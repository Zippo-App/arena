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
        private const string PlainKeyword = "_ARENA_PLAIN";
        /// <summary>The automatic quality does not give up details to go faster than this.</summary>
        private const int AutomaticGoalFps = 60;

        private readonly QualityData _data;
        private readonly ISettingsService _settings;
        private readonly IDisposable _subscription;
        private readonly Action<GraphicsLevel> _onChanged;
        private readonly UniversalRenderPipelineAsset _pipeline;
        private readonly Action _restorePipeline;
        private readonly SlownessMeter _slowness = new SlownessMeter();
        private readonly VSyncCheck _vSync = new VSyncCheck();
        private int _index;
        private int _screenLines;
        private bool _wasInMatch;
        private FramePacing _pacing;
        private bool _waitsForMonitor = true;

        public QualitySettingsApplier(QualityData data, ISettingsService settings, IEventBus events, Action<GraphicsLevel> onChanged)
        {
            _data = data;
            _settings = settings;
            _onChanged = onChanged;
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null) _restorePipeline = RememberPipeline(_pipeline);

            _subscription = events.Subscribe<SettingChanged>(changed =>
            {
                if (changed.SettingId == SettingIds.Quality) ChooseLevel();
            });
            ChooseLevel();
            Pace(false, true);
        }

        public GraphicsLevel Level => _data.Levels[_index];

        private bool IsAutomatic => _settings.GetOption(SettingIds.Quality) == SettingOptions.AutomaticQuality;

        public void Tick(float deltaSeconds, bool isInMatch)
        {
            CheckVSync(deltaSeconds);
            Pace(isInMatch, false);
            if (Screen.height != _screenLines) ApplyScale();

            if (isInMatch != _wasInMatch) _slowness.Restart();
            _wasInMatch = isInMatch;
            if (!isInMatch || _index == 0 || !Application.isFocused || !IsAutomatic) return;
            if (!_slowness.IsSlow(deltaSeconds, GoalFps())) return;
            ApplyLevel(_index - 1);
            Debug.Log($"[Arena] Partita lenta: la qualità automatica scende a '{Level.Id}'.");
        }

        public void Dispose()
        {
            _subscription.Dispose();
            _restorePipeline?.Invoke();
            Shader.DisableKeyword(PlainKeyword);
            OnDemandRendering.renderFrameInterval = 1;
        }

        private static Action RememberPipeline(UniversalRenderPipelineAsset pipeline)
        {
            int msaa = pipeline.msaaSampleCount;
            float scale = pipeline.renderScale;
            float shadows = pipeline.shadowDistance;
            int texels = pipeline.mainLightShadowmapResolution;
            int cascades = pipeline.shadowCascadeCount;
            int lights = pipeline.maxAdditionalLightsCount;
            return () =>
            {
                pipeline.msaaSampleCount = msaa;
                pipeline.renderScale = scale;
                pipeline.shadowDistance = shadows;
                pipeline.mainLightShadowmapResolution = texels;
                pipeline.shadowCascadeCount = cascades;
                pipeline.maxAdditionalLightsCount = lights;
            };
        }

        private void ChooseLevel()
        {
            int index = _data.IndexOf(_settings.GetOption(SettingIds.Quality));
            // Only the automatic quality is not in the list.
            ApplyLevel(index >= 0 ? index : _data.IndexFor(SystemInfo.graphicsMemorySize));
        }

        private void ApplyLevel(int index)
        {
            _index = index;
            _slowness.Restart();
            GraphicsLevel level = Level;
            if (_pipeline != null)
            {
                _pipeline.msaaSampleCount = level.MsaaSamples;
                // Without shadows it is the sun that stops casting them. See ArenaLook.
                if (level.ShadowMeters > 0f) _pipeline.shadowDistance = level.ShadowMeters;
                _pipeline.mainLightShadowmapResolution = level.ShadowTexels;
                _pipeline.shadowCascadeCount = level.ShadowCascades;
                _pipeline.maxAdditionalLightsCount = level.LightsPerObject;
            }
            ApplyScale();
            if (level.PlainSurfaces) Shader.EnableKeyword(PlainKeyword);
            else Shader.DisableKeyword(PlainKeyword);
            _onChanged(level);
        }

        private void ApplyScale()
        {
            _screenLines = Screen.height;
            if (_pipeline != null) _pipeline.renderScale = Level.RenderScale(_screenLines);
        }

        private void CheckVSync(float deltaSeconds)
        {
            float refreshRate = RefreshRate();
            if (_pacing.VSyncs == 0 || refreshRate < 1f || !_vSync.IsIgnored(deltaSeconds, refreshRate / _pacing.VSyncs)) return;
            _waitsForMonitor = false;
            Debug.Log("[Arena] Il monitor non limita i fotogrammi: il limite lo tiene il gioco.");
        }

        private void Pace(bool isInMatch, bool isFirst)
        {
            FramePacing pacing = FramePacing.For(
                _settings.GetOption(SettingIds.FrameLimit), RefreshRate(), Application.isFocused, isInMatch, _waitsForMonitor);
            if (!isFirst && pacing.Equals(_pacing)) return;
            _pacing = pacing;
            _vSync.Restart();
            QualitySettings.vSyncCount = pacing.VSyncs;
            Application.targetFrameRate = pacing.TargetFps;
            OnDemandRendering.renderFrameInterval = pacing.FramesPerDrawing;
        }

        private float GoalFps()
        {
            int limit = FramePacing.LimitOf(_settings.GetOption(SettingIds.FrameLimit), RefreshRate());
            return limit == FramePacing.NoLimit ? AutomaticGoalFps : Mathf.Min(limit, AutomaticGoalFps);
        }

        private static float RefreshRate() => (float)Screen.currentResolution.refreshRateRatio.value;
    }
}
