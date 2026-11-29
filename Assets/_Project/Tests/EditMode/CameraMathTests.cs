using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // 카메라 계산식 테스트(설계 7.8). 숫자는 설계의 시작 값 기준이다
    public class CameraMathTests
    {
        const float Tolerance = 0.001f;

        [Test]
        public void Lookahead_IsThreeWhenWalkingAndSixWhenDashing()
        {
            Assert.That(CameraMath.CalculateLookahead(12f, 24f, 6f), Is.EqualTo(3f).Within(Tolerance));
            Assert.That(CameraMath.CalculateLookahead(24f, 24f, 6f), Is.EqualTo(6f).Within(Tolerance));
            Assert.That(CameraMath.CalculateLookahead(-12f, 24f, 6f), Is.EqualTo(-3f).Within(Tolerance));
            Assert.That(CameraMath.CalculateLookahead(30f, 24f, 6f), Is.EqualTo(6f).Within(Tolerance));
        }

        [Test] // 작은 점프에 화면이 출렁이지 않게, 여유 범위(위 3·아래 1)를 벗어난 만큼만 따라간다
        public void AirBaseline_MovesOnlyOutsideDeadZone()
        {
            Assert.That(CameraMath.CalculateAirBaseline(0f, 2.5f, 3f, 1f), Is.EqualTo(0f).Within(Tolerance));
            Assert.That(CameraMath.CalculateAirBaseline(0f, 4f, 3f, 1f), Is.EqualTo(1f).Within(Tolerance));
            Assert.That(CameraMath.CalculateAirBaseline(0f, -1.5f, 3f, 1f), Is.EqualTo(-0.5f).Within(Tolerance));
        }

        [Test]
        public void Clamp_KeepsViewInsideBounds()
        {
            var bounds = new Rect(0, 0, 100, 30);
            var half = new Vector2(20f, 11.25f);
            AssertClose(CameraMath.ClampToBounds(new Vector2(5, 5), bounds, half), new Vector2(20f, 11.25f));
            AssertClose(CameraMath.ClampToBounds(new Vector2(95, 25), bounds, half), new Vector2(80f, 18.75f));
        }

        [Test]
        public void Clamp_CentersWhenMapSmallerThanView()
        {
            var clamped = CameraMath.ClampToBounds(new Vector2(5, 5), new Rect(0, 0, 30, 10), new Vector2(20f, 11.25f));
            AssertClose(clamped, new Vector2(15f, 5f));
        }

        [Test] // Review Focus 3: 16:9가 아닌 화면(맥의 16:10 등)에서도 실제 비율로 계산해야 맵 밖이 보이지 않는다
        public void ViewHalfExtents_FollowAspectRatio()
        {
            AssertClose(CameraMath.CalculateViewHalfExtents(22.5f, 16f / 9f), new Vector2(20f, 11.25f));
            AssertClose(CameraMath.CalculateViewHalfExtents(22.5f, 1.6f), new Vector2(18f, 11.25f));
        }

        [Test] // 설계 7.8: 시야각 30°면 거리 약 42
        public void DistanceForViewHeight_MatchesFov()
        {
            Assert.That(CameraMath.CalculateDistanceForViewHeight(22.5f, 30f), Is.EqualTo(41.99f).Within(0.01f));
        }

        static void AssertClose(Vector2 actual, Vector2 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), "x");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), "y");
        }
    }
}
