using System;
using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Draws a line around the models of the enemies, only on this machine.
    /// It uses copies of the materials, with another shader or one more pass: properties on each renderer would lose the fast path of the pipeline.
    /// </summary>
    public sealed class EnemyOutlines : IDisposable
    {
        private static readonly int Outline = Shader.PropertyToID("_ArenaEnemyOutline");

        /// <summary>The pass of Arena/Mago that the materials keep off.</summary>
        private const string OutlinePass = "SRPDefaultUnlit";

        private readonly Shader _toon;
        private readonly Shader _mage;
        private readonly Shader _enemy;
        /// <summary>Two enemies with the same character share the copies.</summary>
        private readonly Dictionary<Material, Material> _copies = new Dictionary<Material, Material>();

        public EnemyOutlines(Shader enemy, Color color, float width)
        {
            _toon = Shader.Find("Arena/Toon");
            _mage = Shader.Find("Arena/Mago");
            _enemy = enemy;
            color = color.linear;
            Shader.SetGlobalVector(Outline, new Vector4(color.r, color.g, color.b, width));
        }

        public void Add(GameObject model)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, CopyOf);
        }

        public void Dispose()
        {
            foreach (Material copy in _copies.Values) UnityEngine.Object.Destroy(copy);
            _copies.Clear();
        }

        private Material CopyOf(Material source)
        {
            if (source == null || (source.shader != _toon && source.shader != _mage)) return source;
            if (_copies.TryGetValue(source, out Material copy)) return copy;
            copy = new Material(source);
            if (source.shader == _toon) copy.shader = _enemy;
            else copy.SetShaderPassEnabled(OutlinePass, true);
            _copies.Add(source, copy);
            return copy;
        }
    }
}
