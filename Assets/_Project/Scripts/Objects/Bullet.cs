using UnityEngine;

namespace Game
{
    // 곧게 날아가다 벽에 닿거나 수명이 끝나면 사라진다(설계 7.7).
    // 충돌체 없이 매 스텝 이동 경로 전체를 직접 검사한다. 빠른 총알이 얇은 벽을 건너뛰지 않게 하기 위해서다
    [RequireComponent(typeof(Rigidbody2D))]
    public class Bullet : MonoBehaviour
    {
        [SerializeField] LayerMask _groundMask;
        [SerializeField] float _speed = 40f;
        [SerializeField] float _lifetime = 0.45f;

        Rigidbody2D _rigidbody;
        // MovePosition은 다음 물리 계산 때 반영되므로 다음 스텝의 검사 기준을 따로 들고 있는다
        Vector2 _position;
        Vector2 _direction;
        float _remainingLifetime;

        public void Configure(LayerMask groundMask) => _groundMask = groundMask;

        public void Launch(int direction)
        {
            _direction = new Vector2(direction, 0f);
            _remainingLifetime = _lifetime;
        }

        void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            _position = transform.position;
            if (_groundMask.value == 0)
            {
                Debug.LogError($"{name}: Bullet의 Ground Mask가 비어 있습니다.", this);
                enabled = false;
            }
        }

        void FixedUpdate()
        {
            _remainingLifetime -= Time.fixedDeltaTime;
            var distance = _speed * Time.fixedDeltaTime;
            if (_remainingLifetime <= 0f || Physics2D.Raycast(_position, _direction, distance, _groundMask))
            {
                Destroy(gameObject);
                return;
            }
            _position += _direction * distance;
            _rigidbody.MovePosition(_position);
        }
    }
}
