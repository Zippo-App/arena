namespace Arena.Core
{
    /// <summary>How the PC is doing, published while the player asks to see it.</summary>
    public readonly struct PcStatisticsMeasured : IGameEvent
    {
        public PcStatisticsMeasured(
            float framesPerSecond, float frameMilliseconds, float cpuMilliseconds, float gpuMilliseconds, float? cpuCelsius, float? gpuCelsius)
        {
            FramesPerSecond = framesPerSecond;
            FrameMilliseconds = frameMilliseconds;
            CpuMilliseconds = cpuMilliseconds;
            GpuMilliseconds = gpuMilliseconds;
            CpuCelsius = cpuCelsius;
            GpuCelsius = gpuCelsius;
        }

        public float FramesPerSecond { get; }
        public float FrameMilliseconds { get; }
        /// <summary>Work of the busiest processor thread, without the wait for the monitor. 0 when it is not known.</summary>
        public float CpuMilliseconds { get; }
        /// <summary>0 when the graphics card does not tell.</summary>
        public float GpuMilliseconds { get; }
        /// <summary>Null when Windows does not give it.</summary>
        public float? CpuCelsius { get; }
        public float? GpuCelsius { get; }
    }
}
