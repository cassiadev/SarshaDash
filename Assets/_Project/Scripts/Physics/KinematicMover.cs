using UnityEngine;

namespace Game
{
    // 몸: 두뇌가 정한 이동량만큼 실제로 움직인다. 2D 물리는 "어디에 부딪히나" 확인하는 데만 쓴다(설계 8장).
    // 플레이어에 대해서는 모른다. 나중에 적도 같은 몸을 쓸 수 있게 하기 위해서다
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class KinematicMover : MonoBehaviour
    {
        // 45°처럼 경계에 딱 걸린 경사가 소수점 오차로 벽이 되지 않게 하는 여유(Review Focus 2)
        const float SlopeAngleTolerance = 0.01f;
        const int MaxDepenetrationPasses = 4;

        [SerializeField] LayerMask _groundMask;
        // 상자를 이만큼 작게 해서 검사한다. 면에 딱 붙은 상태에서 검사가 꼬이는 걸 막는다.
        // 2D 물리의 겹침 검사는 Default Contact Offset(0.01)의 두 배인 0.02 안쪽을 겹친 것으로 보므로,
        // 이보다 작으면 바닥에 서 있기만 해도 끼었다고 판정된다(2026-11-04 측정)
        [SerializeField] float _skinWidth = 0.03f;
        // 땅 붙이기 때 경사를 내려갈 거리에 더해 아래로 더 살펴보는 여유(설계 8장 4)
        [SerializeField] float _groundSnapPadding = 1f / 16f;

        Rigidbody2D _rigidbody;
        BoxCollider2D _collider;

        // 상자 가운데. MovePosition은 다음 물리 계산 때 반영되므로, 한 스텝 안의 검사는 모두 이 값을 기준으로 한다
        public Vector2 Position { get; private set; }

        // 이 각도까지는 바닥, 더 가파르면 벽이다. PlayerController가 매 스텝 MovementSettings 값으로 맞춘다
        public float MaxSlopeAngle { get; set; }

        Vector2 BoxCenter => Position + _collider.offset;
        Vector2 CastSize => _collider.size - 2f * _skinWidth * Vector2.one;

        public void Configure(LayerMask groundMask, float maxSlopeAngle)
        {
            _groundMask = groundMask;
            MaxSlopeAngle = maxSlopeAngle;
        }

        void Awake()
        {
            _rigidbody = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            _rigidbody.bodyType = RigidbodyType2D.Kinematic;
            _rigidbody.interpolation = RigidbodyInterpolation2D.Interpolate;
            Position = _rigidbody.position;
            if (_groundMask.value == 0)
            {
                Debug.LogError($"{name}: KinematicMover의 Ground Mask가 비어 있습니다.", this);
                enabled = false;
            }
            if (_skinWidth <= 2f * Physics2D.defaultContactOffset)
            {
                Debug.LogWarning($"{name}: Skin Width({_skinWidth})가 Contact Offset의 두 배보다 작아 땅에 서 있어도 끼었다고 판정됩니다.", this);
            }
        }

        public MoveResult Move(Vector2 delta, bool stickToGround)
        {
            var result = new MoveResult();
            PushOutOfGround();
            MoveHorizontally(delta.x, ref result);
            MoveVertically(delta.y, ref result);
            if (stickToGround)
            {
                StickToGround(delta.x);
            }
            CheckGround(ref result);
            _rigidbody.MovePosition(Position);
            return result;
        }

        // 검사 없이 바로 옮긴다(맵 밖으로 떨어졌을 때 다시 시작하기 등)
        public void Teleport(Vector2 position)
        {
            Position = position;
            _rigidbody.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }

        // 설계 8장 1: 작은 상자가 땅과 겹쳐 있으면 겹치지 않을 때까지 밀어낸다
        void PushOutOfGround()
        {
            for (int pass = 0; pass < MaxDepenetrationPasses; pass++)
            {
                var other = Physics2D.OverlapBox(BoxCenter, CastSize, 0f, _groundMask);
                if (other == null)
                {
                    return;
                }
                // Distance는 Rigidbody2D의 현재 위치로 잰다. 끼임은 드물어서 이때 화면 보간이 한 번 끊겨도 괜찮다
                _rigidbody.position = Position;
                var distance = other.Distance(_collider);
                if (!distance.isOverlapped)
                {
                    return;
                }
                Position += distance.pointA - distance.pointB;
            }
            if (Physics2D.OverlapBox(BoxCenter, CastSize, 0f, _groundMask) != null)
            {
                Debug.LogWarning($"{name}: {MaxDepenetrationPasses}번 밀어냈지만 아직 땅과 겹쳐 있습니다.", this);
            }
        }

        // 설계 8장 2: 경사(Task 8) 전까지는 가로로 부딪힌 면을 모두 벽으로 본다
        void MoveHorizontally(float dx, ref MoveResult result)
        {
            if (dx == 0f || !Sweep(new Vector2(Mathf.Sign(dx), 0f), Mathf.Abs(dx)))
            {
                return;
            }
            if (dx > 0f)
            {
                result.HitWallRight = true;
            }
            else
            {
                result.HitWallLeft = true;
            }
        }

        // 설계 8장 3: 착지는 마지막 땅 확인이 정한다. 여기서는 천장만 본다
        void MoveVertically(float dy, ref MoveResult result)
        {
            if (dy != 0f && Sweep(new Vector2(0f, Mathf.Sign(dy)), Mathf.Abs(dy)) && dy > 0f)
            {
                result.HitCeiling = true;
            }
        }

        // 설계 8장 4: 땅에 붙어 있어야 하는 스텝이면 아래(경사를 내려갈 만큼 + 여유)를 살펴, 걸을 수 있는 면 위로 내려간다.
        // 땅 확인(5)은 0.04칸 가까이 떠 있어도 땅으로 쳐서, 이게 없으면 천천히 내려앉은 몸이 그만큼 뜬 채로 선다.
        // 이미 바닥에 닿아 있으면 0만큼 내려가므로 땅인지 따로 거르지 않는다
        void StickToGround(float dx)
        {
            var reach = Mathf.Abs(dx) * Mathf.Tan(MaxSlopeAngle * Mathf.Deg2Rad) + _groundSnapPadding;
            var hit = Physics2D.BoxCast(BoxCenter, CastSize, 0f, Vector2.down, reach + _skinWidth, _groundMask);
            if (hit && IsWalkable(hit.normal))
            {
                Position += Vector2.down * Mathf.Max(0f, hit.distance - _skinWidth);
            }
        }

        // 설계 8장 5: 바로 아래 skin × 2 안에 걸을 수 있는 면이 있으면 땅에 있다
        void CheckGround(ref MoveResult result)
        {
            var hit = Physics2D.BoxCast(BoxCenter, CastSize, 0f, Vector2.down, 2f * _skinWidth, _groundMask);
            if (!hit || !IsWalkable(hit.normal))
            {
                return;
            }
            result.IsGrounded = true;
            result.GroundNormal = hit.normal;
            result.GroundAngle = Vector2.Angle(hit.normal, Vector2.up);
            result.GroundCollider = hit.collider;
        }

        // 작은 상자를 direction으로 distance만큼 보내 보고, 부딪힌 곳 skin 앞까지 옮긴다
        RaycastHit2D Sweep(Vector2 direction, float distance)
        {
            var hit = Physics2D.BoxCast(BoxCenter, CastSize, 0f, direction, distance + _skinWidth, _groundMask);
            Position += direction * (hit ? Mathf.Max(0f, hit.distance - _skinWidth) : distance);
            return hit;
        }

        bool IsWalkable(Vector2 normal) => Vector2.Angle(normal, Vector2.up) <= MaxSlopeAngle + SlopeAngleTolerance;
    }
}
