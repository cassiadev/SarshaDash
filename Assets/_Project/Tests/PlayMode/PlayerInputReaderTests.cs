using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    // 실제 바인딩 파일(GameControls)을 읽어 키보드·게임패드 입력이 PlayerIntent로 바뀌는지 확인한다.
    // 바인딩 경로를 잘못 적으면 여기서 걸린다
    public class PlayerInputReaderTests : InputTestFixture
    {
        Keyboard _keyboard;
        Gamepad _gamepad;
        InputActionAsset _controls;
        PlayerInputReader _reader;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _controls = InputActionAsset.FromJson(File.ReadAllText("Assets/_Project/Settings/GameControls.inputactions"));
            _reader = CreateReader(_controls);
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_reader.gameObject);
            Object.DestroyImmediate(_controls);
            base.TearDown();
        }

        [Test]
        public void JumpPress_IsReportedOnceUntilConsumed()
        {
            Press(_keyboard.zKey);
            var first = _reader.ConsumeIntent();
            Assert.That(first.JumpPressed, Is.True);
            Assert.That(first.JumpHeld, Is.True);
            var second = _reader.ConsumeIntent();
            Assert.That(second.JumpPressed, Is.False);
            Assert.That(second.JumpHeld, Is.True);
        }

        [Test] // 점프 버퍼 규칙의 입력 쪽: 눌렀다 뗀 기록이 남아야 낮은 점프가 나간다
        public void JumpPressedAndReleasedBeforeConsume_IsPressedButNotHeld()
        {
            PressAndRelease(_keyboard.zKey);
            var intent = _reader.ConsumeIntent();
            Assert.That(intent.JumpPressed, Is.True);
            Assert.That(intent.JumpHeld, Is.False);
        }

        [Test]
        public void ArrowLayout_MovesAndFires()
        {
            Press(_keyboard.leftArrowKey);
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(-1));
            Release(_keyboard.leftArrowKey);
            Press(_keyboard.rightArrowKey);
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(1));
            Release(_keyboard.rightArrowKey);
            Press(_keyboard.xKey);
            Assert.That(_reader.ConsumeIntent().FireHeld, Is.True);
        }

        [Test]
        public void WasdLayout_MapsToSameIntents()
        {
            Press(_keyboard.aKey);
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(-1));
            Release(_keyboard.aKey);
            Press(_keyboard.dKey);
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(1));
            Release(_keyboard.dKey);
            PressAndRelease(_keyboard.jKey);
            Assert.That(_reader.ConsumeIntent().JumpPressed, Is.True);
            Press(_keyboard.kKey);
            Assert.That(_reader.ConsumeIntent().FireHeld, Is.True);
            Release(_keyboard.kKey);
            PressAndRelease(_keyboard.sKey);
            Assert.That(_reader.ConsumeIntent().DownPressed, Is.True);
            Press(_keyboard.leftShiftKey);
            Assert.That(_reader.ConsumeIntent().DashHeld, Is.True);
        }

        // 0.3·0.7은 기준 0.5에서 일부러 멀리 잡았다. 스틱에는 기본 데드존 보정이 붙어 0.5 근처 값은 조금 달라진다
        [Test]
        public void Stick_CountsAsPressedFromHalfTilt()
        {
            Set(_gamepad.leftStick, new Vector2(0.3f, 0f));
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(0));
            Set(_gamepad.leftStick, new Vector2(0.7f, 0f));
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(1));
            Set(_gamepad.leftStick, new Vector2(-0.7f, 0f));
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(-1));
            Set(_gamepad.leftStick, new Vector2(0f, -0.7f));
            Assert.That(_reader.ConsumeIntent().DownPressed, Is.True);
        }

        [Test]
        public void GamepadButtons_MapToJumpFireDash()
        {
            PressAndRelease(_gamepad.buttonSouth);
            Assert.That(_reader.ConsumeIntent().JumpPressed, Is.True);
            Press(_gamepad.buttonWest);
            Assert.That(_reader.ConsumeIntent().FireHeld, Is.True);
            Release(_gamepad.buttonWest);
            Press(_gamepad.rightShoulder);
            Assert.That(_reader.ConsumeIntent().DashHeld, Is.True);
            Release(_gamepad.rightShoulder);
            Press(_gamepad.dpad.left);
            Assert.That(_reader.ConsumeIntent().MoveX, Is.EqualTo(-1));
        }

        [Test]
        public void DownPress_IsReportedOnce()
        {
            Press(_keyboard.downArrowKey);
            Assert.That(_reader.ConsumeIntent().DownPressed, Is.True);
            Assert.That(_reader.ConsumeIntent().DownPressed, Is.False);
        }

        [Test] // 꺼져 있는 동안(처음 켜기 전 포함) 눌러 둔 버튼도 켠 뒤 Held로 보인다. 새로 누른 것(Pressed)으로는 치지 않는다
        public void ButtonsPressedWhileDisabled_AreHeldButNotPressedAfterEnable()
        {
            _reader.enabled = false;
            Press(_keyboard.zKey);
            Press(_keyboard.xKey);
            Press(_keyboard.leftShiftKey);
            Press(_keyboard.downArrowKey);
            _reader.enabled = true;
            InputSystem.Update(); // 켠 뒤 첫 입력 갱신. 여기서 예전 눌림이 새 눌림으로 바뀌면 안 된다
            var intent = _reader.ConsumeIntent();
            Assert.That(intent.FireHeld, Is.True);
            Assert.That(intent.DashHeld, Is.True);
            Assert.That(intent.JumpHeld, Is.True);
            Assert.That(intent.JumpPressed, Is.False);
            Assert.That(intent.DownPressed, Is.False);
        }

        [Test] // 누른 채로 껐다 켜도 Held가 이어진다. 껐을 때 지운 점프 눌림은 되살아나지 않는다
        public void ButtonsHeldThroughReenable_StayHeldWithoutNewPress()
        {
            Press(_keyboard.zKey);
            Press(_keyboard.xKey);
            Press(_keyboard.leftShiftKey);
            _reader.enabled = false;
            _reader.enabled = true;
            InputSystem.Update();
            var intent = _reader.ConsumeIntent();
            Assert.That(intent.JumpHeld, Is.True);
            Assert.That(intent.FireHeld, Is.True);
            Assert.That(intent.DashHeld, Is.True);
            Assert.That(intent.JumpPressed, Is.False);
        }

        [Test] // 설계 6.5: 연결이 비어 있으면 에러 로그를 남기고 꺼진다
        public void MissingControls_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex("Controls"));
            var reader = CreateReader(null);
            Assert.That(reader.enabled, Is.False);
            Assert.That(reader.ConsumeIntent().MoveX, Is.EqualTo(0));
            Object.DestroyImmediate(reader.gameObject);
        }

        // 비활성 상태에서 설정한 뒤 켠다. OnEnable의 연결 검사가 설정보다 먼저 돌지 않게 하기 위해서다
        static PlayerInputReader CreateReader(InputActionAsset controls)
        {
            var body = new GameObject("Input");
            body.SetActive(false);
            var reader = body.AddComponent<PlayerInputReader>();
            reader.Configure(controls);
            body.SetActive(true);
            return reader;
        }
    }
}
