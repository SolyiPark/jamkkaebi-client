using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>조회 한 번으로 전달할 전시 패키지. 서버 DTO와 구분되는 모의 어댑터의 출력입니다.</summary>
    public sealed class ExhibitionSnapshot
    {
        public string OwnerCode { get; }
        public string CapturedAt { get; }
        public bool HasGrid { get; }
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<SnapshotPlacement> Placements { get; }
        public IReadOnlyList<string> ParseWarnings { get; }
        public string GiftState { get; }
        public bool VisitRewardAvailable { get; }

        /// <summary>
        /// 구경하는 손님(나)의 방문 기록. 친구의 도깨비가 처음 온 친구인지 여러 번 온 친구인지 알아보는 데 쓴다.
        /// 응답에 없으면(모의 모드, 그 값을 보내지 않는 서버) <see cref="SpiritVisitor.Unknown"/>이다.
        /// </summary>
        public SpiritVisitor Visitor { get; }

        /// <summary>소유자·배치 목록·격자·캡처 시각과 일일 행동 상태, 손님의 방문 기록을 보관합니다.</summary>
        public ExhibitionSnapshot(string code, IEnumerable<SnapshotPlacement> placements, bool hasGrid = true,
            int width = 7, int height = 7, string capturedAt = "2026-10-08 15:00", string giftState = "AVAILABLE", bool visitRewardAvailable = true,
            IEnumerable<string> parseWarnings = null, SpiritVisitor visitor = null)
        {
            OwnerCode = code; CapturedAt = capturedAt; HasGrid = hasGrid; Width = width; Height = height;
            GiftState = giftState; VisitRewardAvailable = visitRewardAvailable;
            Visitor = visitor ?? SpiritVisitor.Unknown;
            Placements = System.Array.AsReadOnly(placements.ToArray());
            ParseWarnings = System.Array.AsReadOnly((parseWarnings ?? System.Array.Empty<string>()).ToArray());
        }
    }
}
