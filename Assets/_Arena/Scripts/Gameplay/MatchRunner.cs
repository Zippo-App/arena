using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    public enum PlayerControl
    {
        /// <summary>Keyboard and mouse of this machine.</summary>
        Local,
        Simulated,
        /// <summary>A person on another machine.</summary>
        Remote
    }

    /// <summary>A player already placed on their spawn point.</summary>
    public readonly struct SpawnedPlayer
    {
        public SpawnedPlayer(MatchPlayer player, PlayerControl control, GameObject model)
        {
            Player = player;
            Control = control;
            Model = model;
        }

        public MatchPlayer Player { get; }
        public PlayerControl Control { get; }
        public GameObject Model { get; }
    }

    /// <summary>Everything a match needs from the rest of the game.</summary>
    public sealed class MatchSetup
    {
        public GameCatalog Catalog;
        public GameplayAssets Assets;
        public ArenaData Arena;
        /// <summary>How long everybody stands still at the start of each round.</summary>
        public float IntroSeconds;
        public MatchFormat Format = MatchFormat.Single;
        public IReadOnlyList<SpawnedPlayer> Players;
        public Func<GameObject, Transform, GameObject> CreateEffect;
        public Func<CharacterData, GameObject> CreateModel;
        public Camera Camera;
        public ISettingsService Settings;
        public IEventBus Events;
        public IMatchChannel Channel;
    }

    /// <summary>
    /// What a match has in common on every machine: bodies, attacks, camera and cursor.
    /// <see cref="HostMatch"/> decides what happens, <see cref="GuestMatch"/> shows it.
    /// </summary>
    public abstract class MatchRunner : MonoBehaviour
    {
        protected const float SecondsBetweenPackets = 1f / 30f;

        private readonly List<FighterBody> _bodies = new List<FighterBody>();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private ShoulderCamera _camera;
        private StatusVisuals _statusVisuals;
        private MatchFeel _feel;
        private StructureHighlight _highlight;
        private EnemyOutlines _outlines;
        private SalvoQueue _salvos;
        /// <summary>Where each fighter begins a round, in the order of the bodies.</summary>
        private readonly List<Pose> _starts = new List<Pose>();
        private float _fightTime;
        private int _countdown;
        private int _shownSeconds;
        private bool _menuIsOpen;
        private bool _structureIsAimed;
        private float _secondsSincePacket;

        protected MatchSetup Setup { get; private set; }
        protected AttackSystem Attacks { get; private set; }
        protected IReadOnlyList<FighterBody> Bodies => _bodies;
        /// <summary>The fighter of the player who is at this machine.</summary>
        protected FighterBody Local { get; private set; }
        protected bool HasEnded { get; private set; }
        /// <summary>From 1.</summary>
        protected int Round { get; private set; } = 1;
        /// <summary>The round is over and the next one has not begun yet.</summary>
        protected bool IsRoundOver { get; private set; }
        /// <summary>Nothing that happens now can change the result.</summary>
        protected bool IsDecided => HasEnded || IsRoundOver;
        /// <summary>When the countdown of this round ends, on <see cref="Clock"/>.</summary>
        protected float FightTime => _fightTime;
        protected bool IsTimeOver => Setup.Format.HasLimit && Clock >= _fightTime + Setup.Format.RoundSeconds;
        /// <summary>Seconds since the start of the match, on this machine.</summary>
        protected float Clock { get; private set; }
        /// <summary>During the countdown nobody acts and no value changes.</summary>
        protected bool IsWaiting => Clock < _fightTime;
        /// <summary>Null in normal matches.</summary>
        protected virtual ITrainingControls Training => null;

        public static MatchRunner Begin(MatchSetup setup, bool isHost)
        {
            if (isHost) return Begin<HostMatch>(setup);
            return Begin<GuestMatch>(setup);
        }

        public static T Begin<T>(MatchSetup setup) where T : MatchRunner
        {
            T runner = new GameObject("Match").AddComponent<T>();
            runner.Initialize(setup);
            return runner;
        }

        /// <summary>Everything stops at once, although Unity destroys the objects at the end of the frame.</summary>
        public void End()
        {
            enabled = false;
            Setup.Channel.MatchMessageReceived -= OnMessage;
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            _feel.Dispose();
            _outlines.Dispose();
            _camera.enabled = false;
            Destroy(_camera);
            Destroy(gameObject);
            SetCursorFree(true);
        }

        /// <summary>Called when somebody leaves the room during the match.</summary>
        public virtual void KeepOnly(ICollection<string> playerIds)
        {
        }

        protected abstract IFighter CreateFighter(SpawnedPlayer player, CharacterData character);
        protected abstract FighterController CreateController(FighterBody body, SpawnedPlayer player);
        /// <param name="shot">Several calls, with growing numbers, for an ability that shoots several projectiles.</param>
        protected abstract void OnReleased(FighterBody body, AbilityRelease release, int shot);
        protected abstract void OnHit(AttackHit hit);
        /// <summary>An enemy is on a crack or on a trail.</summary>
        protected abstract void OnStepped(GroundContact contact);
        protected abstract void OnMessage(string senderId, PacketReader message);
        protected abstract void TickBody(FighterBody body, float deltaSeconds);
        protected abstract void SendPacket();

        /// <summary>Called for each fighter that enters, before it has a controller.</summary>
        protected virtual void OnAdded(FighterBody body)
        {
        }

        /// <summary>The values of a fighter go back to the ones of the start.</summary>
        protected abstract void RestartFighter(FighterBody body);

        /// <summary>Called once, when all the bodies are ready.</summary>
        protected abstract void OnBegin();

        protected virtual void OnFrameEnd()
        {
        }

        protected int IndexOf(FighterBody body) => _bodies.IndexOf(body);

        protected int IndexOf(FighterBody body, AbilityData ability) => CharacterOf(body).AllAbilities.ToList().IndexOf(ability);

        /// <summary>Another fighter takes the place of the local one. The model is already where it has to be.</summary>
        protected FighterBody ReplaceLocal(FighterBody current, SpawnedPlayer player)
        {
            Attacks.Clear();
            _salvos.Clear();
            // Disabled now, because Unity destroys it only at the end of the frame.
            current.Transform.gameObject.SetActive(false);
            Destroy(current.Transform.gameObject);

            FighterBody body = CreateBody(player);
            _bodies[IndexOf(current)] = body;
            Local = body;
            _camera.Retarget(body.Transform);
            body.Controller = CreateLocalController(body);
            return body;
        }

        /// <summary>Everybody goes back to the start, as in a new match. Who has left the room stays out.</summary>
        protected void BeginRound(int number, IReadOnlyList<bool> isPresent)
        {
            Round = number;
            IsRoundOver = false;
            Attacks.Clear();
            _salvos.Clear();
            for (int index = 0; index < _bodies.Count; index++)
            {
                if (!isPresent[index]) continue;
                FighterBody body = _bodies[index];
                Pose start = _starts[index];
                RestartFighter(body);
                body.Transform.rotation = start.rotation;
                body.Return(start.position);
                body.Controller.Restart(start.position, start.rotation.eulerAngles.y);
                if (body == Local) _camera.Face(start.rotation.eulerAngles.y);
            }
            Physics.SyncTransforms();
            Setup.Events.Publish(new RoundStarted(number));
            BeginCountdown();
        }

        /// <summary>Where a fighter begins every round.</summary>
        protected Vector3 StartOf(FighterBody body) => _starts[IndexOf(body)].position;

        protected void Listen(IDisposable subscription) => _subscriptions.Add(subscription);

        protected CharacterData CharacterOf(FighterBody body)
        {
            Setup.Catalog.TryGetCharacter(body.Fighter.CharacterId, out CharacterData character);
            return character;
        }

        /// <summary>The local player stands still while the menu is open, and everybody does when the round is over.</summary>
        protected void TickController(FighterBody body, float deltaSeconds)
        {
            bool canAct = !IsDecided && !IsWaiting && !(_menuIsOpen && body.Fighter.IsLocal);
            if (canAct) body.Controller.Tick(deltaSeconds);
            else body.Controller.Stop();
        }

        private void Initialize(MatchSetup setup)
        {
            Setup = setup;
            var effects = new EffectPool(setup.CreateEffect, transform);
            Attacks = new AttackSystem(
                _bodies, setup.Assets, setup.Catalog.Hits, effects, transform, CharacterOf, OnHit, OnStepped, view => _feel.OnEffect(view));
            _salvos = new SalvoQueue(OnReleased);
            _statusVisuals = new StatusVisuals(_bodies, setup.Catalog.Statuses, effects);
            _camera = setup.Camera.gameObject.AddComponent<ShoulderCamera>();
            _feel = new MatchFeel(_bodies, setup, _camera, effects, transform);
            _highlight = new StructureHighlight();

            foreach (SpawnedPlayer player in setup.Players)
            {
                _bodies.Add(CreateBody(player));
                _starts.Add(new Pose(player.Model.transform.position, player.Model.transform.rotation));
            }
            Local = _bodies.First(body => body.Fighter.IsLocal);

            for (int index = 0; index < _bodies.Count; index++)
            {
                FighterBody body = _bodies[index];
                if (body.Fighter.IsLocal)
                {
                    _camera.Begin(setup.Catalog.GameCamera, setup.Catalog.Feel, setup.Settings, body.Transform);
                    body.Controller = CreateLocalController(body);
                }
                else
                {
                    body.Controller = CreateController(body, setup.Players[index]);
                }
            }

            FeelData feel = setup.Catalog.Feel;
            _outlines = new EnemyOutlines(feel.EnemyShader, feel.EnemyOutlineColor, feel.EnemyOutlineWidth);
            foreach (FighterBody body in _bodies)
                if (body.Fighter.Team != Local.Fighter.Team) _outlines.Add(body.Transform.gameObject);

            Listen(setup.Events.Subscribe<MatchMenuChanged>(OnMenuChanged));
            Listen(setup.Events.Subscribe<MatchEnded>(ended => OnEnded(ended.WinningTeam)));
            Listen(setup.Events.Subscribe<RoundEnded>(_ => IsRoundOver = true));
            setup.Channel.MatchMessageReceived += OnMessage;
            OnBegin();
            SetCursorFree(false);
            setup.Events.Publish(new MatchStarted(
                _bodies.Select(body => (IFighterView)body.Fighter).ToList(), new FighterPlaces(_bodies, setup.Camera.transform), Training));
            BeginCountdown();
        }

        private FighterBody CreateBody(SpawnedPlayer player)
        {
            Setup.Catalog.TryGetCharacter(player.Player.CharacterId, out CharacterData character);
            var body = new FighterBody(CreateFighter(player, character), Setup.Catalog.Movement, player.Model);
            body.Fighter.Released += release =>
            {
                release = WithStructure(body, release);
                OnReleased(body, release, 0);
                _salvos.Add(body, release);
            };
            body.Fighter.MoveStarted += ability => ShowGesture(body, ability);
            if (character.StructureThrow != null)
                body.Fighter.MoveStarted += ability =>
                {
                    if (ability.Input == CombatInput.Heavy) Attacks.Grab(body);
                };
            _feel.Add(body);
            OnAdded(body);
            return body;
        }

        /// <summary>A heavy attack begun on an own structure throws it. The cost and the combo stay the ones of the heavy attack.</summary>
        private AbilityRelease WithStructure(FighterBody body, AbilityRelease release)
        {
            bool isThrown = release.Ability.Input == CombatInput.Heavy && Attacks.HasGrabbed(body);
            return isThrown ? new AbilityRelease(CharacterOf(body).StructureThrow, release.ComboAttackId) : release;
        }

        /// <summary>The local player sees which structure the heavy attack would throw, and the interface is told.</summary>
        private void TickAimedStructure(float deltaSeconds)
        {
            bool canThrow = Local.Fighter.IsAlive && CharacterOf(Local).StructureThrow != null;
            GameObject aimed = canThrow ? Attacks.AimedStructure(Local) : null;
            _highlight.Tick(aimed, deltaSeconds);
            bool isAimed = aimed != null;
            if (isAimed == _structureIsAimed) return;
            _structureIsAimed = isAimed;
            Setup.Events.Publish(new StructureAimed(isAimed));
        }

        /// <summary>For a gesture that begins now on this machine.</summary>
        protected void ShowGesture(FighterBody body, AbilityData ability) => _feel.OnGesture(body, ability);

        private void BeginCountdown()
        {
            _fightTime = Clock + Setup.IntroSeconds;
            _countdown = -1;
            _shownSeconds = -1;
            ShowTime();
            if (!IsWaiting) return;
            _camera.BeginIntro(Setup.IntroSeconds);
            Count();
        }

        private void ShowTime()
        {
            if (!Setup.Format.HasLimit || IsDecided) return;
            float seconds = Setup.Format.RoundSeconds - Mathf.Max(0f, Clock - _fightTime);
            int secondsLeft = Mathf.Max(0, Mathf.CeilToInt(seconds));
            if (secondsLeft == _shownSeconds) return;
            _shownSeconds = secondsLeft;
            Setup.Events.Publish(new RoundTimeChanged(secondsLeft));
        }

        private void Count()
        {
            int secondsLeft = Mathf.Max(0, Mathf.CeilToInt(_fightTime - Clock));
            if (secondsLeft == _countdown) return;
            _countdown = secondsLeft;
            Setup.Events.Publish(new CountdownChanged(secondsLeft));
        }

        private FighterController CreateLocalController(FighterBody body) =>
            new PlayerController(body.Fighter, Setup.Catalog.Controls, _camera);

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            bool wasWaiting = IsWaiting;
            Clock += deltaSeconds;
            if (wasWaiting) Count();
            ShowTime();
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive) continue;
                TickBody(body, deltaSeconds);
                // Who has just been eliminated falls: another pose would make them stand again.
                if (body.Fighter.IsAlive) body.Animate(deltaSeconds);
            }

            // Bodies moved by the network do not go through the CharacterController.
            Physics.SyncTransforms();
            if (!IsDecided) _salvos.Tick(deltaSeconds);
            Attacks.Tick(deltaSeconds);
            _statusVisuals.Tick();
            _feel.Tick(deltaSeconds);
            TickAimedStructure(deltaSeconds);
            OnFrameEnd();

            _secondsSincePacket += deltaSeconds;
            if (_secondsSincePacket < SecondsBetweenPackets) return;
            _secondsSincePacket %= SecondsBetweenPackets;
            SendPacket();
        }

        private void OnEnded(int winningTeam)
        {
            HasEnded = true;
            _feel.OnEnded(winningTeam);
            SetCursorFree(true);
        }

        private void OnMenuChanged(MatchMenuChanged change)
        {
            _menuIsOpen = change.IsOpen;
            SetCursorFree(_menuIsOpen || HasEnded);
        }

        private static void SetCursorFree(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }
    }
}
