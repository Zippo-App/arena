using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Turns what happens in the match into what is felt: camera shake, reactions of the models, lights, dust,
    /// slow motion at the end. It only listens, on every machine, and never changes the result.
    /// </summary>
    public sealed class MatchFeel : IDisposable
    {
        private const float ReducedFlash = 0.3f;
        private const float DustSeconds = 1.2f;
        private const float ChargeLightMeters = 3f;

        private readonly IReadOnlyList<FighterBody> _bodies;
        private readonly MatchSetup _setup;
        private readonly FeelData _feel;
        private readonly ShoulderCamera _camera;
        private readonly EffectPool _effects;
        private readonly EffectLights _lights;
        private readonly IDisposable _subscription;
        private readonly Dictionary<FighterBody, StepTracker> _steps = new Dictionary<FighterBody, StepTracker>();
        private readonly List<(GameObject visual, float endTime)> _dust = new List<(GameObject, float)>();
        /// <summary>Flames and the like around who prepares an ability.</summary>
        private readonly List<(GameObject visual, GameObject prefab, FighterBody body, float endTime)> _charges =
            new List<(GameObject, GameObject, FighterBody, float)>();
        private float _seconds;
        private float _slowSecondsLeft;

        public MatchFeel(IReadOnlyList<FighterBody> bodies, MatchSetup setup, ShoulderCamera camera, EffectPool effects, Transform parent)
        {
            _bodies = bodies;
            _setup = setup;
            _feel = setup.Catalog.Feel;
            _camera = camera;
            _effects = effects;
            _lights = new EffectLights(_feel, parent, camera.transform, bodies);
            _subscription = setup.Events.Subscribe<HitLanded>(OnHit);
        }

        private float FlashStrength =>
            _setup.Settings.GetOption(SettingIds.Flashes) == SettingOptions.ReducedFlashes ? ReducedFlash : 1f;

        /// <summary>For each fighter that enters the match.</summary>
        public void Add(FighterBody body)
        {
            _steps[body] = new StepTracker(_feel.StrideMeters, (kind, speed) => OnStep(body, kind, speed));
            body.Moved += _steps[body].Tick;
        }

        /// <summary>Called when a gesture begins, on every machine.</summary>
        public void OnGesture(FighterBody body, AbilityData ability)
        {
            _setup.Events.Publish(new GestureShown(body.Fighter.PlayerId, ability.Id, PointOf(body.Chest)));
            if (ability.ChargePrefab != null) BeginCharge(body, ability);
            if (!body.Fighter.IsLocal) return;
            if (ability.Delivery == AbilityDelivery.Dash) _camera.Kick(_feel.DashFov);
            else if (ability.Input == CombatInput.Heavy || ability.Input == CombatInput.Ultimate) _camera.Kick(-_feel.HeavyFov);
        }

        public void OnEffect(EffectView view)
        {
            Vector3 position = view.Visual.transform.position;
            if (view.Moment == EffectMoment.Launch) _lights.Follow(view.Visual, view.Color, view.SizeMeters);
            else
            {
                _lights.Flash(position, view.Color, view.SizeMeters);
                float distance = Vector3.Distance(position, _camera.TargetPosition);
                float strength = 1f - Mathf.Clamp01(distance / _feel.ExplosionShakeMeters);
                // A small impact does not shake like an explosion.
                _camera.Shake(_feel.ExplosionShake * strength * Mathf.Clamp01(view.SizeMeters / 4f));
            }
            // Something that stays on the ground after the strike is not a new launch to hear.
            if (view.IsAnnounced)
                _setup.Events.Publish(new EffectShown(view.Owner.Fighter.PlayerId, view.Ability.Id, view.Moment, PointOf(position)));
        }

        public void OnEnded(int winningTeam)
        {
            _camera.BeginOutro();
            foreach (FighterBody body in _bodies)
                if (body.Fighter.IsAlive && body.Fighter.Team == winningTeam) body.Animation?.Celebrate();
            if (_feel.EndSlowSeconds <= 0f) return;
            _slowSecondsLeft = _feel.EndSlowSeconds;
            Time.timeScale = _feel.EndTimeScale;
        }

        public void Tick(float deltaSeconds)
        {
            _seconds += deltaSeconds;
            TickCharges();
            _lights.Tick(deltaSeconds);
            for (int index = _dust.Count - 1; index >= 0; index--)
            {
                if (_seconds < _dust[index].endTime) continue;
                _effects.Return(_setup.Assets.Dust, _dust[index].visual);
                _dust.RemoveAt(index);
            }

            if (_slowSecondsLeft <= 0f) return;
            _slowSecondsLeft -= Time.unscaledDeltaTime;
            if (_slowSecondsLeft <= 0f) Time.timeScale = 1f;
        }

        public void Dispose()
        {
            _subscription.Dispose();
            // Also when somebody leaves during the slow motion.
            Time.timeScale = 1f;
        }

        private void BeginCharge(FighterBody body, AbilityData ability)
        {
            GameObject visual = _effects.Take(ability.ChargePrefab, body.Chest, Quaternion.identity);
            _charges.Add((visual, ability.ChargePrefab, body, _seconds + ability.WindupSeconds));
            if (_setup.Catalog.TryGetCharacter(body.Fighter.CharacterId, out CharacterData character))
                _lights.Follow(visual, character.Element.LightColor, ChargeLightMeters);
        }

        private void TickCharges()
        {
            for (int index = _charges.Count - 1; index >= 0; index--)
            {
                (GameObject visual, GameObject prefab, FighterBody body, float endTime) = _charges[index];
                if (_seconds >= endTime || !body.Fighter.IsAlive || !_bodies.Contains(body))
                {
                    _effects.Return(prefab, visual);
                    _charges.RemoveAt(index);
                }
                else visual.transform.position = body.Chest;
            }
        }

        private void OnHit(HitLanded hit)
        {
            FighterBody target = Find(hit.TargetId);
            FighterBody attacker = Find(hit.AttackerId);
            if (target == null) return;

            HitFeel feel = _feel.For(hit.Damage);
            Vector3 from = attacker?.Chest ?? target.Chest;
            Vector3 direction = target.Chest - from;
            direction.y = 0f;
            target.Animation?.React(direction.normalized, feel, FlashStrength);
            if (target.Fighter.IsLocal) _camera.Shake(feel.ShakeTaken);
            else if (attacker != null && attacker.Fighter.IsLocal) _camera.Shake(feel.ShakeDealt);
            _setup.Events.Publish(new HitShown(hit.AttackerId, hit.TargetId, hit.Damage, hit.IsHeadShot, PointOf(target.Chest), PointOf(from)));
        }

        private void OnStep(FighterBody body, StepKind kind, float fallSpeed)
        {
            Vector3 feet = body.Transform.position;
            _setup.Events.Publish(new StepShown(body.Fighter.PlayerId, kind, PointOf(feet)));
            bool raisesDust = kind == StepKind.Jump || (kind == StepKind.Land && fallSpeed >= _feel.HardLandingSpeed);
            if (raisesDust && _setup.Assets.Dust != null)
                _dust.Add((_effects.Take(_setup.Assets.Dust, feet, Quaternion.identity), _seconds + DustSeconds));
        }

        private FighterBody Find(string playerId)
        {
            foreach (FighterBody body in _bodies)
                if (body.Fighter.PlayerId == playerId) return body;
            return null;
        }

        private static WorldPoint PointOf(Vector3 position) => new WorldPoint(position.x, position.y, position.z);
    }
}
