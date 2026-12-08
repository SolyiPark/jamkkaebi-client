namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>튜토리얼이 구분하는 셸 탭. 셸 탭 목록(MainTabs)의 ID에서 정한다(<see cref="TutorialTabs.Of"/>).</summary>
    public enum TutorialTab
    {
        Other = 0,      // 모르는 탭이거나 아직 아무 탭도 보이지 않음
        Home = 1,
        Workbench = 2,
        Collection = 3,
        Friends = 4
    }
}
