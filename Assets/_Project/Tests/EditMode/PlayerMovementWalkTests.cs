using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // PlayerMovement의 걷기·대시·낙하 테스트(설계 7.2·7.3).
    // 화면 없이 가짜 몸(FakeBody)으로 0.02초 스텝을 진행한다. 숫자는 MovementSettings 시작 값 기준이다
    public class PlayerMovementWalkTests
    {
        const float Tolerance = 0.01f;
        static readonly PlayerIntent Right = new() { MoveX = 1 };
        static readonly PlayerIntent RightDash = new() { MoveX = 1, DashHeld = true };
        static readonly PlayerIntent Left = new() { MoveX = -1 };

        MovementSettings _settings;
        PlayerMovement _movement;
        FakeBody _body;

        [SetUp]
        public void CreateGroundedPlayer()
        {
            _settings = ScriptableObject.CreateInstance<MovementSettings>();
            (_movement, _body) = CreateGroundedMovement(new FakeBody());
        }

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test] // 설계 PlayerMovement 테스트 1
        public void HoldingRight_ReachesWalkSpeedIn0_3s()
        {
            FakeBody.Step(_movement, _body, Right, steps: 15);
            Assert.That(_movement.Velocity.x, Is.EqualTo(12f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 2
        public void HoldingRightWithDash_ReachesDashSpeedIn0_6s()
        {
            FakeBody.Step(_movement, _body, RightDash, steps: 30);
            Assert.That(_movement.Velocity.x, Is.EqualTo(24f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 3(경계 앞뒤 스텝에서 확인)
        public void ReleasingDashAt24_SlowsTo12Between0_24And0_26s()
        {
            FakeBody.Step(_movement, _body, RightDash, steps: 30);
            FakeBody.Step(_movement, _body, Right, steps: 12);
            Assert.That(_movement.Velocity.x, Is.GreaterThan(12f));
            FakeBody.Step(_movement, _body, Right);
            Assert.That(_movement.Velocity.x, Is.EqualTo(12f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 4(경계 앞뒤 스텝에서 확인)
        public void ReleasingInputAt12_StopsBetween0_24And0_26s()
        {
            FakeBody.Step(_movement, _body, Right, steps: 15);
            FakeBody.Step(_movement, _body, default, steps: 12);
            Assert.That(_movement.Velocity.x, Is.GreaterThan(0f));
            FakeBody.Step(_movement, _body, default);
            Assert.That(_movement.Velocity.x, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 5
        public void OppositeInput_SlowsThreeTimesFasterThanNoInput()
        {
            var (turning, turningBody) = CreateGroundedMovement(new FakeBody());
            FakeBody.Step(_movement, _body, Right, steps: 15);
            FakeBody.Step(turning, turningBody, Right, steps: 15);
            var released = MeasureSlowdown(_movement, _body, default);
            var opposite = MeasureSlowdown(turning, turningBody, Left);
            Assert.That(released, Is.GreaterThan(0f)); // 둘 다 0이면 "3배"가 저절로 맞아 버린다
            Assert.That(opposite, Is.EqualTo(3f * released).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 6
        public void InAirAboveMaxSpeed_HoldingSameDirection_KeepsSpeed()
        {
            var (movement, body) = CreateGroundedMovement(new FakeBody(edgeX: 10f));
            // 30스텝에 24가 되고(7.2칸), 6스텝 더 가면 x 10을 넘어 떨어진다
            FakeBody.Step(movement, body, RightDash, steps: 36);
            Assert.That(movement.State, Is.EqualTo(MovementState.Airborne));
            FakeBody.Step(movement, body, Right, steps: 10);
            Assert.That(movement.Velocity.x, Is.EqualTo(24f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 11
        public void FallSpeed_NeverExceeds22()
        {
            var movement = new PlayerMovement(_settings);
            var body = new FakeBody(groundY: -1000f);
            for (var i = 0; i < 100; i++)
            {
                FakeBody.Step(movement, body, default);
                Assert.That(movement.Velocity.y, Is.GreaterThanOrEqualTo(-22f), $"step {i}");
            }
            Assert.That(movement.Velocity.y, Is.EqualTo(-22f).Within(Tolerance));
        }

        [Test] // 설계 PlayerMovement 테스트 15의 벽 부분
        public void HitWallRight_ZeroesRightwardSpeed()
        {
            FakeBody.Step(_movement, _body, Right, steps: 15);
            _movement.ApplyMoveResult(new MoveResult { IsGrounded = true, GroundNormal = Vector2.up, HitWallRight = true });
            Assert.That(_movement.Velocity.x, Is.EqualTo(0f));
        }

        [Test] // 설계 7.2: 막힌 쪽으로 가던 속도만 0으로 한다
        public void HitWallLeft_ZeroesOnlyLeftwardSpeed()
        {
            FakeBody.Step(_movement, _body, Left, steps: 15);
            _movement.ApplyMoveResult(new MoveResult { IsGrounded = true, GroundNormal = Vector2.up, HitWallRight = true });
            Assert.That(_movement.Velocity.x, Is.EqualTo(-12f).Within(Tolerance));
            _movement.ApplyMoveResult(new MoveResult { IsGrounded = true, GroundNormal = Vector2.up, HitWallLeft = true });
            Assert.That(_movement.Velocity.x, Is.EqualTo(0f));
        }

        [Test] // 설계 7.2
        public void Facing_FollowsLastHorizontalInput()
        {
            Assert.That(_movement.Facing, Is.EqualTo(1));
            FakeBody.Step(_movement, _body, Left);
            Assert.That(_movement.Facing, Is.EqualTo(-1));
            FakeBody.Step(_movement, _body, default);
            Assert.That(_movement.Facing, Is.EqualTo(-1));
        }

        [Test] // 설계 7.2
        public void NoInputInAir_SlowsByAirDrag()
        {
            var (movement, body) = CreateGroundedMovement(new FakeBody(edgeX: 2f));
            // 15스텝에 12가 되고(1.8칸), 16스텝째에 x 2를 넘어 떨어진다
            FakeBody.Step(movement, body, Right, steps: 16);
            Assert.That(movement.State, Is.EqualTo(MovementState.Airborne));
            FakeBody.Step(movement, body, default);
            Assert.That(movement.Velocity.x, Is.EqualTo(12f - 48f * 0.3f * 0.02f).Within(Tolerance));
        }

        [Test]
        public void Landing_SetsGroundedAndStopsFalling()
        {
            var movement = new PlayerMovement(_settings);
            var body = new FakeBody { Position = new Vector2(0f, 3f) };
            for (var i = 0; i < 100; i++)
            {
                if (FakeBody.Step(movement, body, default).IsGrounded)
                {
                    Assert.That(movement.State, Is.EqualTo(MovementState.Grounded), $"step {i}");
                    Assert.That(movement.Velocity.y, Is.EqualTo(0f));
                    return;
                }
                Assert.That(movement.State, Is.EqualTo(MovementState.Airborne), $"step {i}");
            }
            Assert.Fail("100스텝 안에 착지하지 않았다");
        }

        [Test] // 설계 7.9: 맵 밖으로 떨어져 시작 지점으로 돌아갈 때
        public void ResetToAirborne_StopsAndBecomesAirborne()
        {
            FakeBody.Step(_movement, _body, RightDash, steps: 30);
            _movement.ResetToAirborne();
            Assert.That(_movement.State, Is.EqualTo(MovementState.Airborne));
            Assert.That(_movement.Velocity, Is.EqualTo(Vector2.zero));
        }

        // PlayerMovement는 공중 상태로 시작하므로, 빈 입력으로 한 스텝 떨어뜨려 땅에 세운다
        (PlayerMovement, FakeBody) CreateGroundedMovement(FakeBody body)
        {
            var movement = new PlayerMovement(_settings);
            FakeBody.Step(movement, body, default);
            Assert.That(movement.State, Is.EqualTo(MovementState.Grounded));
            return (movement, body);
        }

        static float MeasureSlowdown(PlayerMovement movement, FakeBody body, PlayerIntent intent)
        {
            var before = movement.Velocity.x;
            FakeBody.Step(movement, body, intent);
            return before - movement.Velocity.x;
        }
    }
}
