using System;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Npc.Memory;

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

        /// <summary>
        /// 이름 짓기 반응을 청했을 때 이 요청이 말하는 이름 바꾸기. 그 밖의 입력이거나 남겨 둔 것이 없었으면 null.
        /// 대사를 만드는 사이 이름이 또 바뀌면 남겨 둔 것이 새것으로 바뀐다. 마무리할 때 이것과 같은 것일 때만 지워,
        /// 예전 이름의 대사를 띄운 것으로 새 이름의 반응까지 지우지 않는다.
        /// </summary>
        internal NpcNamingReaction Naming { get; }

        /// <summary><see cref="Today"/>가 서버 날짜를 받기 전의 기기 시계 날짜인지. 기억을 남길 때 함께 적는다.</summary>
        public bool DeviceDated { get; }

        internal NpcDialogueTurn(int relicId, SpiritDialogueInput input, DateTime today, NpcContext context,
            NpcNamingReaction naming = null, bool deviceDated = false)
        {
            Naming = naming;
            DeviceDated = deviceDated;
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
