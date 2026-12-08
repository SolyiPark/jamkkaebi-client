namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 첫 도깨비를 홈에 세우기까지 이끄는 필수 흐름의 단계. 순서가 곧 진행도다.
    /// </summary>
    /// <remarks>
    /// 단계는 저장하지 않고 작업대 상태와 <see cref="TutorialRecord"/>에서 <see cref="TutorialProgress.Decide"/>로 계산한다.
    /// 상자 연출의 「유물 정화하러 가기」나 미니게임 한 판처럼 화면 위치가 다른 장면은 같은 단계 안에서 안내할 곳만 바꾼다.
    /// </remarks>
    public enum TutorialStep
    {
        Greeting = 0,        // 첫 인사(세계관 한두 줄)
        OpenBox = 1,         // 홈의 상자 아이콘으로 첫 유물 얻기
        Purify = 2,          // 첫 유물을 세 페이즈까지 정화하기
        PlaceSpirit = 3,     // 깨어난 도깨비를 홈에 세우기
        TalkToSpirit = 4,    // 세운 도깨비에게 말 걸기
        CollectionIntro = 5, // 도감에 모인다고 알려 주기
        Done = 6             // 끝났거나 이미 진행한 계정이라 안내하지 않음
    }
}
