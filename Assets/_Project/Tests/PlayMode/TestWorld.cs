using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    // 몸 테스트용 지형과 몸을 코드로 만들고, 테스트가 끝나면 모두 지운다
    public static class TestWorld
    {
        static readonly List<GameObject> Created = new();

        public static GameObject CreateBox(Rect rect)
        {
            var box = Track(new GameObject("Box") { layer = LayerMask.NameToLayer("Ground") });
            box.transform.position = rect.center;
            box.AddComponent<BoxCollider2D>().size = rect.size;
            Physics2D.SyncTransforms();
            return box;
        }

        // 상자 조각들을 Ground의 CompositeCollider2D로 합친다(설계 5.5). 조각 사이 이음새를 없애기 위해서다
        public static CompositeCollider2D CreateBlocks(params Rect[] blocks)
        {
            var ground = Track(new GameObject("Ground") { layer = LayerMask.NameToLayer("Ground") });
            ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var composite = ground.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            foreach (var rect in blocks)
            {
                var block = new GameObject("Block") { layer = ground.layer };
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

        // 비활성 상태에서 설정한 뒤 켠다. Awake의 연결 검사가 설정보다 먼저 돌지 않게 하기 위해서다
        public static KinematicMover CreateMover(Vector2 center)
        {
            var body = Track(new GameObject("Mover") { layer = LayerMask.NameToLayer("Player") });
            body.SetActive(false);
            body.transform.position = center;
            body.AddComponent<BoxCollider2D>().size = new Vector2(0.75f, 1.5f);
            var mover = body.AddComponent<KinematicMover>();
            mover.Configure(LayerMask.GetMask("Ground"), 45f);
            body.SetActive(true);
            Physics2D.SyncTransforms();
            return mover;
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
            foreach (var created in Created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }
            Created.Clear();
        }

        static GameObject Track(GameObject created)
        {
            Created.Add(created);
            return created;
        }
    }
}
