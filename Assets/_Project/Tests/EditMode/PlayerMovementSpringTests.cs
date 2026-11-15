using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // PlayerMovement의 스프링 발사 테스트(설계 7.5). 숫자는 MovementSettings 시작 값 기준이다
    public class PlayerMovementSpringTests
    {
        const float LaunchHeight = 10f;
        const float StepTime = 0.02f;
        static readonly PlayerIntent PressJump = new() { JumpPressed = true, JumpHeld = true };
        static readonly PlayerIntent Right = new() { MoveX = 1 };

        MovementSettings _settings;
        PlayerMovement _movement;
        FakeBody _body;

        float LaunchSpeed => Mathf.Sqrt(2f * _settings.RiseGravity * LaunchHeight);

        [SetUp]
        public void CreateGroundedPlayer()
        {
            _settings = ScriptableObject.CreateInstance<MovementSettings>();
            _movement = new PlayerMovement(_settings);
            _body = new FakeBody();
            FakeBody.Step(_movement, _body, default); // PlayerMovement는 공중 상태로 시작하므로 한 스텝 떨어뜨려 땅에 세운다
            Assert.That(_movement.State, Is.EqualTo(MovementState.Grounded));
        }

        [TearDown]
        public void DestroySettings() => Object.DestroyImmediate(_settings);

        [Test] // 설계 PlayerMovement 테스트 14
        public void SpringLaunch_PeaksAtLaunchHeightEvenIfJumpReleased()
        {
            _movement.LaunchBySpring(LaunchHeight);
            Assert.That(MeasureRiseWithoutJumpButton(), Is.EqualTo(LaunchHeight).Within(0.05f));
        }

        [Test] // 설계 7.3: 스프링으로 튕겨 오를 때는 점프 끊기를 하지 않는다. 뛰자마자 스프링에 닿아도 마찬가지다
        public void SpringLaunch_ClearsPendingJumpCut()
        {
            FakeBody.Step(_movement, _body, PressJump);
            _movement.LaunchBySpring(LaunchHeight);
            Assert.That(MeasureRiseWithoutJumpButton(), Is.EqualTo(LaunchHeight).Within(0.05f));
        }

        [Test] // 설계 7.5
        public void SpringLaunch_KeepsHorizontalSpeed()
        {
            FakeBody.Step(_movement, _body, Right, steps: 15);
            _movement.LaunchBySpring(LaunchHeight);
            Assert.That(_movement.Velocity.x, Is.EqualTo(12f).Within(0.01f));
            Assert.That(_movement.State, Is.EqualTo(MovementState.Airborne));
        }

        [Test] // 설계 7.3: 코요테 타임은 걸어서 땅을 벗어났을 때만 시작한다
        public void SpringLaunch_DoesNotStartCoyoteTime()
        {
            _movement.LaunchBySpring(LaunchHeight);
            var launchSpeed = LaunchSpeed;
            FakeBody.Step(_movement, _body, default, steps: 2);
            FakeBody.Step(_movement, _body, PressJump);
            Assert.That(_movement.Velocity.y, Is.EqualTo(launchSpeed - _settings.RiseGravity * 3f * StepTime).Within(0.01f));
        }

        [Test] // 걸어 나간 직후 스프링에 닿아도 남은 코요테 타임으로 점프가 발사 속도를 덮어쓰면 안 된다
        public void SpringLaunch_ClearsRemainingCoyoteTime()
        {
            var body = new FakeBody(edgeX: 0.1f);
            var movement = new PlayerMovement(_settings);
            FakeBody.Step(movement, body, default);
            for (var i = 0; i < 50 && movement.State == MovementState.Grounded; i++)
            {
                FakeBody.Step(movement, body, Right);
            }
            Assert.That(movement.State, Is.EqualTo(MovementState.Airborne));
            movement.LaunchBySpring(LaunchHeight);
            FakeBody.Step(movement, body, PressJump);
            Assert.That(movement.Velocity.y, Is.EqualTo(LaunchSpeed - _settings.RiseGravity * StepTime).Within(0.01f));
        }

        // 점프 버튼을 누르지 않고 80스텝(1.6초) 진행해 얼마나 올라갔는지 잰다
        float MeasureRiseWithoutJumpButton()
        {
            var start = _body.Position.y;
            var peak = start;
            for (var i = 0; i < 80; i++)
            {
                FakeBody.Step(_movement, _body, default);
                peak = Mathf.Max(peak, _body.Position.y);
            }
            return peak - start;
        }
    }
}
