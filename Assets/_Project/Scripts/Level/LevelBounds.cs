using UnityEngine;

namespace Game
{
    // 맵의 범위. Ground의 합쳐진 충돌 모양으로 계산한다. 맵 밖 낙하(설계 7.9)와 카메라(설계 7.8)가 쓴다
    public class LevelBounds : MonoBehaviour
    {
        [SerializeField] CompositeCollider2D _ground;

        public Rect WorldRect { get; private set; }

        public void Configure(CompositeCollider2D ground) => _ground = ground;

        void Awake()
        {
            if (_ground == null)
            {
                Debug.LogError($"{name}: LevelBounds의 Ground가 비어 있습니다.", this);
                enabled = false;
                return;
            }
            var bounds = _ground.bounds;
            WorldRect = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }
    }
}
