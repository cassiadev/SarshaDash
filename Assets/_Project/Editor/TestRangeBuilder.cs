using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    // 테스트 맵 TestRange 씬(설계 10장)을 코드로 만든다. 배치표를 고친 뒤 다시 실행하면 씬을 새로 만든다
    public static class TestRangeBuilder
    {
        public const float CameraFieldOfView = 30f;  // 세로 시야각. Task 9에서 25·30·40을 비교해 사용자가 30으로 정했다(2026-11-06)
        public const float CameraViewHeight = 22.5f; // 놀이 평면에서 보이는 세로 칸 수(설계 5.2)
        public const string ScenePath = "Assets/_Project/Scenes/TestRange.unity";

        static readonly Vector3 SpawnPosition = new(3f, 0.8f, 0f);
        static readonly Vector3 FinishPosition = new(231.5f, 1f, 0f);

        [MenuItem("SarshaDash/Build All")]
        public static void BuildAll()
        {
            if (!ConfirmSceneRebuild())
            {
                return;
            }
            PlaceholderArtGenerator.GenerateAll();
            PrefabBuilder.BuildAll();
            WriteScene();
        }

        [MenuItem("SarshaDash/Build Test Range")]
        public static void BuildScene()
        {
            if (ConfirmSceneRebuild())
            {
                WriteScene();
            }
        }

        // 열린 씬의 저장하지 않은 변경과 손으로 고친 TestRange를 잃지 않게 먼저 묻는다.
        // 배치 모드는 물을 사람이 없어서 씬이 이미 있으면 예외로 멈춘다. -executeMethod가 종료 코드 1로 끝나 실패가 드러난다
        public static bool ConfirmSceneRebuild()
        {
            if (Application.isBatchMode)
            {
                if (File.Exists(ScenePath))
                {
                    throw new System.InvalidOperationException(
                        $"{ScenePath}가 이미 있어 배치 모드에서는 새로 만들지 않습니다. 손으로 만든 구간이 지워지기 때문입니다. 정말 새로 만들려면 에디터 메뉴에서 실행하세요.");
                }
                return true;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }
            return !File.Exists(ScenePath) || EditorUtility.DisplayDialog("Build Test Range",
                $"{ScenePath}를 새로 만들어 덮어씁니다. 이 씬에서 손으로 고친 내용은 사라집니다.", "덮어쓰기", "취소");
        }

        static void WriteScene()
        {
            PlaceholderArtGenerator.EnsureFolder(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateLight();
            var bounds = CreateGround();
            var spawn = new GameObject("SpawnPoint").transform;
            spawn.position = SpawnPosition;
            var player = CreatePlayer(bounds, spawn);
            CreateCamera(player, bounds);
            CreateSpring(153.5f, 10f);
            CreateSpring(163.5f, 15f);
            PrefabBuilder.CreateCube("Finish", null, new Vector3(1f, 2f, 1f), "Finish").position = FinishPosition;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void CreateLight()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        // 블록 조각을 모두 Ground 아래에 두고 CompositeCollider2D 하나로 합친다(설계 5.5)
        static LevelBounds CreateGround()
        {
            var ground = new GameObject("Ground") { layer = LayerMask.NameToLayer("Ground") };
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var composite = ground.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            PlaceLayout(ground.transform);
            // 조각은 원점에 생긴 뒤 코드로 옮겨지는데, 에디터에서는 옮긴 위치가 물리에 바로 반영되지 않는다.
            // 반영한 뒤 합친 모양을 다시 만들어야 씬에 저장되는 모양이 배치와 맞는다
            Physics2D.SyncTransforms();
            composite.GenerateGeometry();
            var bounds = ground.AddComponent<LevelBounds>();
            bounds.Configure(composite);
            return bounds;
        }

        // 설계 10장 배치표. 칸 단위이고 범위는 [시작, 끝)이다. 바닥 윗면이 y = 0이다.
        // 직사각형은 Block 하나를 늘려 놓고, 경사는 1칸짜리 쐐기를 놓은 뒤 그 아래를 바닥까지 채운다
        static void PlaceLayout(Transform ground)
        {
            void AddRect(float xMin, float xMax, float yMin, float yMax) => PlaceRect(ground, xMin, xMax, yMin, yMax);
            void AddWedge(string shape, int x, int y) => PlacePiece(ground, shape, new Vector3(x + 0.5f, y + 0.5f, 0f));
            void AddSlope(string shape, int x, int layer)
            {
                AddWedge(shape, x, layer);
                if (layer > 0)
                {
                    AddRect(x, x + 1, 0, layer);
                }
            }

            // 맵 끝 벽 기둥과 바닥. 구간 3의 구덩이(x 97~102)는 바닥을 비운다
            AddRect(-1, 0, -3, 23);
            AddRect(235, 236, -3, 23);
            AddRect(0, 97, -3, 0);
            AddRect(103, 235, -3, 0);
            // 구간 3 점프: 높이 1·2 발판, 높이 4 벽, 높이 2 발판과 바로 옆 높이 6 벽
            AddRect(72, 75, 0, 1);
            AddRect(77, 80, 0, 2);
            AddRect(83, 85, 0, 4);
            AddRect(89, 91, 0, 2);
            AddRect(91, 93, 0, 6);
            // 구간 4 경사 언덕: 45° 오르막, 높이 4 평지, 완만한 내리막, 평지, 완만한 오르막, 45° 내리막, 가파른 면과 기둥
            for (var i = 0; i < 4; i++)
            {
                AddSlope("Slope45_R", 112 + i, i);
            }
            AddRect(116, 120, 0, 4);
            for (var i = 0; i < 8; i++) // 완만한 경사는 두 칸에 한 칸씩 높이가 바뀐다
            {
                AddSlope(i % 2 == 0 ? "GentleHigh_L" : "GentleLow_L", 120 + i, 3 - i / 2);
            }
            for (var i = 0; i < 8; i++)
            {
                AddSlope(i % 2 == 0 ? "GentleLow_R" : "GentleHigh_R", 131 + i, i / 2);
            }
            for (var i = 0; i < 4; i++)
            {
                AddSlope("Slope45_L", 139 + i, 3 - i);
            }
            AddWedge("SteepLow_R", 146, 0);
            AddWedge("SteepHigh_R", 146, 1);
            AddRect(147, 148, 0, 2);
            // 구간 5 스프링 선반. 스프링은 Ground에 합치지 않고 WriteScene에서 따로 놓는다
            AddRect(155, 161, 0, 9);
            AddRect(165, 175, 0, 14);
            // 구간 7 낮은 통로의 천장, 구간 8 사격 벽
            AddRect(190, 205, 3, 7);
            AddRect(225, 227, 0, 3);
        }

        static void PlaceRect(Transform ground, float xMin, float xMax, float yMin, float yMax)
        {
            var center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            PlacePiece(ground, "Block", center).localScale = new Vector3(xMax - xMin, yMax - yMin, 1f);
        }

        static Transform PlacePiece(Transform ground, string pieceName, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuilder.BlockFolder}/{pieceName}.prefab");
            var piece = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, ground)).transform;
            piece.position = position;
            return piece;
        }

        static PlayerController CreatePlayer(LevelBounds bounds, Transform spawn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.PlayerPath);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.transform.position = SpawnPosition;
            var controller = player.GetComponent<PlayerController>();
            controller.Configure(controller.Settings, bounds, spawn);
            // 프리팹 인스턴스를 코드로 바꾼 값은 이렇게 알려야 씬에 저장된다
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            return controller;
        }

        static void CreateSpring(float x, float launchHeight)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.SpringPath);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            body.transform.position = new Vector3(x, 0.25f, 0f);
            var spring = body.GetComponent<Spring>();
            spring.Configure(launchHeight);
            PrefabUtility.RecordPrefabInstancePropertyModifications(spring);
        }

        // 씬 최상위에 두고 CameraFollow로 플레이어를 따라간다(설계 7.8). 처음 위치는 시작 지점 앞이고, Play하면 CameraFollow가 맞춘다
        static void CreateCamera(PlayerController player, LevelBounds bounds)
        {
            var holder = new GameObject("Main Camera") { tag = "MainCamera" };
            holder.AddComponent<AudioListener>();
            var camera = holder.AddComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = CameraFieldOfView;
            camera.clearFlags = CameraClearFlags.SolidColor;
            ColorUtility.TryParseHtmlString("#1B1F2B", out var background);
            camera.backgroundColor = background;
            // 시야각을 바꿔도 거리가 따라오게 계산한다(30°면 41.99)
            var distance = CameraMath.CalculateDistanceForViewHeight(CameraViewHeight, CameraFieldOfView);
            holder.transform.position = new Vector3(SpawnPosition.x, SpawnPosition.y, -distance);
            holder.AddComponent<CameraFollow>().Configure(player, bounds);
        }
    }
}
