namespace Arena.Visuals
{
    /// <summary>
    /// Notices when the game draws faster than the monitor should allow. It happens in the Game view of the
    /// editor and when the graphics driver turns the vertical sync off: the limit must then be kept by the game.
    /// </summary>
    public sealed class VSyncCheck
    {
        private const float SecondsPerMeasure = 1f;
        /// <summary>Above the small differences between the declared rate of a monitor and the real one.</summary>
        private const float Tolerance = 1.25f;

        private float _seconds;
        private int _frames;

        public void Restart()
        {
            _seconds = 0f;
            _frames = 0;
        }

        /// <summary>To call at every frame drawn while waiting for the monitor.</summary>
        public bool IsIgnored(float frameSeconds, float expectedFps)
        {
            _seconds += frameSeconds;
            _frames++;
            if (_seconds < SecondsPerMeasure) return false;

            bool isIgnored = _frames / _seconds > expectedFps * Tolerance;
            Restart();
            return isIgnored;
        }
    }
}
