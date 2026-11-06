using UnityEngine;

namespace Game
{
    // 카메라 계산식(설계 7.8). 컴포넌트와 떼어 두어 화면 없이 EditMode에서 테스트한다
    public static class CameraMath
    {
        // 앞보기 = 이동 방향 × 최대 거리 × (|가로 속도| ÷ 대시 최고 속도, 최대 1). 걸을 때 3칸, 대시할 때 6칸
        public static float CalculateLookahead(float velocityX, float dashMaxSpeed, float maxDistance) =>
            Mathf.Sign(velocityX) * maxDistance * Mathf.Min(Mathf.Abs(velocityX) / dashMaxSpeed, 1f);

        // 공중에서는 플레이어가 기준 높이 위 above, 아래 below 범위 안이면 그대로 두고, 벗어나면 벗어난 만큼만 따라간다
        public static float CalculateAirBaseline(float baseline, float playerY, float above, float below) =>
            Mathf.Clamp(baseline, playerY - above, playerY + below);

        // 화면 중심을 경계 안쪽으로 halfExtents만큼 들여 제한해 맵 밖이 보이지 않게 한다. 맵이 화면보다 작은 방향은 맵 가운데에 둔다
        public static Vector2 ClampToBounds(Vector2 center, Rect bounds, Vector2 halfExtents) =>
            new(ClampAxis(center.x, bounds.xMin, bounds.xMax, halfExtents.x), ClampAxis(center.y, bounds.yMin, bounds.yMax, halfExtents.y));

        // 놀이 평면(z = 0)에서 보이는 크기의 절반. 가로는 실제 화면 비율로 구한다(Review Focus 3)
        public static Vector2 CalculateViewHalfExtents(float viewHeight, float aspect) =>
            new(viewHeight * 0.5f * aspect, viewHeight * 0.5f);

        // 놀이 평면에서 세로 viewHeight칸이 보이는 카메라 거리(30°, 22.5칸이면 41.99)
        public static float CalculateDistanceForViewHeight(float viewHeight, float verticalFovDegrees) =>
            viewHeight * 0.5f / Mathf.Tan(verticalFovDegrees * 0.5f * Mathf.Deg2Rad);

        static float ClampAxis(float value, float min, float max, float halfExtent) =>
            max - min <= 2f * halfExtent ? (min + max) * 0.5f : Mathf.Clamp(value, min + halfExtent, max - halfExtent);
    }
}
