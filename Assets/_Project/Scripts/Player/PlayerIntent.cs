namespace Game
{
    // 물리 스텝 한 번 동안의 입력 묶음. PlayerMovement는 키보드인지 게임패드인지 모르고 이것만 본다.
    // Pressed는 "지난번 꺼낸 뒤로 눌린 적이 있다", Held는 "지금 누르고 있다"
    public struct PlayerIntent
    {
        public int MoveX; // -1, 0, 1
        public bool JumpPressed, JumpHeld, FireHeld, DashHeld, DownPressed;
    }
}
