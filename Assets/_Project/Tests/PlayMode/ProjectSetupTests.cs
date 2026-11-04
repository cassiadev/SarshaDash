using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    // 움직임 계산과 테스트가 0.02초 고정 간격을 전제로 하므로(설계 5.4) Unity 기본값이 바뀌지 않았는지 지킨다
    public class ProjectSetupTests
    {
        [Test]
        public void FixedTimestep_Is0_02Seconds()
        {
            // Unity 6은 시간을 틱 단위로 바꿔 다뤄서 0.02가 0.0199999921로 나온다. 그 오차만큼은 허용한다
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.02f).Within(1e-6f));
        }
    }
}
