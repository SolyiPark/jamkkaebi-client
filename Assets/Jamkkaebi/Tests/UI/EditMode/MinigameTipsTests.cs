using System;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Minigame;
using Jamkkaebi.Scripts.UI.Tutorial;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>미니게임 튜토리얼 팁을 처음 마주친 일에 맞춰 한 번씩 내주는지 확인한다.</summary>
    public sealed class MinigameTipsTests
    {
        private MemoryPreferenceStore _store;
        private TutorialRecord _record;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryPreferenceStore();
            _record = new TutorialRecord(_store, "account-a");
            _record.Mark(TutorialMilestone.Began);
        }

        private static TileBreakInfo Break(TileContent content, bool full = true, bool endReveal = false) =>
            new TileBreakInfo(null, null, Color.white, full, ToolMode.SafeDestroy, content, endReveal);

        [Test]
        public void NoRecordGivesNoTips()
        {
            var tips = new MinigameTips(null);
            Assert.That(tips.Enabled, Is.False);
            Assert.That(tips.OnScout(), Is.False);
            Assert.That(tips.HasPending, Is.False);
        }

        [Test]
        public void AccountThatSkippedTheTutorialGetsNoTips()
        {
            var tips = new MinigameTips(new TutorialRecord(_store, "account-b"));
            Assert.That(tips.Enabled, Is.False, "튜토리얼을 시작하지 않은(이미 진행하던) 계정에는 팁을 띄우지 않는다");
            Assert.That(tips.OnDamage(), Is.False);
        }

        [Test]
        public void TipIsGivenOnceAndRemembered()
        {
            var tips = new MinigameTips(_record);
            Assert.That(tips.OnScout(), Is.True);
            Assert.That(tips.OnScout(), Is.False, "기다리는 팁은 다시 쌓지 않는다");
            Assert.That(tips.TryTake(out TutorialTip tip), Is.True);
            Assert.That(tip, Is.EqualTo(TutorialTip.MinigameScout));
            Assert.That(_record.Has(TutorialTip.MinigameScout), Is.True, "꺼낸 팁은 본 것으로 남긴다");
            Assert.That(tips.OnScout(), Is.False, "본 팁은 다시 내주지 않는다");
            Assert.That(new MinigameTips(_record).OnScout(), Is.False, "다음 판에서도 다시 내주지 않는다");
        }

        [Test]
        public void TipsComeOutInOrder()
        {
            var tips = new MinigameTips(_record);
            tips.OnDamage();
            tips.OnBreak(Break(TileContent.Target));
            Assert.That(tips.TryTake(out TutorialTip first), Is.True);
            Assert.That(tips.TryTake(out TutorialTip second), Is.True);
            Assert.That(tips.TryTake(out _), Is.False);
            Assert.That(first, Is.EqualTo(TutorialTip.MinigameDamage));
            Assert.That(second, Is.EqualTo(TutorialTip.MinigameShape));
        }

        [Test]
        public void TipAlreadySeenElsewhereIsSkipped()
        {
            var tips = new MinigameTips(_record);
            tips.OnScout();
            tips.OnDamage();
            _record.Mark(TutorialTip.MinigameScout);
            Assert.That(tips.TryTake(out TutorialTip tip), Is.True);
            Assert.That(tip, Is.EqualTo(TutorialTip.MinigameDamage));
        }

        [TestCase(TileContent.Target, TutorialTip.MinigameShape)]
        [TestCase(TileContent.Helper, TutorialTip.MinigameHelper)]
        [TestCase(TileContent.Bonus, TutorialTip.MinigameBonus)]
        public void BreakingAContentTileGivesItsTip(TileContent content, TutorialTip expected)
        {
            Assert.That(MinigameTips.TipFor(Break(content)), Is.EqualTo(expected));
        }

        [TestCase(TileContent.Empty)]
        [TestCase(TileContent.Threat)]
        public void OtherTilesGiveNoTip(TileContent content)
        {
            Assert.That(MinigameTips.TipFor(Break(content)), Is.Null, "위협은 손상도가 오를 때 알린다");
        }

        [Test]
        public void HalfBreaksAndEndRevealGiveNoTip()
        {
            Assert.That(MinigameTips.TipFor(Break(TileContent.Target, full: false)), Is.Null, "강화만 벗겨지면 내용물이 보이지 않는다");
            Assert.That(MinigameTips.TipFor(Break(TileContent.Target, endReveal: true)), Is.Null, "판이 끝난 뒤의 정답 공개는 플레이어가 연 것이 아니다");
        }

        [Test]
        public void ToolsLowIsGivenWhenTheCountDropsToTheThreshold()
        {
            var tips = new MinigameTips(_record);
            Assert.That(tips.OnToolsLeft(5), Is.False, "처음 본 수로는 알리지 않는다");
            Assert.That(tips.OnToolsLeft(4), Is.False);
            Assert.That(tips.OnToolsLeft(MinigameTips.ToolsLowThreshold), Is.True);
            Assert.That(tips.OnToolsLeft(2), Is.False, "이미 기다리는 팁");
        }

        [Test]
        public void ToolsLowIsNotGivenWhenTheBoardStartsLow()
        {
            var tips = new MinigameTips(_record);
            tips.OnToolsLeft(MinigameTips.ToolsLowThreshold);
            Assert.That(tips.OnToolsLeft(2), Is.False, "처음부터 적게 주어진 판에서는 알리지 않는다");
        }

        [Test]
        public void ToolsLowIsNotGivenWhenNothingIsLeft()
        {
            var tips = new MinigameTips(_record);
            tips.OnToolsLeft(4);
            Assert.That(tips.OnToolsLeft(0), Is.False, "다 썼으면 판이 끝난다");
        }

        [Test]
        public void ClearDropsWaitingTipsWithoutMarkingThem()
        {
            var tips = new MinigameTips(_record);
            tips.OnScout();
            tips.Clear();
            Assert.That(tips.HasPending, Is.False);
            Assert.That(_record.Has(TutorialTip.MinigameScout), Is.False, "보이지 않은 팁은 다음에 다시 마주치면 보인다");
            Assert.That(tips.OnScout(), Is.True);
        }

        [Test]
        public void ToolsLowTextUsesTheCountWhenShown()
        {
            // 문턱에서 예약했어도 띄우기 전에 도구를 더 썼으면 그때 남은 수를 보인다.
            Assert.That(MinigameTips.TextOf(TutorialTip.MinigameToolsLow, MinigameTips.ToolsLowThreshold),
                Does.Contain($"{MinigameTips.ToolsLowThreshold}번 남았어요"));
            Assert.That(MinigameTips.TextOf(TutorialTip.MinigameToolsLow, 2), Does.Contain("2번 남았어요"));
            Assert.That(MinigameTips.TextOf(TutorialTip.MinigameToolsLow, 0), Is.EqualTo(TutorialText.MinigameToolsLow));
        }

        [Test]
        public void BonusTipLeavesOutTheJeongseongExplanationOnceSeen()
        {
            var tips = new MinigameTips(_record);
            Assert.That(tips.TextFor(TutorialTip.MinigameBonus, 5), Is.EqualTo(TutorialText.MinigameBonus));
            Assert.That(TutorialText.MinigameBonus, Does.Contain(TutorialText.JeongseongCurrency));
            _record.Mark(TutorialTip.Jeongseong);
            Assert.That(tips.TextFor(TutorialTip.MinigameBonus, 5), Is.EqualTo(TutorialText.MinigameBonusFound),
                "성공 화면에서 정성 설명을 봤으면 찾았다는 말만");
            Assert.That(new MinigameTips(null).TextFor(TutorialTip.MinigameBonus, 5), Is.EqualTo(TutorialText.MinigameBonus));
        }

        [Test]
        public void OtherTipsUseTheirFixedText()
        {
            Assert.That(MinigameTips.TextOf(TutorialTip.MinigameScout, 2), Is.EqualTo(TutorialText.MinigameScout));
        }

        [Test]
        public void EveryTipHasText()
        {
            foreach (TutorialTip tip in Enum.GetValues(typeof(TutorialTip)))
                Assert.That(TutorialText.Tip(tip), Is.Not.Null.And.Not.Empty, tip + "의 글");
        }

        [Test]
        public void TipKeysDoNotCollideWithMilestones()
        {
            Assert.That(_record.KeyOf(TutorialTip.MinigameScout), Is.EqualTo("Jamkkaebi.Tutorial.account-a.Tip.MinigameScout"));
            Assert.That(_record.KeyOf(TutorialTip.MinigameScout), Is.Not.EqualTo(_record.KeyOf(TutorialMilestone.Began)));
            Assert.Throws<ArgumentException>(() => _record.KeyOf((TutorialTip)999));
        }

        [Test]
        public void TipsAreKeptPerAccount()
        {
            _record.Mark(TutorialTip.MinigameDamage);
            var other = new TutorialRecord(_store, "account-b");
            Assert.That(other.Has(TutorialTip.MinigameDamage), Is.False);
        }

        [Test]
        public void ShowsTipsOnlyForAccountsThatBegan()
        {
            Assert.That(TutorialAccount.ShowsTips(null), Is.False);
            Assert.That(TutorialAccount.ShowsTips(new TutorialRecord(_store, "account-b")), Is.False);
            Assert.That(TutorialAccount.ShowsTips(_record), Is.True);
        }
    }
}
