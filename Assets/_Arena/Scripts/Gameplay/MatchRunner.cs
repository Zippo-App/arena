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
        public IReadOnlyList<SpawnedPlayer> Players;
        public Func<GameObject, Transform, GameObject> CreateEffect;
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
        private bool _menuIsOpen;
        private float _secondsSincePacket;

        protected MatchSetup Setup { get; private set; }
        protected AttackSystem Attacks { get; private set; }
        protected IReadOnlyList<FighterBody> Bodies => _bodies;
        protected bool HasEnded { get; private set; }
        /// <summary>Seconds since the start, on this machine.</summary>
        protected float Clock { get; private set; }

        public static MatchRunner Begin(MatchSetup setup, bool isHost)
        {
            var match = new GameObject("Match");
            MatchRunner runner = isHost ? (MatchRunner)match.AddComponent<HostMatch>() : match.AddComponent<GuestMatch>();
            runner.Initialize(setup);
            return runner;
        }

        /// <summary>Everything stops at once, although Unity destroys the objects at the end of the frame.</summary>
        public void End()
        {
            enabled = false;
            Setup.Channel.MatchMessageReceived -= OnMessage;
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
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
        protected abstract void OnReleased(FighterBody body, AbilityRelease release);
        protected abstract void OnHit(AttackHit hit);
        protected abstract void OnMessage(string senderId, PacketReader message);
        protected abstract void TickBody(FighterBody body, float deltaSeconds);
        protected abstract void SendPacket();

        /// <summary>Called once, when all the bodies are ready.</summary>
        protected abstract void OnBegin();

        protected virtual void OnFrameEnd()
        {
        }

        protected int IndexOf(FighterBody body) => _bodies.IndexOf(body);

        protected int IndexOf(FighterBody body, AbilityData ability) => CharacterOf(body).AllAbilities.ToList().IndexOf(ability);

        protected void Listen(IDisposable subscription) => _subscriptions.Add(subscription);

        protected CharacterData CharacterOf(FighterBody body)
        {
            Setup.Catalog.TryGetCharacter(body.Fighter.CharacterId, out CharacterData character);
            return character;
        }

        /// <summary>The local player stands still while the menu is open, and everybody does at the end.</summary>
        protected void TickController(FighterBody body, float deltaSeconds)
        {
            bool canAct = !HasEnded && !(_menuIsOpen && body.Fighter.IsLocal);
            if (canAct) body.Controller.Tick(deltaSeconds);
            else body.Controller.Stop();
        }

        private void Initialize(MatchSetup setup)
        {
            Setup = setup;
            var effects = new EffectPool(setup.CreateEffect, transform);
            Attacks = new AttackSystem(_bodies, setup.Assets, effects, transform, body => CharacterOf(body).Element.Color, OnHit);
            _statusVisuals = new StatusVisuals(_bodies, setup.Catalog.Statuses, effects);
            _camera = setup.Camera.gameObject.AddComponent<ShoulderCamera>();

            foreach (SpawnedPlayer player in setup.Players)
            {
                setup.Catalog.TryGetCharacter(player.Player.CharacterId, out CharacterData character);
                var body = new FighterBody(CreateFighter(player, character), setup.Catalog.Movement, player.Model);
                body.Fighter.Released += release => OnReleased(body, release);
                _bodies.Add(body);
            }

            for (int index = 0; index < _bodies.Count; index++)
            {
                FighterBody body = _bodies[index];
                if (body.Fighter.IsLocal)
                {
                    _camera.Begin(setup.Catalog.GameCamera, setup.Settings, body.Transform);
                    body.Controller = new PlayerController(body.Fighter, setup.Catalog.Controls, _camera);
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
            setup.Events.Publish(new MatchStarted(_bodies.Select(body => (IFighterView)body.Fighter).ToList()));
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            Clock += deltaSeconds;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive) continue;
                TickBody(body, deltaSeconds);
                body.Animate(deltaSeconds);
            }

            // Bodies moved by the network do not go through the CharacterController.
            Physics.SyncTransforms();
            Attacks.Tick(deltaSeconds);
            _statusVisuals.Tick();
            OnFrameEnd();

            _secondsSincePacket += deltaSeconds;
            if (_secondsSincePacket < SecondsBetweenPackets) return;
            _secondsSincePacket %= SecondsBetweenPackets;
            SendPacket();
        }

        private void OnEnded()
        {
            HasEnded = true;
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
