using UnityEngine;

namespace Game
{
    // 연사 간격을 재고 총알을 만든다(설계 7.7). 언제 쏠 수 있는지는 PlayerController가 정해서 넘긴다
    public class PlayerShooter : MonoBehaviour
    {
        [SerializeField] Bullet _bulletPrefab;
        [SerializeField] LayerMask _groundMask;
        [SerializeField] float _fireInterval = 0.15f;
        [SerializeField] Vector2 _muzzleOffset = new(0.6f, 0.15f);

        // 다음 발까지 남은 시간(초). 0 이하이면 쏠 수 있다
        float _cooldown;

        public void Configure(Bullet bulletPrefab, LayerMask groundMask)
        {
            _bulletPrefab = bulletPrefab;
            _groundMask = groundMask;
        }

        void Awake()
        {
            if (_bulletPrefab == null || _groundMask.value == 0)
            {
                Debug.LogError($"{name}: PlayerShooter의 Bullet Prefab이나 Ground Mask가 비어 있습니다.", this);
                enabled = false;
            }
        }

        // origin은 캐릭터 가운데다. 꺼져도 PlayerController가 계속 부르므로 먼저 확인한다
        public void Tick(bool wantsToFire, int facing, Vector2 origin, float dt)
        {
            if (!enabled)
            {
                return;
            }
            if (_cooldown > 0f)
            {
                _cooldown -= dt;
            }
            if (!wantsToFire || _cooldown > 0f)
            {
                return;
            }
            var muzzle = origin + new Vector2(_muzzleOffset.x * facing, _muzzleOffset.y);
            if (Physics2D.Linecast(origin, muzzle, _groundMask))
            {
                return; // 벽에 붙어서 쏘면 총구가 벽 너머에 있다
            }
            var bullet = Instantiate(_bulletPrefab, muzzle, Quaternion.identity);
            bullet.gameObject.SetActive(true); // 테스트의 총알 템플릿은 꺼진 채로 복제된다
            bullet.Launch(facing);
            // 0에서 다시 재지 않고 더한다. 스텝 단위로 넘친 시간을 이어 받아야 간격이 0.16초로 늘어나지 않는다
            _cooldown += _fireInterval;
        }
    }
}
