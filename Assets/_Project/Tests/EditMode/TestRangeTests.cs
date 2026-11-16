using System.Collections.Generic;
using System.Linq;
using Game.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Tests.EditMode
{
    // 생성기가 만든 TestRange 씬 확인(설계 5.2·5.5·10장): 연결 누락, 바닥 합치기, 배치, 카메라와 조명
    public class TestRangeTests
    {
        Scene _scene;

        [SetUp]
        public void OpenTestRange() => _scene = EditorSceneManager.OpenScene(TestRangeBuilder.ScenePath, OpenSceneMode.Additive);

        [TearDown]
        public void CloseTestRange() => EditorSceneManager.CloseScene(_scene, true);

        [Test] // 설계 6.5: 연결이 하나라도 비면 Play했을 때 컴포넌트가 꺼진다
        public void TestRange_PlayerIsFullyLinked()
        {
            var player = FindSingle<PlayerController>();
            var controller = new SerializedObject(player);
            Assert.That(controller.FindProperty("_settings").objectReferenceValue, Is.Not.Null);
            Assert.That(controller.FindProperty("_levelBounds").objectReferenceValue, Is.Not.Null);
            Assert.That(controller.FindProperty("_spawnPoint").objectReferenceValue, Is.Not.Null);
            var mover = new SerializedObject(player.GetComponent<KinematicMover>());
            Assert.That(mover.FindProperty("_groundMask").intValue, Is.EqualTo(LayerMask.GetMask("Ground")));
            var input = new SerializedObject(player.GetComponent<PlayerInputReader>());
            Assert.That(input.FindProperty("_controls").objectReferenceValue, Is.Not.Null);
        }

        [Test] // 설계 6.5: PlayerShooter와 총알 프리팹의 연결이 비면 Play했을 때 쏘지 못한다
        public void TestRange_PlayerShooterIsLinked()
        {
            var ground = LayerMask.GetMask("Ground");
            var shooter = new SerializedObject(FindSingle<PlayerController>().GetComponent<PlayerShooter>());
            Assert.That(shooter.FindProperty("_groundMask").intValue, Is.EqualTo(ground));
            var prefab = (Bullet)shooter.FindProperty("_bulletPrefab").objectReferenceValue;
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Bullet")));
            Assert.That(new SerializedObject(prefab).FindProperty("_groundMask").intValue, Is.EqualTo(ground));
        }

        [Test] // 설계 5.5: 블록 조각을 하나의 모양으로 합쳐야 조각 사이 이음새에 걸리지 않는다
        public void TestRange_GroundUsesMergedComposite()
        {
            var composite = FindSingle<CompositeCollider2D>();
            var groundLayer = LayerMask.NameToLayer("Ground");
            Assert.That(composite.name, Is.EqualTo("Ground"));
            Assert.That(composite.geometryType, Is.EqualTo(CompositeCollider2D.GeometryType.Polygons));
            Assert.That(composite.GetComponent<Rigidbody2D>().bodyType, Is.EqualTo(RigidbodyType2D.Static));
            Assert.That(composite.gameObject.layer, Is.EqualTo(groundLayer));
            var pieces = composite.GetComponentsInChildren<Collider2D>(true).Where(c => c != composite).ToArray();
            Assert.That(pieces, Is.Not.Empty);
            foreach (var piece in pieces)
            {
                Assert.That(piece.gameObject.layer, Is.EqualTo(groundLayer), piece.name);
                Assert.That(piece.compositeOperation, Is.EqualTo(Collider2D.CompositeOperation.Merge), piece.name);
            }
        }

        // 설계 5.5: 손으로 놓은 조각이 Ground 밖에 있으면 혼자서도 밟히기는 하지만 바닥 모양에 합쳐지지 않고,
        // 맵 범위(LevelBounds)에도 들어가지 않는다(2026-11-15 실제로 있었다)
        [Test]
        public void TestRange_EveryMergedPieceIsUnderGround()
        {
            var composite = FindSingle<CompositeCollider2D>();
            var pieces = FindAll<Collider2D>().Where(c => c.compositeOperation != Collider2D.CompositeOperation.None);
            foreach (var piece in pieces)
            {
                Assert.That(piece.GetComponentInParent<CompositeCollider2D>(), Is.EqualTo(composite), $"{piece.name} {piece.transform.position}");
            }
        }

        // 설계 10장 배치표의 구간 3·7·8을 칸 가운데 점으로 확인한다.
        // 합친 모양은 다시 만들지 않는다. 게임은 씬에 저장된 모양을 그대로 쓰므로, 저장된 모양이 배치와 맞는지 봐야 한다
        [Test]
        public void TestRange_LayoutMatchesSpecSections()
        {
            Physics2D.SyncTransforms();
            AssertGround(83.5f, 3.5f, true);   // 높이 4 벽
            AssertGround(83.5f, 4.5f, false);
            AssertGround(91.5f, 5.5f, true);   // 높이 6 벽
            AssertGround(91.5f, 6.5f, false);
            for (var x = 97.5f; x <= 102.5f; x++) // 구덩이: 바닥부터 맨 위까지 비어 있다
            {
                for (var y = -2.5f; y <= 22.5f; y++)
                {
                    AssertGround(x, y, false);
                }
            }
            AssertGround(190.5f, 3.5f, true);  // 낮은 통로의 천장
            AssertGround(190.5f, 2.5f, false);
            AssertGround(225.5f, 2.5f, true);  // 사격 벽
            AssertGround(225.5f, 3.5f, false);
        }

        [Test] // 설계 5.2·7.8: 원근 카메라가 놀이 평면에서 세로 CameraViewHeight칸을 보도록 떨어져 있다
        public void TestRange_CameraAndLightAreSetUp()
        {
            var camera = FindSingle<Camera>();
            Assert.That(camera.orthographic, Is.False);
            Assert.That(camera.fieldOfView, Is.EqualTo(TestRangeBuilder.CameraFieldOfView).Within(0.001f));
            Assert.That(camera.transform.parent, Is.Null);
            var distance = CameraMath.CalculateDistanceForViewHeight(TestRangeBuilder.CameraViewHeight, TestRangeBuilder.CameraFieldOfView);
            Assert.That(camera.transform.position.z, Is.EqualTo(-distance).Within(0.1f));
            var shadowedSuns = FindAll<Light>().Count(l => l.type == LightType.Directional && l.shadows != LightShadows.None);
            Assert.That(shadowedSuns, Is.EqualTo(1));
        }

        [Test] // 설계 7.8: 카메라는 플레이어 자식이 아니라 CameraFollow로 따라간다
        public void TestRange_CameraFollowsPlayer()
        {
            var follow = FindSingle<CameraFollow>();
            Assert.That(follow.transform.parent, Is.Null);
            var serialized = new SerializedObject(follow);
            Assert.That(serialized.FindProperty("_target").objectReferenceValue, Is.Not.Null);
            Assert.That(serialized.FindProperty("_levelBounds").objectReferenceValue, Is.Not.Null);
            // 보이는 세로 칸 수는 생성기 상수와 같아야 한다. 다르면 Play 중 거리가 생성기가 놓은 거리와 어긋난다
            Assert.That(serialized.FindProperty("_viewHeight").floatValue, Is.EqualTo(TestRangeBuilder.CameraViewHeight));
        }

        [Test] // 설계 10장 구간 5. Ground에 합치면 어느 충돌체가 스프링인지 알 수 없다(설계 5.5)
        public void TestRange_HasTwoSprings()
        {
            var springs = FindAll<Spring>().OrderBy(s => s.transform.position.x).ToArray();
            Assert.That(springs.Length, Is.EqualTo(2));
            AssertSpring(springs[0], 153.5f, 10f);
            AssertSpring(springs[1], 163.5f, 15f);
        }

        // 브랜치 전체 리뷰 Minor 2: 배치 모드는 물을 사람이 없어서, 손으로 고친 씬을 말없이 덮어쓰지 않고 예외로 멈춘다.
        // 확인 함수만 부른다. 덮어쓰는 BuildScene을 부르면 고치기 전에는 사용자가 만든 구간이 실제로 지워진다
        [Test]
        public void RebuildInBatchMode_RefusesToOverwriteExistingScene()
        {
            if (!Application.isBatchMode)
            {
                Assert.Ignore("배치 모드에서만 확인한다. 에디터에서는 확인 창이 뜬다");
            }
            Assert.That(System.IO.File.Exists(TestRangeBuilder.ScenePath), Is.True);
            Assert.Throws<System.InvalidOperationException>(() => TestRangeBuilder.ConfirmSceneRebuild());
        }

        static void AssertSpring(Spring spring, float x, float launchHeight)
        {
            Assert.That(spring.transform.position.x, Is.EqualTo(x).Within(0.001f));
            Assert.That(spring.LaunchHeight, Is.EqualTo(launchHeight));
            Assert.That(spring.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Ground")));
            Assert.That(spring.GetComponentInParent<CompositeCollider2D>(), Is.Null);
        }

        static void AssertGround(float x, float y, bool expected)
        {
            var hit = Physics2D.OverlapPoint(new Vector2(x, y), LayerMask.GetMask("Ground")) != null;
            Assert.That(hit, Is.EqualTo(expected), $"({x}, {y})");
        }

        T FindSingle<T>() where T : Component => FindAll<T>().Single();

        IEnumerable<T> FindAll<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
    }
}
