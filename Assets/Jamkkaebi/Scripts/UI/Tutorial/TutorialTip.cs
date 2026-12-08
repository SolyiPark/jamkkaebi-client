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
        MinigameToolsLow  // 파괴 도구가 얼마 남지 않음
    }
}
