namespace Game
{
    // 캐릭터의 움직임 상태(설계 6.3). 내려찍기는 공중 정지(Hover) → 낙하(Fall) → 착지 경직(Land) 순서로 지나간다
    public enum MovementState { Grounded, Airborne, GroundPoundHover, GroundPoundFall, GroundPoundLand }
}
