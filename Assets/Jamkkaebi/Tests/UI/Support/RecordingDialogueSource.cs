using System;
using System.Collections;
using System.Collections.Generic;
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

        /// <summary>요청마다 함께 받은 정령의 상태. <see cref="Requests"/>와 같은 순서다.</summary>
        public List<SpiritDialogueState> States { get; } = new List<SpiritDialogueState>();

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

        public IEnumerator Request(int relicId, SpiritDialogueInput input, SpiritDialogueState state,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking = null)
        {
            Requests.Add((relicId, input));
            States.Add(state);
            if (thinking != null) _thinking.Add(thinking);
            SpiritDialogueLine line = Reply != null ? Reply(input) : new SpiritDialogueLine(input.ToString());
            if (DelaySeconds > 0)
            {
                // 코루틴이 멈추면 대사는 끝내 오지 않는다. 화면이 닫으며 코루틴을 실제로 멈추는지 볼 수 있다.
                float until = Time.realtimeSinceStartup + DelaySeconds;
                while (Time.realtimeSinceStartup < until) yield return null;
            }
            if (Hold) _pending.Add(() => Shown.Add(completed(line)));
            else Shown.Add(completed(line));
            yield break;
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
