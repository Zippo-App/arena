using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>A player already placed on their spawn point.</summary>
    public readonly struct SpawnedPlayer
    {
        public SpawnedPlayer(MatchPlayer player, bool isLocal, GameObject model)
        {
            Player = player;
            IsLocal = isLocal;
            Model = model;
        }

        public MatchPlayer Player { get; }
        public bool IsLocal { get; }
        public GameObject Model { get; }
    }

    /// <summary>Runs one match, from the first frame to the last team standing.</summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        private readonly List<FighterBody> _bodies = new List<FighterBody>();
        private GameCatalog _catalog;
        private IEventBus _events;
        private AttackSystem _attacks;
        private ShoulderCamera _camera;
        private IDisposable _menuSubscription;
        private bool _menuIsOpen;
        private bool _hasEnded;

        public static MatchRunner Begin(
            GameCatalog catalog, GameplayAssets assets, ArenaData arena, IReadOnlyList<SpawnedPlayer> players,
            Func<GameObject, Transform, GameObject> createEffect, Camera camera, ISettingsService settings, IEventBus events)
        {
            var runner = new GameObject("Match").AddComponent<MatchRunner>();
            runner.Initialize(catalog, assets, arena, players, createEffect, camera, settings, events);
            return runner;
        }

        private void Initialize(
            GameCatalog catalog, GameplayAssets assets, ArenaData arena, IReadOnlyList<SpawnedPlayer> players,
            Func<GameObject, Transform, GameObject> createEffect, Camera camera, ISettingsService settings, IEventBus events)
        {
            _catalog = catalog;
            _events = events;
            _attacks = new AttackSystem(_bodies, assets, new EffectPool(createEffect, transform), ColorOf, OnHit);

            foreach (SpawnedPlayer spawned in players) _bodies.Add(CreateBody(spawned));

            _camera = camera.gameObject.AddComponent<ShoulderCamera>();
            foreach (FighterBody body in _bodies)
            {
                if (body.Fighter.IsLocal)
                {
                    _camera.Begin(catalog.GameCamera, settings, body.Transform);
                    body.Controller = new PlayerController(body.Fighter, catalog.Controls, _camera);
                }
                else
                {
                    body.Controller = new BotController(body, _bodies, catalog.Bots, catalog.Combos.Combos, arena.EngagementRangeMeters);
                }
            }

            _menuSubscription = events.Subscribe<MatchMenuChanged>(OnMenuChanged);
            SetCursorFree(false);
            events.Publish(new MatchStarted(_bodies.Select(body => (IFighterView)body.Fighter).ToList()));
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            foreach (FighterBody body in _bodies)
            {
                if (!body.Fighter.IsAlive) continue;

                bool canAct = !_hasEnded && !(_menuIsOpen && body.Fighter.IsLocal);
                if (canAct) body.Controller.Tick(deltaSeconds);
                else body.Controller.Stop();
                body.Fighter.Tick(deltaSeconds);
                body.Tick(deltaSeconds);
            }
            _attacks.Tick(deltaSeconds);
            // After all the attacks of the frame, so fighters who fall together are treated the same.
            if (!_hasEnded) CheckEnd();
        }

        /// <summary>Everything stops at once, although Unity destroys the objects at the end of the frame.</summary>
        public void End()
        {
            enabled = false;
            _menuSubscription.Dispose();
            _camera.enabled = false;
            Destroy(_camera);
            Destroy(gameObject);
            SetCursorFree(true);
        }

        private FighterBody CreateBody(SpawnedPlayer spawned)
        {
            _catalog.TryGetCharacter(spawned.Player.CharacterId, out CharacterData character);
            var fighter = new Fighter(
                spawned.Player, spawned.IsLocal, character, _catalog.Fatigue, _catalog.Combos, _catalog.Ultimate, _events);
            var body = new FighterBody(fighter, _catalog.Movement, spawned.Model);
            fighter.Released += release => OnReleased(body, release);
            return body;
        }

        private void OnReleased(FighterBody body, AbilityRelease release)
        {
            switch (release.Ability.Delivery)
            {
                case AbilityDelivery.Projectile:
                    _attacks.LaunchProjectile(body, release);
                    break;
                case AbilityDelivery.Area:
                    _attacks.PlaceStrike(body, release);
                    break;
                case AbilityDelivery.Dash:
                    body.Dash(release.Ability);
                    body.Fighter.ResolveAttack(release.ComboAttackId, false);
                    break;
                default:
                    body.Fighter.ResolveAttack(release.ComboAttackId, false);
                    break;
            }
        }

        private void OnHit(FighterBody attacker, FighterBody target, float damage)
        {
            if (_hasEnded || !target.Fighter.IsAlive) return;

            target.Fighter.TakeDamage(damage);
            attacker.Fighter.OnDamageDealt(damage);
            _events.Publish(new HitLanded(attacker.Fighter.PlayerId, target.Fighter.PlayerId, damage));
            if (target.Fighter.IsAlive) return;

            target.Remove();
            _events.Publish(new FighterEliminated(target.Fighter.PlayerId, attacker.Fighter.PlayerId));
        }

        private void CheckEnd()
        {
            List<int> teams = _bodies.Where(body => body.Fighter.IsAlive).Select(body => body.Fighter.Team).Distinct().ToList();
            if (teams.Count > 1) return;

            _hasEnded = true;
            SetCursorFree(true);
            _events.Publish(new MatchEnded(teams.Count == 1 ? teams[0] : MatchEnded.NoTeam));
        }

        private void OnMenuChanged(MatchMenuChanged change)
        {
            _menuIsOpen = change.IsOpen;
            SetCursorFree(_menuIsOpen || _hasEnded);
        }

        private Color ColorOf(FighterBody body)
        {
            _catalog.TryGetCharacter(body.Fighter.CharacterId, out CharacterData character);
            return character.Element.Color;
        }

        private static void SetCursorFree(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }
    }
}
