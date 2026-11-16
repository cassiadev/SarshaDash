using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 컨트롤러 테스트: 가짜 입력 → PlayerMovement → KinematicMover가 실제 물리 스텝으로 이어지는지 본다(설계 6.4)
    public class PlayerControllerTests
    {
        const float Tolerance = 0.02f;

        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [UnityTest]
        public IEnumerator HoldingRight_WalksAt12AfterHalfSecond()
        {
            TestWorld.CreateBlocks(new Rect(-10, -1, 40, 1));
            var input = new FakeIntentSource { Next = new() { MoveX = 1 } };
            var player = TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            yield return TestWorld.WaitFixedSteps(25);
            Assert.That(player.Velocity.x, Is.EqualTo(12f).Within(0.01f));
            Assert.That(player.IsGrounded, Is.True);
            Assert.That(player.GetComponent<KinematicMover>().Position.x, Is.GreaterThan(3f));
        }

        [UnityTest] // 설계 몸 테스트 12
        public IEnumerator FallingBelowMap_RespawnsAtSpawnPoint()
        {
            var bounds = TestWorld.CreateLevelBounds(TestWorld.CreateBlocks(new Rect(0, 0, 10, 1)));
            var player = TestWorld.CreatePlayer(new Vector2(15, 3), new FakeIntentSource(), bounds, spawn: new Vector2(3, 1.8f));
            yield return TestWorld.WaitFixedSteps(100);
            var position = player.GetComponent<KinematicMover>().Position;
            Assert.That(position.x, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(position.y, Is.EqualTo(1.75f).Within(Tolerance));
            Assert.That(player.IsGrounded, Is.True);
        }

        [UnityTest] // 설계 몸 테스트 9
        public IEnumerator HittingCeiling_StartsFallingImmediately()
        {
            // 바닥 윗면 y 0, 천장 아랫면 y 3(테스트 맵 구간 7의 낮은 통로와 같은 높이)
            TestWorld.CreateBlocks(new Rect(-10, -1, 20, 1), new Rect(-10, 3, 20, 1));
            var input = new FakeIntentSource();
            var player = TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            var mover = player.GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(2);
            Assert.That(player.IsGrounded, Is.True); // 먼저 바닥에 선 다음 뛴다
            input.Next = new PlayerIntent { JumpPressed = true, JumpHeld = true };
            var touchedCeiling = false;
            for (var i = 0; i < 30; i++)
            {
                yield return new WaitForFixedUpdate();
                var top = mover.Position.y + 0.75f; // 상자 높이 1.5의 절반
                Assert.That(top, Is.LessThanOrEqualTo(3f), $"step {i}");
                if (touchedCeiling)
                {
                    Assert.That(player.Velocity.y, Is.LessThanOrEqualTo(0f), $"step {i}");
                    yield break;
                }
                touchedCeiling = top >= 3f - 0.02f;
            }
            Assert.Fail("30스텝 안에 천장에 닿지 않았다");
        }

        [UnityTest] // 설계 몸 테스트 6
        public IEnumerator GroundPoundAt30_DoesNotPassThroughThinFloor()
        {
            TestWorld.CreateBox(new Rect(-10, 0, 20, 1)); // 두께 1, 윗면 y 1
            var input = new FakeIntentSource { Next = new() { DownPressed = true } };
            var player = TestWorld.CreatePlayer(new Vector2(0, 10), input);
            for (var i = 0; i < 80 && player.State != MovementState.GroundPoundLand; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(player.State, Is.EqualTo(MovementState.GroundPoundLand));
            Assert.That(player.GetComponent<KinematicMover>().Position.y, Is.EqualTo(1.75f).Within(Tolerance));
        }

        [Test] // 설계 6.5: 연결이 비어 있으면 에러 로그를 남기고 꺼진다
        public void MissingSettings_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex("MovementSettings"));
            var bounds = TestWorld.CreateLevelBounds(TestWorld.CreateBlocks(new Rect(0, 0, 10, 1)));
            var body = TestWorld.CreateInactiveBody("Player", new Vector2(3, 1.75f));
            var controller = body.AddComponent<PlayerController>();
            controller.Configure(null, bounds, bounds.transform);
            controller.SetIntentSource(new FakeIntentSource());
            body.GetComponent<PlayerShooter>().Configure(TestWorld.CreateBulletTemplate(), LayerMask.GetMask("Ground"));
            body.SetActive(true);
            Assert.That(controller.enabled, Is.False);
        }

        // 브랜치 전체 리뷰 Minor 1: 몸이 꺼져 있으면(Ground Mask가 비어 Awake에서 스스로 꺼진 경우) 컨트롤러도 멈춘다.
        // 계속 움직이면 검사 대상이 없는 몸이 바닥을 뚫고 떨어져 부활을 끝없이 되풀이한다
        [UnityTest]
        public IEnumerator DisabledMover_StopsController()
        {
            LogAssert.Expect(LogType.Error, new Regex("KinematicMover"));
            TestWorld.CreateBlocks(new Rect(-10, -1, 20, 1));
            var player = TestWorld.CreatePlayer(new Vector2(0, 0.75f), new FakeIntentSource());
            player.GetComponent<KinematicMover>().enabled = false;
            yield return null; // 모든 Awake가 끝난 뒤의 Start
            Assert.That(player.enabled, Is.False);
        }
    }
}
