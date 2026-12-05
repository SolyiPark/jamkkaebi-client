using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Tests.UI.Support
{
    /// <summary>
    /// 유물 상세 조회의 응답 시점을 테스트가 정하는 작업대 백엔드 대역. 값은 모의 백엔드(정령 2 선명, 8 흐려짐, 9 재봉인)에서 얻는다.
    /// </summary>
    /// <remarks>
    /// 붙잡는 중(<see cref="Hold"/>)에 온 조회는 <see cref="Release"/>를 부를 때까지 응답하지 않는다.
    /// 화면을 닫은 뒤에 응답이 오는 순서를 만들 때 쓴다. 다른 요청은 모의 백엔드로 그대로 넘긴다.
    /// </remarks>
    public sealed class HeldRelicDetailBackend : IWorkbenchBackend
    {
        private readonly IWorkbenchBackend _inner;
        private Action _pending;

        /// <summary>true인 동안 온 조회는 응답을 미룬다.</summary>
        public bool Hold { get; set; }

        /// <summary>null이 아니면 조회가 이 사유로 실패한다.</summary>
        public string Failure { get; set; }

        /// <summary>받은 유물 상세 조회 수.</summary>
        public int DetailRequests { get; private set; }

        /// <summary>미뤄 둔 응답이 있는지.</summary>
        public bool HasPending => _pending != null;

        public HeldRelicDetailBackend(Func<DateTime> clock)
        {
            _inner = WorkbenchDemo.CreateBackend(clock, 0);
        }

        /// <summary>미뤄 둔 응답을 지금 전달한다.</summary>
        public void Release()
        {
            Action pending = _pending;
            _pending = null;
            pending?.Invoke();
        }

        /// <summary>모의 백엔드의 유물 상세를 그 자리에서 읽는다. 테스트가 기대값을 만들 때 쓴다.</summary>
        public RelicDetail DetailOf(int relicId)
        {
            RelicDetail found = null;
            Drain(_inner.GetRelicDetail(relicId, detail => found = detail, error => throw new InvalidOperationException(error)));
            return found;
        }

        public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed)
        {
            DetailRequests++;
            string failure = Failure;
            Action respond = failure != null
                ? (Action)(() => failed(failure))
                : () => Drain(_inner.GetRelicDetail(relicId, completed, failed));
            if (Hold) _pending = respond;
            else respond();
            yield break;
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

        public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
            Action<string> failed) => _inner.ReportPurification(sessionToken, report, completed, failed);

        public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
            _inner.RenameSpirit(relicId, name, completed, failed);

        public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
            _inner.GetBuilding(buildingId, completed, failed);

        public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
            Action<string> failed) =>
            _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);

        /// <summary>코루틴을 기다림 없이 끝까지 돌린다. 모의 백엔드의 지연은 0초로 만들어 두었다.</summary>
        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator nested) Drain(nested);
        }
    }
}
