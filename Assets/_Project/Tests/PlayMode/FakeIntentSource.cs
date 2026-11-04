namespace Game.Tests.PlayMode
{
    // 정해 둔 입력을 넘기는 가짜 입력(설계 11.1). 눌림(Pressed)은 진짜 입력처럼 한 번 넘기면 지운다
    public class FakeIntentSource : IPlayerIntentSource
    {
        public PlayerIntent Next;

        public PlayerIntent ConsumeIntent()
        {
            var intent = Next;
            Next.JumpPressed = false;
            Next.DownPressed = false;
            return intent;
        }
    }
}
