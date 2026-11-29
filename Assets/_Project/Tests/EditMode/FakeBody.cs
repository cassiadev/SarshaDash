using UnityEngine;

namespace Game.Tests.EditMode
{
    // 바닥 높이만 아는 가짜 몸. PlayerMovement 테스트에서 KinematicMover 대신 쓴다. Position은 발 위치다
    public class FakeBody
    {
        const float StepTime = 0.02f;

        readonly float _groundY;
        readonly float _edgeX;
        public Vector2 Position;

        // edgeX보다 오른쪽은 바닥이 없다
        public FakeBody(float groundY = 0f, float edgeX = float.PositiveInfinity)
        {
            _groundY = groundY;
            _edgeX = edgeX;
        }

        // 바닥 아래로 내려가면 바닥 위로 맞추고 땅에 있다고 알린다
        public MoveResult Move(Vector2 delta)
        {
            Position += delta;
            if (Position.x > _edgeX || Position.y > _groundY)
            {
                return default;
            }
            Position.y = _groundY;
            return new MoveResult { IsGrounded = true, GroundNormal = Vector2.up };
        }

        // PlayerMovement와 가짜 몸을 0.02초씩 steps번 진행하고 마지막 결과를 돌려준다
        public static MoveResult Step(PlayerMovement movement, FakeBody body, PlayerIntent intent, int steps = 1)
        {
            var result = default(MoveResult);
            for (var i = 0; i < steps; i++)
            {
                result = body.Move(movement.CalculateStep(intent, StepTime));
                movement.ApplyMoveResult(result);
            }
            return result;
        }
    }
}
