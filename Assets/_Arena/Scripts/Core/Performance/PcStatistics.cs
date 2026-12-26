namespace Arena.Core
{
    /// <summary>How the PC is doing, published while the player asks to see it.</summary>
    public readonly struct PcStatisticsMeasured : IGameEvent
    {
        public PcStatisticsMeasured(float framesPerSecond, float frameMilliseconds, float? cpuCelsius, float? gpuCelsius)
        {
            FramesPerSecond = framesPerSecond;
            FrameMilliseconds = frameMilliseconds;
            CpuCelsius = cpuCelsius;
            GpuCelsius = gpuCelsius;
        }

        public float FramesPerSecond { get; }
        public float FrameMilliseconds { get; }
        /// <summary>Null when Windows does not give it.</summary>
        public float? CpuCelsius { get; }
        public float? GpuCelsius { get; }
    }
}
