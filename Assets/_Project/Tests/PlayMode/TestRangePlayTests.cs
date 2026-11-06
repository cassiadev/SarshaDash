#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 생성된 TestRange 씬을 Play 모드로 불러 첫 플레이가 되는지 본다.
    // 씬에 저장된 바닥 모양이 배치와 어긋나면 캐릭터가 바닥을 뚫고 떨어진다(2026-11-04 Task 6에서 실제로 있었다)
    public class TestRangePlayTests
    {
        const string ScenePath = "Assets/_Project/Scenes/TestRange.unity";

        Scene _scene;
        float _bulletReach;

        // 실패해도 씬을 내린다. 남아 있으면 다른 테스트의 몸이 이 씬의 바닥에 부딪힌다
        [UnityTearDown]
        public IEnumerator UnloadTestRange()
        {
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        [UnityTest]
        public IEnumerator TestRange_PlayerLandsOnSpawnFloor()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(ScenePath);
            var player = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerController>()).Single();
            yield return TestWorld.WaitFixedSteps(50);
            var position = player.GetComponent<KinematicMover>().Position;
            Assert.That(player.enabled, Is.True);
            Assert.That(player.IsGrounded, Is.True);
            Assert.That(position.x, Is.EqualTo(3f).Within(0.02f));
            Assert.That(position.y, Is.EqualTo(0.75f).Within(0.02f));
        }

        // 설계 7.8: 대시하면 앞을 더 보여 주고, 맵 경계 밖은 비추지 않는다.
        // 보이는 가로 크기는 실제 화면 비율로 구한다(Review Focus 3. 배치 모드의 화면 비율은 Game 창과 다르다)
        [UnityTest]
        public IEnumerator TestRange_CameraLooksAheadAndStaysInsideMap()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(ScenePath);
            var player = FindInScene<PlayerController>();
            var camera = FindInScene<CameraFollow>().GetComponent<Camera>();
            var bounds = FindInScene<LevelBounds>();
            yield return null; // CameraFollow.Start와 첫 LateUpdate
            var half = CameraMath.CalculateViewHalfExtents(22.5f, camera.aspect); // 설계 5.2의 세로 22.5칸
            AssertViewInside(camera, bounds.WorldRect, half); // 시작 지점(x 3)은 맵 왼쪽 끝에 가까워 경계에 막혀 있다
            player.SetIntentSource(new FakeIntentSource { Next = new() { MoveX = 1, DashHeld = true } });
            var end = Time.time + 1.5f;
            while (Time.time < end)
            {
                yield return null;
                AssertViewInside(camera, bounds.WorldRect, half);
            }
            // 앞보기 6칸에서 따라가기 지연(초당 24칸 × 0.15초 = 3.6칸)을 빼면 약 2.4칸 앞이다
            Assert.That(camera.transform.position.x - player.transform.position.x, Is.GreaterThan(1f));
        }

        // Codex 리뷰(P2): 구덩이에서 부활하면 카메라도 바로 와야 한다. 천천히 따라오면 조작할 수 있는 캐릭터가 화면 밖에 남는다
        [UnityTest]
        public IEnumerator TestRange_RespawnKeepsPlayerOnScreen()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(ScenePath);
            var player = FindInScene<PlayerController>();
            var mover = player.GetComponent<KinematicMover>();
            var camera = FindInScene<CameraFollow>().GetComponent<Camera>();
            player.SetIntentSource(new FakeIntentSource());
            mover.Teleport(new Vector2(100f, 1f)); // 구간 3의 구덩이 위. 시작 지점(x 3)과 화면 몇 개만큼 떨어져 있다
            for (var i = 0; i < 200 && mover.Position.x > 10f; i++)
            {
                yield return new WaitForFixedUpdate();
            }
            Assert.That(mover.Position.x, Is.LessThan(10f), "시작 지점으로 돌아오지 않았다");
            yield return null;
            var half = CameraMath.CalculateViewHalfExtents(22.5f, camera.aspect);
            Assert.That(Mathf.Abs(player.transform.position.x - camera.transform.position.x), Is.LessThanOrEqualTo(half.x));
            Assert.That(Mathf.Abs(player.transform.position.y - camera.transform.position.y), Is.LessThanOrEqualTo(half.y));
        }

        // 설계 10장 구간 8: 통로 끝에서 쏘면 벽 앞에서 사라지고, 가까이 가면 벽에 닿는다. 실제 씬과 Bullet.prefab으로 쏜다
        [UnityTest]
        public IEnumerator TestRange_BulletReachesSection8WallOnlyFromClose()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(ScenePath);
            var player = FindInScene<PlayerController>();
            yield return MeasureBulletReach(player, 205.5f);
            Assert.That(_bulletReach, Is.LessThan(224f), "통로 끝에서는 벽(x 225)에 닿지 않는다");
            yield return MeasureBulletReach(player, 207.5f);
            Assert.That(_bulletReach, Is.InRange(224f, 225f), "가까이 가면 벽 면까지 가서 사라진다");
        }

        // 한 발을 쏘고 사라질 때까지 총알이 간 가장 먼 x를 잰다
        IEnumerator MeasureBulletReach(PlayerController player, float x)
        {
            var input = new FakeIntentSource { Next = new() { FireHeld = true } };
            player.GetComponent<KinematicMover>().Teleport(new Vector2(x, 0.75f));
            player.SetIntentSource(input);
            yield return new WaitForFixedUpdate();
            input.Next = default;
            var body = Object.FindAnyObjectByType<Bullet>().GetComponent<Rigidbody2D>();
            for (var i = 0; i < 30 && body != null; i++)
            {
                _bulletReach = body.position.x;
                yield return new WaitForFixedUpdate();
            }
        }

        static void AssertViewInside(Camera camera, Rect bounds, Vector2 half)
        {
            var center = (Vector2)camera.transform.position;
            Assert.That(center.x - half.x, Is.GreaterThanOrEqualTo(bounds.xMin - 0.01f), "왼쪽");
            Assert.That(center.x + half.x, Is.LessThanOrEqualTo(bounds.xMax + 0.01f), "오른쪽");
            Assert.That(center.y - half.y, Is.GreaterThanOrEqualTo(bounds.yMin - 0.01f), "아래");
            Assert.That(center.y + half.y, Is.LessThanOrEqualTo(bounds.yMax + 0.01f), "위");
        }

        T FindInScene<T>() where T : Component =>
            _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>()).Single();

        // 구간 4(설계 10장)는 쐐기 조각을 합친 모양이다. 대시로 지나도 45° 오르막(x 112)부터
        // 가파른 면(x 146) 앞까지 땅에서 한 번도 떨어지지 않고, 가파른 면에서는 막혀야 한다
        [UnityTest]
        public IEnumerator TestRange_DashingOverSlopeHills_StaysGroundedUntilSteepFace()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(ScenePath);
            var player = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerController>()).Single();
            var mover = player.GetComponent<KinematicMover>();
            player.SetIntentSource(new FakeIntentSource { Next = new() { MoveX = 1, DashHeld = true } });
            mover.Teleport(new Vector2(106f, 0.8f));
            for (var i = 0; i < 200 && mover.Position.x < 145f; i++)
            {
                yield return new WaitForFixedUpdate();
                if (mover.Position.x > 111f)
                {
                    Assert.That(player.IsGrounded, Is.True, $"x {mover.Position.x}, y {mover.Position.y}");
                }
            }
            yield return TestWorld.WaitFixedSteps(20);
            Assert.That(mover.Position.x + 0.375f, Is.InRange(145.9f, 146.05f));
            Assert.That(player.IsGrounded, Is.True);
        }
    }
}
#endif
