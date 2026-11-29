using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    // Input System에서 입력을 읽어 PlayerIntent로 바꾼다(설계 5.3).
    // 점프·아래는 누른 순간을 모아 두었다가 ConsumeIntent 때 넘기고 비운다.
    // 화면 프레임과 물리 스텝은 따로 돌아서, 그 사이에 눌렀다 뗀 입력을 놓치지 않기 위해서다(설계 9장)
    public class PlayerInputReader : MonoBehaviour, IPlayerIntentSource
    {
        [SerializeField] InputActionAsset _controls;

        InputActionMap _map;
        InputAction _move, _jump, _fire, _dash, _down;
        bool _jumpPressed, _downPressed;

        public void Configure(InputActionAsset controls) => _controls = controls;

        void OnEnable()
        {
            if (_controls == null)
            {
                Debug.LogError($"{name}: PlayerInputReader의 Controls가 비어 있습니다.", this);
                enabled = false;
                return;
            }
            _map = _controls.FindActionMap("Player", throwIfNotFound: true);
            _move = _map.FindAction("Move", throwIfNotFound: true);
            _jump = _map.FindAction("Jump", throwIfNotFound: true);
            _fire = _map.FindAction("Fire", throwIfNotFound: true);
            _dash = _map.FindAction("Dash", throwIfNotFound: true);
            _down = _map.FindAction("Down", throwIfNotFound: true);
            _jump.performed += RecordJump;
            _down.performed += RecordDown;
            _map.Enable();
        }

        void OnDisable()
        {
            if (_map == null)
            {
                return;
            }
            _jump.performed -= RecordJump;
            _down.performed -= RecordDown;
            _map.Disable();
            _map = null;
            // 꺼져 있던 동안의 눌림이 다시 켰을 때 튀어나오지 않게 한다
            _jumpPressed = false;
            _downPressed = false;
        }

        public PlayerIntent ConsumeIntent()
        {
            if (_map == null)
            {
                return default;
            }
            var move = _move.ReadValue<float>();
            // 스틱은 기본 누름 기준(0.5) 이상 기울여야 움직임으로 친다. 키보드는 항상 -1이나 1이다.
            // 아래(Down)는 버튼 액션이라 이 기준을 저절로 쓰므로, 좌우도 같은 값을 읽어 둘이 어긋나지 않게 한다(설계 5.3)
            var pressPoint = InputSystem.settings.defaultButtonPressPoint;
            var intent = new PlayerIntent
            {
                MoveX = move >= pressPoint ? 1 : move <= -pressPoint ? -1 : 0,
                JumpPressed = _jumpPressed,
                JumpHeld = IsAnyControlPressed(_jump),
                FireHeld = IsAnyControlPressed(_fire),
                DashHeld = IsAnyControlPressed(_dash),
                DownPressed = _downPressed,
            };
            _jumpPressed = false;
            _downPressed = false;
            return intent;
        }

        // Held는 "지금 누르고 있다"라서 연결된 키·버튼의 현재 상태를 직접 읽는다.
        // 버튼 액션은 켠 뒤에 바뀐 입력만 알아서, 켜기 전부터 누르고 있던 버튼을 모르기 때문이다.
        // 눌림(Pressed)은 그대로 performed로만 받으므로, 누른 채 켜도 새로 누른 것으로 치지 않는다.
        // shortcut: 바인딩에 붙인 Interaction·Processor는 거치지 않는다. Jump·Fire·Dash 바인딩에 그런 설정을 붙이게 되면 다른 방법으로 바꾼다
        static bool IsAnyControlPressed(InputAction action)
        {
            var controls = action.controls;
            for (var i = 0; i < controls.Count; i++)
            {
                if (controls[i].IsPressed())
                {
                    return true;
                }
            }
            return false;
        }

        void RecordJump(InputAction.CallbackContext context) => _jumpPressed = true;

        void RecordDown(InputAction.CallbackContext context) => _downPressed = true;
    }
}
