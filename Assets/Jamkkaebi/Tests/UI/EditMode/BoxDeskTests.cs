using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 상자 창구가 열기 요청을 한 번만 보내고, 응답을 받지 못한 요청만 같은 번호·같은 경로로 다시 보내는지 검사합니다.
    /// 백엔드는 응답 시점을 테스트가 정하는 대역입니다.
    /// </summary>
    public sealed class BoxDeskTests
    {
        private sealed class FakeBackend : IWorkbenchBackend, IBoxOpenRefusal
        {
            public readonly List<(BoxSource source, string id)> Opens = new List<(BoxSource, string)>();
            public int StatusRequests;
            public Action<BoxOpenOutcome> OpenDone;
            public Action<string> OpenFailed;
            public Action<BoxStatus> StatusDone;
            public Action<string> StatusFailed;
            public bool LastOpenBoxRefused { get; set; }

            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed)
            {
                StatusRequests++;
                StatusDone = completed;
                StatusFailed = failed;
                yield break;
            }

            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed, Action<string> failed)
            {
                Opens.Add((source, requestId));
                OpenDone = completed;
                OpenFailed = failed;
                yield break;
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed) => throw new NotSupportedException();
            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed) => throw new NotSupportedException();
            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty, Action<PurificationSession> completed,
                Action<string> failed) => throw new NotSupportedException();
            public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
                Action<string> failed) => throw new NotSupportedException();
            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                throw new NotSupportedException();

            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
                throw new NotSupportedException();

            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) =>
                throw new NotSupportedException();
        }

        private FakeBackend _backend;
        private BoxDesk _desk;
        private int _ids;
        private int _changes;
        private readonly List<BoxOpenOutcome> _opened = new List<BoxOpenOutcome>();
        private readonly List<string> _failed = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _backend = new FakeBackend();
            _ids = 0;
            _changes = 0;
            _opened.Clear();
            _failed.Clear();
            _desk = new BoxDesk(_backend, Drain, () => "id-" + ++_ids);
            _desk.Changed += () => _changes++;
            _desk.Opened += _opened.Add;
            _desk.Failed += _failed.Add;
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private static BoxStatus Status(bool free = true, bool gift = false, bool full = false) =>
            new BoxStatus(free, null, gift, 50, 0, 3, full, null);

        private static BoxOpenOutcome Outcome(BoxStatus status = null) => new BoxOpenOutcome(AcquireResult.New, 4, 0, 0, 0, status);

        [Test]
        public void Open_SendsOnceAndKeepsTheResultUntilItIsTaken()
        {
            Assert.IsTrue(_desk.Open(BoxSource.Gift));
            Assert.IsTrue(_desk.Opening);
            Assert.IsFalse(_desk.Open(BoxSource.Free), "여는 중에는 또 보내지 않는다");
            Assert.AreEqual(1, _backend.Opens.Count);
            Assert.AreEqual((BoxSource.Gift, "id-1"), _backend.Opens[0]);

            BoxStatus after = Status(free: false);
            _backend.OpenDone(Outcome(after));

            Assert.IsFalse(_desk.Opening);
            Assert.IsFalse(_desk.HasPending);
            Assert.AreSame(after, _desk.Status, "응답에 실린 상태로 바뀐다");
            Assert.AreEqual(1, _opened.Count);
            Assert.AreSame(_opened[0], _desk.Unseen, "창이 가져가기 전까지 남는다");
            Assert.AreSame(_opened[0], _desk.TakeUnseen());
            Assert.IsNull(_desk.Unseen);

            // 다음 열기는 새 번호다.
            _desk.Open(BoxSource.Free);
            Assert.AreEqual((BoxSource.Free, "id-2"), _backend.Opens[1]);
        }

        /// <summary>응답을 받지 못한 요청은 기억해, 어느 경로를 고르든 같은 번호·같은 경로로만 다시 보내는지 검사합니다.</summary>
        [Test]
        public void UnansweredOpen_IsResentWithTheSameIdAndRoute()
        {
            _desk.Open(BoxSource.Purchase);
            _backend.LastOpenBoxRefused = false;
            _backend.OpenFailed("서버에 연결할 수 없어요.");

            Assert.AreEqual(1, _failed.Count);
            Assert.IsTrue(_desk.HasPending);
            Assert.AreEqual(BoxSource.Purchase, _desk.PendingSource);
            Assert.AreEqual(1, _backend.Opens.Count, "스스로 다시 보내지 않는다");

            _desk.Open(BoxSource.Free);
            Assert.AreEqual((BoxSource.Purchase, "id-1"), _backend.Opens[1], "다른 경로를 골라도 기억한 요청을 보낸다");

            _backend.OpenDone(Outcome());
            Assert.IsFalse(_desk.HasPending);
        }

        /// <summary>서버가 거절한 요청은 뽑히지 않았으므로 기억하지 않고 다른 경로를 고를 수 있는지 검사합니다.</summary>
        [Test]
        public void RefusedOpen_IsNotRemembered()
        {
            _desk.Open(BoxSource.Purchase);
            _backend.LastOpenBoxRefused = true;
            _backend.OpenFailed("정성이 부족합니다.");

            Assert.AreEqual("정성이 부족합니다.", _failed[0]);
            Assert.IsFalse(_desk.HasPending);

            _desk.Open(BoxSource.Free);
            Assert.AreEqual((BoxSource.Free, "id-2"), _backend.Opens[1]);
        }

        [Test]
        public void ForgetPending_DropsTheRememberedRequestButNotWhileOpening()
        {
            _desk.Open(BoxSource.Free);
            Assert.IsFalse(_desk.ForgetPending(), "여는 중에는 잊지 않는다");
            _backend.LastOpenBoxRefused = false;
            _backend.OpenFailed("실패");

            Assert.IsTrue(_desk.ForgetPending());
            Assert.IsFalse(_desk.HasPending);
            Assert.IsFalse(_desk.ForgetPending());
        }

        [Test]
        public void Refresh_TakesTheStatusAndForgetsItOnFailure()
        {
            Assert.IsTrue(_desk.Refresh());
            Assert.IsTrue(_desk.LoadingStatus);
            Assert.IsFalse(_desk.Refresh(), "묻는 중에는 또 묻지 않는다");
            Assert.AreEqual(1, _backend.StatusRequests);

            BoxStatus status = Status();
            _backend.StatusDone(status);
            Assert.AreSame(status, _desk.Status);
            Assert.IsFalse(_desk.LoadingStatus);

            _desk.Refresh();
            _backend.StatusFailed("실패");
            Assert.IsNull(_desk.Status, "모르는 것으로 둔다");
            Assert.AreEqual(2, _backend.StatusRequests, "실패해도 다시 묻지 않는다");
        }

        /// <summary>상태 조회가 나가 있는 사이 열기 응답이 더 새 상태를 알렸으면, 늦게 온 조회의 값으로 덮어쓰지 않는지 검사합니다.</summary>
        [Test]
        public void Refresh_AnsweredAfterAnOpenDoesNotOverwriteTheNewerStatus()
        {
            _desk.Refresh();
            _desk.Open(BoxSource.Free);
            BoxStatus afterOpen = Status(free: false);
            _backend.OpenDone(Outcome(afterOpen));

            _backend.StatusDone(Status(free: true));

            Assert.AreSame(afterOpen, _desk.Status);
            Assert.IsFalse(_desk.LoadingStatus);
        }

        /// <summary>
        /// 열기 응답이 새 상태를 알리지 않으면 열기 전의 상태를 버리고 한 번 다시 묻는지,
        /// 그 사이 나가 있던 옛 조회의 답은 쓰지 않고 다시 묻는지 검사합니다.
        /// </summary>
        [Test]
        public void OpenWithoutAStatus_DropsTheOldStatusAndAsksAgain()
        {
            _desk.Refresh();
            _backend.StatusDone(Status(free: true));
            Assert.AreEqual(1, _backend.StatusRequests);

            _desk.Open(BoxSource.Free);
            _backend.OpenDone(Outcome());
            Assert.IsNull(_desk.Status, "열기 전의 상태는 더는 맞지 않는다");
            Assert.AreEqual(2, _backend.StatusRequests, "한 번 다시 묻는다");
            BoxStatus fresh = Status(free: false);
            _backend.StatusDone(fresh);
            Assert.AreSame(fresh, _desk.Status);

            // 조회가 나가 있는 사이에 열린 경우: 옛 조회의 답은 버리고 다시 묻는다.
            _desk.Refresh();
            Action<BoxStatus> stale = _backend.StatusDone;
            _desk.Open(BoxSource.Gift);
            _backend.OpenDone(Outcome());
            Assert.AreEqual(3, _backend.StatusRequests, "묻는 중이라 아직 새로 묻지 않는다");
            stale(Status(free: true));
            Assert.IsNull(_desk.Status);
            Assert.AreEqual(4, _backend.StatusRequests);
            Assert.IsTrue(_desk.LoadingStatus);
        }

        /// <summary>계정이 바뀌어 비운 뒤에는 앞 계정의 상태·기억한 요청·결과가 남지 않고 늦은 응답도 버리는지 검사합니다.</summary>
        [Test]
        public void Reset_ClearsEverythingAndDropsLateAnswers()
        {
            _desk.Refresh();
            _backend.StatusDone(Status());
            _desk.Open(BoxSource.Gift);
            Action<BoxOpenOutcome> late = _backend.OpenDone;
            _desk.Refresh();
            Action<BoxStatus> lateStatus = _backend.StatusDone;

            _desk.Reset();

            Assert.IsNull(_desk.Status);
            Assert.IsFalse(_desk.HasPending);
            Assert.IsFalse(_desk.Opening);
            Assert.IsFalse(_desk.LoadingStatus);

            late(Outcome(Status()));
            lateStatus(Status());
            Assert.IsNull(_desk.Status);
            Assert.IsNull(_desk.Unseen);
            Assert.AreEqual(0, _opened.Count);
        }

        [Test]
        public void Open_RejectsAnUndefinedRoute()
        {
            Assert.Throws<ArgumentException>(() => _desk.Open((BoxSource)99));
            Assert.AreEqual(0, _backend.Opens.Count);
        }
    }
}
