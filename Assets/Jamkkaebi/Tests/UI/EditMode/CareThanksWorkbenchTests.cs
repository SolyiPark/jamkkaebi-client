using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 작업대가 관리 뒤 감사에 넘길 값을 확인한다: 어떤 정산이 감사를 남기는지, 관리 전의 값을 어디서 얻는지,
    /// 모의 정산이 관리 뒤 선명도를 알려 주는지. 작업대 화면이 정산 응답을 받아 실제로 알리는 흐름은
    /// 미니게임 씬이 필요해 여기서 돌리지 않는다.
    /// </summary>
    public sealed class CareThanksWorkbenchTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
        // 모의 백엔드의 정령: 2 선명, 8 흐려짐, 9 재봉인.
        private const int ClearRelic = 2, FadedRelic = 8, ResealedRelic = 9;

        private MockWorkbenchBackend _backend;

        [SetUp]
        public void SetUp() => _backend = WorkbenchDemo.CreateBackend(() => Now, 0);

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private T Run<T>(Func<Action<T>, Action<string>, IEnumerator> call) where T : class
        {
            T value = null;
            string failure = null;
            Drain(call(result => value = result, error => failure = error));
            Assert.That(failure, Is.Null);
            Assert.That(value, Is.Not.Null);
            return value;
        }

        private RelicDetail Detail(int relicId) => Run<RelicDetail>((c, f) => _backend.GetRelicDetail(relicId, c, f));

        /// <summary>관리 플레이 한 판을 시작해 주어진 결과로 정산한다.</summary>
        private SettlementResult Care(int relicId, MinigameDifficulty difficulty, PlayResult result)
        {
            PurificationSession session = Run<PurificationSession>((c, f) => _backend.StartPurification(relicId, difficulty, c, f));
            Assume.That(session.Route, Is.EqualTo(EntryRoute.Care));
            var report = result == PlayResult.Success
                ? new PlayReport(PlayResult.Success, null, 3, 1, 10, 0)
                : new PlayReport(PlayResult.Failure, FailReason.DamageFull, 3, 1, 100, 0);
            return Run<SettlementResult>((c, f) => _backend.ReportPurification(session.SessionToken, report, c, f));
        }

        // ---------- 어떤 정산이 감사를 남기는가 ----------

        [Test]
        public void OnlyASuccessfulCarePlayEarnsThanks()
        {
            var careDone = new SettlementResult(PlayResult.Success, NextAction.Done, null, false, null, Clarity.Clear);
            var careFailed = new SettlementResult(PlayResult.Failure, NextAction.Retry,
                new PlayPlan(EntryRoute.Care, new[] { Phase.Guard }, new[] { MinigameDifficulty.Normal }, Clarity.Faded), false, null,
                Clarity.Faded);
            var firstCompleted = new SettlementResult(PlayResult.Success, NextAction.Done, null, true, null, Clarity.Clear);

            Assert.That(WorkbenchScreenController.EarnsThanks(EntryRoute.Care, careDone), Is.True);
            Assert.That(WorkbenchScreenController.EarnsThanks(EntryRoute.Care, careFailed), Is.False, "실패한 판은 감사를 남기지 않는다");
            Assert.That(WorkbenchScreenController.EarnsThanks(EntryRoute.First, firstCompleted), Is.False,
                "최초 정화의 완료는 관리 감사가 아니라 처음 깨어남의 감사를 남긴다");
            Assert.That(WorkbenchScreenController.EarnsAwakening(firstCompleted), Is.True);
            Assert.That(WorkbenchScreenController.EarnsAwakening(careDone), Is.False, "관리 플레이는 처음 깨어남이 아니다");
            Assert.That(WorkbenchScreenController.EarnsAwakening(careFailed), Is.False);
            Assert.Throws<ArgumentNullException>(() => WorkbenchScreenController.EarnsAwakening(null));
            Assert.Throws<ArgumentNullException>(() => WorkbenchScreenController.EarnsThanks(EntryRoute.Care, null));
        }

        [Test]
        public void MockDetailCarriesTheDefaultSpiritNameForTheNamingReaction()
        {
            Assert.That(Detail(ClearRelic).DefaultSpiritName, Is.EqualTo("향산이"), "모의 백엔드도 서버처럼 기본 이름을 알려 준다");

            string saved = null;
            Drain(_backend.RenameSpirit(ClearRelic, "솔바람", name => saved = name, error => Assert.Fail(error)));

            Assert.That(saved, Is.EqualTo("솔바람"));
            Assert.That(Detail(ClearRelic).SpiritName, Is.EqualTo("솔바람"));
            Assert.That(Detail(ClearRelic).DefaultSpiritName, Is.EqualTo("향산이"), "이름을 지어도 기본 이름은 그대로다");
        }

        [Test]
        public void NamesForTheNamingReactionComeFromTheSpiritDetailOnScreen()
        {
            var builder = new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);
            RelicDetail detail = Detail(ClearRelic);
            SpiritDetailData spirit = builder.SpiritDetail(detail, Now);

            // 이름 고치기 시트를 열 때(미리 만들기)와 저장할 때(반응 남기기)가 이 값을 함께 쓴다.
            WorkbenchScreenController.NamesBeforeNaming(ClearRelic, spirit, detail, out string previousName, out string defaultName);
            Assert.That(previousName, Is.EqualTo(spirit.SpiritName));
            Assert.That(defaultName, Is.EqualTo("향산이"));

            WorkbenchScreenController.NamesBeforeNaming(FadedRelic, spirit, detail, out previousName, out defaultName);
            Assert.That(previousName, Is.Null, "다른 정령의 상세를 섞어 쓰지 않는다");
            Assert.That(defaultName, Is.Null);

            WorkbenchScreenController.NamesBeforeNaming(ClearRelic, null, null, out previousName, out defaultName);
            Assert.That(previousName, Is.Null);
            Assert.That(defaultName, Is.Null);
        }

        [Test]
        public void MidwayCarePlayThatStillNeedsMorePlaysAlsoEarnsThanks()
        {
            SettlementResult partial = Care(ResealedRelic, MinigameDifficulty.Normal, PlayResult.Success);
            Assume.That(partial.Next, Is.EqualTo(NextAction.ContinueRestore));

            Assert.That(WorkbenchScreenController.EarnsThanks(EntryRoute.Care, partial), Is.True,
                "한 칸만 올라도 관리해 준 것이다. 이어서 관리하면 한 번의 감사로 묶인다");
        }

        // ---------- 관리 전의 값 ----------

        [Test]
        public void StateBeforeTheCareComesFromTheSpiritDetailOnScreen()
        {
            RelicDetail detail = Detail(FadedRelic);

            SpiritDialogueState before = WorkbenchScreenController.CareStateBefore(FadedRelic, detail);

            Assert.That(before.Clarity, Is.EqualTo(Clarity.Faded));
            Assert.That(before.LastPurifiedAt, Is.EqualTo(detail.LastPurifiedAt));
            Assert.That(before.CareCount, Is.EqualTo(detail.CareCount));
        }

        [Test]
        public void StateBeforeTheCareIsUnknownWithoutTheDetailOfThatSpirit()
        {
            Assert.That(WorkbenchScreenController.CareStateBefore(FadedRelic, null), Is.SameAs(SpiritDialogueState.Unknown));
            Assert.That(WorkbenchScreenController.CareStateBefore(FadedRelic, Detail(ClearRelic)), Is.SameAs(SpiritDialogueState.Unknown),
                "다른 정령의 상세를 섞어 쓰지 않는다");
        }

        // ---------- 관리 뒤의 값: 모의 정산 ----------

        [Test]
        public void MockSettlementReportsTheClarityReachedByEachCarePlay()
        {
            // 보통 난이도는 한 칸씩 오른다: 재봉인 → 흐려짐 → 선명.
            SettlementResult first = Care(ResealedRelic, MinigameDifficulty.Normal, PlayResult.Success);
            Assert.That(first.Clarity, Is.EqualTo(Clarity.Faded));
            Assert.That(first.Next, Is.EqualTo(NextAction.ContinueRestore));

            SettlementResult second = Care(ResealedRelic, MinigameDifficulty.Normal, PlayResult.Success);
            Assert.That(second.Clarity, Is.EqualTo(Clarity.Clear));
            Assert.That(second.Next, Is.EqualTo(NextAction.Done), "선명이 된 판도 선명도를 알려 준다");
        }

        [Test]
        public void MockSettlementOfAFailedCarePlayKeepsTheClarityItHad()
        {
            SettlementResult failed = Care(FadedRelic, MinigameDifficulty.Normal, PlayResult.Failure);

            Assert.That(failed.Clarity, Is.EqualTo(Clarity.Faded));
            Assert.That(failed.Next, Is.EqualTo(NextAction.Retry));
        }

        [Test]
        public void RememberedCareMatchesWhatTheWorkbenchKnewBeforeAndTheSettlementSaysAfter()
        {
            // 작업대 화면이 하는 일을 그대로 잇는다: 시작할 때의 상세가 관리 전, 정산 결과가 관리 뒤.
            var dialogue = new Jamkkaebi.Tests.UI.Support.RecordingDialogueSource();
            RelicDetail shown = Detail(ResealedRelic);
            SpiritDialogueState before = WorkbenchScreenController.CareStateBefore(ResealedRelic, shown);
            SettlementResult settlement = Care(ResealedRelic, MinigameDifficulty.Normal, PlayResult.Success);

            if (WorkbenchScreenController.EarnsThanks(EntryRoute.Care, settlement))
                dialogue.RememberCare(ResealedRelic, before, settlement.Clarity);

            Assert.That(dialogue.OwesThanks(ResealedRelic), Is.True);
            Assert.That(dialogue.Cares[0].before.Clarity, Is.EqualTo(Clarity.Resealed));
            Assert.That(dialogue.Cares[0].before.LastPurifiedAt, Is.EqualTo(shown.LastPurifiedAt),
                "정산 뒤의 상세에는 방금 정화한 시각만 남는다. 시작할 때의 값을 써야 한다");
            Assert.That(dialogue.Cares[0].clarityAfter, Is.EqualTo(Clarity.Faded));
            Assert.That(Detail(ResealedRelic).LastPurifiedAt, Is.Not.EqualTo(shown.LastPurifiedAt));
        }
    }
}
