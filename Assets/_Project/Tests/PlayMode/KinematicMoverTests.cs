using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 몸(KinematicMover) 테스트. Move를 한 번 부를 때마다 물리 스텝을 진행한다.
    // MovePosition은 다음 물리 계산 때 반영되기 때문이다(설계 8장)
    public class KinematicMoverTests
    {
        const float Tolerance = 0.02f;
        const float HalfWidth = 0.375f;
        const float HalfHeight = 0.75f;

        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [UnityTest] // 설계 몸 테스트 1
        public IEnumerator StandingOnFlatGround_DoesNotMoveForOneSecond()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            var start = mover.Position;
            for (int i = 0; i < 50; i++)
            {
                Assert.That(mover.Move(Vector2.zero, stickToGround: true).IsGrounded, Is.True, $"step {i}");
                yield return new WaitForFixedUpdate();
            }
            Assert.That(Vector2.Distance(mover.Position, start), Is.LessThan(1f / 16f));
        }

        [UnityTest]
        public IEnumerator MovingRight_StopsAtWallAndReportsHitWallRight()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateBox(new Rect(3, 0, 1, 5));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            var result = default(MoveResult);
            for (int i = 0; i < 20; i++)
            {
                result = mover.Move(new Vector2(0.48f, 0), stickToGround: true);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(result.HitWallRight, Is.True);
            Assert.That(mover.Position.x + HalfWidth, Is.EqualTo(3f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator MovingLeft_StopsAtWallAndReportsHitWallLeft()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            TestWorld.CreateBox(new Rect(-4, 0, 1, 5));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            var result = default(MoveResult);
            for (int i = 0; i < 20; i++)
            {
                result = mover.Move(new Vector2(-0.48f, 0), stickToGround: true);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(result.HitWallLeft, Is.True);
            Assert.That(mover.Position.x - HalfWidth, Is.EqualTo(-3f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator MovingUp_StopsAtCeilingAndReportsHitCeiling()
        {
            TestWorld.CreateBox(new Rect(-5, 3, 10, 1));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            var hitCeiling = false;
            for (int i = 0; i < 10; i++)
            {
                hitCeiling |= mover.Move(new Vector2(0, 0.5f), stickToGround: false).HitCeiling;
                yield return new WaitForFixedUpdate();
            }
            Assert.That(hitCeiling, Is.True);
            Assert.That(mover.Position.y + HalfHeight, Is.EqualTo(3f).Within(Tolerance));
        }

        [UnityTest] // 설계 몸 테스트 6의 몸 부분
        public IEnumerator FallingFast_DoesNotTunnelThroughThinFloor()
        {
            TestWorld.CreateBox(new Rect(-5, -1, 10, 1));
            var mover = TestWorld.CreateMover(new Vector2(0, 5f));
            var result = default(MoveResult);
            for (int i = 0; i < 20; i++)
            {
                result = mover.Move(new Vector2(0, -0.6f), stickToGround: false);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(result.IsGrounded, Is.True);
            Assert.That(mover.Position.y, Is.EqualTo(0.75f).Within(Tolerance));
        }

        [UnityTest] // 설계 몸 테스트 13
        public IEnumerator StartingInsideWall_IsPushedOut()
        {
            TestWorld.CreateBox(new Rect(0, 0, 2, 2));
            var mover = TestWorld.CreateMover(new Vector2(0.2f, 1f));
            mover.Move(Vector2.zero, stickToGround: false);
            yield return new WaitForFixedUpdate();
            // 몸이 검사에 쓰는 것과 같은, skin(0.03)만큼 작은 상자로 확인한다
            var skinnedSize = new Vector2(0.75f, 1.5f) - Vector2.one * 0.06f;
            Assert.That(Physics2D.OverlapBox(mover.Position, skinnedSize, 0f, LayerMask.GetMask("Ground")), Is.Null);
        }

        [UnityTest]
        public IEnumerator Teleport_MovesWithoutSweeping()
        {
            TestWorld.CreateBox(new Rect(4, 0, 1, 5));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            mover.Teleport(new Vector2(10, 0.75f));
            yield return new WaitForFixedUpdate();
            Assert.That(Vector2.Distance(mover.Position, new Vector2(10, 0.75f)), Is.LessThan(0.001f));
        }

        [UnityTest] // Review Focus 1
        public IEnumerator DashingAcrossBlockSeams_NeverHitsWall()
        {
            var blocks = new Rect[35];
            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = new Rect(-5 + i, -1, 1, 1);
            }
            TestWorld.CreateBlocks(blocks);
            var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
            for (int i = 0; i < 40; i++)
            {
                var result = mover.Move(new Vector2(0.48f, 0), stickToGround: true);
                Assert.That(result.HitWallRight, Is.False, $"step {i}");
                Assert.That(result.IsGrounded, Is.True, $"step {i}");
                yield return new WaitForFixedUpdate();
            }
            Assert.That(mover.Position.x, Is.EqualTo(19.2f).Within(Tolerance));
        }

        [UnityTest] // 설계 8장 4(땅 붙이기): 땅 확인 범위 밖으로 살짝 뜬 몸도 땅에 붙어야 하는 스텝이면 내려 붙인다
        public IEnumerator SlightlyAboveGround_StickToGround_SnapsDown()
        {
            TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
            var mover = TestWorld.CreateMover(new Vector2(0, 0.8f));
            var result = mover.Move(Vector2.zero, stickToGround: true);
            yield return new WaitForFixedUpdate();
            Assert.That(result.IsGrounded, Is.True);
            Assert.That(mover.Position.y, Is.EqualTo(0.75f).Within(Tolerance));
        }

        [UnityTest] // Review Focus 4
        public IEnumerator FallingWhilePressingIntoWall_SlidesDown()
        {
            TestWorld.CreateBox(new Rect(1, -10, 1, 20));
            var mover = TestWorld.CreateMover(new Vector2(0.625f, 5f));
            for (int i = 0; i < 10; i++)
            {
                var before = mover.Position.y;
                var result = mover.Move(new Vector2(0.24f, -0.3f), stickToGround: false);
                Assert.That(before - mover.Position.y, Is.EqualTo(0.3f).Within(0.01f), $"step {i}");
                Assert.That(result.HitWallRight, Is.True, $"step {i}");
                yield return new WaitForFixedUpdate();
            }
        }
    }
}
