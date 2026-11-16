using UnityEngine;

namespace Game
{
    // 플레이어를 앞보기와 함께 부드럽게 따라가고, 맵 경계 밖의 놀이 평면은 비추지 않는다(설계 7.8).
    // 계산식은 CameraMath에 있고, 여기서는 매 프레임 바뀌는 앞보기·기준 높이·따라가기 속도만 들고 있다
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] PlayerController _target;
        [SerializeField] LevelBounds _levelBounds;
        [SerializeField] float _maxLookahead = 6f;
        [SerializeField] float _lookaheadTime = 0.4f;
        [SerializeField] float _followTimeX = 0.15f;
        [SerializeField] float _followTimeY = 0.2f;
        [SerializeField] float _airAbove = 3f;
        [SerializeField] float _airBelow = 1f;
        // 놀이 평면에서 보이는 세로 칸 수. TestRangeBuilder.CameraViewHeight와 같아야 한다(설계 5.2)
        [SerializeField] float _viewHeight = 22.5f;

        Camera _camera;
        float _lookahead, _lookaheadSpeed;
        float _baseline;
        Vector2 _followSpeed;

        public void Configure(PlayerController target, LevelBounds levelBounds)
        {
            _target = target;
            _levelBounds = levelBounds;
        }

        void Awake()
        {
            _camera = GetComponent<Camera>();
            var missing = _target == null ? "Target(PlayerController)"
                : _target.Settings == null ? "Target의 MovementSettings"
                : _levelBounds == null ? "LevelBounds"
                : null;
            if (missing != null)
            {
                Debug.LogError($"{name}: CameraFollow의 연결이 비어 있습니다: {missing}", this);
                enabled = false;
            }
        }

        void OnEnable() => _target.Respawned += SnapToTarget;

        // Awake에서 연결이 비어 꺼질 때도 불리므로 _target을 확인한다
        void OnDisable()
        {
            if (_target != null)
            {
                _target.Respawned -= SnapToTarget;
            }
        }

        // 맵 경계가 자기 연결 검사(Awake)에서 꺼졌으면 같이 멈춘다. 계속 쓰면 빈 경계에 맞춰 카메라가 (0, 0)에 붙는다.
        // 다른 오브젝트의 Awake 순서는 정해져 있지 않아 모든 Awake가 끝난 Start에서 본다
        void Start()
        {
            if (!_levelBounds.enabled)
            {
                Debug.LogError($"{name}: LevelBounds가 꺼져 있어 CameraFollow도 멈춥니다.", this);
                enabled = false;
                return;
            }
            SnapToTarget();
        }

        // 첫 프레임과 부활한 순간에는 따라가지 않고 바로 옮겨 온다. 천천히 오면 조작할 수 있는 캐릭터가 화면 밖에 남는다
        void SnapToTarget()
        {
            _lookahead = _lookaheadSpeed = 0f;
            _followSpeed = Vector2.zero;
            _baseline = _target.transform.position.y;
            PlaceAt(_target.transform.position);
        }

        void LateUpdate()
        {
            // 화면에 그려지는(보간된) 위치를 따라가야 캐릭터와 카메라가 따로 떨리지 않는다
            var player = (Vector2)_target.transform.position;
            var lookaheadGoal = CameraMath.CalculateLookahead(_target.Velocity.x, _target.Settings.dashMaxSpeed, _maxLookahead);
            _lookahead = Mathf.SmoothDamp(_lookahead, lookaheadGoal, ref _lookaheadSpeed, _lookaheadTime);
            _baseline = _target.IsGrounded ? player.y : CameraMath.CalculateAirBaseline(_baseline, player.y, _airAbove, _airBelow);
            var goal = CameraMath.ClampToBounds(new Vector2(player.x + _lookahead, _baseline), _levelBounds.WorldRect, ViewHalfExtents);
            var current = (Vector2)transform.position;
            PlaceAt(new Vector2(
                Mathf.SmoothDamp(current.x, goal.x, ref _followSpeed.x, _followTimeX),
                Mathf.SmoothDamp(current.y, goal.y, ref _followSpeed.y, _followTimeY)));
        }

        Vector2 ViewHalfExtents => CameraMath.CalculateViewHalfExtents(_viewHeight, _camera.aspect);

        // 경계 안으로 한 번 더 맞춘다. Game 창 크기(화면 비율)를 바꾼 순간에도 맵 밖이 보이지 않게 하기 위해서다.
        // 거리는 매 프레임 시야각으로 다시 구해서, 시야각을 바꿔도 보이는 세로 칸 수가 그대로다
        void PlaceAt(Vector2 center)
        {
            var clamped = CameraMath.ClampToBounds(center, _levelBounds.WorldRect, ViewHalfExtents);
            var distance = CameraMath.CalculateDistanceForViewHeight(_viewHeight, _camera.fieldOfView);
            transform.position = new Vector3(clamped.x, clamped.y, -distance);
        }
    }
}
