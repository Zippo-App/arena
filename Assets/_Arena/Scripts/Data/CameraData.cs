using Arena.Core;
using UnityEngine;

namespace Arena.Data
{
    /// <summary>The over-the-shoulder camera. Field of view and sensitivity come from the player's settings.</summary>
    [CreateAssetMenu(menuName = "Arena/Camera di gioco", fileName = "CAM_Shoulder")]
    public sealed class CameraData : DataDefinition
    {
        [Tooltip("Punto attorno a cui ruota la camera: altezza dai piedi.")]
        [SerializeField, Min(0)] private float pivotHeight = 1.6f;
        [Tooltip("Spostamento verso la spalla destra.")]
        [SerializeField] private float shoulderOffset = 0.7f;
        [SerializeField, Min(0.5f)] private float distance = 3.2f;
        [SerializeField, Range(-89, 0)] private float minPitch = -50;
        [SerializeField, Range(0, 89)] private float maxPitch = 60;
        [Tooltip("Gradi per unità di movimento del mouse, con sensibilità 1.")]
        [SerializeField, Min(0.01f)] private float degreesPerMouseUnit = 2;
        [Tooltip("Spazio libero attorno alla camera per non entrare nei muri.")]
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;

        public float PivotHeight => pivotHeight;
        public float ShoulderOffset => shoulderOffset;
        public float Distance => distance;
        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;
        public float DegreesPerMouseUnit => degreesPerMouseUnit;
        public float CollisionRadius => collisionRadius;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            report.Require(maxPitch > minPitch, name, "limiti verticali della camera non validi");
        }
    }
}
