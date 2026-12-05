using System;
using System.Collections;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 상자를 여는 하나의 창구. 상자 상태와, 결과를 받지 못한 열기 요청(요청 번호와 경로)을 화면보다 오래 기억한다.
    /// 셸이 하나를 만들어 들고, 전시관의 가챠 창이 이것으로만 상자를 연다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>열기 요청은 한 번만 보낸다. 실패해도 스스로 다시 보내지 않고 모의로 바꾸지 않는다.</item>
    /// <item>응답을 받지 못했거나 읽지 못한 요청은 기억해 두고, 사용자가 다시 고르면 같은 요청 번호·같은 경로로 보낸다.
    /// 서버가 이미 뽑았으면 같은 결과를 돌려주므로 두 번 뽑히지 않는다. 기억하는 동안 다른 상자는 열지 않는다.</item>
    /// <item>서버가 거절한 요청(<see cref="IBoxOpenRefusal"/>)은 뽑히지 않았으므로 기억하지 않는다.</item>
    /// <item>창이 닫힌 뒤에 온 결과는 <see cref="Unseen"/>에 두었다가 다음에 창을 열 때 보인다.</item>
    /// </list>
    /// </remarks>
    public sealed class BoxDesk
    {
        private readonly IWorkbenchBackend _backend;
        private readonly Action<IEnumerator> _run;
        private readonly Func<string> _newRequestId;
        private string _pendingId;
        // 비울 때마다 올린다. 앞 계정의 늦은 응답을 가려낸다.
        private int _epoch;
        // 상태 조회를 내보낸 순서와 열기가 상태를 알려 준 횟수. 열기 응답보다 먼저 나간 조회의 늦은 응답은 묵은 값이다.
        private int _statusStamp;

        /// <summary>상자 요청을 보내는 백엔드. 화면이 가진 정성을 읽을 때 쓴다.</summary>
        public IWorkbenchBackend Backend => _backend;
        /// <summary>가장 최근에 안 상자 상태. 아직 모르거나 조회가 실패했으면 null.</summary>
        public BoxStatus Status { get; private set; }
        /// <summary>상태 조회가 나가 있는지.</summary>
        public bool LoadingStatus { get; private set; }
        /// <summary>열기 요청이 나가 있는지.</summary>
        public bool Opening { get; private set; }
        /// <summary>결과를 받지 못한 열기 요청이 있는지.</summary>
        public bool HasPending => _pendingId != null;
        /// <summary>결과를 받지 못한 요청의 경로. <see cref="HasPending"/>일 때만 뜻이 있다.</summary>
        public BoxSource PendingSource { get; private set; }
        /// <summary>받았지만 아직 화면에 보이지 않은 결과. 없으면 null.</summary>
        public BoxOpenOutcome Unseen { get; private set; }

        /// <summary>상태, 진행 여부, 기억한 요청 가운데 무엇이든 바뀌었다.</summary>
        public event Action Changed;
        /// <summary>상자를 열었다. 듣는 쪽이 결과를 보였으면 <see cref="TakeUnseen"/>으로 가져간다.</summary>
        public event Action<BoxOpenOutcome> Opened;
        /// <summary>열기가 실패했다. 서버나 백엔드가 준 이유다.</summary>
        public event Action<string> Failed;

        /// <param name="backend">상자 요청을 보낼 백엔드(셸의 공유 백엔드).</param>
        /// <param name="run">코루틴을 돌릴 곳. 화면이 꺼져도 끝까지 가도록 셸이 돌린다.</param>
        /// <param name="newRequestId">요청 번호(UUID)를 만드는 곳. 넣지 않으면 새 GUID를 쓴다.</param>
        /// <exception cref="ArgumentNullException">backend나 run이 null인 경우.</exception>
        public BoxDesk(IWorkbenchBackend backend, Action<IEnumerator> run, Func<string> newRequestId = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _newRequestId = newRequestId ?? (() => Guid.NewGuid().ToString());
        }

        /// <summary>상자 상태를 다시 묻는다. 이미 묻는 중이면 아무 일도 하지 않는다. 실패하면 모르는 것으로 두고 다시 묻지 않는다.</summary>
        /// <returns>조회를 내보냈으면 true.</returns>
        public bool Refresh()
        {
            if (LoadingStatus) return false;
            LoadingStatus = true;
            int epoch = _epoch;
            int stamp = _statusStamp;
            Changed?.Invoke();
            _run(_backend.GetBoxStatus(
                status =>
                {
                    if (epoch != _epoch) return;
                    LoadingStatus = false;
                    // 기다리는 사이 열기 응답이 더 새 상태를 알렸으면 이 값은 그 전에 읽은 것이다.
                    if (stamp == _statusStamp) Status = status;
                    Changed?.Invoke();
                    RefreshIfInvalidated(stamp);
                },
                _ =>
                {
                    if (epoch != _epoch) return;
                    LoadingStatus = false;
                    if (stamp == _statusStamp) Status = null;
                    Changed?.Invoke();
                    RefreshIfInvalidated(stamp);
                }));
            return true;
        }

        // 조회가 나가 있는 사이 상자가 열렸는데 그 응답이 새 상태를 알리지 않았으면, 버린 조회 대신 한 번 다시 묻는다.
        private void RefreshIfInvalidated(int stamp)
        {
            if (stamp != _statusStamp && Status == null) Refresh();
        }

        /// <summary>
        /// 그 경로로 상자를 연다. 결과를 받지 못한 요청이 있으면 경로와 상관없이 그 요청을 같은 번호·같은 경로로 다시 보낸다.
        /// </summary>
        /// <returns>요청을 내보냈으면 true. 이미 여는 중이면 false.</returns>
        /// <exception cref="ArgumentException">source가 정의되지 않은 값인 경우.</exception>
        public bool Open(BoxSource source)
        {
            if (!Enum.IsDefined(typeof(BoxSource), source))
                throw new ArgumentException($"상자 경로 {source}는 정의되지 않았습니다.", nameof(source));
            if (Opening) return false;
            if (_pendingId == null)
            {
                _pendingId = _newRequestId();
                PendingSource = source;
            }

            string requestId = _pendingId;
            Opening = true;
            int epoch = _epoch;
            Changed?.Invoke();
            _run(_backend.OpenBox(PendingSource, requestId,
                outcome =>
                {
                    if (epoch != _epoch) return;
                    Opening = false;
                    _pendingId = null;
                    Unseen = outcome;
                    // 응답이 새 상태를 알리지 않았어도 열기 전의 상태는 더는 맞지 않는다. 버리고 다시 묻는다.
                    Status = outcome.Status;
                    _statusStamp++;
                    Changed?.Invoke();
                    Opened?.Invoke(outcome);
                    if (Status == null) Refresh();
                },
                error =>
                {
                    if (epoch != _epoch) return;
                    Opening = false;
                    // 서버가 거절했으면 뽑히지 않았다. 번호를 버려 다른 경로를 고를 수 있게 한다.
                    // 응답을 받지 못했거나 읽지 못했으면 이미 뽑혔을 수 있어 번호를 남긴다.
                    if (!(_backend is IBoxOpenRefusal refusal) || refusal.LastOpenBoxRefused) _pendingId = null;
                    Changed?.Invoke();
                    Failed?.Invoke(error);
                }));
            return true;
        }

        /// <summary>
        /// 결과를 받지 못한 요청을 잊는다. 서버가 이미 뽑았다면 유물은 작업대에 올라가 있고 결과만 보지 못한다.
        /// 여는 중에는 잊지 않는다.
        /// </summary>
        /// <returns>잊었으면 true.</returns>
        public bool ForgetPending()
        {
            if (_pendingId == null || Opening) return false;
            _pendingId = null;
            Changed?.Invoke();
            return true;
        }

        /// <summary>보이지 않은 결과를 가져가며 비운다.</summary>
        public BoxOpenOutcome TakeUnseen()
        {
            BoxOpenOutcome outcome = Unseen;
            Unseen = null;
            return outcome;
        }

        /// <summary>
        /// 모두 비운다(계정이 바뀜). 앞 계정의 상태·기억한 요청·보이지 않은 결과를 남기지 않고, 나가 있던 요청의 늦은 응답은 버린다.
        /// </summary>
        public void Reset()
        {
            _epoch++;
            _statusStamp = 0;
            _pendingId = null;
            Status = null;
            Unseen = null;
            LoadingStatus = false;
            Opening = false;
            Changed?.Invoke();
        }
    }
}
