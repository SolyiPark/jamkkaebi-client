using System;
using Jamkkaebi.Npc;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사 요청 하나. <see cref="NpcDialogueService.Begin"/>이 만들고 <see cref="NpcDialogueService.Finish"/>가 한 번 마무리한다.
    /// </summary>
    public sealed class NpcDialogueTurn
    {
        private bool _finished;

        public int RelicId { get; }

        /// <summary>화면이 건넨 입력.</summary>
        public SpiritDialogueInput Input { get; }

        /// <summary>요청을 만들 때의 오늘(한국 달력 날짜). 기억을 남길 때 같은 날짜를 써야 며칠 전인지가 맞는다.</summary>
        public DateTime Today { get; }

        /// <summary>패키지의 컨텍스트 구성기가 만든 요청과 마무리 정보.</summary>
        public NpcContext Context { get; }

        internal NpcDialogueTurn(int relicId, SpiritDialogueInput input, DateTime today, NpcContext context)
        {
            RelicId = relicId;
            Input = input;
            Today = today;
            Context = context ?? throw new ArgumentNullException(nameof(context));
        }

        /// <summary>마무리할 차례를 잡는다. 처음 부를 때만 true.</summary>
        internal bool TryFinish()
        {
            if (_finished) return false;
            _finished = true;
            return true;
        }
    }
}
