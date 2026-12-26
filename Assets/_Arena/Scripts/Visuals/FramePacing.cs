using System;

namespace Arena.Visuals
{
    /// <summary>
    /// How often the game draws. A frame that nobody notices still heats the machine, so menus and a
    /// window in the background are drawn less than a match.
    /// </summary>
    public readonly struct FramePacing : IEquatable<FramePacing>
    {
        public const string MonitorOption = "vsync";
        public const string FreeOption = "free";
        public const int NoLimit = -1;

        private const int MenuFps = 60;
        /// <summary>Who hosts a room must keep answering the others, so in the background only the drawing slows down.</summary>
        private const int BackgroundFps = 30;
        private const int BackgroundFramesPerDrawing = 5;
        /// <summary>The most screen refreshes that Unity can wait for.</summary>
        private const int MaxVSyncs = 4;

        private FramePacing(int vSyncs, int targetFps, int framesPerDrawing)
        {
            VSyncs = vSyncs;
            TargetFps = targetFps;
            FramesPerDrawing = framesPerDrawing;
        }

        /// <summary>Screen refreshes for each frame. With 0 the limit is <see cref="TargetFps"/>.</summary>
        public int VSyncs { get; }
        public int TargetFps { get; }
        public int FramesPerDrawing { get; }

        /// <param name="waitsForMonitor">False where the screen refreshes are ignored: see <see cref="VSyncCheck"/>.</param>
        /// <param name="option">"vsync" follows the monitor, "free" has no limit, the others are frames per second such as "fps_60".</param>
        public static FramePacing For(string option, float refreshRate, bool isFocused, bool isInMatch, bool waitsForMonitor = true)
        {
            if (!isFocused) return new FramePacing(0, BackgroundFps, BackgroundFramesPerDrawing);

            int limit = LimitOf(option, refreshRate);
            if (!isInMatch) limit = limit == NoLimit ? MenuFps : Math.Min(limit, MenuFps);
            if (limit == NoLimit) return new FramePacing(option == MonitorOption ? 1 : 0, NoLimit, 1);

            // Waiting for the monitor avoids torn images, when its rate is a multiple of the limit.
            int vSyncs = (int)Math.Round(refreshRate / limit);
            bool fits = waitsForMonitor && vSyncs >= 1 && vSyncs <= MaxVSyncs && Math.Abs(refreshRate / vSyncs - limit) <= 1f;
            return fits ? new FramePacing(vSyncs, NoLimit, 1) : new FramePacing(0, limit, 1);
        }

        /// <summary>Frames per second asked by the option, or <see cref="NoLimit"/>.</summary>
        public static int LimitOf(string option, float refreshRate)
        {
            if (option == FreeOption) return NoLimit;
            if (option != MonitorOption) return int.Parse(option.Substring(option.IndexOf('_') + 1));
            // Some machines do not tell the rate of the monitor.
            return refreshRate >= 1f ? (int)Math.Round(refreshRate) : NoLimit;
        }

        public bool Equals(FramePacing other) =>
            VSyncs == other.VSyncs && TargetFps == other.TargetFps && FramesPerDrawing == other.FramesPerDrawing;

        public override bool Equals(object other) => other is FramePacing pacing && Equals(pacing);

        public override int GetHashCode() => (VSyncs * 31 + TargetFps) * 31 + FramesPerDrawing;
    }
}
