using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Debug = UnityEngine.Debug;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사 요청 경계를 NPC 대사 생성기로 채운 구현. 요청 하나의 수명(만들기, 기다리기, 마무리)을 책임진다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 요청마다 마무리(<see cref="NpcDialogueService.Finish"/>)를 꼭 한 번 한다. 화면이 띄웠다고 답함, 버렸다고 답함,
    /// <see cref="Cancel"/>, 같은 정령의 새 요청 가운데 먼저 온 것에서 한다.
    /// </item>
    /// <item>
    /// 화면은 코루틴을 멈추는 방식으로 요청을 버린다. 그래서 마무리는 코루틴이 아니라 여기서 갖고 있는 요청 기록에서 한다.
    /// 멈춘 코루틴이 남긴 요청은 화면이 이어서 부르는 Cancel이나 다음 요청이 정리한다.
    /// </item>
    /// <item>응답이 이미 준비돼 있으면 프레임을 넘기지 않고 그 자리에서 돌려준다. 규칙 기반 기본 대사가 그렇다.</item>
    /// </list>
    /// </remarks>
    public sealed class NpcSpiritDialogueSource : ISpiritDialogueSource, IDisposable
    {
        private readonly NpcDialogueService _service;
        private readonly Dictionary<int, Pending> _pending = new Dictionary<int, Pending>();

        /// <exception cref="ArgumentNullException">service가 null인 경우.</exception>
        public NpcSpiritDialogueSource(NpcDialogueService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
        }

        public bool HasStories(int relicId) => _service.HasStories(relicId);

        public void RememberCare(int relicId, SpiritDialogueState before, Clarity? clarityAfter) =>
            _service.RememberCare(relicId, before, clarityAfter);

        public bool OwesThanks(int relicId) => _service.OwesThanks(relicId);

        public void RememberAwakening(int relicId) => _service.RememberAwakening(relicId);

        public bool OwesAwakening(int relicId) => _service.OwesAwakening(relicId);

        public void RememberNaming(int relicId, string previousName, string name, string defaultName, bool reset) =>
            _service.RememberNaming(relicId, previousName, name, defaultName, reset);

        public bool OwesNaming(int relicId) => _service.OwesNaming(relicId);

        public void Prepare(int relicId) => _service.Prepare(relicId);

        public void Expect(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            _service.Expect(relicId, state, currentName, defaultName);

        public void ExpectNaming(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            _service.ExpectNaming(relicId, state, currentName, defaultName);

        public void SetPlacedSpirits(IEnumerable<int> relicIds) => _service.SetPlacedSpirits(relicIds);

        public bool MakesLinesAhead => _service.MakesLinesAhead;

        public bool ModelLoading => _service.ModelLoading;

        public IEnumerator WaitForLines(TimeSpan max, Action<float> progress = null, Action<string> finished = null)
        {
            if (!_service.MakesLinesAhead)
            {
                finished?.Invoke(SilentSpiritDialogueSource.NoLinesAhead);
                yield break;
            }
            // 패키지는 진행률을 다른 스레드에서 알린다. 마지막 것만 받아 두고 화면 스레드에서 읽어 알린다.
            var latest = new LatestProgress();
            Task<NpcPrefetchProgress> waiting = _service.WaitForLinesAsync(max, latest);
            float shown = -1;
            while (!waiting.IsCompleted)
            {
                NpcPrefetchProgress now = latest.Value;
                if (now != null && now.Fraction != shown)
                {
                    shown = now.Fraction;
                    progress?.Invoke(shown);
                }
                yield return null;
            }
            // 패키지의 기다리기는 예외를 던지지 않는다. 그래도 실패하면 결과 대신 까닭을 남긴다(로딩은 그대로 넘어간다).
            string summary;
            if (waiting.Status == TaskStatus.RanToCompletion)
            {
                NpcPrefetchProgress result = waiting.Result;
                progress?.Invoke(result.Fraction);
                summary = result.ToString();
            }
            else
            {
                summary = $"미리 만든 대사를 기다리지 못함: {waiting.Exception?.GetBaseException().Message ?? "취소됨"}";
            }
            Debug.Log("[NPC] " + summary);
            DevLog.Write(DevLog.Prefetch, "로딩 화면의 기다리기 끝: " + summary);
            finished?.Invoke(summary);
        }

        /// <summary>마지막으로 알린 진행률만 들고 있는다. 어느 스레드에서 알려도 된다.</summary>
        private sealed class LatestProgress : IProgress<NpcPrefetchProgress>
        {
            private volatile NpcPrefetchProgress _value;

            public NpcPrefetchProgress Value => _value;

            public void Report(NpcPrefetchProgress value) => _value = value;
        }

        /// <summary>진행 중인 요청을 모두 버리고 모델을 내린다. 셸이 내려갈 때 부른다.</summary>
        public void Dispose()
        {
            foreach (Pending pending in new List<Pending>(_pending.Values)) Settle(pending, null);
            _service.Dispose();
        }

        /// <summary>
        /// 아직 남기지 못한 대화 기억과 이야기 순서가 있으면 파일에 남긴다. 앱이 일시정지되거나 꺼질 때 셸이 부른다.
        /// 띄운 반응은 그때마다 이미 남기므로, 보통은 앞서 쓰지 못한 것이 있을 때만 일을 한다.
        /// </summary>
        /// <returns>파일에 남겼으면 true.</returns>
        public bool Save()
        {
            bool saved = _service.Save();
            // 미리 만든 대사 파일이 붙어 있으면 함께 쓴다. 모바일에서는 일시정지 뒤에 앱이 그대로 꺼질 수 있다.
            _service.SaveLines();
            return saved;
        }

        public IEnumerator Request(int relicId, SpiritDialogueInput input, SpiritDialogueState state,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking = null)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (input == SpiritDialogueInput.Visit)
                throw new ArgumentException("손님 관람은 RequestVisit으로 청합니다.", nameof(input));

            // 같은 정령의 앞선 요청을 먼저 마무리한다. 그 요청이 고른 이야기를 되돌린 뒤에 새 요청이 이야기를 고르게 한다.
            // 요청 관리자에는 취소를 알리지 않는다. 그 취소는 화면을 열며 시작한 미리 읽기까지 멈추는데,
            // 첫 대사 요청은 그 미리 읽기에 이어서 읽어야 빨라진다. 앞선 요청은 새 요청이 오면 요청 관리자가 스스로 버린다.
            DropPending(relicId);
            return Send(_service.Begin(relicId, input, state), completed, thinking);
        }

        public IEnumerator RequestVisit(int relicId, SpiritVisitor visitor, Func<SpiritDialogueLine, bool> completed,
            Action<string> thinking = null)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (visitor == null) throw new ArgumentNullException(nameof(visitor));
            if (completed == null) throw new ArgumentNullException(nameof(completed));

            // 주인으로 청한 요청과 같은 자리를 쓴다. 손님 관람은 이야기를 고르지 않지만, 같은 정령의 요청은 하나만 둔다.
            DropPending(relicId);
            return Send(_service.BeginVisit(relicId, visitor), completed, thinking);
        }

        /// <summary>만든 요청을 진행 중으로 두고 요청 관리자에 보낸다. 돌려준 코루틴이 응답을 기다려 화면에 알린다.</summary>
        private IEnumerator Send(NpcDialogueTurn turn, Func<SpiritDialogueLine, bool> completed, Action<string> thinking)
        {
            var pending = new Pending(turn);
            _pending[turn.RelicId] = pending;
            pending.Response = _service.RequestAsync(turn, pending.Cancellation.Token, pending);
            return Wait(pending, completed, thinking);
        }

        public void Cancel(int relicId)
        {
            DropPending(relicId);
            // 보낸 요청이 없어도 알린다. 상세 조회를 기다리는 중에 화면을 닫으면 요청은 없지만
            // 화면을 열며 시작한 미리 읽기는 돌고 있다. 요청 관리자의 취소가 그것도 멈춘다.
            _service.Cancel(relicId);
        }

        /// <summary>그 정령의 진행 중인 요청이 있으면 띄우지 못한 것으로 마무리하고 그 요청의 생성을 멈춘다. 미리 읽기는 건드리지 않는다.</summary>
        private void DropPending(int relicId)
        {
            if (!_pending.TryGetValue(relicId, out Pending pending)) return;
            Settle(pending, null);
            pending.Cancellation.Cancel();
        }

        private IEnumerator Wait(Pending pending, Func<SpiritDialogueLine, bool> completed, Action<string> thinking)
        {
            while (!pending.Response.IsCompleted)
            {
                if (pending.Settled) yield break;
                // 생각 중 글은 생성기가 다른 스레드에서 알릴 수 있다. 여기(화면의 스레드)에서 꺼내 전한다.
                string notice = pending.TakeThinking();
                if (notice != null) thinking?.Invoke(notice);
                yield return null;
            }
            // 기다리는 사이에 취소됐거나 새 요청에 밀렸으면 화면에 알리지 않는다.
            if (pending.Settled) yield break;

            // 요청 관리자는 예외를 던지지 않는다. 그래도 실패했으면 띄울 것이 없는 응답으로 다룬다.
            NpcResponse response = pending.Response.Status == TaskStatus.RanToCompletion ? pending.Response.Result : null;
            // 모델을 불렀는데 기본 대사로 대신했으면 이유를 콘솔에 남긴다. 화면에는 "음..." 뒤에 기본 대사가 뜰 뿐이라
            // 남기지 않으면 모델의 대사가 버려지고 있는지 알 수 없다. 취소된 요청은 위에서 이미 빠졌다.
            // 시간 초과처럼 모델의 결과를 받지 못한 채 넘어간 경우에는 모델의 결과(SlmAttempt)가 없다. 모델이 올라와 있고
            // 모델로 만드는 입력이면 그때도 남긴다. 이야기와 처음 깨어남은 늘 정해진 대사라 남기지 않는다.
            if (response != null && response.UsedFallback && (response.SlmAttempt != null || UsesModel(pending.Turn.Input)))
            {
                string attempt = response.SlmAttempt != null
                    ? $" ({response.SlmAttempt.FailReason}: {response.SlmAttempt.FailDetail})"
                    : string.Empty;
                Debug.Log($"도깨비 {pending.Turn.RelicId}의 대사를 모델 대신 기본 대사로 답했습니다. {response.Note}{attempt}");
            }
            bool shown = false;
            try
            {
                shown = completed(_service.LineOf(response));
            }
            finally
            {
                // 화면이 받았는지 안 뒤에 남긴다. 버린 응답이 띄운 대사처럼 보이지 않게 가른다.
                LogOrigin(pending, response, shown);
                Settle(pending, shown ? response : null);
            }
        }

        /// <summary>
        /// 디버그 기록에 이 대사가 어느 길로 나왔는지, 말을 건 뒤 얼마 만에 나왔는지를 남긴다. 기록이 꺼져 있으면 아무 일도 하지 않는다.
        /// 모델로 만들 입력인데 기본 대사가 나왔으면 요청의 상황 문장도 남겨, 미리 만든 견본의 상황 문장과 견줄 수 있게 한다.
        /// </summary>
        private void LogOrigin(Pending pending, NpcResponse response, bool shown)
        {
            if (!DevLog.Enabled) return;
            if (!shown)
            {
                // 띄우지 않은 응답은 대사 갈래에 넣지 않는다. 로그 창의 "최근 대사"는 화면에 뜬 것만 가리킨다.
                DevLog.Write(DevLog.Prefetch, $"도깨비 {pending.Turn.RelicId} {pending.Turn.Input}의 응답을 화면이 받지 않아 띄우지 않음");
                return;
            }
            SpiritDialogueOrigin origin = SpiritDialogueOrigins.Of(response);
            NpcDialogueTurn turn = pending.Turn;
            string line = $"도깨비 {turn.RelicId} {turn.Input} → {SpiritDialogueOrigins.Label(origin)} · " +
                          $"{pending.Elapsed.TotalSeconds:0.00}초";
            if (!string.IsNullOrEmpty(response?.Note)) line += $" | {response.Note}";
            if (response?.SlmAttempt != null && response.SlmAttempt.FailReason != FailReason.None)
                line += $" ({response.SlmAttempt.FailReason}: {response.SlmAttempt.FailDetail})";
            if (origin == SpiritDialogueOrigin.Default && UsesModel(turn.Input))
                line += $" | 상황: {turn.Context.Request.Situation}";
            DevLog.Write(DevLog.Dialogue, line);
        }

        /// <summary>모델과 미리 만든 대사의 지금 상태 한 줄. 달라진 것은 디버그 기록에 남긴다. 디버그 화면이 주기적으로 부른다.</summary>
        public string ReportProgress() => _service.ReportProgress();

        /// <summary>모델이 올라와 있고 그 입력의 대사를 모델로 만드는지. 이야기와 처음 깨어남은 모델을 부르지 않는다.</summary>
        private bool UsesModel(SpiritDialogueInput input) =>
            _service.ModelReady && input != SpiritDialogueInput.ListenStory && input != SpiritDialogueInput.Awaken;

        private void Settle(Pending pending, NpcResponse shown)
        {
            if (pending.Settled) return;
            pending.Settled = true;
            if (_pending.TryGetValue(pending.Turn.RelicId, out Pending current) && current == pending)
                _pending.Remove(pending.Turn.RelicId);
            _service.Finish(pending.Turn, shown);
        }

        /// <summary>진행 중인 요청 하나의 기록. 생성기의 생각 중 알림도 여기로 받는다.</summary>
        private sealed class Pending : IProgress<string>
        {
            private string _thinking;
            private readonly Stopwatch _clock = Stopwatch.StartNew();

            /// <summary>요청을 만든 뒤 흐른 시간.</summary>
            public TimeSpan Elapsed => _clock.Elapsed;

            public NpcDialogueTurn Turn { get; }
            public CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();
            public Task<NpcResponse> Response { get; set; }

            /// <summary>마무리했는지. 한 번 마무리한 요청은 화면에 알리지 않는다.</summary>
            public bool Settled { get; set; }

            public Pending(NpcDialogueTurn turn)
            {
                Turn = turn;
            }

            public void Report(string value) => Interlocked.Exchange(ref _thinking, value);

            /// <summary>받아 둔 생각 중 글을 한 번 꺼낸다. 없으면 null.</summary>
            public string TakeThinking() => Interlocked.Exchange(ref _thinking, null);
        }
    }
}
