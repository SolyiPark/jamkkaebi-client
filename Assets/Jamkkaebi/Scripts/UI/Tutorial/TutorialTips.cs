using System;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 지금 화면에서 처음 마주친 상황이 있으면 띄울 탭 상황 팁을 고른다. 셸의 안내(<see cref="TutorialGuide"/>)가 매 프레임 묻는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>팁은 그 화면을 처음 볼 때의 짧은 설명이라 필수 안내보다 먼저 띄운다. 읽고 누르면 필수 안내가 이어진다.</item>
    /// <item>유물·건물 배치와 연속 성공 일수는 첫 도깨비까지의 흐름과 상관없어, 필수 안내를 마친 뒤에만 띄운다.</item>
    /// <item>본 팁은 건너뛴다. 한 화면에 여러 팁이 맞으면 아래 순서로 하나씩 띄운다.</item>
    /// <item>
    /// 정성 설명은 미니게임의 정성 보너스 팁에 붙어 있다. 그 팁을 못 본 채 정화에 성공하면, 성공 화면이 가진 정성을 다 세어 올린 뒤
    /// 정성 알약을 가리키며 따로 띄운다. 성공 화면은 작업대가 바쁜 때지만 이 팁만은 띄운다.
    /// </item>
    /// </list>
    /// </remarks>
    public static class TutorialTips
    {
        /// <summary>지금 띄울 팁. 없으면 null.</summary>
        /// <param name="scene">지금 화면 상태.</param>
        /// <param name="flowFinished">필수 안내를 마쳤는지.</param>
        /// <param name="seen">이미 본 팁인지.</param>
        /// <exception cref="ArgumentNullException">scene이나 seen이 null인 경우.</exception>
        public static TutorialTip? Next(TutorialScene scene, bool flowFinished, Func<TutorialTip, bool> seen)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (seen == null) throw new ArgumentNullException(nameof(seen));
            if (!scene.Ready) return null;

            switch (scene.Tab)
            {
                case TutorialTab.Workbench:
                    if (scene.SuccessJeongseongShown)
                        return seen(TutorialTip.MinigameBonus) ? null : Unseen(TutorialTip.Jeongseong, seen);
                    if (scene.WorkbenchBusy) return null;
                    if (scene.WorkbenchPage == WorkbenchScreenController.Page.SpiritDetail && scene.SpiritPageReady)
                        return Unseen(TutorialTip.SpiritCare, seen);
                    if (scene.WorkbenchPage == WorkbenchScreenController.Page.Home && scene.WorkbenchFull)
                        return Unseen(TutorialTip.WorkbenchFull, seen);
                    return null;
                case TutorialTab.Home:
                    if (scene.GachaChoicesOpen) return Unseen(TutorialTip.GachaChoices, seen);
                    if (!flowFinished) return null;
                    // 배치 서랍이 목록을 다시 받는 동안은 비었거나 지난 서랍이라 기다린다.
                    if (scene.ArrangeActive && !scene.ArrangeSpiritMode)
                        return scene.ArrangeLoading ? null : Unseen(TutorialTip.HomeArrange, seen);
                    bool calm = !scene.GachaOpen && !scene.ArrangeActive && !scene.SpiritDetailOpen;
                    return calm && scene.StreakVisible ? Unseen(TutorialTip.SuccessStreak, seen) : null;
                case TutorialTab.Collection:
                    return scene.CollectionRelicOpen ? Unseen(TutorialTip.CollectionRelic, seen) : null;
                case TutorialTab.Friends:
                    if (scene.FriendVisitOpen) return Unseen(TutorialTip.FriendVisit, seen);
                    return scene.FriendsListOpen ? Unseen(TutorialTip.FriendsList, seen) : null;
                default:
                    return null;
            }
        }

        private static TutorialTip? Unseen(TutorialTip tip, Func<TutorialTip, bool> seen) => seen(tip) ? (TutorialTip?)null : tip;
    }
}
