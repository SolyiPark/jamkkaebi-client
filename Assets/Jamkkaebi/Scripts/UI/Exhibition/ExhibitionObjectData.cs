using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>로컬 표현과 서버 소유 객체의 식별자를 분리한 불변 배치 데이터.</summary>
    public abstract class ExhibitionObjectData
    {
        public string LocalId { get; }
        public int ServerId { get; }
        public abstract string Type { get; }
        public bool Placed { get; }
        public Vector2Int Cell { get; }
        public Vector2Int Footprint { get; }
        public int QuarterTurns { get; }
        /// <summary>좌우로 뒤집어 놓았는지. 건물만 쓴다.</summary>
        public bool Flipped { get; }
        public string Key => Type + ":" + ServerId;

        /// <summary>로컬 식별자·서버 ID·배치 여부·논리 좌표와 크기·회전을 고정합니다.</summary>
        protected ExhibitionObjectData(string localId, int serverId, bool placed, Vector2Int cell,
            Vector2Int footprint, int quarterTurns, bool flipped = false)
        {
            LocalId = localId; ServerId = serverId; Placed = placed; Cell = cell;
            Footprint = footprint; QuarterTurns = quarterTurns; Flipped = flipped;
        }
    }
}
