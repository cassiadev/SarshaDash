using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.EditorTools
{
    // 블록 조각 11종과 Player 프리팹을 만든다(설계 5.5·5.6). 이미 있는 프리팹은 덮어써서, 몇 번을 실행해도 결과가 같다
    public static class PrefabBuilder
    {
        public const string BlockFolder = "Assets/_Project/Prefabs/Blocks";
        public const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";
        public const string SpringPath = "Assets/_Project/Prefabs/Spring.prefab";
        public const string BulletPath = "Assets/_Project/Prefabs/Bullet.prefab";
        public const string SettingsPath = "Assets/_Project/Settings/DefaultMovementSettings.asset";
        const string ControlsPath = "Assets/_Project/Settings/GameControls.inputactions";

        [MenuItem("SarshaDash/Build Prefabs")]
        public static void BuildAll()
        {
            PlaceholderArtGenerator.EnsureFolder(BlockFolder);
            BuildBlock();
            foreach (var (name, outline) in SlopeShapes.Outlines)
            {
                BuildWedge(name, outline);
            }
            BuildBullet();
            BuildPlayer(LoadOrCreateSettings());
            BuildSpring();
            AssetDatabase.SaveAssets();
        }

        // 벽 확인은 이동 경로 검사로 해서 충돌체가 없다(Bullet)
        static void BuildBullet()
        {
            var root = new GameObject("Bullet") { layer = LayerMask.NameToLayer("Bullet") };
            root.AddComponent<Bullet>().Configure(LayerMask.GetMask("Ground"));
            CreatePrimitive(PrimitiveType.Sphere, "Visual", root.transform, Vector3.one * 0.25f, "Bullet");
            SaveAndDestroy(root, BulletPath);
        }

        // Composite에 합치지 않는다. 합치면 어느 충돌체가 스프링인지 알 수 없다(설계 5.5)
        static void BuildSpring()
        {
            var root = new GameObject("Spring") { layer = LayerMask.NameToLayer("Ground") };
            root.AddComponent<BoxCollider2D>().size = new Vector2(1f, 0.5f);
            root.AddComponent<Spring>();
            CreateCube("Visual", root.transform, new Vector3(1f, 0.5f, 1f), "Spring");
            SaveAndDestroy(root, SpringPath);
        }

        internal static Transform CreateCube(string name, Transform parent, Vector3 size, string materialName) =>
            CreatePrimitive(PrimitiveType.Cube, name, parent, size, materialName);

        // 2D 물리만 쓰므로 GameObject.CreatePrimitive가 붙이는 3D 충돌체는 지운다
        static Transform CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 size, string materialName)
        {
            var shape = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localScale = size;
            shape.GetComponent<MeshRenderer>().sharedMaterial = PlaceholderArtGenerator.LoadMaterial(materialName);
            return shape.transform;
        }

        // 1칸 상자. 맵에서는 루트의 Scale을 늘려 큰 직사각형을 만든다
        static void BuildBlock()
        {
            var root = new GameObject("Block") { layer = LayerMask.NameToLayer("Ground") };
            root.AddComponent<BoxCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
            CreateCube("Visual", root.transform, new Vector3(1f, 1f, 2f), "Block");
            SaveAndDestroy(root, $"{BlockFolder}/Block.prefab");
        }

        static void BuildWedge(string name, Vector2[] outline)
        {
            var root = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
            var collider = root.AddComponent<PolygonCollider2D>();
            collider.points = outline;
            collider.compositeOperation = Collider2D.CompositeOperation.Merge;
            root.AddComponent<MeshFilter>().sharedMesh = PlaceholderArtGenerator.LoadWedgeMesh(name);
            var material = name.StartsWith("Steep") ? "Steep" : "Block";
            root.AddComponent<MeshRenderer>().sharedMaterial = PlaceholderArtGenerator.LoadMaterial(material);
            SaveAndDestroy(root, $"{BlockFolder}/{name}.prefab");
        }

        // 맵 경계와 시작 지점은 씬마다 달라서 씬에서 연결한다(TestRangeBuilder)
        static void BuildPlayer(MovementSettings settings)
        {
            var root = new GameObject("Player") { layer = LayerMask.NameToLayer("Player") };
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            root.AddComponent<BoxCollider2D>().size = new Vector2(0.75f, 1.5f);
            root.AddComponent<KinematicMover>().Configure(LayerMask.GetMask("Ground"), settings.maxSlopeAngle);
            root.AddComponent<PlayerInputReader>().Configure(AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath));
            root.AddComponent<PlayerController>().Configure(settings, null, null);
            root.GetComponent<PlayerShooter>().Configure(AssetDatabase.LoadAssetAtPath<Bullet>(BulletPath), LayerMask.GetMask("Ground"));
            // 방향을 바꿀 때 이 Visual을 y축으로 돌린다(PlayerController)
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            CreateCube("Body", visual, new Vector3(0.75f, 1.5f, 0.75f), "Player");
            CreateCube("Nose", visual, new Vector3(0.2f, 0.2f, 0.2f), "Nose").localPosition = new Vector3(0.45f, 0.4f, 0f);
            SaveAndDestroy(root, PlayerPath);
        }

        // 사용자가 Inspector에서 다듬은 값을 지우지 않도록 없을 때만 만든다
        static MovementSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MovementSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<MovementSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            return settings;
        }

        static void SaveAndDestroy(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
