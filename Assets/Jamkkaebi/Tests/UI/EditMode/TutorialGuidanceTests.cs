using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>튜토리얼이 단계와 화면 상태로 가리킬 곳과 글을 정하는지 확인한다.</summary>
    public sealed class TutorialGuidanceTests
    {
        private static TutorialScene Scene(TutorialTab tab) => new TutorialScene { Ready = true, Tab = tab };

        private static TutorialFocus FocusOf(TutorialStep step, TutorialScene scene, int phases = 0) =>
            TutorialGuidance.For(step, scene, phases).Focus;

        [Test]
        public void NullSceneIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => TutorialGuidance.For(TutorialStep.Greeting, null, 0));
        }

        [Test]
        public void NothingIsShownUntilTheShellIsReady()
        {
            var scene = Scene(TutorialTab.Home);
            scene.Ready = false;
            Assert.That(TutorialGuidance.For(TutorialStep.Greeting, scene, 0), Is.EqualTo(TutorialGuidance.Nothing));
        }

        [Test]
        public void DoneShowsNothing()
        {
            Assert.That(FocusOf(TutorialStep.Done, Scene(TutorialTab.Home)), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void NothingHasNoMessage()
        {
            var guidance = new TutorialGuidance(TutorialFocus.None, "무시되는 글");
            Assert.That(guidance.Message, Is.Null);
            Assert.That(guidance, Is.EqualTo(TutorialGuidance.Nothing));
        }

        [Test]
        public void GreetingIsSaidOnACalmHome()
        {
            TutorialGuidance guidance = TutorialGuidance.For(TutorialStep.Greeting, Scene(TutorialTab.Home), 0);
            Assert.That(guidance.Focus, Is.EqualTo(TutorialFocus.Greeting));
            Assert.That(guidance.IsSay, Is.True, "첫 인사는 구멍 없이 말하고 화면을 누르면 넘어간다");
            Assert.That(guidance.Message, Is.EqualTo(TutorialText.Greeting));
        }

        [Test]
        public void GreetingWaitsWhileTheGachaIsOpen()
        {
            var scene = Scene(TutorialTab.Home);
            scene.GachaOpen = true;
            Assert.That(FocusOf(TutorialStep.Greeting, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void OpenBoxPointsAtTheGachaIconOnHome()
        {
            TutorialGuidance guidance = TutorialGuidance.For(TutorialStep.OpenBox, Scene(TutorialTab.Home), 0);
            Assert.That(guidance.Focus, Is.EqualTo(TutorialFocus.GachaIcon));
            Assert.That(guidance.IsSay, Is.False);
            Assert.That(guidance.Message, Is.EqualTo(TutorialText.OpenBox));
        }

        [TestCase(TutorialTab.Workbench)]
        [TestCase(TutorialTab.Collection)]
        [TestCase(TutorialTab.Friends)]
        public void OpenBoxLeadsHomeFromOtherTabs(TutorialTab tab)
        {
            Assert.That(FocusOf(TutorialStep.OpenBox, Scene(tab)), Is.EqualTo(TutorialFocus.HomeTab));
        }

        [Test]
        public void OpenBoxDoesNotInterruptTheReveal()
        {
            var scene = Scene(TutorialTab.Home);
            scene.GachaOpen = true;
            Assert.That(FocusOf(TutorialStep.OpenBox, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void OpenBoxWaitsWhileTheWorkbenchPlays()
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.Playing;
            Assert.That(FocusOf(TutorialStep.OpenBox, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void PurifyPointsAtTheRevealButtonOnceTheResultIsShown()
        {
            var scene = Scene(TutorialTab.Home);
            scene.GachaOpen = true;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.None), "결과가 뜨기 전에는 연출을 막지 않는다");
            scene.GachaPurifyReady = true;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.GachaPurify));
        }

        [TestCase(TutorialTab.Home)]
        [TestCase(TutorialTab.Collection)]
        [TestCase(TutorialTab.Friends)]
        public void PurifyLeadsToTheWorkbench(TutorialTab tab)
        {
            Assert.That(FocusOf(TutorialStep.Purify, Scene(tab)), Is.EqualTo(TutorialFocus.WorkbenchTab));
        }

        [Test]
        public void PurifyPointsAtTheSlotOnTheWorkbenchHome()
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.Home;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.WorkbenchSlot));
            scene.WorkbenchSheetOpen = true;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.None), "펼친 목록 시트가 슬롯을 덮으면 접을 때까지 띄우지 않는다");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void PurifyPointsAtThePurifyButtonWithTheCount(int phases)
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.RelicDetail;
            scene.PurifyReady = true;
            TutorialGuidance guidance = TutorialGuidance.For(TutorialStep.Purify, scene, phases);
            Assert.That(guidance.Focus, Is.EqualTo(TutorialFocus.PurifyButton));
            Assert.That(guidance.Message, Does.Contain($"({phases}/{TutorialText.PhasesToAwaken})"));
        }

        [Test]
        public void PurifyCountIsClamped()
        {
            Assert.That(TutorialText.Purify(-1), Does.Contain($"(0/{TutorialText.PhasesToAwaken})"));
            Assert.That(TutorialText.Purify(9), Does.Contain($"({TutorialText.PhasesToAwaken - 1}/{TutorialText.PhasesToAwaken})"));
        }

        [TestCase(WorkbenchScreenController.Page.Playing)]
        [TestCase(WorkbenchScreenController.Page.Result)]
        [TestCase(WorkbenchScreenController.Page.ReportRetry)]
        [TestCase(WorkbenchScreenController.Page.BuildingNotice)]
        public void PurifyLetsTheWorkbenchLeadDuringPlay(WorkbenchScreenController.Page page)
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = page;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void PurifyWaitsWhileTheWorkbenchIsBusy()
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.RelicDetail;
            scene.PurifyReady = true;
            scene.WorkbenchBusy = true;
            Assert.That(FocusOf(TutorialStep.Purify, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void PlaceSpiritLeadsHomeAfterTheAwakening()
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.SpiritDetail;
            TutorialGuidance guidance = TutorialGuidance.For(TutorialStep.PlaceSpirit, scene, 0);
            Assert.That(guidance.Focus, Is.EqualTo(TutorialFocus.HomeTab));
            Assert.That(guidance.Message, Is.EqualTo(TutorialText.GoHomeToPlace));
        }

        [Test]
        public void PlaceSpiritWaitsForTheSuccessScreen()
        {
            var scene = Scene(TutorialTab.Workbench);
            scene.WorkbenchPage = WorkbenchScreenController.Page.RelicDetail;
            scene.WorkbenchBusy = true;
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void PlaceSpiritWalksThroughTheArrangeMode()
        {
            var scene = Scene(TutorialTab.Home);
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.SpiritArrangeIcon));

            scene.ArrangeActive = true;
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.ArrangeExit),
                "건물·유물 배치로 들어왔으면 나갔다가 도깨비 배치로 다시 들어온다");

            scene.ArrangeSpiritMode = true;
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.ArrangeDrawer));

            scene.ArrangeDrawerOpen = true;
            scene.HasUnplacedSpiritCard = true;
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.SpiritCard));

            scene.HasUnplacedSpiritCard = false;
            TutorialGuidance exit = TutorialGuidance.For(TutorialStep.PlaceSpirit, scene, 0);
            Assert.That(exit.Focus, Is.EqualTo(TutorialFocus.ArrangeExit));
            Assert.That(exit.Message, Is.EqualTo(TutorialText.ArrangeExit));
        }

        [Test]
        public void PlaceSpiritWaitsWhileAnotherWindowIsOpen()
        {
            var scene = Scene(TutorialTab.Home);
            scene.SpiritDetailOpen = true;
            Assert.That(FocusOf(TutorialStep.PlaceSpirit, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void TalkToSpiritPointsAtTheSpiritThenAskStatus()
        {
            var scene = Scene(TutorialTab.Home);
            Assert.That(FocusOf(TutorialStep.TalkToSpirit, scene), Is.EqualTo(TutorialFocus.PlacedSpirit));

            scene.SpiritDetailOpen = true;
            Assert.That(FocusOf(TutorialStep.TalkToSpirit, scene), Is.EqualTo(TutorialFocus.None), "상세가 다 뜨기 전에는 기다린다");

            scene.AskStatusReady = true;
            Assert.That(FocusOf(TutorialStep.TalkToSpirit, scene), Is.EqualTo(TutorialFocus.AskStatus));
        }

        [Test]
        public void TalkToSpiritLeavesTheArrangeModeFirst()
        {
            var scene = Scene(TutorialTab.Home);
            scene.ArrangeActive = true;
            scene.ArrangeSpiritMode = true;
            Assert.That(FocusOf(TutorialStep.TalkToSpirit, scene), Is.EqualTo(TutorialFocus.ArrangeExit));
        }

        [TestCase(TutorialTab.Workbench)]
        [TestCase(TutorialTab.Friends)]
        public void TalkToSpiritLeadsHome(TutorialTab tab)
        {
            Assert.That(FocusOf(TutorialStep.TalkToSpirit, Scene(tab)), Is.EqualTo(TutorialFocus.HomeTab));
        }

        [Test]
        public void CollectionIntroPointsAtTheCollectionTabThenSaysGoodbye()
        {
            Assert.That(FocusOf(TutorialStep.CollectionIntro, Scene(TutorialTab.Home)), Is.EqualTo(TutorialFocus.CollectionTab));

            TutorialGuidance closing = TutorialGuidance.For(TutorialStep.CollectionIntro, Scene(TutorialTab.Collection), 0);
            Assert.That(closing.Focus, Is.EqualTo(TutorialFocus.Closing));
            Assert.That(closing.IsSay, Is.True);
            Assert.That(closing.Message, Is.EqualTo(TutorialText.Closing));
        }

        [Test]
        public void CollectionIntroWaitsUntilTheDetailIsClosed()
        {
            var scene = Scene(TutorialTab.Home);
            scene.SpiritDetailOpen = true;
            Assert.That(FocusOf(TutorialStep.CollectionIntro, scene), Is.EqualTo(TutorialFocus.None));
        }

        [Test]
        public void SameGuidanceIsEqual()
        {
            var a = new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeForBox);
            var b = new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeForBox);
            Assert.That(a == b, Is.True);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
            Assert.That(a != new TutorialGuidance(TutorialFocus.HomeTab, TutorialText.GoHomeToPlace), Is.True);
        }

        [Test]
        public void PurifyCountFollowsTheRelicOnScreen()
        {
            // 첫 칸(7)은 아직 정화 전이고 다른 칸(9)은 두 번 정화했다.
            var phases = new Dictionary<int, int> { [7] = 0, [9] = 2 };
            Assert.That(TutorialGuide.PurifiedPhases(phases, 0, 7), Is.EqualTo(0), "상세가 없으면 강조하는 첫 칸의 횟수");
            Assert.That(TutorialGuide.PurifiedPhases(phases, 7, 7), Is.EqualTo(0), "첫 칸 상세는 다른 칸의 횟수를 보이지 않는다");
            Assert.That(TutorialGuide.PurifiedPhases(phases, 9, 7), Is.EqualTo(2), "다른 칸 상세는 그 유물의 횟수");
            Assert.That(TutorialGuide.PurifiedPhases(phases, 5, 7), Is.EqualTo(0), "칸에 없는 유물은 0");
            Assert.That(TutorialGuide.PurifiedPhases(new Dictionary<int, int>(), 0, 0), Is.EqualTo(0));
        }
    }
}
