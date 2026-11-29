using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.EditorTools
{
    // 쐐기 10종의 단면 꼭짓점(칸 단위, 조각 가운데가 (0, 0)). 메시와 충돌 모양이 이 표 하나를 써서 어긋나지 않는다.
    // _R은 오른쪽으로 올라가는 모양이고, _L은 x 부호를 뒤집은 거울 모양이다
    public static class SlopeShapes
    {
        static readonly Dictionary<string, Vector2[]> RightFacing = new()
        {
            ["Slope45"] = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f) },
            ["GentleLow"] = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0f) },
            ["GentleHigh"] = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0f) },
            ["SteepLow"] = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(0f, 0.5f) },
            ["SteepHigh"] = new Vector2[] { new(0f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f) },
        };

        public static readonly IReadOnlyDictionary<string, Vector2[]> Outlines = RightFacing
            .SelectMany(pair => new[]
            {
                (Name: pair.Key + "_R", Points: pair.Value),
                (Name: pair.Key + "_L", Points: pair.Value.Select(p => new Vector2(-p.x, p.y)).ToArray()),
            })
            .ToDictionary(shape => shape.Name, shape => shape.Points);
    }
}
