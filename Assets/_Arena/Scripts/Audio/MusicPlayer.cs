using System.Collections.Generic;
using System.Linq;
using Arena.Data;
using UnityEngine;

namespace Arena.Audio
{
    /// <summary>
    /// The music of the menus, the one of the match in layers that play together, and the ambience.
    /// Layers never stop: only their volume follows the fight, so they stay on the same beat.
    /// </summary>
    internal sealed class MusicPlayer
    {
        /// <summary>Time for Unity to prepare all the layers before they begin on the same sample.</summary>
        private const double StartDelaySeconds = 0.2;
        /// <summary>How far over its threshold the fight has to be for a layer to be at full volume.</summary>
        private const float LayerBlend = 0.15f;

        private readonly SoundData _data;
        private readonly AudioSource _menu;
        private readonly AudioSource _ambience;
        private readonly List<AudioSource> _layers;
        private bool _isMatch;

        public MusicPlayer(SoundData data, Transform parent)
        {
            _data = data;
            _menu = Create(data.MenuMusic, parent);
            _ambience = Create(data.Ambience, parent);
            _layers = data.MatchMusic.Select(clip => Create(clip, parent)).ToList();
            _ambience.Play();
        }

        public float MusicVolume { get; set; } = 1f;
        public float EffectsVolume { get; set; } = 1f;
        /// <summary>From 0, calm, to 1.</summary>
        public float Intensity { get; set; }

        public void SetMatch(bool isMatch)
        {
            if (_isMatch == isMatch) return;
            _isMatch = isMatch;
            if (!isMatch) return;
            double start = AudioSettings.dspTime + StartDelaySeconds;
            foreach (AudioSource layer in _layers)
            {
                layer.Stop();
                layer.PlayScheduled(start);
            }
        }

        public void Tick(float deltaSeconds)
        {
            float step = deltaSeconds / _data.MusicFadeSeconds;
            Fade(_menu, _isMatch ? 0f : MusicVolume * _data.MusicVolume, step);
            if (!_isMatch && !_menu.isPlaying) _menu.Play();
            else if (_isMatch && _menu.volume <= 0f) _menu.Stop();
            Fade(_ambience, EffectsVolume * _data.AmbienceVolume * (_isMatch ? 1f : 0.5f), step);
            for (int index = 0; index < _layers.Count; index++)
            {
                float from = _data.MatchMusicFrom[index];
                float amount = from <= 0f ? 1f : Mathf.Clamp01((Intensity - from) / LayerBlend);
                Fade(_layers[index], _isMatch ? amount * MusicVolume * _data.MusicVolume : 0f, step);
                if (!_isMatch && _layers[index].volume <= 0f) _layers[index].Stop();
            }
        }

        private static void Fade(AudioSource source, float target, float step) =>
            source.volume = Mathf.MoveTowards(source.volume, target, step);

        private static AudioSource Create(AudioClip clip, Transform parent)
        {
            var source = new GameObject(clip.name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            // Never given up in favour of an effect.
            source.priority = 0;
            return source;
        }
    }
}
