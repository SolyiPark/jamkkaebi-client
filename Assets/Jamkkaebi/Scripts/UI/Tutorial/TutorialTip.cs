namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 처음 마주칠 때 한 번 띄우는 상황 팁. 본 팁은 계정 기록(<see cref="TutorialRecord"/>)에 남는다.
    /// </summary>
    /// <remarks>이름이 저장 키에 들어간다. 이름을 바꾸면 이미 본 팁을 다시 보인다.</remarks>
    public enum TutorialTip
    {
        MinigameScout,    // 정찰 도구로 숫자를 처음 봄
        MinigameDamage,   // 위협을 건드려 손상도가 처음 오름
        MinigameShape,    // 형상 조각을 처음 찾음
        MinigameHelper,   // 도움 타일을 처음 깸
        MinigameBonus,    // 정성 보너스 타일을 처음 깸
        MinigameToolsLow, // 파괴 도구가 얼마 남지 않음
        SpiritCare,       // 작업대에서 깨어난 도깨비 상세를 처음 봄(선명도·관리 정화)
        WorkbenchFull,    // 작업대 칸이 모두 찬 채로 작업대 홈을 봄
        GachaChoices,     // 홈의 상자 고르기 창(선물 열기·상자 구매)을 처음 봄
        HomeArrange,      // 필수 안내를 마친 뒤 유물·건물 배치 모드에 처음 들어감
        CollectionRelic,  // 도감에서 복원한 유물 상세를 처음 봄
        FriendsList,      // 친구 탭을 처음 봄
        FriendVisit,      // 친구의 홈에 처음 놀러 감
        SuccessStreak,    // 필수 안내를 마친 뒤 프로필 바의 연속 성공 일수를 처음 봄
        Jeongseong        // 정성 보너스 팁을 못 본 채 정화 성공 화면에서 가진 정성을 세어 올린 뒤(정성 설명)
    }
}
