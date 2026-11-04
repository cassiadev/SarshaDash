using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    // 임시 그림(설계 5.6): 단색 재질과 쐐기 메시를 만든다.
    // 이미 있는 파일은 내용만 바꾼다. 새로 만들면 파일 ID(GUID)가 바뀌어 프리팹과 씬의 연결이 끊기기 때문이다
    public static class PlaceholderArtGenerator
    {
        public const string ArtFolder = "Assets/_Project/Art/Placeholder";
        // 깊이 방향 두께의 절반. 블록은 z -1~1(두께 2칸)이다(설계 5.6)
        const float HalfDepth = 1f;

        // 색은 원작과 겹치지 않게 새로 정했다
        static readonly Dictionary<string, string> MaterialColors = new()
        {
            ["Player"] = "#3FA7D6",
            ["Nose"] = "#FFFFFF",
            ["Block"] = "#6B5B4B",
            ["Steep"] = "#8B6B5B",
            ["Spring"] = "#F2C14E",
            ["Bullet"] = "#FFF3B0",
            ["Finish"] = "#7BC67B",
        };

        [MenuItem("SarshaDash/Generate Placeholder Art")]
        public static void GenerateAll()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("URP Lit 셰이더를 찾지 못해 임시 그림을 만들지 않았습니다.");
                return;
            }
            EnsureFolder(ArtFolder);
            foreach (var (name, hex) in MaterialColors)
            {
                ColorUtility.TryParseHtmlString(hex, out var color);
                var material = LoadOrCreate($"{ArtFolder}/{name}.mat", () => new Material(shader));
                material.shader = shader;
                material.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(material);
            }
            foreach (var (name, outline) in SlopeShapes.Outlines)
            {
                var mesh = LoadOrCreate($"{ArtFolder}/{name}.asset", () => new Mesh());
                FillWedgeMesh(mesh, name, outline);
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();
        }

        public static Material LoadMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{ArtFolder}/{name}.mat");

        public static Mesh LoadWedgeMesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>($"{ArtFolder}/{name}.asset");

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }
            var parent = Path.GetDirectoryName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static T LoadOrCreate<T>(string path, Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = create();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        // 단면을 z -1~1로 밀어낸다. 면마다 꼭짓점을 따로 둬서 모서리가 각지게 보이게 한다
        static void FillWedgeMesh(Mesh mesh, string name, Vector2[] outline)
        {
            // 감는 방향을 반시계로 맞춰 둬야 아래 면 순서가 모두 바깥을 향한다. _L 조각은 거울이라 시계 방향이다
            var points = CalculateSignedArea(outline) < 0f ? outline.Reverse().ToArray() : outline;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            AddCap(points, -HalfDepth, facesCamera: true, vertices, triangles);
            AddCap(points, HalfDepth, facesCamera: false, vertices, triangles);
            for (var i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                var start = vertices.Count;
                vertices.Add(new Vector3(a.x, a.y, -HalfDepth));
                vertices.Add(new Vector3(b.x, b.y, -HalfDepth));
                vertices.Add(new Vector3(b.x, b.y, HalfDepth));
                vertices.Add(new Vector3(a.x, a.y, HalfDepth));
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // 앞면(z = -1, 카메라 쪽)이나 뒷면을 부채꼴로 나눈다. 쐐기 단면은 모두 볼록해서 부채꼴로 충분하다.
        // Unity는 시계 방향으로 보이는 쪽을 앞면으로 그리므로, 카메라 쪽 면은 순서를 뒤집는다
        static void AddCap(Vector2[] points, float z, bool facesCamera, List<Vector3> vertices, List<int> triangles)
        {
            var start = vertices.Count;
            foreach (var point in points)
            {
                vertices.Add(new Vector3(point.x, point.y, z));
            }
            for (var i = 1; i < points.Length - 1; i++)
            {
                triangles.AddRange(facesCamera
                    ? new[] { start, start + i + 1, start + i }
                    : new[] { start, start + i, start + i + 1 });
            }
        }

        static float CalculateSignedArea(Vector2[] points)
        {
            var area = 0f;
            for (var i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }
    }
}
