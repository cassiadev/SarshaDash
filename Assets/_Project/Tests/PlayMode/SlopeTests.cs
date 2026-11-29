using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 경사 테스트(설계 7.4·8장). 가짜 입력으로 컨트롤러를 실제 물리 스텝으로 움직인다.
    // 지형은 표면 꺾은선 하나로 만든 PolygonCollider2D라 이음새가 없다
    public class SlopeTests
    {
        const float HalfWidth = 0.375f;
        static readonly PlayerIntent Right = new() { MoveX = 1 };
        static readonly PlayerIntent DashRight = new() { MoveX = 1, DashHeld = true };
        static readonly PlayerIntent DashRightJump = new() { MoveX = 1, DashHeld = true, JumpPressed = true, JumpHeld = true };
        // 길이 20칸짜리 45° 오르막과 내리막. 대시로 달리다 가운데에서 뛰기에 충분하다
        static readonly Vector2[] LongUphill = { new(-20, 0), new(0, 0), new(20, 20), new(40, 20) };
        static readonly Vector2[] LongDownhill = { new(-20, 20), new(0, 20), new(20, 0), new(40, 0) };

        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [UnityTest] // 설계 몸 테스트 3
        public IEnumerator WalkingUpFortyFiveDegreeSlope_KeepsHorizontalSpeed12()
        {
            TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(10, 10), new(30, 10));
            var player = TestWorld.CreatePlayer(new Vector2(-6, 0.75f), new FakeIntentSource { Next = Right });
            var mover = player.GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(40); // 평지에서 12까지 가속하고 경사에 올라선다
            var startX = mover.Position.x;
            yield return TestWorld.WaitFixedSteps(10); // 0.2초
            Assert.That((mover.Position.x - startX) / 0.2f, Is.EqualTo(12f).Within(0.1f));
            Assert.That(player.IsGrounded, Is.True);
        }

        [UnityTest] // 설계 몸 테스트 2
        public IEnumerator StandingOnFortyFiveDegreeSlope_DoesNotSlideForTwoSeconds()
        {
            TestWorld.CreateTerrain(new(-10, 0), new(0, 0), new(10, 10), new(20, 10));
            var player = TestWorld.CreatePlayer(new Vector2(5, 7), new FakeIntentSource());
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            var landed = mover.Position;
            yield return TestWorld.WaitFixedSteps(100);
            Assert.That(Vector2.Distance(mover.Position, landed), Is.LessThan(1f / 16f));
            Assert.That(player.IsGrounded, Is.True);
        }

        [UnityTest] // 설계 몸 테스트 4
        public IEnumerator DashingDownFortyFiveDegreeSlope_StaysGrounded()
        {
            TestWorld.CreateTerrain(new(-20, 10), new(0, 10), new(10, 0), new(30, 0));
            var player = TestWorld.CreatePlayer(new Vector2(-10, 10.75f), new FakeIntentSource { Next = DashRight });
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            // 꼭대기(x 0)를 넘어 내리막 끝(x 10)을 지나 상자 전체가 아래 평지로 내려올 때까지
            for (var i = 0; i < 200 && mover.Position.x - HalfWidth < 11f; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(player.IsGrounded, Is.True, $"step {i}, x {mover.Position.x}");
            }
            Assert.That(mover.Position.x - HalfWidth, Is.GreaterThanOrEqualTo(11f));
        }

        [UnityTest] // 설계 몸 테스트 5
        public IEnumerator SteepFace_CannotBeWalkedUp()
        {
            TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(1, 2), new(10, 2)); // 63.4° 면
            var player = TestWorld.CreatePlayer(new Vector2(-5, 0.75f), new FakeIntentSource { Next = DashRight });
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            for (var i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.That(mover.Position.x + HalfWidth, Is.LessThanOrEqualTo(0.02f), $"step {i}");
                Assert.That(player.IsGrounded, Is.True, $"step {i}");
            }
        }

        [UnityTest] // Review Focus 2: 정확히 45°인 경사가 소수점 오차로 벽이 되면 안 된다
        public IEnumerator ExactFortyFiveDegreeSlope_IsWalkable()
        {
            TestWorld.CreateTerrain(new(-10, 0), new(0, 0), new(4, 4), new(10, 4));
            var player = TestWorld.CreatePlayer(new Vector2(-5, 0.75f), new FakeIntentSource { Next = Right });
            var mover = player.GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(55); // 오르막(x 0~4)을 다 올라 높이 4 위 가운데쯤(x 6)에 온다
            Assert.That(mover.Position.x - HalfWidth, Is.GreaterThan(4f));
            Assert.That(mover.Position.y, Is.EqualTo(4.75f).Within(0.02f));
            Assert.That(player.IsGrounded, Is.True);
        }

        [UnityTest] // 설계 7.4: 공중에서 45°보다 가파른 면에 떨어지면 서지 못하고 미끄러져 내려간다
        public IEnumerator LandingOnSteepFace_SlidesDown()
        {
            TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(1, 2), new(10, 2));
            var player = TestWorld.CreatePlayer(new Vector2(0.5f, 4f), new FakeIntentSource());
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            // 처음 땅에 선 곳이 면 아래 바닥이면 면 위에서는 한 번도 서지 않은 것이다.
            // 면과 바닥이 만나는 모서리에서는 상자가 skin(0.03)만큼 면에 겹칠 수 있어서, 가운데가 면 왼쪽인지만 본다
            Assert.That(mover.Position.y, Is.EqualTo(0.75f).Within(0.02f));
            Assert.That(mover.Position.x, Is.LessThan(0f));
        }

        // 설계 7.4: 45°보다 조금만 가파른 면(50°)도 미끄러져야 한다. 63.4° 면은 끼임 풀기가 밀어내 우연히 내려가지만,
        // 50° 면은 틈(0.0225)이 겹침 기준(0.02)보다 넓어 밀어내지 않는다. maxSlopeAngle을 낮추면 45° 경사도 이 경우가 된다
        [UnityTest]
        public IEnumerator LandingOnFaceJustSteeperThanMax_SlidesDown()
        {
            var rise = 2f * Mathf.Tan(50f * Mathf.Deg2Rad);
            TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(2, rise), new(10, rise));
            var player = TestWorld.CreatePlayer(new Vector2(1f, 4f), new FakeIntentSource());
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            Assert.That(mover.Position.y, Is.EqualTo(0.75f).Within(0.02f));
            Assert.That(mover.Position.x, Is.LessThan(0f));
        }

        // 브랜치 전체 리뷰 Minor 4: 내려찍기로 가파른 면에 떨어져도 매달리지 않고 면을 따라 내려가, 아래 바닥에서 착지 경직이 된다.
        // 63.4° 면은 끼임 풀기가 우연히 밀어 내려 주므로(위 테스트 설명) 그 도움이 없는 50° 면을 쓴다
        [UnityTest]
        public IEnumerator GroundPoundOntoSteepFace_SlidesDownThenLands()
        {
            var rise = 2f * Mathf.Tan(50f * Mathf.Deg2Rad);
            TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(2, rise), new(10, rise));
            var player = TestWorld.CreatePlayer(new Vector2(1f, 5f), new FakeIntentSource { Next = new() { DownPressed = true } });
            var mover = player.GetComponent<KinematicMover>();
            for (var i = 0; i < 100 && player.State != MovementState.GroundPoundLand; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(player.State, Is.EqualTo(MovementState.GroundPoundLand));
            Assert.That(mover.Position.y, Is.EqualTo(0.75f).Within(0.02f));
            Assert.That(mover.Position.x, Is.LessThan(0f));
        }

        [UnityTest] // 설계 7.4: 땅 붙이기 거리보다 더 떨어지는 곳(낭떠러지)에서는 공중 상태가 된다
        public IEnumerator WalkingOffCliff_BecomesAirborne()
        {
            TestWorld.CreateTerrain(new(-20, 2), new(0, 2), new(0, 0), new(20, 0)); // 높이 2 낭떠러지
            var player = TestWorld.CreatePlayer(new Vector2(-3, 2.75f), new FakeIntentSource { Next = Right });
            var mover = player.GetComponent<KinematicMover>();
            yield return WaitUntilGrounded(player);
            for (var i = 0; i < 100 && mover.Position.x - HalfWidth <= 0f; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(mover.Position.x - HalfWidth, Is.GreaterThan(0f));
            Assert.That(player.State, Is.EqualTo(MovementState.Airborne));
            Assert.That(mover.Position.y, Is.GreaterThan(2f)); // 아래 바닥으로 끌려 내려가지 않았다
        }

        [UnityTest] // 설계 몸 테스트 14(오르막). 경사가 계속 높아져 꼭대기 전에 다시 닿으므로 첫 스텝만 잰다
        public IEnumerator JumpStepOnUphill_RisesSameAsOnFlatGround()
        {
            TestWorld.CreateTerrain(LongUphill);
            yield return CheckJumpStepRise(new Vector2(-15, 0.75f));
        }

        [UnityTest] // 설계 몸 테스트 14(내리막)
        public IEnumerator JumpStepOnDownhill_RisesSameAsOnFlatGround()
        {
            TestWorld.CreateTerrain(LongDownhill);
            yield return CheckJumpStepRise(new Vector2(-15, 20.75f));
        }

        // 설계 몸 테스트 14의 한계(GPT 리뷰): 아주 짧게 누른 점프는 첫 스텝 상승량(약 0.25)이 대시로 45° 오르막을 오르는 양(0.48)보다
        // 작아 경사에 닿고 경사를 따라 올라간다. 평지와 같게 하려면 부딪힐 때 가로 이동을 줄여야 해서 대시 속도를 잃는다.
        // 1단계는 속도를 지키는 쪽을 택했다(2026-11-15 직접 확인에서도 그대로 두었다)
        [UnityTest]
        public IEnumerator ShortHopWhileDashingUphill_RidesSlopeKeepingSpeed()
        {
            TestWorld.CreateTerrain(LongUphill);
            var input = new FakeIntentSource { Next = DashRight };
            var mover = TestWorld.CreatePlayer(new Vector2(-15, 0.75f), input).GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(60); // 최고 속도로 경사 가운데(x 7쯤)까지 달린다
            var start = mover.Position;
            input.Next = new() { MoveX = 1, DashHeld = true, JumpPressed = true }; // 누르자마자 뗐다(JumpHeld 없음)
            yield return new WaitForFixedUpdate();
            var step = mover.Position - start;
            Assert.That(step.x, Is.EqualTo(24f * Time.fixedDeltaTime).Within(0.01f)); // 가로 속도를 잃지 않는다
            Assert.That(step.y, Is.EqualTo(step.x).Within(0.01f)); // 45° 경사를 따라 올라간다(평지의 짧은 점프 첫 스텝은 약 0.25)
        }

        [UnityTest] // 설계 몸 테스트 14: 내리막에서 뛴 점프는 뛴 위치보다 5칸 올라간다
        public IEnumerator JumpingWhileDashingDownhill_PeaksFiveTilesAboveTakeoff()
        {
            TestWorld.CreateTerrain(LongDownhill);
            var input = new FakeIntentSource { Next = DashRight };
            var mover = TestWorld.CreatePlayer(new Vector2(-15, 20.75f), input).GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(60); // 최고 속도로 경사 가운데(x 7쯤)까지 달린다
            var takeoffY = mover.Position.y;
            input.Next = DashRightJump;
            var peak = takeoffY;
            for (var i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, mover.Position.y);
            }
            Assert.That(peak - takeoffY, Is.EqualTo(5f).Within(0.05f));
        }

        // 경사 가운데까지 대시로 달린 뒤 뛰고, 뛴 스텝의 세로 이동량이 평지에서 뛴 첫 스텝과 같은지 본다
        static IEnumerator CheckJumpStepRise(Vector2 start)
        {
            var input = new FakeIntentSource { Next = DashRight };
            var player = TestWorld.CreatePlayer(start, input);
            var mover = player.GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(60); // 최고 속도로 경사 가운데(x 7쯤)까지 달린다
            Assert.That(player.IsGrounded, Is.True);
            Assert.That(mover.Position.x, Is.InRange(2f, 18f), "경사 위에서 뛰어야 한다");
            var takeoffY = mover.Position.y;
            input.Next = DashRightJump;
            yield return new WaitForFixedUpdate();
            var settings = player.Settings;
            var dt = Time.fixedDeltaTime;
            var flatRise = settings.JumpSpeed * dt - 0.5f * settings.RiseGravity * dt * dt; // 약 0.51
            Assert.That(mover.Position.y - takeoffY, Is.EqualTo(flatRise).Within(0.01f));
        }

        static IEnumerator WaitUntilGrounded(PlayerController player)
        {
            for (var i = 0; i < 100 && !player.IsGrounded; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(player.IsGrounded, Is.True, "100스텝 안에 땅에 서지 않았다");
        }
    }
}
