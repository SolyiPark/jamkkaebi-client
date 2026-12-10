using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사 생성기가 없을 때 쓰는 빈 구현. 요청마다 대사 없는 반응을 그 자리에서 돌려주고, 들려줄 이야기는 없다고 답한다.
    /// 셸 없이 홈 씬이나 친구 씬만 열었을 때 화면이 이것을 쓴다.
    /// </summary>
    public sealed class SilentSpiritDialogueSource : ISpiritDialogueSource
    {
        private static readonly SpiritDialogueLine NoLine = new SpiritDialogueLine(null);

        public bool HasStories(int relicId) => false;

        public void RememberCare(int relicId, SpiritDialogueState before, Clarity? clarityAfter)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (before == null) throw new ArgumentNullException(nameof(before));
        }

        public bool OwesThanks(int relicId) => false;

        public void RememberAwakening(int relicId)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
        }

        public bool OwesAwakening(int relicId) => false;

        public void RememberNaming(int relicId, string previousName, string name, string defaultName, bool reset)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
        }

        public bool OwesNaming(int relicId) => false;

        public void Prepare(int relicId)
        {
        }

        public void Expect(int relicId, SpiritDialogueState state, string currentName, string defaultName)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
        }

        public void ExpectNaming(int relicId, SpiritDialogueState state, string currentName, string defaultName)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
        }

        public void SetPlacedSpirits(IEnumerable<int> relicIds)
        {
            if (relicIds == null) throw new ArgumentNullException(nameof(relicIds));
        }

        public bool MakesLinesAhead => false;

        public bool ModelLoading => false;

        public IEnumerator WaitForLines(TimeSpan max, Action<float> progress = null, Action<string> finished = null)
        {
            finished?.Invoke(NoLinesAhead);
            return Done();
        }

        /// <summary>미리 만들지 않아 기다리지 않았을 때 <see cref="WaitForLines"/>가 알리는 글.</summary>
        public const string NoLinesAhead = "대사를 미리 만들지 않음";

        public IEnumerator Request(int relicId, SpiritDialogueInput input, SpiritDialogueState state,
            Func<SpiritDialogueLine, bool> completed, Action<string> thinking = null)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (input == SpiritDialogueInput.Visit)
                throw new ArgumentException("손님 관람은 RequestVisit으로 청합니다.", nameof(input));
            completed(NoLine);
            return Done();
        }

        public IEnumerator RequestVisit(int relicId, SpiritVisitor visitor, Func<SpiritDialogueLine, bool> completed,
            Action<string> thinking = null)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (visitor == null) throw new ArgumentNullException(nameof(visitor));
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            completed(NoLine);
            return Done();
        }

        public void Cancel(int relicId)
        {
        }

        private static IEnumerator Done()
        {
            yield break;
        }
    }
}
