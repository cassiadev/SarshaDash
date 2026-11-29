using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    // 충돌 검사와 프리팹이 이 레이어 번호를 쓰므로(설계 5.4) 프로젝트 설정이 맞는지 지킨다
    public class ProjectSetupTests
    {
        [Test]
        public void GameLayers_AreDefined()
        {
            Assert.That(LayerMask.NameToLayer("Ground"), Is.EqualTo(6));
            Assert.That(LayerMask.NameToLayer("Player"), Is.EqualTo(7));
            Assert.That(LayerMask.NameToLayer("Bullet"), Is.EqualTo(8));
        }
    }
}
