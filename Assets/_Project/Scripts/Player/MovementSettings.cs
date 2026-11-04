using UnityEngine;

namespace Game
{
    // 움직임 숫자 모음. 에셋으로 만들어 Inspector에서 고친다(설계 7.1)
    [CreateAssetMenu(menuName = "SarshaDash/Movement Settings")]
    public class MovementSettings : ScriptableObject
    {
        // 설계 7.1의 이름과 시작 값 그대로. Inspector에서 고치는 데이터라 public 필드로 둔다
        public float walkMaxSpeed = 12f, dashMaxSpeed = 24f, timeToWalkMax = 0.3f, timeToStop = 0.25f;
        public float turnMultiplier = 3f, airControl = 0.7f, airDrag = 0.3f;
        public float jumpHeight = 5f, timeToApex = 0.38f, fallGravityMultiplier = 1.6f, maxFallSpeed = 22f;
        public float jumpCutMultiplier = 0.5f, coyoteTime = 0.1f, jumpBufferTime = 0.1f, maxSlopeAngle = 45f;
        public float groundPoundHoverTime = 0.15f, groundPoundFallSpeed = 30f, groundPoundLandTime = 0.1f;

        public float Acceleration => walkMaxSpeed / timeToWalkMax;                // 40
        public float Deceleration => walkMaxSpeed / timeToStop;                   // 48
        public float RiseGravity => 2f * jumpHeight / (timeToApex * timeToApex); // 약 69.25
        public float JumpSpeed => 2f * jumpHeight / timeToApex;                  // 약 26.32
    }
}
