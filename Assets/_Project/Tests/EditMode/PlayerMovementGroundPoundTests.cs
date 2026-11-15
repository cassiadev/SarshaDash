using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // PlayerMovement의 내려찍기 테스트(설계 7.6). 공중(높이 10)에서 시작하고, 시간은 아래를 누른 스텝부터 센다
    public class PlayerMovementGroundPoundTests
    {
        static readonly PlayerIntent Down = new() { DownPressed = true };
        static readonly PlayerIntent Right = new() { MoveX = 1 };
        static readonly PlayerIntent Left = new() { MoveX = -1 };
        static readonly PlayerIntent PressJump = new() { JumpPressed = true, JumpHeld = true };
        static readonly PlayerIntent HoldJump = new() { JumpHeld = true };

        MovementSettings _settings;
        PlayerMovement _movement;
        FakeBody _body;

        [SetUp]
        public void CreateAirbornePlayer()
        {
            _settings = ScriptableObject.CreateInstance<MovementSettings>();
            _movement = new PlayerMovement(_settings);
            _body = new FakeBody { Position = new Vector2(0f, 10f) };
        }

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test] // 설계 PlayerMovement 테스트 12(경계 앞뒤 스텝에서 확인)
        public void GroundPound_HoversThenFallsAt30()
        {
            FakeBody.Step(_movement, _body, Down);
            FakeBody.Step(_movement, _body, Right, steps: 6); // 0.14초까지
            Assert.That(_movement.Velocity, Is.EqualTo(Vector2.zero));
            Assert.That(_body.Position.y, Is.EqualTo(10f));
            Assert.That(_movement.CanShoot, Is.False);
            FakeBody.Step(_movement, _body, Right, steps: 2); // 0.18초
            Assert.That(_movement.Velocity.x, Is.EqualTo(0f));
            Assert.That(_movement.Velocity.y, Is.EqualTo(-30f).Within(0.01f));
            Assert.That(_movement.CanShoot, Is.False);
        }

        [Test] // 공중에서 올라가거나 달리던 속도가 공중 정지에 남으면 안 된다
        public void GroundPound_StopsRisingAndMovingImmediately()
        {
            _movement.LaunchBySpring(10f);
            FakeBody.Step(_movement, _body, Right, steps: 3);
            var height = _body.Position.y;
            FakeBody.Step(_movement, _body, Down);
            Assert.That(_movement.Velocity, Is.EqualTo(Vector2.zero));
            Assert.That(_body.Position.y, Is.EqualTo(height));
        }

        [Test] // 설계 PlayerMovement 테스트 13(경계 앞뒤 스텝에서 확인)
        public void GroundPoundLanding_BlocksMoveAndJumpUntil0_1s()
        {
            FallIntoLanding();
            var moveAndJump = new PlayerIntent { MoveX = 1, JumpPressed = true, JumpHeld = true };
            FakeBody.Step(_movement, _body, moveAndJump, steps: 4); // 0.08초
            Assert.That(_movement.Velocity, Is.EqualTo(Vector2.zero));
            Assert.That(_movement.CanShoot, Is.False);
            FakeBody.Step(_movement, _body, moveAndJump, steps: 2); // 0.12초
            Assert.That(_movement.Velocity.x, Is.GreaterThan(0f));
            Assert.That(_movement.Velocity.y, Is.GreaterThan(0f));
            Assert.That(_movement.CanShoot, Is.True);
        }

        [Test] // 설계 7.6: 착지 경직 중에 누른 점프는 점프 버퍼 규칙대로 처리한다
        public void JumpPressedDuringLandStun_IsBuffered()
        {
            FallIntoLanding();
            FakeBody.Step(_movement, _body, default, steps: 2);
            FakeBody.Step(_movement, _body, PressJump); // 착지 0.06초 뒤
            FakeBody.Step(_movement, _body, HoldJump, steps: 3); // 0.12초
            Assert.That(_movement.Velocity.y, Is.GreaterThan(20f));
        }

        [Test] // 설계 7.2: 내려찍기 중에는 방향이 바뀌지 않는다
        public void GroundPound_KeepsFacing()
        {
            FakeBody.Step(_movement, _body, new PlayerIntent { DownPressed = true, MoveX = -1 });
            FakeBody.Step(_movement, _body, Left, steps: 20);
            Assert.That(_movement.Facing, Is.EqualTo(1));
        }

        [Test] // 설계 7.6: 땅에서 아래 입력은 1단계에서 아무 일도 하지 않는다
        public void DownOnGround_DoesNothing()
        {
            var body = new FakeBody();
            var movement = new PlayerMovement(_settings);
            FakeBody.Step(movement, body, default);
            FakeBody.Step(movement, body, Down);
            Assert.That(movement.State, Is.EqualTo(MovementState.Grounded));
            Assert.That(movement.Velocity, Is.EqualTo(Vector2.zero));
        }

        [Test] // Review Focus 5
        public void ResetToAirborne_ClearsGroundPoundFall()
        {
            FakeBody.Step(_movement, _body, Down, steps: 9);
            Assert.That(_movement.State, Is.EqualTo(MovementState.GroundPoundFall));
            _movement.ResetToAirborne();
            Assert.That(_movement.State, Is.EqualTo(MovementState.Airborne));
            Assert.That(_movement.Velocity, Is.EqualTo(Vector2.zero));
            Assert.That(_movement.CanShoot, Is.True);
            FakeBody.Step(_movement, _body, Right);
            Assert.That(_movement.Velocity.x, Is.GreaterThan(0f));
        }

        [Test] // Review Focus 5
        public void ResetToAirborne_ClearsGroundPoundHover()
        {
            FakeBody.Step(_movement, _body, Down);
            Assert.That(_movement.State, Is.EqualTo(MovementState.GroundPoundHover));
            _movement.ResetToAirborne();
            FakeBody.Step(_movement, _body, default);
            Assert.That(_movement.Velocity.y, Is.LessThan(0f));
        }

        // 내려찍기로 바닥에 닿은 스텝까지 진행한다
        void FallIntoLanding()
        {
            FakeBody.Step(_movement, _body, Down);
            for (var i = 0; i < 60 && _movement.State != MovementState.GroundPoundLand; i++)
            {
                FakeBody.Step(_movement, _body, default);
            }
            Assert.That(_movement.State, Is.EqualTo(MovementState.GroundPoundLand));
        }
    }
}
