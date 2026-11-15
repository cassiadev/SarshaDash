using UnityEngine;

namespace Game
{
    // 밟으면 위로 튕기는 블록(설계 7.5). 튕기는 계산은 PlayerMovement가 하고, 여기는 높이만 들고 있다
    public class Spring : MonoBehaviour
    {
        [SerializeField] float _launchHeight = 10f;

        public float LaunchHeight => _launchHeight;

        public void Configure(float launchHeight) => _launchHeight = launchHeight;
    }
}
