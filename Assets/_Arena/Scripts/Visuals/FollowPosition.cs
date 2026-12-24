using UnityEngine;

namespace Arena.Visuals
{
    /// <summary>Stays where the target is, without turning with it.</summary>
    internal sealed class FollowPosition : MonoBehaviour
    {
        public Transform Target { get; set; }

        private void LateUpdate() => transform.position = Target.position;
    }
}
