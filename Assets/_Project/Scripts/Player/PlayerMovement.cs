using UnityEngine;

namespace Game
{
    // 입력과 부딪힘 결과로 상태와 속도를 정하고, 이번 스텝의 이동량을 돌려준다(설계 6.3·7장).
    // Unity 물리를 모르는 일반 C# 클래스라 화면 없이 EditMode에서 테스트한다
    public class PlayerMovement
    {
        readonly MovementSettings _settings;
        // 남은 시간(초). 0보다 크면 아직 유효하다(설계 7.3)
        float _coyoteTimer, _jumpBufferTimer;
        // 내려찍기의 공중 정지와 착지 경직에 남은 시간(초). 그 단계에 들어갈 때마다 새로 정해서 다른 때는 쓰지 않는다
        float _stateTimer;
        // 이번 점프를 아직 끊을 수 있는지. 뛸 때 켜고, 버튼이 떨어져 있는 걸 한 번 보면 끈다
        bool _canCutJump;
        // 이번 스텝 입력의 JumpHeld. 착지 스텝의 버퍼 점프는 입력을 받지 않는 ApplyMoveResult에서 시작해서 기억해 둔다
        bool _jumpHeld;

        public PlayerMovement(MovementSettings settings) => _settings = settings;

        public MovementState State { get; private set; } = MovementState.Airborne;
        public Vector2 Velocity { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool CanShoot => !IsGroundPounding;
        // 뛰는 스텝은 CalculateStep에서 이미 공중 상태가 되므로 "땅 상태이고 이번 스텝에 뛰지 않음"과 같다(설계 6.3)
        public bool WantsGroundStick => State is MovementState.Grounded or MovementState.GroundPoundLand;

        bool IsGroundPounding =>
            State is MovementState.GroundPoundHover or MovementState.GroundPoundFall or MovementState.GroundPoundLand;

        public Vector2 CalculateStep(PlayerIntent intent, float dt)
        {
            _jumpHeld = intent.JumpHeld;
            _coyoteTimer -= dt;
            _jumpBufferTimer -= dt;
            _stateTimer -= dt;
            if (intent.JumpPressed)
            {
                _jumpBufferTimer = _settings.jumpBufferTime;
            }
            UpdateGroundPound(intent.DownPressed);
            if (IsGroundPounding)
            {
                return Velocity * dt; // 내려찍기는 속도가 고정이라 평균을 낼 필요가 없다. 입력도 받지 않는다
            }
            if (intent.MoveX != 0)
            {
                Facing = intent.MoveX;
            }
            if ((State == MovementState.Grounded || _coyoteTimer > 0f) && _jumpBufferTimer > 0f)
            {
                StartJump();
            }
            CutJumpIfReleased();
            // 뛴 스텝은 점프 시작 속도에서 출발한다. 그래야 꼭대기 높이가 jumpHeight와 맞는다
            var previous = Velocity;
            var grounded = State == MovementState.Grounded;
            Velocity = new Vector2(CalculateHorizontalSpeed(intent, grounded, dt), CalculateVerticalSpeed(grounded, dt));
            // 스텝 처음과 끝 속도의 평균만큼 움직인다. 등가속도 공식 v·dt + ½·a·dt²와 같다(설계 7.3)
            return (previous + Velocity) * 0.5f * dt;
        }

        // 맵 밖으로 떨어져 시작 지점으로 돌아갈 때 쓴다(설계 7.9). 타이머를 비워야 떨어지며 누른 점프가 시작 지점에서 튀어나오지 않는다
        public void ResetToAirborne()
        {
            Velocity = Vector2.zero;
            State = MovementState.Airborne;
            _coyoteTimer = _jumpBufferTimer = 0f;
        }

        // 설계 7.5: 정확히 height칸 올라가는 속도로 튕긴다. 가로 속도는 그대로 둔다.
        // 점프가 아니므로 끊지 않고, 남은 코요테 타임으로 점프가 발사 속도를 덮어쓰지 않게 비운다
        public void LaunchBySpring(float height)
        {
            Velocity = new Vector2(Velocity.x, Mathf.Sqrt(2f * _settings.RiseGravity * height));
            State = MovementState.Airborne;
            _coyoteTimer = 0f;
            _canCutJump = false;
        }

        public void ApplyMoveResult(MoveResult result)
        {
            if (State == MovementState.GroundPoundFall && result.IsGrounded)
            {
                State = MovementState.GroundPoundLand;
                Velocity = Vector2.zero;
                _stateTimer = _settings.groundPoundLandTime;
                return;
            }
            var velocity = Velocity;
            if ((result.HitWallRight && velocity.x > 0f) || (result.HitWallLeft && velocity.x < 0f))
            {
                velocity.x = 0f;
            }
            // 천장을 먼저 본다. 머리 위가 바로 막혀 못 뛰었으면 아래 착지 확인에서 그대로 땅에 선다
            if (result.HitCeiling && velocity.y > 0f)
            {
                velocity.y = 0f;
            }
            var landed = State == MovementState.Airborne && result.IsGrounded && velocity.y <= 0f;
            if (landed)
            {
                State = MovementState.Grounded;
                velocity.y = 0f;
            }
            else if (State == MovementState.Grounded && !result.IsGrounded)
            {
                // 걸어서 땅을 벗어났을 때만 온다. 뛸 때는 CalculateStep에서 이미 공중 상태가 됐다
                State = MovementState.Airborne;
                _coyoteTimer = _settings.coyoteTime;
            }
            Velocity = velocity;
            // 착지한 스텝에 바로 뛴다(설계 PlayerMovement 테스트 10). 다음 스텝으로 미루면 누른 지 0.1초가 되어 버퍼 경계에 걸린다
            if (landed && _jumpBufferTimer > 0f)
            {
                StartJump();
                // 착지 전에 이미 뗐으면 바로 끊는다. 다음 스텝으로 미루면 그 스텝에 다시 눌렀을 때 끊기가 빠진다(Codex 리뷰)
                CutJumpIfReleased();
            }
        }

        // 설계 7.6: 공중에서 아래를 누르면 멈췄다가 고정 속도로 떨어진다. 착지 경직이 끝난 스텝은 일반 땅 상태로 진행해
        // 그 스텝에 점프 버퍼까지 확인한다
        void UpdateGroundPound(bool downPressed)
        {
            if (State == MovementState.Airborne && downPressed)
            {
                State = MovementState.GroundPoundHover;
                Velocity = Vector2.zero;
                _stateTimer = _settings.groundPoundHoverTime;
            }
            else if (State == MovementState.GroundPoundHover && _stateTimer <= 0f)
            {
                State = MovementState.GroundPoundFall;
                Velocity = new Vector2(0f, -_settings.groundPoundFallSpeed);
            }
            else if (State == MovementState.GroundPoundLand && _stateTimer <= 0f)
            {
                State = MovementState.Grounded;
            }
        }

        // 설계 7.3: 점프하면 버퍼와 코요테 타임을 비운다
        void StartJump()
        {
            Velocity = new Vector2(Velocity.x, _settings.JumpSpeed);
            State = MovementState.Airborne;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _canCutJump = true;
        }

        // 설계 7.3: 점프로 올라가는 동안 버튼이 떨어져 있으면(중간에 뗐거나, 버퍼 점프가 시작될 때 이미 뗀 상태)
        // 세로 속도를 한 번만 줄인다. 꼭대기를 지났으면 줄일 게 없다
        void CutJumpIfReleased()
        {
            if (!_canCutJump || _jumpHeld)
            {
                return;
            }
            _canCutJump = false;
            if (Velocity.y > 0f)
            {
                Velocity = new Vector2(Velocity.x, Velocity.y * _settings.jumpCutMultiplier);
            }
        }

        // 설계 7.2
        float CalculateHorizontalSpeed(PlayerIntent intent, bool grounded, float dt)
        {
            var vx = Velocity.x;
            var deceleration = _settings.Deceleration;
            if (intent.MoveX == 0)
            {
                var drag = grounded ? 1f : _settings.airDrag;
                return Mathf.MoveTowards(vx, 0f, deceleration * drag * dt);
            }
            var control = grounded ? 1f : _settings.airControl;
            if (vx * intent.MoveX < 0f)
            {
                // 반대 방향은 빨리 줄이되 이번 스텝은 0에서 멈추고, 다음 스텝부터 반대쪽으로 빨라진다
                return Mathf.MoveTowards(vx, 0f, deceleration * _settings.turnMultiplier * control * dt);
            }
            var maxSpeed = intent.DashHeld ? _settings.dashMaxSpeed : _settings.walkMaxSpeed;
            var target = intent.MoveX * maxSpeed;
            if (Mathf.Abs(vx) > maxSpeed)
            {
                // 최고 속도보다 빠르면(대시를 뗌) 땅에서는 줄이고, 공중에서는 그대로 둔다
                return grounded ? Mathf.MoveTowards(vx, target, deceleration * dt) : vx;
            }
            return Mathf.MoveTowards(vx, target, _settings.Acceleration * control * dt);
        }

        // 설계 7.3 중 중력·최대 낙하 속도
        float CalculateVerticalSpeed(bool grounded, float dt)
        {
            if (grounded)
            {
                return 0f; // 땅에서는 중력을 쓰지 않는다. 경사에 서 있어도 미끄러지지 않는 이유다
            }
            var vy = Velocity.y;
            var gravity = vy >= 0f ? _settings.RiseGravity : _settings.RiseGravity * _settings.fallGravityMultiplier;
            return Mathf.Max(vy - gravity * dt, -_settings.maxFallSpeed);
        }
    }
}
