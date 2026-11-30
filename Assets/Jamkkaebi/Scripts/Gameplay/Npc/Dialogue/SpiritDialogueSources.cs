using System;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사 요청 경계를 만들어 주는 곳. UI 어셈블리는 NPC 대사 생성기 패키지를 참조하지 않으므로,
    /// 패키지 타입이 드러나지 않는 이 창구로만 생성기를 붙인다.
    /// </summary>
    public static class SpiritDialogueSources
    {
        /// <summary>패키지에 들어 있는 대사 자료로 NPC 대사 생성기를 붙인 경계를 만든다.</summary>
        /// <param name="clock">대사에 쓸 날짜·시각·닉네임을 주는 게임 시계.</param>
        /// <exception cref="ArgumentNullException">clock이 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">패키지의 대사 자료를 읽지 못한 경우.</exception>
        public static ISpiritDialogueSource CreateNpc(GameClock clock)
        {
            return new NpcSpiritDialogueSource(NpcDialogueService.Create(clock));
        }
    }
}
