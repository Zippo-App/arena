using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Arena.Audio
{
    /// <summary>Listens to what happens in the game and decides what is heard.</summary>
    public sealed class AudioDirector : IDisposable
    {
        private const float HeartbeatSeconds = 0.95f;
        /// <summary>How much a hit that involves the player lights up the music.</summary>
        private const float IntensityPerHit = 0.22f;
        private const float LowHealthIntensity = 0.7f;

        private readonly SoundData _data;
        private readonly ISettingsService _settings;
        private readonly GameObject _root;
        private readonly CuePlayer _cues;
        private readonly MusicPlayer _music;
        private readonly IDisposable[] _subscriptions;
        private IFighterView _local;
        private bool _isTraining;
        private bool _isFighting;
        private bool _wasUltimateReady;
        private float _heartbeatSeconds;
        private float _heat;

        public AudioDirector(SoundData data, ISettingsService settings, IEventBus events)
        {
            _data = data;
            _settings = settings;
            _root = new GameObject("Audio");
            Object.DontDestroyOnLoad(_root);
            _cues = new CuePlayer(_root.transform);
            _music = new MusicPlayer(data, _root.transform);
            ApplyVolumes();

            _subscriptions = new[]
            {
                events.Subscribe<SettingChanged>(_ => ApplyVolumes()),
                events.Subscribe<InterfaceTouched>(touched => _cues.Play(touched.Touch == InterfaceTouch.Hover ? data.Hover : data.Click)),
                events.Subscribe<MatchStarted>(started => Begin(started.Fighters.First(fighter => fighter.IsLocal), started.Training != null)),
                events.Subscribe<LocalFighterChanged>(changed => Follow(changed.Fighter)),
                events.Subscribe<CountdownChanged>(countdown => _cues.Play(countdown.SecondsLeft > 0 ? data.Countdown : data.Fight)),
                events.Subscribe<GestureShown>(gesture => _cues.Play(data.For(gesture.AbilityId)?.Gesture, gesture.Point, LoudnessOf(gesture.PlayerId))),
                events.Subscribe<EffectShown>(OnEffect),
                events.Subscribe<StepShown>(OnStep),
                events.Subscribe<HitShown>(OnHit),
                events.Subscribe<FighterEliminated>(_ => _cues.Play(data.Eliminated)),
                events.Subscribe<ComboCompleted>(combo => PlayForLocal(combo.PlayerId, data.ComboCompleted)),
                events.Subscribe<ComboMissed>(combo => PlayForLocal(combo.PlayerId, data.ComboMissed)),
                events.Subscribe<SignatureCancelUsed>(cancel => PlayForLocal(cancel.PlayerId, data.SignatureCancel)),
                events.Subscribe<BurnoutChanged>(burnout =>
                    PlayForLocal(burnout.PlayerId, burnout.Active ? data.BurnoutBegins : data.BurnoutEnds)),
                events.Subscribe<MatchEnded>(OnEnded)
            };
        }

        /// <summary>The match is closed and the menus are back.</summary>
        public void LeaveMatch()
        {
            _local = null;
            _isFighting = false;
            _music.SetMatch(false);
        }

        public void Tick(float deltaSeconds)
        {
            _heat = Mathf.Max(0f, _heat - deltaSeconds / _data.CalmSeconds);
            bool isInDanger = _isFighting && _local.IsAlive && _local.Health / _local.MaxHealth <= _data.HeartbeatHealth;
            _music.Intensity = Mathf.Max(_heat, isInDanger ? LowHealthIntensity : 0f);
            _music.Tick(deltaSeconds);
            if (!_isFighting) return;

            bool isReady = _local.UltimatePercent >= 100f;
            if (isReady && !_wasUltimateReady) _cues.Play(_data.UltimateReady);
            _wasUltimateReady = isReady;

            _heartbeatSeconds -= deltaSeconds;
            if (!isInDanger || _heartbeatSeconds > 0f) return;
            _heartbeatSeconds = HeartbeatSeconds;
            _cues.Play(_data.Heartbeat);
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions) subscription.Dispose();
            Object.Destroy(_root);
        }

        private void Begin(IFighterView local, bool isTraining)
        {
            _isTraining = isTraining;
            Follow(local);
            _isFighting = true;
            _heat = 0f;
            _heartbeatSeconds = 0f;
            _music.SetMatch(true);
        }

        private void Follow(IFighterView local)
        {
            _local = local;
            _wasUltimateReady = local.UltimatePercent >= 100f;
        }

        private void OnEffect(EffectShown effect)
        {
            AbilitySounds sounds = _data.For(effect.AbilityId);
            if (sounds != null) _cues.Play(effect.Moment == EffectMoment.Launch ? sounds.Launch : sounds.Impact, effect.Point, LoudnessOf(effect.OwnerId));
        }

        /// <summary>A dummy that shoots all the time would cover everything else.</summary>
        private float LoudnessOf(string playerId) =>
            _isTraining && _local != null && playerId != _local.PlayerId ? _data.DummyVolume : 1f;

        private void OnStep(StepShown step) =>
            _cues.Play(step.Kind == StepKind.Run ? _data.Run : step.Kind == StepKind.Jump ? _data.Jump : _data.Land, step.Point);

        private void OnHit(HitShown hit)
        {
            if (_local == null) return;
            bool isTaken = hit.TargetId == _local.PlayerId;
            bool isDealt = hit.AttackerId == _local.PlayerId;
            if (isTaken) _cues.Play(_data.HitTaken);
            else if (isDealt) _cues.Play(_data.HitDealt(hit.Damage, hit.IsHeadShot));
            if (isTaken || isDealt) _heat = Mathf.Min(1f, _heat + IntensityPerHit);
        }

        private void OnEnded(MatchEnded ended)
        {
            if (_local == null) return;
            _isFighting = false;
            _heat = 0f;
            _cues.Play(ended.WinningTeam == _local.Team ? _data.Victory : _data.Defeat);
        }

        private void PlayForLocal(string playerId, SoundCue cue)
        {
            if (_local != null && playerId == _local.PlayerId) _cues.Play(cue);
        }

        private void ApplyVolumes()
        {
            _cues.Volume = Loudness(SettingIds.EffectsVolume);
            _music.EffectsVolume = _cues.Volume;
            _music.MusicVolume = Loudness(SettingIds.MusicVolume);
        }

        /// <summary>Squared, because the ear does not hear volume in a linear way.</summary>
        private float Loudness(string settingId)
        {
            float value = _settings.GetNumber(settingId);
            return value * value;
        }
    }
}
