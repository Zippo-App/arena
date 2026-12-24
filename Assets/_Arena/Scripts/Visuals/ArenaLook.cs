using System;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Arena.Visuals
{
    /// <summary>
    /// Everything the camera adds to an arena: reflected light, shadows of the clouds, glow, colors and
    /// what floats in the air. The values are in <see cref="LookData"/>.
    /// </summary>
    public sealed class ArenaLook : IDisposable
    {
        private static readonly int Bounce = Shader.PropertyToID("_ArenaBounce");
        private static readonly int CloudShadow = Shader.PropertyToID("_ArenaCloudShadow");

        private readonly Camera _camera;
        private readonly GameObject _root;
        private readonly VolumeProfile _profile;
        private readonly Bloom _bloom;
        private readonly ColorAdjustments _colors;
        private readonly SplitToning _tones;
        private readonly Vignette _vignette;
        private readonly AirEffects _air;

        public ArenaLook(Camera camera)
        {
            _camera = camera;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            _root = new GameObject("Look");
            Object.DontDestroyOnLoad(_root);
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _bloom = _profile.Add<Bloom>(true);
            _colors = _profile.Add<ColorAdjustments>(true);
            _tones = _profile.Add<SplitToning>(true);
            _vignette = _profile.Add<Vignette>(true);
            // Keeps the colors of the style and only softens what is brighter than white.
            _profile.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;

            var volume = _root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = _profile;
            _air = new AirEffects(_root.transform, camera.transform);
        }

        public void Show(LookData look, float airAmount)
        {
            Vector4 bounce = look.BounceColor.linear;
            bounce.w = 1f;
            // As vectors, so that Unity does not convert them again.
            Shader.SetGlobalVector(Bounce, bounce);
            Shader.SetGlobalVector(CloudShadow, new Vector4(look.CloudShadowStrength, look.CloudShadowThreshold));

            _bloom.threshold.value = look.BloomThreshold;
            _bloom.intensity.value = look.BloomIntensity;
            _bloom.scatter.value = look.BloomScatter;
            _colors.postExposure.value = look.Exposure;
            _colors.contrast.value = look.Contrast;
            _colors.saturation.value = look.Saturation;
            _tones.shadows.value = look.ShadowTone;
            _tones.highlights.value = look.HighlightTone;
            _vignette.intensity.value = look.Vignette;
            _air.Show(look, airAmount);
        }

        public void Dispose()
        {
            // The editor keeps global values after leaving Play mode.
            Shader.SetGlobalVector(Bounce, Vector4.zero);
            Shader.SetGlobalVector(CloudShadow, Vector4.zero);
            _air.Dispose();
            Object.Destroy(_root);
            Object.Destroy(_profile);
        }
    }
}
