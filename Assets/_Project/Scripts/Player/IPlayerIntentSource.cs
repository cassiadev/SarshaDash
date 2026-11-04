namespace Game
{
    // 입력을 넘겨주는 쪽. 테스트에서는 키보드 대신 정해 둔 입력을 넘기는 가짜로 바꿔 끼운다(설계 11.1)
    public interface IPlayerIntentSource
    {
        PlayerIntent ConsumeIntent();
    }
}
