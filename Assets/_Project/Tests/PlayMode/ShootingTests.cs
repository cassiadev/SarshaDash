using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 쏘기 테스트(설계 7.7). 가짜 입력으로 컨트롤러를 실제 물리 스텝으로 움직인다
    public class ShootingTests
    {
        static readonly PlayerIntent Fire = new() { FireHeld = true };

        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [UnityTest] // 설계 몸 테스트 11
        public IEnumerator ShootingWhileTouchingWall_CreatesNoBullet()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateBox(new Rect(1, 0, 1, 5)); // 몸 가운데(x 0.5)와 총구(x 1.1) 사이 x = 1에 벽 면
            var input = new FakeIntentSource { Next = Fire };
            TestWorld.CreatePlayer(new Vector2(0.5f, 0.75f), input);
            yield return TestWorld.WaitFixedSteps(10);
            Assert.That(Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest] // 설계 몸 테스트 10. 벽을 얇게 둬서 이동 경로 전체를 검사하는지도 본다(한 스텝에 0.8칸 간다)
        public IEnumerator Bullet_DisappearsWhenHittingWall()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateBox(new Rect(3.2f, 0, 0.1f, 5)); // 왼쪽 면 x 3.2
            var input = new FakeIntentSource { Next = Fire };
            TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            yield return new WaitForFixedUpdate();
            input.Next = default;
            var body = FindBulletBody();
            var lastX = body.position.x;
            for (var i = 0; i < 5 && body != null; i++)
            {
                lastX = body.position.x;
                Assert.That(lastX, Is.LessThanOrEqualTo(3.2f), $"step {i}");
                yield return new WaitForFixedUpdate();
            }
            yield return WaitForDestroy();
            Assert.That(CountBullets(), Is.EqualTo(0));
            Assert.That(lastX, Is.GreaterThan(2f), "벽 앞까지 날아가야 한다");
        }

        [UnityTest] // 설계 몸 테스트 10
        public IEnumerator Bullet_DisappearsAfterLifetime()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            var input = new FakeIntentSource { Next = Fire };
            TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            yield return new WaitForFixedUpdate();
            input.Next = default;
            yield return TestWorld.WaitFixedSteps(19); // 0.40초
            Assert.That(CountBullets(), Is.EqualTo(1));
            yield return TestWorld.WaitFixedSteps(5); // 0.50초
            yield return WaitForDestroy();
            Assert.That(CountBullets(), Is.EqualTo(0));
        }

        [UnityTest] // 설계 7.7
        public IEnumerator HoldingFire_FiresImmediatelyThenAbout0_15sApart()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreatePlayer(new Vector2(0, 0.75f), new FakeIntentSource { Next = Fire });
            yield return TestWorld.WaitFixedSteps(5); // 0.10초
            Assert.That(CountBullets(), Is.EqualTo(1));
            yield return TestWorld.WaitFixedSteps(6); // 0.22초
            Assert.That(CountBullets(), Is.EqualTo(2));
            yield return TestWorld.WaitFixedSteps(8); // 0.38초
            Assert.That(CountBullets(), Is.EqualTo(3));
        }

        [Test] // 계획 Step 3: 스텝 단위로 넘친 시간을 이어 받아야 간격이 0.16초로 늘어나지 않는다. 0.15초면 3.1초에 21발, 0.16초면 20발이다
        public void HoldingFire_KeepsAverageIntervalOf0_15s()
        {
            var shooter = CreateShooter(TestWorld.CreateBulletTemplate());
            for (var i = 0; i < 156; i++)
            {
                shooter.Tick(true, 1, Vector2.zero, 0.02f);
            }
            Assert.That(CountBullets(), Is.EqualTo(21));
        }

        [UnityTest] // 설계 7.7
        public IEnumerator Bullet_DoesNotInheritPlayerSpeed()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 60, 1));
            var input = new FakeIntentSource { Next = new() { MoveX = 1, DashHeld = true } };
            var player = TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            yield return TestWorld.WaitFixedSteps(40);
            Assert.That(player.Velocity.x, Is.EqualTo(24f).Within(0.01f));
            input.Next.FireHeld = true;
            yield return new WaitForFixedUpdate();
            var body = FindBulletBody();
            var start = body.position.x;
            yield return new WaitForFixedUpdate();
            Assert.That(body.position.x - start, Is.EqualTo(0.8f).Within(0.01f));
        }

        [UnityTest] // 설계 7.7: 바라보는 쪽 총구(가운데에서 0.6칸 옆, 0.15칸 위)에서 나간다
        public IEnumerator Bullet_GoesInFacingDirection()
        {
            TestWorld.CreateBox(new Rect(-30, -1, 60, 1));
            var input = new FakeIntentSource { Next = new() { MoveX = -1, FireHeld = true } };
            TestWorld.CreatePlayer(new Vector2(0, 0.75f), input);
            yield return new WaitForFixedUpdate();
            input.Next = default;
            var body = FindBulletBody();
            var start = body.position;
            Assert.That(start.x, Is.LessThanOrEqualTo(-0.6f));
            Assert.That(start.y, Is.EqualTo(0.9f).Within(0.01f));
            yield return TestWorld.WaitFixedSteps(3);
            Assert.That(body.position.x, Is.LessThan(start.x));
            Assert.That(body.position.y, Is.EqualTo(start.y));
        }

        [UnityTest] // 설계 7.6: PlayerMovement의 CanShoot을 컨트롤러가 실제로 쓰는지 본다
        public IEnumerator HoldingFireDuringGroundPound_CreatesNoBullet()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            var input = new FakeIntentSource { Next = new() { DownPressed = true } };
            var player = TestWorld.CreatePlayer(new Vector2(0, 10), input);
            yield return new WaitForFixedUpdate();
            Assert.That(player.State, Is.EqualTo(MovementState.GroundPoundHover));
            input.Next = Fire;
            yield return TestWorld.WaitFixedSteps(10);
            Assert.That(CountBullets(), Is.EqualTo(0));
        }

        [Test] // 설계 6.5: 연결이 비어 있으면 에러 로그를 남기고 꺼진다. 꺼져도 PlayerController는 Tick을 부른다
        public void MissingBulletPrefab_LogsErrorAndDoesNotFire()
        {
            LogAssert.Expect(LogType.Error, new Regex("PlayerShooter"));
            var shooter = CreateShooter(null);
            Assert.That(shooter.enabled, Is.False);
            Assert.DoesNotThrow(() => shooter.Tick(true, 1, Vector2.zero, 0.02f));
        }

        [Test] // 설계 6.5
        public void MissingGroundMask_LogsErrorAndDisablesBullet()
        {
            LogAssert.Expect(LogType.Error, new Regex("Bullet"));
            var bullet = TestWorld.CreateBulletTemplate();
            bullet.Configure(default);
            bullet.gameObject.SetActive(true);
            Assert.That(bullet.enabled, Is.False);
        }

        // 컨트롤러 없이 Tick을 바로 부를 때 쓴다
        static PlayerShooter CreateShooter(Bullet prefab)
        {
            var holder = TestWorld.CreateInactiveBody("Shooter", Vector2.zero);
            var shooter = holder.AddComponent<PlayerShooter>();
            shooter.Configure(prefab, LayerMask.GetMask("Ground"));
            holder.SetActive(true);
            return shooter;
        }

        static int CountBullets() => Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Length;

        // 비활성 템플릿은 찾지 않으므로 실제로 쏜 총알만 나온다
        static Rigidbody2D FindBulletBody()
        {
            var bullet = Object.FindAnyObjectByType<Bullet>();
            Assert.That(bullet, Is.Not.Null, "총알이 없다");
            return bullet.GetComponent<Rigidbody2D>();
        }

        // Destroy는 프레임이 끝날 때 지운다. 프레임을 넘겨야 결과가 보인다
        static IEnumerator WaitForDestroy()
        {
            yield return null;
            yield return null;
        }
    }
}
