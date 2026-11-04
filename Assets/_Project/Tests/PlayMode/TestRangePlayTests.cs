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
    }
}
#endif
