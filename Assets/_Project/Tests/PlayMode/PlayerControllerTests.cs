using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 컨트롤러 테스트: 가짜 입력 → 두뇌 → 몸이 실제 물리 스텝으로 이어지는지 본다(설계 6.4)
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

        [Test] // 설계 6.5: 연결이 비어 있으면 에러 로그를 남기고 꺼진다
        public void MissingSettings_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex("MovementSettings"));
            var bounds = TestWorld.CreateLevelBounds(TestWorld.CreateBlocks(new Rect(0, 0, 10, 1)));
            var body = TestWorld.CreateInactiveBody("Player", new Vector2(3, 1.75f));
            var controller = body.AddComponent<PlayerController>();
            controller.Configure(null, bounds, bounds.transform);
            controller.SetIntentSource(new FakeIntentSource());
            body.SetActive(true);
            Assert.That(controller.enabled, Is.False);
        }
    }
}
