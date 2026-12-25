namespace Arena.Visuals
{
    /// <summary>Tells when a match has been slow for some seconds, so that the automatic quality can go down.</summary>
    public sealed class SlownessMeter
    {
        /// <summary>The first frames of a match are slow on every machine.</summary>
        private const float SettleSeconds = 4f;
        private const float SecondsPerCheck = 5f;
        private const float AcceptedShare = 0.85f;
        /// <summary>Longer frames are loads or a window that was moved, not a slow graphics card.</summary>
        private const float LongestFrameSeconds = 0.5f;

        private float _settleLeft;
        private float _seconds;
        private int _frames;

        public SlownessMeter() => Restart();

        /// <summary>For a new match or a new quality.</summary>
        public void Restart()
        {
            _settleLeft = SettleSeconds;
            _seconds = 0f;
            _frames = 0;
        }

        /// <summary>To call at every frame. True when the last seconds were well below the goal.</summary>
        public bool IsSlow(float frameSeconds, float goalFps)
        {
            if (frameSeconds > LongestFrameSeconds) return false;
            if (_settleLeft > 0f)
            {
                _settleLeft -= frameSeconds;
                return false;
            }

            _seconds += frameSeconds;
            _frames++;
            if (_seconds < SecondsPerCheck) return false;
            bool isSlow = _frames / _seconds < goalFps * AcceptedShare;
            _seconds = 0f;
            _frames = 0;
            return isSlow;
        }
    }
}
