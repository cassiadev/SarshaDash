using System.Collections.Generic;
using System.Linq;
using Game.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // 생성기가 만든 블록 프리팹 확인(설계 5.5·5.6). 쐐기의 메시와 충돌 모양이 같은 단면을 쓰는지 본다
    public class BlockPrefabTests
    {
        const float PointTolerance = 0.001f;

        static readonly string[] SlopeNames =
        {
            "Slope45_R", "GentleLow_R", "GentleHigh_R", "SteepLow_R", "SteepHigh_R",
            "Slope45_L", "GentleLow_L", "GentleHigh_L", "SteepLow_L", "SteepHigh_L",
        };

        [TestCase("Slope45_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f })]
        [TestCase("GentleLow_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0f })]
        [TestCase("GentleHigh_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0f })]
        [TestCase("SteepLow_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, 0f, 0.5f })]
        [TestCase("SteepHigh_R", new[] { 0f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f })]
        [TestCase("Slope45_L", new[] { 0.5f, -0.5f, -0.5f, -0.5f, -0.5f, 0.5f })]
        [TestCase("GentleLow_L", new[] { 0.5f, -0.5f, -0.5f, -0.5f, -0.5f, 0f })]
        [TestCase("GentleHigh_L", new[] { 0.5f, -0.5f, -0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0f })]
        [TestCase("SteepLow_L", new[] { 0.5f, -0.5f, -0.5f, -0.5f, -0.5f, 0.5f, 0f, 0.5f })]
        [TestCase("SteepHigh_L", new[] { 0f, -0.5f, -0.5f, -0.5f, -0.5f, 0.5f })]
        public void SlopePieces_HaveExactColliderShapes(string name, float[] xy)
        {
            var expected = Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[2 * i + 1]));
            AssertSamePoints(LoadBlock(name).GetComponent<PolygonCollider2D>().points, expected, name);
        }

        [Test]
        public void SlopePieces_MeshMatchesCollider()
        {
            foreach (var name in SlopeNames)
            {
                var prefab = LoadBlock(name);
                var front = prefab.GetComponent<MeshFilter>().sharedMesh.vertices
                    .Where(v => Mathf.Abs(v.z + 1f) < PointTolerance)
                    .Select(v => (Vector2)v);
                AssertSamePoints(front, prefab.GetComponent<PolygonCollider2D>().points, name);
            }
        }

        [Test] // CreatePrimitive가 붙이는 3D 충돌체가 남으면 2D 물리와 따로 놀며 헷갈리게 한다
        public void Prefabs_HaveNo3DColliders()
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" });
            Assert.That(guids, Is.Not.Empty);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(prefab.GetComponentsInChildren<Collider>(true), Is.Empty, path);
            }
        }

        static GameObject LoadBlock(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuilder.BlockFolder}/{name}.prefab");
            Assert.That(prefab, Is.Not.Null, name);
            return prefab;
        }

        // 점 순서와 겹친 점은 따지지 않고, 같은 점 집합인지 비교한다
        static void AssertSamePoints(IEnumerable<Vector2> actual, IEnumerable<Vector2> expected, string label)
        {
            var actualSet = Distinct(actual);
            var expectedSet = Distinct(expected);
            Assert.That(actualSet.Count, Is.EqualTo(expectedSet.Count), $"{label}: 점 개수");
            foreach (var point in expectedSet)
            {
                Assert.That(actualSet.Any(p => Vector2.Distance(p, point) < PointTolerance), Is.True, $"{label}: {point} 없음");
            }
        }

        static List<Vector2> Distinct(IEnumerable<Vector2> points)
        {
            var result = new List<Vector2>();
            foreach (var point in points)
            {
                if (!result.Any(p => Vector2.Distance(p, point) < PointTolerance))
                {
                    result.Add(point);
                }
            }
            return result;
        }
    }
}
