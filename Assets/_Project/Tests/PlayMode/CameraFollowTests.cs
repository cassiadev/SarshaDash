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
        public void DestroyHolder() => Object.DestroyImmediate(_holder);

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
    }
}
