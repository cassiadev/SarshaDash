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
        // 가로로 가다 걸을 수 있는 면에 닿으면 남은 거리를 새 면을 따라 다시 가는 최대 횟수(설계 8장 2)
        const int MaxSlopeMoves = 3;

        [SerializeField] LayerMask _groundMask;
        // 상자를 이만큼 작게 해서 검사한다. 면에 딱 붙은 상태에서 검사가 꼬이는 걸 막는다.
        // 2D 물리의 겹침 검사는 Default Contact Offset(0.01)의 두 배인 0.02 안쪽을 겹친 것으로 보므로,
        // 이보다 작으면 바닥에 서 있기만 해도 끼었다고 판정된다(2026-11-04 측정)
        [SerializeField] float _skinWidth = 0.03f;
        // 땅 붙이기 때 경사를 내려갈 거리에 더해 아래로 더 살펴보는 여유(설계 8장 4)
        [SerializeField] float _groundSnapPadding = 1f / 16f;

        Rigidbody2D _rigidbody;
        BoxCollider2D _collider;
        // 직전 스텝의 땅 확인 결과. 땅을 따라가는 스텝은 이 바닥면을 따라 가로로 움직인다(설계 8장 2)
        bool _wasGrounded;
        Vector2 _groundNormal;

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
            var followGround = stickToGround && _wasGrounded;
            // 올라가는 이동은 세로를 먼저 한다. 오르막에서 뛸 때 가로 이동이 경사면에 걸려 경사를 따라 올라가면
            // 점프 높이가 달라지기 때문이다(설계 8장)
            if (delta.y > 0f)
            {
                MoveVertically(delta.y, ref result);
                MoveHorizontally(delta.x, followGround, ref result);
            }
            else
            {
                MoveHorizontally(delta.x, followGround, ref result);
                MoveVertically(delta.y, ref result);
            }
            if (stickToGround)
            {
                StickToGround(delta.x);
            }
            CheckGround(ref result);
            _wasGrounded = result.IsGrounded;
            _groundNormal = result.GroundNormal;
            _rigidbody.MovePosition(Position);
            return result;
        }

        // 검사 없이 바로 옮긴다(맵 밖으로 떨어졌을 때 다시 시작하기 등)
        public void Teleport(Vector2 position)
        {
            _wasGrounded = false; // 옮기기 전 바닥면을 따라가지 않게 한다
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

        // 설계 8장 2: 땅을 따라가는 스텝이면 바닥면을 따라, 아니면 가로로 움직인다. 걸을 수 있는 면에 닿으면
        // 남은 가로 거리를 그 면을 따라 다시 가고, 더 가파른 면은 벽이라 멈춘다
        void MoveHorizontally(float dx, bool followGround, ref MoveResult result)
        {
            var sign = Mathf.Sign(dx);
            var remaining = Mathf.Abs(dx);
            var surface = followGround ? _groundNormal : Vector2.up;
            for (var move = 0; move < MaxSlopeMoves && remaining > 0f; move++)
            {
                // 면의 법선에 수직인 진행 방향. 가로 진행이 remaining이 되게 길이를 늘려서 경사에서도 가로 이동량이 평지와 같다(설계 7.4)
                var direction = new Vector2(surface.y, -surface.x) * sign;
                var startX = Position.x;
                var hit = Sweep(direction, remaining / Mathf.Abs(direction.x));
                remaining -= Mathf.Abs(Position.x - startX);
                if (!hit)
                {
                    return;
                }
                if (!IsWalkable(hit.normal))
                {
                    if (sign > 0f)
                    {
                        result.HitWallRight = true;
                    }
                    else
                    {
                        result.HitWallLeft = true;
                    }
                    return;
                }
                surface = hit.normal;
            }
        }

        // 설계 8장 3: 착지는 마지막 땅 확인이 정한다. 올라가다 닿으면 천장이고,
        // 내려가다 가파른 면에 닿으면 남은 이동량에서 면의 법선 성분을 빼 면을 따라 미끄러져 내려간다
        void MoveVertically(float dy, ref MoveResult result)
        {
            if (dy == 0f)
            {
                return;
            }
            var startY = Position.y;
            var hit = Sweep(new Vector2(0f, Mathf.Sign(dy)), Mathf.Abs(dy));
            if (!hit)
            {
                return;
            }
            if (dy > 0f)
            {
                result.HitCeiling = true;
                return;
            }
            if (IsWalkable(hit.normal))
            {
                return;
            }
            var remaining = new Vector2(0f, dy + (startY - Position.y));
            var slide = remaining - Vector2.Dot(remaining, hit.normal) * hit.normal;
            if (slide != Vector2.zero)
            {
                Sweep(slide.normalized, slide.magnitude);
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
