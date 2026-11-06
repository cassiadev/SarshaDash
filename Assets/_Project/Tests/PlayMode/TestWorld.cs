using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    // 몸 테스트용 지형과 몸을 코드로 만들고, 테스트가 끝나면 모두 지운다
    public static class TestWorld
    {
        static readonly List<Object> Created = new();

        public static GameObject CreateBox(Rect rect)
        {
            var box = Track(new GameObject("Box") { layer = LayerMask.NameToLayer("Ground") });
            box.transform.position = rect.center;
            box.AddComponent<BoxCollider2D>().size = rect.size;
            Physics2D.SyncTransforms();
            return box;
        }

        // 상자 조각들을 Ground의 CompositeCollider2D로 합친다(설계 5.5). 조각 사이 이음새를 없애기 위해서다
        public static CompositeCollider2D CreateBlocks(params Rect[] blocks) =>
            CreateComposite("Ground", LayerMask.NameToLayer("Ground"), blocks);

        // 왼쪽에서 오른쪽으로 이어지는 표면 꺾은선 아래를 10칸 깊이까지 채운 PolygonCollider2D 하나. 조각이 없어 이음새도 없다
        public static GameObject CreateTerrain(params Vector2[] surface)
        {
            var bottom = float.MaxValue;
            foreach (var point in surface)
            {
                bottom = Mathf.Min(bottom, point.y);
            }
            bottom -= 10f;
            var outline = new List<Vector2>(surface)
            {
                new(surface[surface.Length - 1].x, bottom),
                new(surface[0].x, bottom),
            };
            var terrain = Track(new GameObject("Terrain") { layer = LayerMask.NameToLayer("Ground") });
            terrain.AddComponent<PolygonCollider2D>().points = outline.ToArray();
            Physics2D.SyncTransforms();
            return terrain;
        }

        // 프리팹과 같은 1 × 0.5칸 스프링. 합치지 않아야 어느 충돌체가 스프링인지 알 수 있다(설계 5.5)
        public static Spring CreateSpring(Vector2 center, float launchHeight)
        {
            var body = Track(new GameObject("Spring") { layer = LayerMask.NameToLayer("Ground") });
            body.transform.position = center;
            body.AddComponent<BoxCollider2D>().size = new Vector2(1f, 0.5f);
            var spring = body.AddComponent<Spring>();
            spring.Configure(launchHeight);
            Physics2D.SyncTransforms();
            return spring;
        }

        public static KinematicMover CreateMover(Vector2 center)
        {
            var body = CreateInactiveBody("Mover", center);
            body.SetActive(true);
            Physics2D.SyncTransforms();
            return body.GetComponent<KinematicMover>();
        }

        public static LevelBounds CreateLevelBounds(CompositeCollider2D ground)
        {
            var holder = Track(new GameObject("LevelBounds"));
            holder.SetActive(false);
            var bounds = holder.AddComponent<LevelBounds>();
            bounds.Configure(ground);
            holder.SetActive(true);
            return bounds;
        }

        // bounds가 없으면 Default 레이어(몸의 검사 대상이 아님)에 넓은 지형을 두고 경계로만 쓴다.
        // spawn이 없으면 center를 쓴다. MovementSettings는 시작 값이다
        public static PlayerController CreatePlayer(Vector2 center, FakeIntentSource input, LevelBounds bounds = null, Vector2? spawn = null)
        {
            bounds ??= CreateLevelBounds(CreateComposite("WideBounds", LayerMask.NameToLayer("Default"), new Rect(-100, -50, 200, 100)));
            var spawnPoint = Track(new GameObject("Spawn")).transform;
            spawnPoint.position = spawn ?? center;
            var body = CreateInactiveBody("Player", center);
            var controller = body.AddComponent<PlayerController>();
            controller.Configure(Track(ScriptableObject.CreateInstance<MovementSettings>()), bounds, spawnPoint);
            controller.SetIntentSource(input);
            body.GetComponent<PlayerShooter>().Configure(CreateBulletTemplate(), LayerMask.GetMask("Ground"));
            body.SetActive(true);
            Physics2D.SyncTransforms();
            return controller;
        }

        // 비활성 총알 템플릿. PlayerShooter는 복제한 뒤 켠다. 꺼져 있어서 FindObjectsByType에는 잡히지 않는다
        public static Bullet CreateBulletTemplate()
        {
            var holder = Track(new GameObject("BulletTemplate") { layer = LayerMask.NameToLayer("Bullet") });
            holder.SetActive(false);
            var bullet = holder.AddComponent<Bullet>();
            bullet.Configure(LayerMask.GetMask("Ground"));
            return bullet;
        }

        // 비활성 상태로 만든다. 설정을 마친 뒤 켜야 Awake의 연결 검사가 설정보다 먼저 돌지 않는다
        public static GameObject CreateInactiveBody(string name, Vector2 center)
        {
            var body = Track(new GameObject(name) { layer = LayerMask.NameToLayer("Player") });
            body.SetActive(false);
            body.transform.position = center;
            body.AddComponent<BoxCollider2D>().size = new Vector2(0.75f, 1.5f);
            body.AddComponent<KinematicMover>().Configure(LayerMask.GetMask("Ground"), 45f);
            return body;
        }

        public static IEnumerator WaitFixedSteps(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        // 바로 지운다. 다음 테스트가 지난 테스트의 충돌체에 부딪히지 않게 하기 위해서다
        public static void DestroyAll()
        {
            // 쏜 총알은 복제본이라 Created에 없다
            foreach (var bullet in Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(bullet.gameObject);
            }
            foreach (var created in Created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }
            Created.Clear();
        }

        static CompositeCollider2D CreateComposite(string name, int layer, params Rect[] blocks)
        {
            var ground = Track(new GameObject(name) { layer = layer });
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var composite = ground.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            foreach (var rect in blocks)
            {
                var block = new GameObject("Block") { layer = layer };
                block.transform.SetParent(ground.transform, false);
                block.transform.localPosition = rect.center;
                var collider = block.AddComponent<BoxCollider2D>();
                collider.size = rect.size;
                collider.compositeOperation = Collider2D.CompositeOperation.Merge;
            }
            composite.GenerateGeometry();
            Physics2D.SyncTransforms();
            return composite;
        }

        static T Track<T>(T created) where T : Object
        {
            Created.Add(created);
            return created;
        }
    }
}
