using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>A fighter moved by another machine.</summary>
    public sealed class NetworkController : FighterController
    {
        private readonly PoseBuffer _poses;

        public NetworkController(float delaySeconds, Transform start)
        {
            _poses = new PoseBuffer(delaySeconds, start.position, start.eulerAngles.y);
            Yaw = start.eulerAngles.y;
            AimOrigin = start.position;
            AimPoint = start.position + start.forward;
        }

        public Vector3 Position => _poses.Position;

        public void Receive(float time, Vector3 position, float yaw) => _poses.Add(time, position, yaw);

        public void ReceiveAim(Vector3 origin, Vector3 point)
        {
            AimOrigin = origin;
            AimPoint = point;
        }

        public override void Restart(Vector3 position, float yaw)
        {
            base.Restart(position, yaw);
            _poses.Restart(position, yaw);
        }

        public override void Tick(float deltaSeconds)
        {
            _poses.Tick(deltaSeconds);
            Yaw = _poses.Yaw;
        }
    }
}
