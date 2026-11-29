using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;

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

        /// <summary>true인 동안 온 요청은 대사를 미룬다.</summary>
        public bool Hold { get; set; }

        /// <summary>돌려줄 반응. 정하지 않으면 입력 이름을 대사로 하는 몸짓 없는 반응을 돌려준다.</summary>
        public Func<SpiritDialogueInput, SpiritDialogueLine> Reply { get; set; }

        public List<(int relicId, SpiritDialogueInput input)> Requests { get; } = new List<(int, SpiritDialogueInput)>();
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

        public IEnumerator Request(int relicId, SpiritDialogueInput input, Action<SpiritDialogueLine> completed)
        {
            Requests.Add((relicId, input));
            SpiritDialogueLine line = Reply != null ? Reply(input) : new SpiritDialogueLine(input.ToString());
            if (Hold) _pending.Add(() => completed(line));
            else completed(line);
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
