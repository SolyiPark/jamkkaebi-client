using Jamkkaebi.Scripts.UI.Shell;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>셸 탭 ID와 <see cref="TutorialTab"/>을 잇는다.</summary>
    public static class TutorialTabs
    {
        /// <summary>도감 탭의 ID(MainTabs). 셸에는 홈·작업대 ID만 상수로 있다.</summary>
        public const string CollectionTabId = "Collection";

        /// <summary>친구 탭의 ID(MainTabs).</summary>
        public const string FriendsTabId = "Friends";

        /// <summary>탭 ID가 가리키는 탭. 모르는 ID면 <see cref="TutorialTab.Other"/>.</summary>
        public static TutorialTab Of(string tabId)
        {
            switch (tabId)
            {
                case ShellNavigator.HomeTabId: return TutorialTab.Home;
                case ShellNavigator.WorkbenchTabId: return TutorialTab.Workbench;
                case CollectionTabId: return TutorialTab.Collection;
                case FriendsTabId: return TutorialTab.Friends;
                default: return TutorialTab.Other;
            }
        }

        /// <summary>그 탭의 ID. <see cref="TutorialTab.Other"/>면 null.</summary>
        public static string IdOf(TutorialTab tab)
        {
            switch (tab)
            {
                case TutorialTab.Home: return ShellNavigator.HomeTabId;
                case TutorialTab.Workbench: return ShellNavigator.WorkbenchTabId;
                case TutorialTab.Collection: return CollectionTabId;
                case TutorialTab.Friends: return FriendsTabId;
                default: return null;
            }
        }
    }
}
