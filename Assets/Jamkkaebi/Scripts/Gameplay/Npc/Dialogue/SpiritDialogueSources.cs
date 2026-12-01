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
        /// <param name="memoryFilePath">
        /// 대화 기억과 이야기 순서를 남길 파일. Application.persistentDataPath 아래 경로를 준다.
        /// 있으면 읽어 되살리고 반응을 띄울 때마다 남긴다. 생략하면 앱이 켜져 있는 동안만 기억한다.
        /// </param>
        /// <exception cref="ArgumentNullException">clock이 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">패키지의 대사 자료를 읽지 못한 경우.</exception>
        /// <param name="device">기기 안의 대사 모델 설정. 생략하면 쓰지 않는다. 주어도 스위치와 기기 조건을 채웠을 때만 붙는다.</param>
        public static NpcSpiritDialogueSource CreateNpc(GameClock clock, string memoryFilePath = null, NpcDeviceSetup device = null)
        {
            return new NpcSpiritDialogueSource(NpcDialogueService.Create(clock, memoryFilePath, device));
        }
    }
}
