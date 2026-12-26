using System.Linq;
using Arena.Core;
using Arena.Data;
using Arena.UI;
using Arena.Visuals;
using NUnit.Framework;
using UnityEditor;

namespace Arena.Tests
{
    /// <summary>What keeps the game light: frame limits, automatic quality and the ready-made noise.</summary>
    public sealed class PerformanceTests
    {
        private QualityData _quality;

        [SetUp]
        public void SetUp() => _quality = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset").Quality;

        [TestCase("fps_60", 60f, 1, -1)]
        [TestCase("fps_60", 59.94f, 1, -1)]
        [TestCase("fps_60", 120f, 2, -1)]
        [TestCase("fps_60", 240f, 4, -1)]
        [TestCase("fps_60", 144f, 0, 60)]
        [TestCase("fps_60", 165f, 0, 60)]
        [TestCase("fps_60", 0f, 0, 60)]
        [TestCase("fps_30", 60f, 2, -1)]
        [TestCase("fps_240", 60f, 0, 240)]
        [TestCase("vsync", 144f, 1, -1)]
        [TestCase("vsync", 0f, 1, -1)]
        [TestCase("free", 144f, 0, -1)]
        public void Match_FollowsTheChosenLimit(string option, float refreshRate, int vSyncs, int targetFps)
        {
            FramePacing pacing = FramePacing.For(option, refreshRate, true, true);
            Assert.AreEqual(vSyncs, pacing.VSyncs);
            Assert.AreEqual(targetFps, pacing.TargetFps);
            Assert.AreEqual(1, pacing.FramesPerDrawing);
        }

        [TestCase("free", 144f, 0, 60)]
        [TestCase("vsync", 120f, 2, -1)]
        [TestCase("fps_240", 60f, 1, -1)]
        [TestCase("fps_30", 144f, 0, 30)]
        public void Menus_NeverGoOverSixty(string option, float refreshRate, int vSyncs, int targetFps)
        {
            FramePacing pacing = FramePacing.For(option, refreshRate, true, false);
            Assert.AreEqual(vSyncs, pacing.VSyncs);
            Assert.AreEqual(targetFps, pacing.TargetFps);
        }

        [TestCase("fps_60", 60f, 60)]
        [TestCase("vsync", 144f, 144)]
        public void IgnoredMonitor_LeavesTheLimitToTheGame(string option, float refreshRate, int targetFps)
        {
            FramePacing pacing = FramePacing.For(option, refreshRate, true, true, false);
            Assert.AreEqual(0, pacing.VSyncs);
            Assert.AreEqual(targetFps, pacing.TargetFps);
        }

        [TestCase(434f, true)]
        [TestCase(61f, false)]
        [TestCase(30f, false)]
        public void VSyncCheck_NoticesOnlyFramesFasterThanTheMonitor(float fps, bool isIgnored)
        {
            var check = new VSyncCheck();
            bool noticed = false;
            for (int i = 0; i < fps * 3f; i++) noticed |= check.IsIgnored(1f / fps, 60f);
            Assert.AreEqual(isIgnored, noticed);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Background_KeepsRunningButDrawsLittle(bool isInMatch)
        {
            FramePacing pacing = FramePacing.For("free", 144f, false, isInMatch);
            Assert.AreEqual(0, pacing.VSyncs);
            Assert.AreEqual(30, pacing.TargetFps);
            Assert.AreEqual(5, pacing.FramesPerDrawing);
        }

        [TestCase(30f, 60f, true)]
        [TestCase(50f, 60f, true)]
        [TestCase(57f, 60f, false)]
        [TestCase(30f, 30f, false)]
        public void SlowMatch_IsNoticed(float fps, float goal, bool expected)
        {
            var meter = new SlownessMeter();
            Assert.AreEqual(expected, Enumerable.Range(0, (int)(fps * 12f)).Any(_ => meter.IsSlow(1f / fps, goal)));
        }

        [Test]
        public void StartOfAMatchAndLoads_AreNotSlowness()
        {
            var meter = new SlownessMeter();
            for (int frame = 0; frame < 20; frame++) Assert.IsFalse(meter.IsSlow(0.15f, 60f));
            for (int frame = 0; frame < 600; frame++) Assert.IsFalse(meter.IsSlow(frame % 100 == 0 ? 3f : 1f / 60f, 60f));
        }

        [TestCase(0, "low")]
        [TestCase(2048, "low")]
        [TestCase(4096, "medium")]
        [TestCase(8192, "high")]
        public void AutomaticQuality_StartsFromTheVideoMemory(int megabytes, string expected) =>
            Assert.AreEqual(expected, _quality.Levels[_quality.IndexFor(megabytes)].Id);

        [Test]
        public void LowerLevels_NeverDrawMore()
        {
            for (int index = 1; index < _quality.Levels.Count; index++)
            {
                GraphicsLevel lighter = _quality.Levels[index - 1];
                GraphicsLevel heavier = _quality.Levels[index];
                Assert.LessOrEqual(lighter.MsaaSamples, heavier.MsaaSamples);
                Assert.LessOrEqual(lighter.RenderScale(2160), heavier.RenderScale(2160));
                Assert.LessOrEqual(lighter.ShadowMeters, heavier.ShadowMeters);
                Assert.LessOrEqual(lighter.ShadowTexels, heavier.ShadowTexels);
                Assert.LessOrEqual(lighter.LightsPerObject, heavier.LightsPerObject);
                Assert.LessOrEqual(lighter.AirParticles, heavier.AirParticles);
            }
        }

        [TestCase("minimum", 1080, 0.5f)]
        [TestCase("medium", 1080, 1f)]
        [TestCase("medium", 2160, 0.5f)]
        [TestCase("high", 2160, 1f)]
        public void Scene_IsDrawnWithTheLinesOfTheLevel(string level, int screenLines, float expected) =>
            Assert.AreEqual(expected, _quality.Levels[_quality.IndexOf(level)].RenderScale(screenLines), 0.001f);

        [Test]
        public void Noise_HasTheNextLayerInTheSamePixel()
        {
            byte[] pixels = NoiseField.Create();
            for (int y = 0; y < NoiseField.Cells; y += 5)
            for (int x = 0; x < NoiseField.Cells; x += 5)
            {
                int above = (y + NoiseField.LayerY) % NoiseField.Cells * NoiseField.Cells + (x + NoiseField.LayerX) % NoiseField.Cells;
                Assert.AreEqual(pixels[above * 4], pixels[(y * NoiseField.Cells + x) * 4 + 1]);
            }
            Assert.AreEqual(127.5, pixels.Average(value => (double)value), 2.0);
        }

        [Test]
        public void SlowestFrames_ShowTheHitchesThatTheAverageHides()
        {
            (float average, float slowest) = PcStatistics.RatesOf(Enumerable.Repeat(0.01f, 198).Concat(new[] { 0.1f, 0.1f }).ToList());
            Assert.AreEqual(91.7f, average, 0.1f);
            Assert.AreEqual(10f, slowest, 0.01f);
        }

        [Test]
        public void Statistics_SayWhenATemperatureIsMissing()
        {
            string text = OverlayScreen.Describe(new PcStatisticsMeasured(60f, 16.67f, null, 61.4f));
            Assert.AreEqual("60 fps   16,7 ms\nCPU n.d.   GPU 61 °C", text);
        }
    }
}
