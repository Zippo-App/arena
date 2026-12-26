using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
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

        /// <summary>The outline of Arena/Flat, by the tag of its pass.</summary>
        private const string OutlinePass = "SRPDefaultUnlit";

        private readonly Camera _camera;
        private readonly GameObject _root;
        private readonly VolumeProfile _profile;
        private readonly Bloom _bloom;
        private readonly ColorAdjustments _colors;
        private readonly SplitToning _tones;
        private readonly Vignette _vignette;
        private readonly AirEffects _air;
        /// <summary>They are assets of the project, so their outline is put back at the end.</summary>
        private readonly HashSet<Material> _withoutOutline = new HashSet<Material>();

        public ArenaLook(Camera camera)
        {
            NoiseTexture.Publish();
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

        public void Show(LookData look, GraphicsLevel level, Scene arena)
        {
            foreach (GameObject root in arena.GetRootGameObjects()) Simplify(root, level);

            Vector4 bounce = look.BounceColor.linear;
            bounce.w = 1f;
            // As vectors, so that Unity does not convert them again.
            Shader.SetGlobalVector(Bounce, bounce);
            Shader.SetGlobalVector(CloudShadow, new Vector4(look.CloudShadowStrength, look.CloudShadowThreshold));

            _bloom.active = level.Bloom;
            _bloom.threshold.value = look.BloomThreshold;
            _bloom.intensity.value = look.BloomIntensity;
            _bloom.scatter.value = look.BloomScatter;
            _colors.postExposure.value = look.Exposure;
            _colors.contrast.value = look.Contrast;
            _colors.saturation.value = look.Saturation;
            _tones.shadows.value = look.ShadowTone;
            _tones.highlights.value = look.HighlightTone;
            _vignette.intensity.value = look.Vignette;
            _air.Show(look, level.AirParticles);
        }

        private void Simplify(GameObject root, GraphicsLevel level)
        {
            foreach (Light light in root.GetComponentsInChildren<Light>())
            {
                if (light.type != LightType.Directional) continue;
                light.shadows = level.ShadowMeters <= 0f ? LightShadows.None : level.SoftShadows ? LightShadows.Soft : LightShadows.Hard;
            }

            foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>())
            {
                Material material = part.sharedMaterial;
                if (material == null) continue;
                bool changes = level.SceneryOutline ? _withoutOutline.Remove(material) : _withoutOutline.Add(material);
                if (changes) material.SetShaderPassEnabled(OutlinePass, level.SceneryOutline);
            }
        }

        public void Dispose()
        {
            // The editor keeps global values after leaving Play mode.
            Shader.SetGlobalVector(Bounce, Vector4.zero);
            Shader.SetGlobalVector(CloudShadow, Vector4.zero);
            foreach (Material material in _withoutOutline) material.SetShaderPassEnabled(OutlinePass, true);
            _air.Dispose();
            Object.Destroy(_root);
            Object.Destroy(_profile);
        }
    }
}
