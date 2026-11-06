using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 스프링 테스트(설계 7.5). 가짜 입력으로 컨트롤러를 실제 물리 스텝으로 움직인다
    public class SpringTests
    {
        const float HalfWidth = 0.375f;
        const float HalfHeight = 0.75f;
        static readonly PlayerIntent Right = new() { MoveX = 1 };

        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [UnityTest] // 설계 몸 테스트 7
        public IEnumerator FallingOntoSpring_LaunchesToTenTilesAboveSpringTop()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateSpring(new Vector2(0, 0.25f), 10f); // 윗면 y 0.5
            var player = TestWorld.CreatePlayer(new Vector2(0, 3), new FakeIntentSource());
            var mover = player.GetComponent<KinematicMover>();
            var peakFeet = float.MinValue;
            for (var i = 0; i < 120; i++)
            {
                yield return new WaitForFixedUpdate();
                peakFeet = Mathf.Max(peakFeet, mover.Position.y - HalfHeight);
            }
            Assert.That(peakFeet - 0.5f, Is.EqualTo(10f).Within(0.1f));
        }

        [UnityTest] // 설계 7.5: 내려찍기로 떨어져도 스프링이 우선이고 착지 경직이 없다
        public IEnumerator GroundPoundOntoSpring_LaunchesWithoutStun()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateSpring(new Vector2(0, 0.25f), 10f);
            var input = new FakeIntentSource { Next = new() { DownPressed = true } };
            var player = TestWorld.CreatePlayer(new Vector2(0, 5), input);
            var mover = player.GetComponent<KinematicMover>();
            var peakFeet = float.MinValue;
            var pounded = false;
            for (var i = 0; i < 90; i++)
            {
                yield return new WaitForFixedUpdate();
                pounded |= player.State == MovementState.GroundPoundFall;
                Assert.That(player.State, Is.Not.EqualTo(MovementState.GroundPoundLand), $"step {i}");
                if (pounded && player.Velocity.y > 0f)
                {
                    peakFeet = Mathf.Max(peakFeet, mover.Position.y - HalfHeight);
                }
            }
            Assert.That(pounded, Is.True);
            Assert.That(peakFeet - 0.5f, Is.EqualTo(10f).Within(0.1f));
        }

        [UnityTest] // 설계 몸 테스트 8
        public IEnumerator RunningIntoSpringSide_IsBlockedWithoutLaunch()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateSpring(new Vector2(3, 0.25f), 10f); // 왼쪽 면 x 2.5
            var player = TestWorld.CreatePlayer(new Vector2(0, 0.75f), new FakeIntentSource { Next = Right });
            var mover = player.GetComponent<KinematicMover>();
            yield return TestWorld.WaitFixedSteps(60);
            Assert.That(mover.Position.x + HalfWidth, Is.EqualTo(2.5f).Within(0.02f));
            Assert.That(player.Velocity.y, Is.EqualTo(0f));
            Assert.That(player.IsGrounded, Is.True);
        }

        [UnityTest] // 설계 7.5: 윗면이 옆 바닥과 높이가 같으면 걸어서 올라서도 바로 튕긴다
        public IEnumerator WalkingOntoLevelSpring_Launches()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 10, 1));
            TestWorld.CreateBox(new Rect(1, -1, 10, 1));
            TestWorld.CreateSpring(new Vector2(0.5f, -0.25f), 10f); // x 0~1, 윗면 y 0
            var player = TestWorld.CreatePlayer(new Vector2(-3, 0.75f), new FakeIntentSource { Next = Right });
            var mover = player.GetComponent<KinematicMover>();
            for (var i = 0; i < 60 && player.Velocity.y <= 30f; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(player.Velocity.y, Is.GreaterThan(30f));
            Assert.That(mover.Position.x - HalfWidth, Is.LessThan(1f), "스프링을 다 지나기 전에 튕겨야 한다");
        }
    }
}
