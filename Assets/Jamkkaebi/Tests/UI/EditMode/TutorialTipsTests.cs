using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>탭 상황 팁 규칙(<see cref="TutorialTips.Next"/>)이 화면마다 맞는 팁을 한 번씩 고르는지 확인한다.</summary>
    public sealed class TutorialTipsTests
    {
        private readonly HashSet<TutorialTip> _seen = new HashSet<TutorialTip>();

        private TutorialTip? Next(TutorialScene scene, bool flowFinished = false) =>
            TutorialTips.Next(scene, flowFinished, _seen.Contains);

        private static TutorialScene On(TutorialTab tab) => new TutorialScene { Ready = true, Tab = tab };

        [SetUp]
        public void SetUp() => _seen.Clear();

        [Test]
        public void NothingUntilTheShellIsReady()
        {
            TutorialScene scene = On(TutorialTab.Friends);
            scene.FriendsListOpen = true;
            scene.Ready = false;
            Assert.That(Next(scene), Is.Null);
        }

        [Test]
        public void SuccessScreenExplainsJeongseongUnlessTheBonusTipDid()
        {
            TutorialScene scene = On(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.Result;
            scene.WorkbenchBusy = true;
            Assert.That(Next(scene), Is.Null, "세어 올리는 중에는 기다린다");
            scene.SuccessJeongseongShown = true;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.Jeongseong), "성공 화면은 바쁜 때여도 정성 설명은 띄운다");
            _seen.Add(TutorialTip.Jeongseong);
            Assert.That(Next(scene), Is.Null, "한 번만");

            _seen.Clear();
            _seen.Add(TutorialTip.MinigameBonus);
            Assert.That(Next(scene), Is.Null, "미니게임 보너스 팁에서 이미 설명했다");
        }

        [Test]
        public void SpiritDetailExplainsCareOnceItIsDrawn()
        {
            TutorialScene scene = On(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.SpiritDetail;
            Assert.That(Next(scene), Is.Null, "받는 중에는 기다린다");
            scene.SpiritPageReady = true;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.SpiritCare));
            scene.WorkbenchBusy = true;
            Assert.That(Next(scene), Is.Null, "난이도 고르기 같은 창이 뜨면 기다린다");
        }

        [Test]
        public void FullWorkbenchIsExplainedOnItsHome()
        {
            TutorialScene scene = On(TutorialTab.Workbench);
            scene.WorkbenchFull = true;
            scene.WorkbenchPage = WorkbenchScreenController.Page.RelicDetail;
            Assert.That(Next(scene), Is.Null, "작업대 홈에서만 말한다");
            scene.WorkbenchPage = WorkbenchScreenController.Page.Home;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.WorkbenchFull));
        }

        [Test]
        public void GachaChoicesAreExplainedEvenDuringTheFlow()
        {
            TutorialScene scene = On(TutorialTab.Home);
            scene.GachaOpen = true;
            scene.GachaChoicesOpen = true;
            Assert.That(Next(scene, flowFinished: false), Is.EqualTo(TutorialTip.GachaChoices));
        }

        [Test]
        public void ArrangeAndStreakWaitUntilTheFlowIsFinished()
        {
            TutorialScene arrange = On(TutorialTab.Home);
            arrange.ArrangeActive = true;
            Assert.That(Next(arrange, flowFinished: false), Is.Null);
            Assert.That(Next(arrange, flowFinished: true), Is.EqualTo(TutorialTip.HomeArrange));
            arrange.ArrangeLoading = true;
            Assert.That(Next(arrange, flowFinished: true), Is.Null, "서랍이 목록을 다시 받는 동안은 기다린다");
            arrange.ArrangeLoading = false;
            arrange.ArrangeSpiritMode = true;
            Assert.That(Next(arrange, flowFinished: true), Is.Null, "도깨비 배치는 필수 안내가 이끈다");

            TutorialScene streak = On(TutorialTab.Home);
            streak.StreakVisible = true;
            Assert.That(Next(streak, flowFinished: false), Is.Null);
            Assert.That(Next(streak, flowFinished: true), Is.EqualTo(TutorialTip.SuccessStreak));
            streak.SpiritDetailOpen = true;
            Assert.That(Next(streak, flowFinished: true), Is.Null, "다른 창이 떠 있으면 기다린다");
        }

        [Test]
        public void CollectionRelicPageIsExplained()
        {
            TutorialScene scene = On(TutorialTab.Collection);
            Assert.That(Next(scene), Is.Null);
            scene.CollectionRelicOpen = true;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.CollectionRelic));
        }

        [Test]
        public void FriendsListThenVisit()
        {
            TutorialScene scene = On(TutorialTab.Friends);
            scene.FriendsListOpen = true;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.FriendsList));
            scene.FriendsListOpen = false;
            scene.FriendVisitOpen = true;
            Assert.That(Next(scene), Is.EqualTo(TutorialTip.FriendVisit));
        }

        [Test]
        public void SeenTipsAreSkipped()
        {
            TutorialScene scene = On(TutorialTab.Friends);
            scene.FriendsListOpen = true;
            _seen.Add(TutorialTip.FriendsList);
            Assert.That(Next(scene), Is.Null);
        }

        [Test]
        public void TipsBelongToTheTabOnScreen()
        {
            // 친구 탭이 남겨 둔 화면 상태가 있어도, 지금 보이는 탭이 홈이면 친구 팁을 말하지 않는다.
            TutorialScene scene = On(TutorialTab.Home);
            scene.FriendsListOpen = true;
            scene.CollectionRelicOpen = true;
            scene.SpiritPageReady = true;
            Assert.That(Next(scene, flowFinished: true), Is.Null);
        }

        [Test]
        public void EveryTabTipHasText()
        {
            foreach (TutorialTip tip in new[]
                     {
                         TutorialTip.SpiritCare, TutorialTip.WorkbenchFull, TutorialTip.GachaChoices, TutorialTip.HomeArrange,
                         TutorialTip.CollectionRelic, TutorialTip.FriendsList, TutorialTip.FriendVisit, TutorialTip.SuccessStreak
                     })
                Assert.That(TutorialText.Tip(tip), Is.Not.Null.And.Not.Empty, tip + "의 글");
        }
    }
}
