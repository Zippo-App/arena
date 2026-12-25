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
        /// <summary>How long everybody stands still at the start.</summary>
        public float IntroSeconds;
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
        private SalvoQueue _salvos;
        private int _countdown;
        private bool _menuIsOpen;
        private bool _structureIsAimed;
        private float _secondsSincePacket;

        protected MatchSetup Setup { get; private set; }
        protected AttackSystem Attacks { get; private set; }
        protected IReadOnlyList<FighterBody> Bodies => _bodies;
        protected bool HasEnded { get; private set; }
        /// <summary>Seconds since the start, on this machine.</summary>
        protected float Clock { get; private set; }
        /// <summary>During the countdown nobody acts and no value changes.</summary>
        protected bool IsWaiting => Clock < Setup.IntroSeconds;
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

        /// <summary>At every frame, for who is in the air while a fighter with a status for it is in the match.</summary>
        protected virtual void OnAirborne(FighterBody body, StatusEffectData status, FighterBody source)
        {
        }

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
            _camera.Retarget(body.Transform);
            body.Controller = CreateLocalController(body);
            return body;
        }

        protected void Listen(IDisposable subscription) => _subscriptions.Add(subscription);

        protected CharacterData CharacterOf(FighterBody body)
        {
            Setup.Catalog.TryGetCharacter(body.Fighter.CharacterId, out CharacterData character);
            return character;
        }

        /// <summary>The local player stands still while the menu is open, and everybody does at the end.</summary>
        protected void TickController(FighterBody body, float deltaSeconds)
        {
            bool canAct = !HasEnded && !IsWaiting && !(_menuIsOpen && body.Fighter.IsLocal);
            if (canAct) body.Controller.Tick(deltaSeconds);
            else body.Controller.Stop();
        }

        private void Initialize(MatchSetup setup)
        {
            Setup = setup;
            var effects = new EffectPool(setup.CreateEffect, transform);
            Attacks = new AttackSystem(
                _bodies, setup.Assets, effects, transform, CharacterOf, OnHit, OnStepped, view => _feel.OnEffect(view));
            _salvos = new SalvoQueue(OnReleased);
            _statusVisuals = new StatusVisuals(_bodies, setup.Catalog.Statuses, effects);
            _camera = setup.Camera.gameObject.AddComponent<ShoulderCamera>();
            _feel = new MatchFeel(_bodies, setup, _camera, effects, transform);
            _highlight = new StructureHighlight();

            foreach (SpawnedPlayer player in setup.Players) _bodies.Add(CreateBody(player));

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

            Listen(setup.Events.Subscribe<MatchMenuChanged>(OnMenuChanged));
            Listen(setup.Events.Subscribe<MatchEnded>(_ => OnEnded()));
            setup.Channel.MatchMessageReceived += OnMessage;
            OnBegin();
            SetCursorFree(false);
            setup.Events.Publish(new MatchStarted(_bodies.Select(body => (IFighterView)body.Fighter).ToList(), Training));
            if (!IsWaiting) return;
            _camera.BeginIntro(setup.IntroSeconds);
            Count();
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
            FighterBody local = _bodies.First(body => body.Fighter.IsLocal);
            bool canThrow = local.Fighter.IsAlive && CharacterOf(local).StructureThrow != null;
            GameObject aimed = canThrow ? Attacks.AimedStructure(local) : null;
            _highlight.Tick(aimed, deltaSeconds);
            bool isAimed = aimed != null;
            if (isAimed == _structureIsAimed) return;
            _structureIsAimed = isAimed;
            Setup.Events.Publish(new StructureAimed(isAimed));
        }

        /// <summary>For a gesture that begins now on this machine.</summary>
        protected void ShowGesture(FighterBody body, AbilityData ability) => _feel.OnGesture(body, ability);

        private void Count()
        {
            int secondsLeft = Mathf.CeilToInt(Setup.IntroSeconds - Clock);
            if (secondsLeft < 0 || (secondsLeft == _countdown && Clock > 0f)) return;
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
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive) continue;
                TickBody(body, deltaSeconds);
                body.Animate(deltaSeconds);
            }

            // Bodies moved by the network do not go through the CharacterController.
            Physics.SyncTransforms();
            TickAir();
            if (!HasEnded) _salvos.Tick(deltaSeconds);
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

        /// <summary>
        /// The rule of who masters the air: everybody in flight has its status, and its enemies fall more slowly.
        /// Each machine works it out, because a fighter falls on the machine of its player.
        /// </summary>
        private void TickAir()
        {
            foreach (FighterBody body in _bodies) body.FallMultiplier = 1f;
            foreach (FighterBody source in _bodies)
            {
                StatusEffectData status = CharacterOf(source).StatusEffect;
                if (!source.Fighter.IsAlive || status == null || !status.MarksAirborne) continue;
                foreach (FighterBody body in _bodies)
                {
                    if (!body.Fighter.IsAlive || !body.IsAirborne) continue;
                    OnAirborne(body, status, source);
                    // Two of them do not slow the fall twice.
                    if (body.Fighter.Team != source.Fighter.Team) body.FallMultiplier = 1f - status.FallSlowPercent / 100f;
                }
            }
        }

        private void OnEnded()
        {
            HasEnded = true;
            _feel.OnEnded();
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
