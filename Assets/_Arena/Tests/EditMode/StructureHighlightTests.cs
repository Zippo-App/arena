using Arena.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>The structure under the crosshair lights up, and only that one.</summary>
    public sealed class StructureHighlightTests
    {
        private const float Long = 1f;
        private static readonly int Highlight = Shader.PropertyToID("_Highlight");
        private static readonly int Dissolve = Shader.PropertyToID("_Dissolve");

        private StructureHighlight _highlight;
        private Renderer _pillar;
        private Renderer _wall;

        [SetUp]
        public void CreateStructures()
        {
            _highlight = new StructureHighlight();
            _pillar = new GameObject("Pillar").AddComponent<MeshRenderer>();
            _wall = new GameObject("Wall").AddComponent<MeshRenderer>();
        }

        [TearDown]
        public void RemoveStructures()
        {
            Object.DestroyImmediate(_pillar.gameObject);
            Object.DestroyImmediate(_wall.gameObject);
        }

        [Test]
        public void Structure_IsLitOnlyWhileAimed()
        {
            _highlight.Tick(_pillar.gameObject, Long);
            Assert.AreEqual(1f, Read(_pillar, Highlight));

            _highlight.Tick(null, Long);
            Assert.AreEqual(0f, Read(_pillar, Highlight));
        }

        [Test]
        public void AnotherStructure_TakesTheLight()
        {
            _highlight.Tick(_pillar.gameObject, Long);
            _highlight.Tick(_wall.gameObject, Long);

            Assert.AreEqual(0f, Read(_pillar, Highlight));
            Assert.AreEqual(1f, Read(_wall, Highlight));
        }

        [Test]
        public void DestroyedStructure_IsForgotten()
        {
            _highlight.Tick(_pillar.gameObject, Long);
            Object.DestroyImmediate(_pillar.gameObject);
            _pillar = new GameObject("Pillar").AddComponent<MeshRenderer>();

            Assert.DoesNotThrow(() => _highlight.Tick(null, Long));
        }

        [Test]
        public void Light_KeepsTheDissolve()
        {
            var properties = new MaterialPropertyBlock();
            properties.SetFloat(Dissolve, 0.4f);
            _pillar.SetPropertyBlock(properties);

            _highlight.Tick(_pillar.gameObject, Long);

            Assert.AreEqual(0.4f, Read(_pillar, Dissolve));
        }

        private static float Read(Renderer renderer, int property)
        {
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            return properties.GetFloat(property);
        }
    }
}
