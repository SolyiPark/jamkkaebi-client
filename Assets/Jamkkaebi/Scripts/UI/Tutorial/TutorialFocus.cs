namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼이 지금 가리킬 곳. <see cref="TutorialGuidance.For"/>가 정하고, 셸의 안내(<see cref="TutorialGuide"/>)가 화면 자리로 바꾼다.
    /// </summary>
    public enum TutorialFocus
    {
        None = 0,              // 안내하지 않음(연출 중이거나 기다릴 때). 오버레이를 걷는다.
        Greeting = 1,          // 구멍 없이 첫 인사. 화면을 누르면 넘어간다.
        Closing = 2,           // 구멍 없이 마무리 인사(도감 탭에서). 화면을 누르면 끝난다.
        HomeTab = 3,           // 아래 바의 홈 탭
        WorkbenchTab = 4,      // 아래 바의 작업대 탭
        CollectionTab = 5,     // 아래 바의 도감 탭
        GachaIcon = 6,         // 홈의 상자 아이콘
        GachaPurify = 7,       // 상자 연출 결과의 「유물 정화하러 가기」
        WorkbenchSlot = 8,     // 작업대 홈의 정화 중인 유물
        PurifyButton = 9,      // 작업대 상세의 [유물 정화하기]
        SpiritArrangeIcon = 10, // 홈의 도깨비 배치 아이콘
        ArrangeDrawer = 11,    // 도깨비 배치 모드의 「도깨비」 탭(서랍 열기)
        SpiritCard = 12,       // 도깨비 배치 서랍의 아직 세우지 않은 도깨비 카드
        ArrangeExit = 13,      // 배치 모드 나가기
        PlacedSpirit = 14,     // 홈에 세운 도깨비
        AskStatus = 15         // 도깨비 상세의 [안부 묻기]
    }
}
