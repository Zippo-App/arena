using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Audio
{
    /// <summary>
    /// Plays sounds with a fixed number of voices. When they are all busy the oldest one gives its place,
    /// so a crowded fight never creates new objects.
    /// </summary>
    internal sealed class CuePlayer
    {
        private const int Voices = 28;
        /// <summary>Within this distance a sound has its full volume.</summary>
        private const float FullVolumeMeters = 5f;

        private readonly AudioSource[] _sources = new AudioSource[Voices];
        private readonly Dictionary<SoundCue, float> _lastTimes = new Dictionary<SoundCue, float>();
        private readonly Dictionary<SoundCue, int> _lastClips = new Dictionary<SoundCue, int>();
        private readonly System.Random _random = new System.Random();
        private int _next;

        public CuePlayer(Transform parent)
        {
            for (int index = 0; index < Voices; index++)
            {
                var source = new GameObject("Voice").AddComponent<AudioSource>();
                source.transform.SetParent(parent, false);
                source.playOnAwake = false;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = FullVolumeMeters;
                _sources[index] = source;
            }
        }

        /// <summary>From 0 to 1, already adapted to how loudness is heard.</summary>
        public float Volume { get; set; } = 1f;

        /// <summary>For the interface and for what only the player hears.</summary>
        public void Play(SoundCue cue) => Play(cue, Vector3.zero, 0f, 1f);

        /// <summary>Loudness goes from 0 to 1, over the volume of the sound.</summary>
        public void Play(SoundCue cue, WorldPoint point, float loudness = 1f) =>
            Play(cue, new Vector3(point.X, point.Y, point.Z), 1f, loudness);

        private void Play(SoundCue cue, Vector3 position, float spatialBlend, float loudness)
        {
            if (cue == null || cue.Clips.Count == 0) return;
            float now = Time.unscaledTime;
            if (_lastTimes.TryGetValue(cue, out float last) && now - last < cue.MinSecondsBetween) return;
            _lastTimes[cue] = now;

            AudioSource source = NextVoice();
            source.Stop();
            source.transform.position = position;
            source.spatialBlend = spatialBlend;
            source.maxDistance = Mathf.Max(cue.MaxMeters, FullVolumeMeters + 1f);
            source.clip = NextClip(cue);
            source.volume = cue.Volume * Volume * loudness;
            source.pitch = Mathf.Pow(2f, ((float)_random.NextDouble() * 2f - 1f) * cue.PitchSemitones / 12f);
            source.Play();
        }

        /// <summary>A free voice, or the one that began first.</summary>
        private AudioSource NextVoice()
        {
            for (int tried = 0; tried < Voices; tried++)
            {
                AudioSource source = _sources[(_next + tried) % Voices];
                if (source.isPlaying) continue;
                _next = (_next + tried + 1) % Voices;
                return source;
            }
            AudioSource oldest = _sources[_next];
            _next = (_next + 1) % Voices;
            return oldest;
        }

        /// <summary>Never the same recording twice in a row.</summary>
        private AudioClip NextClip(SoundCue cue)
        {
            int count = cue.Clips.Count;
            if (count == 1) return cue.Clips[0];
            int index = _lastClips.TryGetValue(cue, out int last)
                ? (last + 1 + _random.Next(count - 1)) % count
                : _random.Next(count);
            _lastClips[cue] = index;
            return cue.Clips[index];
        }
    }
}
