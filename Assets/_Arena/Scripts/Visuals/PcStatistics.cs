using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arena.Core;
using UnityEngine;

namespace Arena.Visuals
{
    /// <summary>
    /// Measures the PC while "Visualizza Statistiche PC" is on, and does nothing while it is off.
    /// At the end of a match it writes a summary in the log of the game, to compare two versions.
    /// </summary>
    public sealed class PcStatistics
    {
        private const float SecondsPerMeasure = 0.5f;
        private const float SecondsPerTemperature = 2f;
        /// <summary>Half an hour at 60 frames per second: longer matches are described by their first part.</summary>
        private const int MaxMatchFrames = 108000;

        private readonly ISettingsService _settings;
        private readonly IEventBus _events;
        private readonly ITemperatures _temperatures;
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly List<float> _matchFrames = new List<float>();
        private Task<(float?, float?)> _reading;
        private float? _cpuCelsius;
        private float? _gpuCelsius;
        private float _seconds;
        private int _frames;
        private double _cpu;
        private double _gpu;
        private int _timings;
        private double _matchCpu;
        private double _matchGpu;
        private int _matchMeasures;
        private float _sinceTemperature;

        public PcStatistics(ISettingsService settings, IEventBus events, ITemperatures temperatures)
        {
            _settings = settings;
            _events = events;
            _temperatures = temperatures;
            Restart();
        }

        /// <summary>To call at every frame.</summary>
        public void Tick(float frameSeconds, bool isInMatch)
        {
            if (_settings.GetOption(SettingIds.Statistics) != SettingOptions.StatisticsOn)
            {
                Restart();
                _matchFrames.Clear();
                return;
            }

            ReadTemperatures(frameSeconds);
            ReadTimings();
            _seconds += frameSeconds;
            _frames++;
            if (isInMatch && _matchFrames.Count < MaxMatchFrames) _matchFrames.Add(frameSeconds);
            if (!isInMatch && _matchFrames.Count > 0) SummarizeMatch();
            if (_seconds >= SecondsPerMeasure) Publish(isInMatch);
        }

        /// <summary>Average frames per second and those of the slowest hundredth of the frames, which are the visible hitches.</summary>
        public static (float average, float slowest) RatesOf(IReadOnlyCollection<float> frameSeconds)
        {
            int slowest = Math.Max(1, frameSeconds.Count / 100);
            return (frameSeconds.Count / frameSeconds.Sum(),
                slowest / frameSeconds.OrderByDescending(seconds => seconds).Take(slowest).Sum());
        }

        private void ReadTimings()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) == 0) return;
            _cpu += Math.Max(_timing[0].cpuMainThreadFrameTime, _timing[0].cpuRenderThreadFrameTime);
            _gpu += _timing[0].gpuFrameTime;
            _timings++;
        }

        private void ReadTemperatures(float frameSeconds)
        {
            if (_reading != null && _reading.IsCompleted)
            {
                if (_reading.IsFaulted) Debug.LogWarning($"[Arena] Temperature non lette: {_reading.Exception.InnerException.Message}");
                else (_cpuCelsius, _gpuCelsius) = _reading.Result;
                _reading = null;
            }

            _sinceTemperature += frameSeconds;
            if (_reading != null || _sinceTemperature < SecondsPerTemperature) return;
            _sinceTemperature = 0f;
            _reading = Task.Run(() =>
            {
                _temperatures.Read(out float? cpu, out float? gpu);
                return (cpu, gpu);
            });
        }

        private void Publish(bool isInMatch)
        {
            float cpu = _timings > 0 ? (float)(_cpu / _timings) : 0f;
            float gpu = _timings > 0 ? (float)(_gpu / _timings) : 0f;
            if (isInMatch)
            {
                _matchCpu += cpu;
                _matchGpu += gpu;
                _matchMeasures++;
            }
            _events.Publish(new PcStatisticsMeasured(_frames / _seconds, _seconds * 1000f / _frames, cpu, gpu, _cpuCelsius, _gpuCelsius));
            StartMeasure();
        }

        private void SummarizeMatch()
        {
            (float average, float slowest) = RatesOf(_matchFrames);
            int measures = Math.Max(1, _matchMeasures);
            Debug.Log($"[Arena] Statistiche della partita: {average:0} fps in media, {slowest:0} fps nell'1% più lento, " +
                      $"CPU {_matchCpu / measures:0.0} ms, GPU {_matchGpu / measures:0.0} ms, temperature finali CPU {Describe(_cpuCelsius)}, " +
                      $"GPU {Describe(_gpuCelsius)}. {SystemInfo.processorType}, {SystemInfo.graphicsDeviceName}, " +
                      $"{Screen.width}x{Screen.height}, qualità {_settings.GetOption(SettingIds.Quality)}.");
            _matchFrames.Clear();
            _matchCpu = _matchGpu = 0;
            _matchMeasures = 0;
        }

        private static string Describe(float? celsius) => celsius.HasValue ? $"{celsius.Value:0} °C" : "n.d.";

        private void Restart()
        {
            StartMeasure();
            _matchCpu = _matchGpu = 0;
            _matchMeasures = 0;
            // The first reading comes at once.
            _sinceTemperature = SecondsPerTemperature;
        }

        private void StartMeasure()
        {
            _seconds = 0f;
            _frames = 0;
            _cpu = _gpu = 0;
            _timings = 0;
        }
    }
}
