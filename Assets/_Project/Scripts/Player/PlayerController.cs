using UnityEngine;

namespace Game
{
    // 물리 스텝마다 입력 → PlayerMovement → KinematicMover를 잇는다(설계 6.4). 맵 밖으로 떨어지면 시작 지점으로 돌려보낸다(설계 7.9)
    [RequireComponent(typeof(KinematicMover), typeof(PlayerShooter))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] MovementSettings _settings;
        [SerializeField] LevelBounds _levelBounds;
        [SerializeField] Transform _spawnPoint;
        // 발이 맵 아래 경계보다 이만큼 더 내려가면 시작 지점으로 돌려보낸다(설계 7.9)
        [SerializeField] float _respawnDepth = 5f;

        KinematicMover _mover;
        PlayerShooter _shooter;
        BoxCollider2D _collider;
        IPlayerIntentSource _intentSource;
        PlayerMovement _movement;
        Transform _visual;

        // 연결이 비어 꺼졌을 때도 다른 컴포넌트가 읽다가 멈추지 않게 기본값을 돌려준다
        public Vector2 Velocity => _movement?.Velocity ?? Vector2.zero;
        public bool IsGrounded => State is MovementState.Grounded or MovementState.GroundPoundLand;
        public int Facing => _movement?.Facing ?? 1;
        public MovementState State => _movement?.State ?? MovementState.Airborne;
        public MovementSettings Settings => _settings;

        // 맵 밖으로 떨어져 시작 지점으로 돌아온 순간 알린다
        public event System.Action Respawned;

        public void Configure(MovementSettings settings, LevelBounds levelBounds, Transform spawnPoint)
        {
            _settings = settings;
            _levelBounds = levelBounds;
            _spawnPoint = spawnPoint;
        }

        // 테스트에서 가짜 입력으로 바꿔 끼운다. 부르지 않으면 같은 GameObject의 PlayerInputReader를 쓴다
        public void SetIntentSource(IPlayerIntentSource source) => _intentSource = source;

        void Awake()
        {
            _mover = GetComponent<KinematicMover>();
            _shooter = GetComponent<PlayerShooter>();
            _collider = GetComponent<BoxCollider2D>();
            // 에디터의 GetComponent는 없는 컴포넌트 자리에 가짜 null을 돌려준다.
            // 인터페이스 칸의 null 검사로는 그걸 못 걸러서 TryGetComponent를 쓴다
            if (_intentSource == null && TryGetComponent(out PlayerInputReader reader))
            {
                _intentSource = reader;
            }
            var missing = _settings == null ? "MovementSettings"
                : _levelBounds == null ? "LevelBounds"
                : _spawnPoint == null ? "Spawn Point"
                : _intentSource == null ? "입력(PlayerInputReader)"
                : null;
            if (missing != null)
            {
                Debug.LogError($"{name}: PlayerController의 연결이 비어 있습니다: {missing}", this);
                enabled = false;
                return;
            }
            _movement = new PlayerMovement(_settings);
            _visual = transform.Find("Visual");
        }

        void FixedUpdate()
        {
            // Inspector에서 바꾼 경사 한계를 플레이 중에도 바로 쓰도록 매 스텝 맞춘다
            _mover.MaxSlopeAngle = _settings.maxSlopeAngle;
            var intent = _intentSource.ConsumeIntent();
            var delta = _movement.CalculateStep(intent, Time.fixedDeltaTime);
            var result = _mover.Move(delta, _movement.WantsGroundStick);
            _movement.ApplyMoveResult(result);
            if (result.IsGrounded && result.GroundCollider.TryGetComponent(out Spring spring))
            {
                _movement.LaunchBySpring(spring.LaunchHeight);
            }
            _shooter.Tick(intent.FireHeld && _movement.CanShoot, _movement.Facing, _mover.Position, Time.fixedDeltaTime);
            RespawnIfFellOffMap();
            FaceVisual();
        }

        void RespawnIfFellOffMap()
        {
            var feetY = _mover.Position.y + _collider.offset.y - _collider.size.y * 0.5f;
            if (feetY < _levelBounds.WorldRect.yMin - _respawnDepth)
            {
                _mover.Teleport(_spawnPoint.position);
                _movement.ResetToAirborne();
                Respawned?.Invoke();
            }
        }

        // 모델을 y축으로 돌려 바라보는 방향을 보여준다(설계 5.6). 테스트용 플레이어처럼 모델이 없으면 건너뛴다
        void FaceVisual()
        {
            if (_visual != null)
            {
                _visual.localRotation = Quaternion.Euler(0f, _movement.Facing > 0 ? 0f : 180f, 0f);
            }
        }
    }
}
