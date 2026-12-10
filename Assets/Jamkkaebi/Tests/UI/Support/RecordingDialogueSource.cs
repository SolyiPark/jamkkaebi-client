using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.Support
{
    /// <summary>
    /// 대사 요청 경계의 대역. 받은 요청과 취소를 기록하고, 대사를 돌려주는 시점을 테스트가 정한다.
    /// </summary>
    /// <remarks>
    /// 붙잡는 중(<see cref="Hold"/>)에 온 요청은 <see cref="Release"/>를 부를 때까지 대사를 돌려주지 않는다.
    /// 실제 구현과 달리 취소된 요청도 Release하면 돌려준다. 화면이 늦게 온 대사를 스스로 버리는지 보기 위해서다.
    /// </remarks>
    public sealed class RecordingDialogueSource : ISpiritDialogueSource
    {
        private readonly List<Action> _pending = new List<Action>();
        private readonly List<Action<string>> _thinking = new List<Action<string>>();

        /// <summary>true인 동안 온 요청은 대사를 미룬다.</summary>
        public bool Hold { get; set; }

        /// <summary>
        /// 0보다 크면 대사를 돌려주기 전에 실제 프레임을 넘기며 이만큼(초) 기다린다. 코루틴이 이어 도는 Play에서만 쓴다.
        /// 모델을 기다리는 생성기처럼, 기다리는 사이에 코루틴이 멈추면 대사를 돌려주지 않는다.
        /// </summary>
        public float DelaySeconds { get; set; }

        /// <summary>돌려줄 반응. 정하지 않으면 입력 이름을 대사로 하는 몸짓 없는 반응을 돌려준다.</summary>
        public Func<SpiritDialogueInput, SpiritDialogueLine> Reply { get; set; }

        /// <summary>이야기가 없다고 답할 정령. 여기에 없는 정령은 이야기가 있다고 답한다.</summary>
        public HashSet<int> WithoutStories { get; } = new HashSet<int>();

        public List<(int relicId, SpiritDialogueInput input)> Requests { get; } = new List<(int, SpiritDialogueInput)>();

        /// <summary>요청마다 함께 받은 정령의 상태. <see cref="Requests"/>와 같은 순서다. 손님으로 청한 요청은 모르는 상태로 남긴다.</summary>
        public List<SpiritDialogueState> States { get; } = new List<SpiritDialogueState>();

        /// <summary>손님으로 청한 요청(<see cref="RequestVisit"/>)마다 함께 받은 방문 기록. 온 순서다. 그 요청은 <see cref="Requests"/>에도 Visit 입력으로 남는다.</summary>
        public List<(int relicId, SpiritVisitor visitor)> Visits { get; } = new List<(int, SpiritVisitor)>();

        /// <summary>화면이 대사를 띄웠다고 답했는지. 대사를 전달한 순서다.</summary>
        public List<bool> Shown { get; } = new List<bool>();

        public List<int> Cancels { get; } = new List<int>();

        /// <summary>미뤄 둔 대사 수.</summary>
        public int PendingCount => _pending.Count;

        /// <summary>미뤄 둔 대사를 온 순서대로 모두 전달한다.</summary>
        public void Release()
        {
            var pending = new List<Action>(_pending);
            _pending.Clear();
            foreach (Action respond in pending) respond();
        }

        /// <summary>
        /// 받은 요청 모두에 생각 중 글을 알린다. 실제 구현과 달리 이미 응답했거나 취소된 요청에도 알린다.
        /// 화면이 늦게 온 알림을 스스로 버리는지 보기 위해서다.
        /// </summary>
        public void Think(string text)
        {
            foreach (Action<string> notify in new List<Action<string>>(_thinking)) notify(text);
        }

        public bool HasStories(int relicId) => !WithoutStories.Contains(relicId);

        /// <summary>감사를 전하지 못한 정령. 테스트가 직접 넣거나 <see cref="RememberCare"/>로 들어온다. 화면이 감사 대사를 띄웠다고 답하면 뺀다.</summary>
        public HashSet<int> Owing { get; } = new HashSet<int>();

        /// <summary>받은 관리 알림. 온 순서다.</summary>
        public List<(int relicId, SpiritDialogueState before, Clarity? clarityAfter)> Cares { get; } =
            new List<(int, SpiritDialogueState, Clarity?)>();

        public void RememberCare(int relicId, SpiritDialogueState before, Clarity? clarityAfter)
        {
            Cares.Add((relicId, before, clarityAfter));
            Owing.Add(relicId);
        }

        public bool OwesThanks(int relicId) => Owing.Contains(relicId);

        /// <summary>
        /// 처음 깨어남의 감사를 전하지 못한 정령. 테스트가 직접 넣거나 <see cref="RememberAwakening"/>으로 들어온다.
        /// 화면이 그 대사를 띄웠다고 답하면 뺀다.
        /// </summary>
        public HashSet<int> Awakened { get; } = new HashSet<int>();

        /// <summary>받은 처음 깨어남 알림. 온 순서다.</summary>
        public List<int> Awakenings { get; } = new List<int>();

        public void RememberAwakening(int relicId)
        {
            Awakenings.Add(relicId);
            Awakened.Add(relicId);
        }

        public bool OwesAwakening(int relicId) => Awakened.Contains(relicId);

        /// <summary>
        /// 이름 짓기 반응을 보이지 못한 정령. 테스트가 직접 넣거나 <see cref="RememberNaming"/>으로 들어온다.
        /// 화면이 그 대사를 띄웠다고 답하면 뺀다.
        /// </summary>
        public HashSet<int> Named { get; } = new HashSet<int>();

        /// <summary>받은 이름 저장 알림. 온 순서다.</summary>
        public List<(int relicId, string previousName, string name, string defaultName, bool reset)> Namings { get; } =
            new List<(int, string, string, string, bool)>();

        public void RememberNaming(int relicId, string previousName, string name, string defaultName, bool reset)
        {
            Namings.Add((relicId, previousName, name, defaultName, reset));
            Named.Add(relicId);
        }

        public bool OwesNaming(int relicId) => Named.Contains(relicId);

        /// <summary>받은 미리 읽기 알림. 온 순서다.</summary>
        public List<int> Prepares { get; } = new List<int>();

        public void Prepare(int relicId) => Prepares.Add(relicId);

        /// <summary>받은 "앞으로 이야기할 수 있음" 알림. 온 순서다.</summary>
        public List<(int relicId, SpiritDialogueState state, string currentName, string defaultName)> Expects { get; } =
            new List<(int, SpiritDialogueState, string, string)>();

        public void Expect(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            Expects.Add((relicId, state, currentName, defaultName));

        /// <summary>받은 "이름을 곧 지어 줄 수 있음" 알림. 온 순서다.</summary>
        public List<(int relicId, SpiritDialogueState state, string currentName, string defaultName)> NamingExpects { get; } =
            new List<(int, SpiritDialogueState, string, string)>();

        public void ExpectNaming(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            NamingExpects.Add((relicId, state, currentName, defaultName));

        /// <summary>받은 "홈에 놓인 정령" 알림. 온 순서이고, 하나마다 그때 놓인 정령의 relicId다.</summary>
        public List<List<int>> PlacedSpirits { get; } = new List<List<int>>();

        public void SetPlacedSpirits(IEnumerable<int> relicIds)
        {
            if (relicIds == null) throw new ArgumentNullException(nameof(relicIds));
            PlacedSpirits.Add(new List<int>(relicIds));
        }

        /// <summary>대사를 미리 만들어 두는 구현인 척할지. 테스트가 정한다.</summary>
        public bool MakesLinesAhead { get; set; }

        /// <summary>대사 모델을 올리는 중인 척할지. 테스트가 정한다.</summary>
        public bool ModelLoading { get; set; }

        /// <summary>미리 만든 대사의 찬 비율인 척할 값(0~1). 1이 되면 <see cref="WaitForLines"/>가 끝난다. 테스트가 정한다.</summary>
        public float LinesFraction { get; set; }

        /// <summary><see cref="WaitForLines"/>를 부른 때의 한도. 온 순서다.</summary>
        public List<TimeSpan> LineWaits { get; } = new List<TimeSpan>();

        public IEnumerator WaitForLines(TimeSpan max, Action<float> progress = null, Action<string> finished = null)
        {
            LineWaits.Add(max);
            while (LinesFraction < 1)
            {
                progress?.Invoke(LinesFraction);
                yield return null;
            }
            progress?.Invoke(1);
            finished?.Invoke("다 참");
        }

        public IEnumerator Request(int relicId, SpiritDialogueInput input, SpiritDialogueState state,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking = null) =>
            Respond(relicId, input, state, null, completed, thinking);

        public IEnumerator RequestVisit(int relicId, SpiritVisitor visitor, Func<SpiritDialogueLine, bool> completed,
            Action<string> thinking = null) =>
            Respond(relicId, SpiritDialogueInput.Visit, SpiritDialogueState.Unknown, visitor, completed, thinking);

        /// <summary>요청을 기록하고 대사를 돌려준다. 실제 구현처럼 코루틴을 처음 돌릴 때 기록한다.</summary>
        private IEnumerator Respond(int relicId, SpiritDialogueInput input, SpiritDialogueState state, SpiritVisitor visitor,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking)
        {
            Requests.Add((relicId, input));
            if (visitor != null) Visits.Add((relicId, visitor));
            States.Add(state);
            if (thinking != null) _thinking.Add(thinking);
            SpiritDialogueLine line = Reply != null ? Reply(input) : new SpiritDialogueLine(input.ToString());
            if (DelaySeconds > 0)
            {
                // 코루틴이 멈추면 대사는 끝내 오지 않는다. 화면이 닫으며 코루틴을 실제로 멈추는지 볼 수 있다.
                float until = Time.realtimeSinceStartup + DelaySeconds;
                while (Time.realtimeSinceStartup < until) yield return null;
            }
            if (Hold) _pending.Add(() => Deliver(relicId, input, line, completed));
            else Deliver(relicId, input, line, completed);
            yield break;
        }

        private void Deliver(int relicId, SpiritDialogueInput input, SpiritDialogueLine line, Func<SpiritDialogueLine, bool> completed)
        {
            bool shown = completed(line);
            Shown.Add(shown);
            // 실제 구현처럼, 감사 대사를 화면이 띄웠을 때만 전한 것으로 친다.
            if (shown && input == SpiritDialogueInput.Care) Owing.Remove(relicId);
            if (shown && input == SpiritDialogueInput.Awaken) Awakened.Remove(relicId);
            if (shown && input == SpiritDialogueInput.Name) Named.Remove(relicId);
        }

        /// <summary>null이 아니면 취소가 이 예외로 실패한다. 취소가 실패해도 화면이 잠금을 되돌리는지 볼 때 쓴다.</summary>
        public Exception CancelFailure { get; set; }

        public void Cancel(int relicId)
        {
            Cancels.Add(relicId);
            if (CancelFailure != null) throw CancelFailure;
        }
    }
}
