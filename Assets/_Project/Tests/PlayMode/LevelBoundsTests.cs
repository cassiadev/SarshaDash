using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class LevelBoundsTests
    {
        [TearDown]
        public void DestroyWorld() => TestWorld.DestroyAll();

        [Test]
        public void WorldRect_MatchesGroundBlocks()
        {
            var ground = TestWorld.CreateBlocks(new Rect(0, 0, 4, 1), new Rect(4, 0, 6, 5)); // 붙어 있는 조각 두 개
            var rect = TestWorld.CreateLevelBounds(ground).WorldRect;
            Assert.That(rect.xMin, Is.EqualTo(0f).Within(0.01f));
            Assert.That(rect.xMax, Is.EqualTo(10f).Within(0.01f));
            Assert.That(rect.yMin, Is.EqualTo(0f).Within(0.01f));
            Assert.That(rect.yMax, Is.EqualTo(5f).Within(0.01f));
        }

        [Test] // 설계 6.5: 연결이 비어 있으면 에러 로그를 남기고 꺼진다
        public void MissingGround_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex("Ground"));
            var bounds = TestWorld.CreateLevelBounds(null);
            Assert.That(bounds.enabled, Is.False);
        }
    }
}
