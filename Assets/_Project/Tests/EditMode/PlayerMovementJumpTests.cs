using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // PlayerMovement의 점프 테스트(설계 7.3): 점프 시작, 점프 끊기, 코요테 타임, 점프 버퍼, 천장.
    // 높이는 가짜 몸의 발 높이(Position.y)로 잰다. 숫자는 MovementSettings 시작 값 기준이다
    public class PlayerMovementJumpTests
    {
        const float DropHeight = 3f;
        static readonly PlayerIntent PressJump = new() { JumpPressed = true, JumpHeld = true };
        static readonly PlayerIntent HoldJump = new() { JumpHeld = true };
        static readonly PlayerIntent Right = new() { MoveX = 1 };
        static readonly PlayerIntent RightPressJump = new() { MoveX = 1, JumpPressed = true, JumpHeld = true };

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

        [Test] // 설계 PlayerMovement 테스트 7
        public void HoldingJump_PeaksAtFiveTiles()
        {
            FakeBody.Step(_movement, _body, PressJump);
            Assert.That(MeasurePeak(_movement, _body, HoldJump), Is.EqualTo(5f).Within(0.05f));
        }

        [Test] // 설계 PlayerMovement 테스트 8
        public void HoldingJumpForOneStep_PeaksBelowTwoTiles()
        {
            FakeBody.Step(_movement, _body, PressJump);
            // 1 초과: 점프가 아예 없으면 최고 높이가 0이라 "2 미만"이 저절로 맞는다
            Assert.That(MeasurePeak(_movement, _body, default), Is.GreaterThan(1f).And.LessThan(2f));
        }

        [Test] // 설계 PlayerMovement 테스트 9(경계 앞뒤 스텝에서 확인)
        public void CoyoteTime_AllowsJump0_08sAfterWalkingOff()
        {
            var (movement, body) = WalkOffEdge();
            FakeBody.Step(movement, body, Right, steps: 3);
            FakeBody.Step(movement, body, RightPressJump); // 걸어 나간 지 4스텝(0.08초)째
            Assert.That(movement.Velocity.y, Is.GreaterThan(20f));
        }

        [Test] // 설계 PlayerMovement 테스트 9(경계 앞뒤 스텝에서 확인)
        public void CoyoteTime_RejectsJump0_12sAfterWalkingOff()
        {
            var (movement, body) = WalkOffEdge();
            FakeBody.Step(movement, body, Right, steps: 5);
            FakeBody.Step(movement, body, RightPressJump); // 걸어 나간 지 6스텝(0.12초)째
            Assert.That(movement.Velocity.y, Is.LessThan(0f));
        }

        [Test] // 설계 PlayerMovement 테스트 10(경계 앞뒤 스텝에서 확인)
        public void JumpBuffer_JumpsOnLandingIfPressed0_08sBefore()
        {
            var (movement, _) = FallAndPressJump(stepsBeforeLanding: 4, HoldJump);
            Assert.That(movement.Velocity.y, Is.GreaterThan(20f));
        }

        [Test] // 설계 PlayerMovement 테스트 10(경계 앞뒤 스텝에서 확인)
        public void JumpBuffer_IgnoresPress0_12sBefore()
        {
            var (movement, _) = FallAndPressJump(stepsBeforeLanding: 6, HoldJump);
            Assert.That(movement.State, Is.EqualTo(MovementState.Grounded));
            Assert.That(movement.Velocity.y, Is.EqualTo(0f));
        }

        [Test] // 설계 7.3: 버퍼로 점프가 실행될 때 이미 뗀 상태면 낮은 점프
        public void BufferedJumpReleasedBeforeLanding_IsLowJump()
        {
            var (movement, body) = FallAndPressJump(stepsBeforeLanding: 4, default);
            Assert.That(MeasurePeak(movement, body, default), Is.GreaterThan(1f).And.LessThan(2f));
        }

        [Test] // 설계 7.3, Codex 리뷰(P2): 버퍼 점프가 시작될 때 이미 뗐으면 착지 바로 다음 스텝에 다시 눌러도 낮은 점프다
        public void BufferedJumpReleasedBeforeLanding_StaysLowIfPressedRightAfter()
        {
            var (movement, body) = FallAndPressJump(stepsBeforeLanding: 4, default);
            FakeBody.Step(movement, body, PressJump);
            Assert.That(MeasurePeak(movement, body, HoldJump), Is.GreaterThan(1f).And.LessThan(2f));
        }

        [Test] // 설계 PlayerMovement 테스트 15의 천장 부분
        public void HitCeiling_ZeroesUpwardSpeed()
        {
            FakeBody.Step(_movement, _body, PressJump);
            Assert.That(_movement.Velocity.y, Is.GreaterThan(20f)); // 뛰어오르지 않았으면 원래 0이라 아래 확인이 저절로 맞는다
            _movement.ApplyMoveResult(new MoveResult { HitCeiling = true });
            Assert.That(_movement.Velocity.y, Is.EqualTo(0f));
        }

        [Test] // 설계 6.3: 막 뛰어오른 몸을 땅이 붙잡지 않게 한다
        public void JumpStep_DoesNotWantGroundStick()
        {
            Assert.That(_movement.WantsGroundStick, Is.True);
            _movement.CalculateStep(PressJump, 0.02f);
            Assert.That(_movement.WantsGroundStick, Is.False);
        }

        [Test] // 설계 7.3: 코요테 타임은 걸어서 땅을 벗어났을 때만 시작한다
        public void JumpingOffGround_DoesNotStartCoyoteTime()
        {
            FakeBody.Step(_movement, _body, PressJump);
            var afterJump = _movement.Velocity.y;
            FakeBody.Step(_movement, _body, PressJump); // 뛴 지 0.02초 뒤 다시 누른다
            Assert.That(_movement.Velocity.y, Is.LessThan(afterJump));
        }

        // 브랜치 전체 리뷰 Minor 4: 코요테 타임에는 공중 상태라 "공중에서 아래를 새로 누름"(설계 7.6)과 "코요테 타임 안의 점프"(설계 7.3)가
        // 같은 스텝에 함께 맞는다. 내려찍기를 먼저 본다: 공중 정지가 시작되고 점프는 나가지 않는다
        [Test]
        public void DownAndJumpInCoyoteTime_StartsGroundPound()
        {
            var (movement, body) = WalkOffEdge();
            FakeBody.Step(movement, body, new PlayerIntent { DownPressed = true, JumpPressed = true, JumpHeld = true });
            Assert.That(movement.State, Is.EqualTo(MovementState.GroundPoundHover));
            Assert.That(movement.Velocity, Is.EqualTo(Vector2.zero));
        }

        [Test] // 설계 7.9: 맵 밖으로 떨어지며 누른 점프가 시작 지점에 내려설 때 튀어나오지 않는다
        public void ResetToAirborne_ForgetsBufferedJump()
        {
            var movement = new PlayerMovement(_settings);
            var body = new FakeBody { Position = new Vector2(0f, 0.05f) };
            FakeBody.Step(movement, body, PressJump); // 공중에서 누른다. 버퍼는 0.1초
            movement.ResetToAirborne();
            var result = FakeBody.Step(movement, body, HoldJump, steps: 2); // 누른 지 0.04초 뒤 착지
            Assert.That(result.IsGrounded, Is.True);
            Assert.That(movement.State, Is.EqualTo(MovementState.Grounded));
        }

        // PlayerMovement는 공중 상태로 시작하므로, 빈 입력으로 한 스텝 떨어뜨려 땅에 세운다
        (PlayerMovement, FakeBody) CreateGroundedMovement(FakeBody body)
        {
            var movement = new PlayerMovement(_settings);
            FakeBody.Step(movement, body, default);
            Assert.That(movement.State, Is.EqualTo(MovementState.Grounded));
            return (movement, body);
        }

        // 발판 끝(x 1)까지 오른쪽으로 걸어, 땅을 벗어난 스텝까지 진행한다
        (PlayerMovement, FakeBody) WalkOffEdge()
        {
            var (movement, body) = CreateGroundedMovement(new FakeBody(edgeX: 1f));
            for (var i = 0; i < 50 && movement.State == MovementState.Grounded; i++)
            {
                FakeBody.Step(movement, body, Right);
            }
            Assert.That(movement.State, Is.EqualTo(MovementState.Airborne));
            return (movement, body);
        }

        // DropHeight에서 떨어지다가 착지 stepsBeforeLanding스텝 전에 점프를 누르고, 착지한 스텝까지 진행한다.
        // 경계 스텝을 정확히 맞추려고 같은 높이에서 한 번 떨어뜨려 착지 스텝을 미리 센다
        (PlayerMovement, FakeBody) FallAndPressJump(int stepsBeforeLanding, PlayerIntent afterPress)
        {
            var landingStep = CountStepsToLand();
            var (movement, body) = CreateFallingMovement();
            FakeBody.Step(movement, body, default, steps: landingStep - stepsBeforeLanding - 1);
            FakeBody.Step(movement, body, PressJump);
            var result = FakeBody.Step(movement, body, afterPress, steps: stepsBeforeLanding);
            Assert.That(result.IsGrounded, Is.True, "마지막 스텝이 착지 스텝이어야 한다");
            return (movement, body);
        }

        int CountStepsToLand()
        {
            var (movement, body) = CreateFallingMovement();
            for (var step = 1; step <= 100; step++)
            {
                if (FakeBody.Step(movement, body, default).IsGrounded)
                {
                    return step;
                }
            }
            Assert.Fail("100스텝 안에 착지하지 않았다");
            return 0;
        }

        (PlayerMovement, FakeBody) CreateFallingMovement() =>
            (new PlayerMovement(_settings), new FakeBody { Position = new Vector2(0f, DropHeight) });

        // 60스텝(1.2초) 동안 진행하며 발 높이의 최댓값을 잰다. 점프 한 번이 끝나기에 충분하다
        static float MeasurePeak(PlayerMovement movement, FakeBody body, PlayerIntent intent)
        {
            var peak = body.Position.y;
            for (var i = 0; i < 60; i++)
            {
                FakeBody.Step(movement, body, intent);
                peak = Mathf.Max(peak, body.Position.y);
            }
            return peak;
        }
    }
}
