using System.Collections.Generic;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// Turns the positions received from the network, which arrive irregularly, into smooth
    /// movement by showing them slightly in the past.
    /// </summary>
    public sealed class PoseBuffer
    {
        private const float MaxDriftSeconds = 0.25f;
        /// <summary>How fast playback gets back in step with the sender, per second.</summary>
        private const float Correction = 2f;

        private readonly struct Pose
        {
            public Pose(float time, Vector3 position, float yaw)
            {
                Time = time;
                Position = position;
                Yaw = yaw;
            }

            public float Time { get; }
            public Vector3 Position { get; }
            public float Yaw { get; }
        }

        private readonly float _delaySeconds;
        private readonly List<Pose> _poses = new List<Pose>();
        private float _playbackTime;

        public PoseBuffer(float delaySeconds, Vector3 position, float yaw)
        {
            _delaySeconds = delaySeconds;
            Position = position;
            Yaw = yaw;
        }

        public Vector3 Position { get; private set; }
        public float Yaw { get; private set; }

        /// <summary>Jumps to a place instead of moving there. The next pose starts the playback again.</summary>
        public void Restart(Vector3 position, float yaw)
        {
            _poses.Clear();
            Position = position;
            Yaw = yaw;
        }

        /// <summary>The time is the sender's. Messages that arrive late are ignored.</summary>
        public void Add(float time, Vector3 position, float yaw)
        {
            if (_poses.Count == 0) _playbackTime = time - _delaySeconds;
            else if (time <= _poses[_poses.Count - 1].Time) return;
            _poses.Add(new Pose(time, position, yaw));
        }

        public void Tick(float deltaSeconds)
        {
            if (_poses.Count == 0) return;

            _playbackTime += deltaSeconds;
            float drift = _poses[_poses.Count - 1].Time - _delaySeconds - _playbackTime;
            _playbackTime += Mathf.Abs(drift) > MaxDriftSeconds ? drift : drift * Mathf.Min(1f, Correction * deltaSeconds);

            while (_poses.Count > 1 && _poses[1].Time <= _playbackTime) _poses.RemoveAt(0);

            Pose from = _poses[0];
            Pose to = _poses.Count > 1 ? _poses[1] : from;
            float progress = to.Time > from.Time ? Mathf.Clamp01((_playbackTime - from.Time) / (to.Time - from.Time)) : 0f;
            Position = Vector3.Lerp(from.Position, to.Position, progress);
            Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, progress);
        }
    }
}
