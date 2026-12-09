using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>튜토리얼 봐주기(<see cref="TutorialMercy"/>)가 첫 도깨비를 깨우는 동안의 거듭된 실패만 성공으로 넘기는지 확인한다.</summary>
    public sealed class TutorialMercyTests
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

        private static PlayReport Failed(FailReason reason = FailReason.DamageFull) =>
            new PlayReport(PlayResult.Failure, reason, 7, 1, 100, 2);

        private string Judge(Phase phase = Phase.Unseal, EntryRoute route = EntryRoute.First, PlayReport report = null) =>
            TutorialMercy.Judge(_record, route, phase, report ?? Failed());

        [Test]
        public void ForgivesTheSecondFailureOfThePhase()
        {
            Assert.That(Judge(report: Failed(FailReason.TapsExhausted)), Is.Null, "첫 실패는 그대로다");
            Assert.That(_record.FailuresOf(Phase.Unseal), Is.EqualTo(TutorialMercy.FailuresBeforeMercy));
            Assert.That(Judge(), Is.EqualTo(TutorialText.Mercy), "두 번째 실패는 넘긴다");
            Assert.That(Judge(), Is.EqualTo(TutorialText.Mercy), "넘긴 뒤 같은 페이즈를 다시 하게 돼도 넘긴다");
        }

        [Test]
        public void CountsEachPhaseApart()
        {
            Judge(Phase.Unseal);
            Assert.That(Judge(Phase.Recall), Is.Null, "다른 페이즈의 실패는 따로 센다");
            Assert.That(_record.FailuresOf(Phase.Recall), Is.EqualTo(1));
        }

        [Test]
        public void TheLastPhaseSaysTheDokkaebiWakes()
        {
            Judge(Phase.Guard);
            Assert.That(Judge(Phase.Guard), Is.EqualTo(TutorialText.MercyLast));
        }

        [Test]
        public void GivingUpIsNeitherCountedNorForgiven()
        {
            for (int i = 0; i < 4; i++) Assert.That(Judge(report: Failed(FailReason.GaveUp)), Is.Null);
            Assert.That(_record.FailuresOf(Phase.Unseal), Is.Zero);
        }

        [Test]
        public void OnlyTheTutorialsFirstPurificationIsForgiven()
        {
            for (int i = 0; i < 4; i++) Assert.That(Judge(route: EntryRoute.Care), Is.Null, "관리 플레이는 넘기지 않는다");
            Assert.That(_record.FailuresOf(Phase.Unseal), Is.Zero);

            var report = new PlayReport(PlayResult.Success, null, 3, 0, 20, 0);
            Assert.That(Judge(report: report), Is.Null, "성공은 그대로다");

            var other = new TutorialRecord(_store, "account-b");
            for (int i = 0; i < 4; i++)
                Assert.That(TutorialMercy.Judge(other, EntryRoute.First, Phase.Unseal, Failed()), Is.Null, "튜토리얼을 시작하지 않은 계정");

            _record.Mark(TutorialMilestone.Finished);
            for (int i = 0; i < 4; i++) Assert.That(Judge(Phase.Recall), Is.Null, "튜토리얼을 마친 계정");
            Assert.That(TutorialMercy.Judge(null, EntryRoute.First, Phase.Unseal, Failed()), Is.Null, "기록이 없음(셸 없이 실행)");
        }

        [Test]
        public void ForgivenReportIsASuccessKeepingTheCounts()
        {
            PlayReport forgiven = TutorialMercy.Forgiven(Failed());
            Assert.That(forgiven.Result, Is.EqualTo(PlayResult.Success));
            Assert.That(forgiven.FailReason, Is.Null);
            Assert.That(forgiven.TapsUsed, Is.EqualTo(7));
            Assert.That(forgiven.ScoutsUsed, Is.EqualTo(1));
            Assert.That(forgiven.Damage, Is.EqualTo(100));
            Assert.That(forgiven.BonusJeongseong, Is.EqualTo(2));
        }

        [Test]
        public void ForgivenReportWaitsForTheServersMinimumPlayTime()
        {
            // 서버는 성공 보고에만 정화 시작부터 최소 5초를 본다. 봐준 판은 판을 열기 시작한 뒤 6초가 지나야 보낸다.
            Assert.That(MinigameLauncher.ForgivenMinSeconds, Is.GreaterThan(5f), "서버 기본 최소 시간보다 여유를 둔다");
            Assert.That(MinigameLauncher.ReportDue(true, 1f), Is.False);
            Assert.That(MinigameLauncher.ReportDue(true, MinigameLauncher.ForgivenMinSeconds - .01f), Is.False);
            Assert.That(MinigameLauncher.ReportDue(true, MinigameLauncher.ForgivenMinSeconds), Is.True);
            Assert.That(MinigameLauncher.ReportDue(false, 0f), Is.True, "그대로인 보고(실패·성공)는 기다리지 않는다");
        }

        [Test]
        public void FailureCountsAreKeptPerAccount()
        {
            Judge();
            Assert.That(new TutorialRecord(_store, "account-a").FailuresOf(Phase.Unseal), Is.EqualTo(1), "다시 들어와도 남는다");
            Assert.That(new TutorialRecord(_store, "account-b").FailuresOf(Phase.Unseal), Is.Zero);
            Assert.That(_record.KeyOf(Phase.Unseal), Is.Not.EqualTo(_record.KeyOf(TutorialMilestone.Began)));
        }
    }
}
