using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class CameraFollowTests
    {
        GameObject _holder;

        [TearDown]
        public void DestroyWorld()
        {
            if (_holder != null)
            {
                Object.DestroyImmediate(_holder);
            }
            TestWorld.DestroyAll();
        }

        [Test] // 설계 6.5, Codex 리뷰(P3): 연결이 비면 에러 로그만 남기고 꺼진다. 꺼지는 중에 예외가 더 나면 안 된다
        public void MissingTarget_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex("Target"));
            _holder = new GameObject("Camera");
            _holder.SetActive(false);
            var follow = _holder.AddComponent<CameraFollow>();
            _holder.SetActive(true);
            Assert.That(follow.enabled, Is.False);
        }

        // 브랜치 전체 리뷰 Minor 1: 맵 경계가 꺼져 있으면(Ground가 비어 Awake에서 스스로 꺼진 경우) 카메라도 멈춘다.
        // 계속 쓰면 빈 경계(0, 0, 0, 0)에 맞춰 카메라가 (0, 0)에 붙는다
        [UnityTest]
        public IEnumerator DisabledLevelBounds_StopsCameraFollow()
        {
            LogAssert.Expect(LogType.Error, new Regex("LevelBounds"));
            var player = TestWorld.CreatePlayer(new Vector2(3, 1.75f), new FakeIntentSource()); // 플레이어는 따로 만든 넓은 경계를 쓴다
            var bounds = TestWorld.CreateLevelBounds(TestWorld.CreateBlocks(new Rect(0, 0, 10, 1)));
            bounds.enabled = false;
            _holder = new GameObject("Camera");
            _holder.SetActive(false);
            var follow = _holder.AddComponent<CameraFollow>();
            follow.Configure(player, bounds);
            _holder.SetActive(true);
            yield return null; // 모든 Awake가 끝난 뒤의 Start
            Assert.That(follow.enabled, Is.False);
        }
    }
}
