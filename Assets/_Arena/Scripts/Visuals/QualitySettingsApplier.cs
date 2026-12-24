using System;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arena.Visuals
{
    /// <summary>
    /// Applies the graphics level and the frame limit chosen by the player. The pipeline is an asset of the
    /// project, so its values are put back at the end or the editor would keep the last choice.
    /// </summary>
    public sealed class QualitySettingsApplier : IDisposable
    {
        private const string MonitorOption = "vsync";
        private const string FreeOption = "free";

        private readonly QualityData _data;
        private readonly ISettingsService _settings;
        private readonly IDisposable _subscription;
        private readonly Action<GraphicsLevel> _onChanged;
        private readonly UniversalRenderPipelineAsset _pipeline;
        private readonly int _msaa;
        private readonly float _scale;
        private readonly float _shadows;

        public QualitySettingsApplier(QualityData data, ISettingsService settings, IEventBus events, Action<GraphicsLevel> onChanged)
        {
            _data = data;
            _settings = settings;
            _onChanged = onChanged;
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null)
            {
                _msaa = _pipeline.msaaSampleCount;
                _scale = _pipeline.renderScale;
                _shadows = _pipeline.shadowDistance;
            }

            _subscription = events.Subscribe<SettingChanged>(changed =>
            {
                if (changed.SettingId == SettingIds.Quality) ApplyLevel();
                else if (changed.SettingId == SettingIds.FrameLimit) ApplyFrameLimit();
            });
            ApplyLevel();
            ApplyFrameLimit();
        }

        public GraphicsLevel Level { get; private set; }

        public void Dispose()
        {
            _subscription.Dispose();
            if (_pipeline != null) SetPipeline(_msaa, _scale, _shadows);
        }

        private void ApplyLevel()
        {
            Level = _data.Find(_settings.GetOption(SettingIds.Quality));
            if (_pipeline != null) SetPipeline(Level.MsaaSamples, Level.RenderScale, Level.ShadowMeters);
            _onChanged(Level);
        }

        private void SetPipeline(int msaa, float scale, float shadows)
        {
            _pipeline.msaaSampleCount = msaa;
            _pipeline.renderScale = scale;
            _pipeline.shadowDistance = shadows;
        }

        /// <summary>"vsync" follows the monitor, "free" has no limit, the others are frames per second such as "fps_120".</summary>
        private void ApplyFrameLimit()
        {
            string option = _settings.GetOption(SettingIds.FrameLimit);
            QualitySettings.vSyncCount = option == MonitorOption ? 1 : 0;
            Application.targetFrameRate = option == MonitorOption || option == FreeOption
                ? -1
                : int.Parse(option.Substring(option.IndexOf('_') + 1));
        }
    }
}
