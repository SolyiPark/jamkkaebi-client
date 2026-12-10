using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 셸이 가진 도깨비를 대사 쪽에 알리는 길을 확인한다: 도깨비마다 상세를 조회해 마지막 정화 시각을 채우는지,
    /// 조회가 실패하면 시각 없이 알리는지, 대사를 미리 만들지 않으면 조회하지 않는지, 도는 사이 대사 쪽이 정리되면 멈추는지.
    /// 백엔드는 모의 백엔드, 대사 쪽은 기록하는 대역이다. 실제 서버의 응답과 기기의 모델은 여기서 돌리지 않는다.
    /// </summary>
    public sealed class DialogueExpectationsTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc);
        // 모의 백엔드의 정령: 2 선명, 8 흐려짐, 9 재봉인.
        private const int ClearRelic = 2, FadedRelic = 8, ResealedRelic = 9;
        // 모의 백엔드가 갖고 있지 않은 유물. 상세 조회가 실패한다.
        private const int MissingRelic = 5;

        private MockWorkbenchBackend _backend;
        private RecordingDialogueSource _dialogue;

        [SetUp]
        public void SetUp()
        {
            _backend = WorkbenchDemo.CreateBackend(() => Now, 0);
            _dialogue = new RecordingDialogueSource { MakesLinesAhead = true };
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private IReadOnlyList<WorkbenchSpirit> Spirits()
        {
            WorkbenchSnapshot snapshot = null;
            Drain(_backend.GetWorkbench(value => snapshot = value, error => Assert.Fail(error)));
            Assert.That(snapshot, Is.Not.Null);
            return snapshot.Spirits;
        }

        private RelicDetail Detail(int relicId)
        {
            RelicDetail detail = null;
            Drain(_backend.GetRelicDetail(relicId, value => detail = value, error => Assert.Fail(error)));
            Assert.That(detail, Is.Not.Null);
            return detail;
        }

        [Test]
        public void EverySpiritIsExpectedInOrderWithTheLastCareTimeFromItsDetail()
        {
            IReadOnlyList<WorkbenchSpirit> spirits = Spirits();
            Assume.That(spirits.Count, Is.GreaterThanOrEqualTo(3));

            Drain(DialogueExpectations.Run(_backend, _dialogue, spirits));

            Assert.That(_dialogue.Expects.Count, Is.EqualTo(spirits.Count));
            for (int i = 0; i < spirits.Count; i++)
            {
                RelicDetail detail = Detail(spirits[i].RelicId);
                Assume.That(detail.LastPurifiedAt, Is.Not.Null);
                Assert.That(_dialogue.Expects[i].relicId, Is.EqualTo(spirits[i].RelicId), "작업대가 준 차례대로 알린다");
                SpiritDialogueState state = _dialogue.Expects[i].state;
                Assert.That(state.LastPurifiedAt, Is.EqualTo(detail.LastPurifiedAt), "상세 화면이 대사를 청할 때와 같은 시각이다");
                Assert.That(state.Clarity, Is.EqualTo(detail.Clarity));
                Assert.That(state.CareCount, Is.EqualTo(detail.CareCount));
                // 미리 만드는 이름 짓기 반응이 처음 지어 줌인지 바꿈인지는 이 이름들로 갈린다.
                Assert.That(_dialogue.Expects[i].currentName, Is.EqualTo(spirits[i].SpiritName), "지금 보이는 이름을 넘긴다");
                Assert.That(detail.DefaultSpiritName, Is.Not.Null, "모의 상세에 기본 이름이 있어야 넘기는 값을 볼 수 있다");
                Assert.That(_dialogue.Expects[i].defaultName, Is.EqualTo(detail.DefaultSpiritName), "기본 이름은 상세의 것이다");
            }
        }

        [Test]
        public void FailedDetailLookupFallsBackToTheWorkbenchValuesAndGoesOn()
        {
            var spirits = new List<WorkbenchSpirit>
            {
                new WorkbenchSpirit(MissingRelic, "없는 도깨비", Clarity.Faded, 4),
                new WorkbenchSpirit(ClearRelic, "향산이", Clarity.Clear, 0)
            };

            Drain(DialogueExpectations.Run(_backend, _dialogue, spirits));

            Assert.That(_dialogue.Expects.Count, Is.EqualTo(2), "하나가 실패해도 나머지를 이어서 알린다");
            Assert.That(_dialogue.Expects[0].relicId, Is.EqualTo(MissingRelic));
            Assert.That(_dialogue.Expects[0].state.LastPurifiedAt, Is.Null, "조회하지 못하면 시각은 모르는 값이다");
            Assert.That(_dialogue.Expects[0].state.Clarity, Is.EqualTo(Clarity.Faded));
            Assert.That(_dialogue.Expects[0].state.CareCount, Is.EqualTo(4));
            Assert.That(_dialogue.Expects[0].currentName, Is.EqualTo("없는 도깨비"), "이름은 작업대 조회의 것을 그대로 넘긴다");
            Assert.That(_dialogue.Expects[0].defaultName, Is.Null, "기본 이름은 상세에만 있어 모르는 값이다");
            Assert.That(_dialogue.Expects[1].state.LastPurifiedAt, Is.EqualTo(Detail(ClearRelic).LastPurifiedAt));
        }

        [Test]
        public void SourceThatDoesNotMakeLinesAheadIsNeitherLookedUpNorTold()
        {
            _dialogue.MakesLinesAhead = false;
            var backend = new CountingBackend(_backend);

            Drain(DialogueExpectations.Run(backend, _dialogue, Spirits()));

            Assert.That(backend.DetailLookups, Is.Zero, "쓰이지 않을 조회를 보내지 않는다");
            Assert.That(_dialogue.Expects, Is.Empty);
        }

        [Test]
        public void StopsLookingUpOnceTheSourceIsDisposedMidway()
        {
            var backend = new CountingBackend(_backend);
            IEnumerator run = DialogueExpectations.Run(backend, _dialogue, Spirits());

            // 첫 도깨비의 조회까지 돌리고, 그 응답을 기다리는 사이 대사 쪽이 정리된 것으로 한다.
            Assert.That(run.MoveNext(), Is.True);
            Drain((IEnumerator)run.Current);
            _dialogue.MakesLinesAhead = false;
            Drain(run);

            Assert.That(backend.DetailLookups, Is.EqualTo(1), "정리된 뒤에는 남은 도깨비를 조회하지 않는다");
            Assert.That(_dialogue.Expects.Count, Is.EqualTo(1), "이미 받은 응답은 그대로 넘긴다. 정리된 대사 쪽은 받아도 아무 일도 하지 않는다");
        }

        [Test]
        public void ListChangedAfterTheCallDoesNotChangeWhatIsTold()
        {
            var spirits = new List<WorkbenchSpirit> { new WorkbenchSpirit(ClearRelic, "향산이", Clarity.Clear, 0) };
            IEnumerator run = DialogueExpectations.Run(_backend, _dialogue, spirits);
            spirits.Add(new WorkbenchSpirit(FadedRelic, "다른 도깨비", Clarity.Faded, 0));

            Drain(run);

            Assert.That(_dialogue.Expects.Count, Is.EqualTo(1), "부른 때의 목록으로 돈다");
        }

        [Test]
        public void StateIgnoresADetailOfAnotherRelicAndRejectsNull()
        {
            var spirit = new WorkbenchSpirit(ClearRelic, "향산이", Clarity.Clear, 2);

            SpiritDialogueState mismatched = DialogueExpectations.StateOf(spirit, Detail(ResealedRelic));

            Assert.That(mismatched.Clarity, Is.EqualTo(Clarity.Clear), "다른 유물의 상세는 쓰지 않는다");
            Assert.That(mismatched.LastPurifiedAt, Is.Null);
            Assert.That(mismatched.CareCount, Is.EqualTo(2));
            Assert.Throws<ArgumentNullException>(() => DialogueExpectations.StateOf(null, null));
            Assert.Throws<ArgumentNullException>(() => DialogueExpectations.Run(null, _dialogue, Spirits()));
            Assert.Throws<ArgumentNullException>(() => DialogueExpectations.Run(_backend, null, Spirits()));
            Assert.Throws<ArgumentNullException>(() => DialogueExpectations.Run(_backend, _dialogue, null));
        }

        /// <summary>상세 조회 횟수를 세고 나머지는 감싼 백엔드에 넘기는 대역.</summary>
        private sealed class CountingBackend : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;

            public int DetailLookups { get; private set; }

            public CountingBackend(IWorkbenchBackend inner) => _inner = inner;

            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed)
            {
                DetailLookups++;
                return _inner.GetRelicDetail(relicId, completed, failed);
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed) =>
                _inner.GetWorkbench(completed, failed);

            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed) =>
                _inner.GetBoxStatus(completed, failed);

            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed, Action<string> failed) =>
                _inner.OpenBox(source, requestId, completed, failed);

            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
                Action<PurificationSession> completed, Action<string> failed) =>
                _inner.StartPurification(relicId, difficulty, completed, failed);

            public IEnumerator ReportPurification(string sessionToken, PlayReport report,
                Action<SettlementResult> completed, Action<string> failed) =>
                _inner.ReportPurification(sessionToken, report, completed, failed);

            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                _inner.RenameSpirit(relicId, name, completed, failed);

            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
                _inner.GetBuilding(buildingId, completed, failed);

            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) =>
                _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }
    }
}
