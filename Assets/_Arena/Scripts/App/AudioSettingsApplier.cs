using System;
using Arena.Core;
using UnityEngine;

namespace Arena.App
{
    /// <summary>Applies the master volume. Music and effects have their own in Arena.Audio.</summary>
    public sealed class AudioSettingsApplier : IDisposable
    {
        private readonly ISettingsService _settings;
        private readonly IDisposable _subscription;

        public AudioSettingsApplier(ISettingsService settings, IEventBus events)
        {
            _settings = settings;
            _subscription = events.Subscribe<SettingChanged>(changed =>
            {
                if (changed.SettingId == SettingIds.MasterVolume) Apply();
            });
            Apply();
        }

        public void Dispose() => _subscription.Dispose();

        private void Apply() => AudioListener.volume = _settings.GetNumber(SettingIds.MasterVolume);
    }
}
