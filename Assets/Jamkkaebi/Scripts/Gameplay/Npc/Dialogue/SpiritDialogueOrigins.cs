using System;
using Jamkkaebi.Npc;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>대사 생성기의 응답에서 대사가 나온 길(<see cref="SpiritDialogueOrigin"/>)을 가린다.</summary>
    public static class SpiritDialogueOrigins
    {
        /// <summary>응답이 어느 길로 나왔는지. 응답이 없으면 <see cref="SpiritDialogueOrigin.None"/>.</summary>
        public static SpiritDialogueOrigin Of(NpcResponse response) =>
            response == null ? SpiritDialogueOrigin.None : Of(response.ShouldShow, response.UsedFallback, response.Note);

        /// <summary>
        /// 응답의 값으로 가린다. 생성기는 미리 만든 대사와 고정 대사를 설명 글(<see cref="NpcResponse.Note"/>)로만 알려 준다.
        /// </summary>
        /// <param name="shouldShow">띄울 응답인지.</param>
        /// <param name="usedFallback">규칙 기반 기본 대사로 답했는지.</param>
        /// <param name="note">생성기가 적은 설명 글. 없으면 null.</param>
        public static SpiritDialogueOrigin Of(bool shouldShow, bool usedFallback, string note)
        {
            if (!shouldShow) return SpiritDialogueOrigin.None;
            note = note ?? string.Empty;
            // 기다려 꺼낸 것의 글에 "미리 만든 대사"가 들어 있다. 긴 쪽을 먼저 본다.
            if (note.Contains(NpcRequestManager.PrefetchWaitedNote)) return SpiritDialogueOrigin.PrefetchedAfterWait;
            if (note.Contains(NpcRequestManager.PrefetchedNote)) return SpiritDialogueOrigin.Prefetched;
            if (note.Contains(NpcRequestManager.FixedLinesNote)) return SpiritDialogueOrigin.Fixed;
            return usedFallback ? SpiritDialogueOrigin.Default : SpiritDialogueOrigin.Generated;
        }

        /// <summary>화면과 기록에 쓰는 이름.</summary>
        /// <exception cref="ArgumentException">origin이 정의되지 않은 값인 경우.</exception>
        public static string Label(SpiritDialogueOrigin origin)
        {
            switch (origin)
            {
                case SpiritDialogueOrigin.None: return "대사 없음";
                case SpiritDialogueOrigin.Fixed: return "정해진 대사";
                case SpiritDialogueOrigin.Prefetched: return "미리 만든 대사";
                case SpiritDialogueOrigin.PrefetchedAfterWait: return "기다려 꺼낸 미리 만든 대사";
                case SpiritDialogueOrigin.Generated: return "그 자리에서 생성";
                case SpiritDialogueOrigin.Default: return "기본 대사";
                default: throw new ArgumentException($"대사가 나온 길 {origin}은(는) 정의되지 않았습니다.", nameof(origin));
            }
        }
    }
}
