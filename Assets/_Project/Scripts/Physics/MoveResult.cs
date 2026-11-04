using UnityEngine;

namespace Game
{
    // 몸(KinematicMover)이 한 스텝 움직인 결과. 두뇌(PlayerMovement)가 이걸 보고 착지·벽·천장을 반영한다
    public struct MoveResult
    {
        public bool IsGrounded;
        public Vector2 GroundNormal;
        public float GroundAngle; // 도(°)
        public Collider2D GroundCollider;
        public bool HitWallLeft;
        public bool HitWallRight;
        public bool HitCeiling;
    }
}
