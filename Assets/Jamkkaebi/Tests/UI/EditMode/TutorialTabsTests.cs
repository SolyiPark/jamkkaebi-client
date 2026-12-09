using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>탭 ID와 튜토리얼이 보는 탭 종류를 서로 바꾸는지 확인한다.</summary>
    public sealed class TutorialTabsTests
    {
        [TestCase(ShellNavigator.HomeTabId, TutorialTab.Home)]
        [TestCase(ShellNavigator.WorkbenchTabId, TutorialTab.Workbench)]
        [TestCase(TutorialTabs.CollectionTabId, TutorialTab.Collection)]
        [TestCase(TutorialTabs.FriendsTabId, TutorialTab.Friends)]
        public void TabIdsRoundTrip(string id, TutorialTab tab)
        {
            Assert.That(TutorialTabs.Of(id), Is.EqualTo(tab));
            Assert.That(TutorialTabs.IdOf(tab), Is.EqualTo(id));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Shop")]
        public void UnknownTabIsOther(string id)
        {
            Assert.That(TutorialTabs.Of(id), Is.EqualTo(TutorialTab.Other));
        }
    }
}
