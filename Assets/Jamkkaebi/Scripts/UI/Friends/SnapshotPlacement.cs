using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>스냅샷의 저장 배치. 런타임 이동 상태와 분리한 읽기 전용 값입니다.</summary>
    /// <remarks>
    /// 건물은 기준 칸(<see cref="Anchor"/>, 두 축의 값이 가장 작은 칸)부터 2×2를 차지하고 도깨비는 한 칸을 차지한다.
    /// 서버의 배치 계약과 내 홈(<c>ExhibitionPlaceable.Footprint</c>)이 같은 크기를 쓴다. 건물의 레벨은 읽지 않는다(강화는 기획에서 뺐다).
    /// </remarks>
    public sealed class SnapshotPlacement
    {
        private static readonly Vector2Int BuildingSize = new Vector2Int(2, 2);

        public bool IsBuilding { get; }
        public int Id { get; }
        public string Name { get; }
        public string Stage { get; }
        public Vector2Int Anchor { get; }

        /// <summary>건물을 좌우로 뒤집어 놓았는지. 도깨비는 항상 false다. 뒤집어도 차지하는 칸은 같다.</summary>
        public bool Flipped { get; }

        /// <summary>차지하는 칸 수. 건물 2×2, 도깨비 1×1.</summary>
        public Vector2Int Size => IsBuilding ? BuildingSize : Vector2Int.one;

        public string Key => (IsBuilding ? "BUILDING:" : "SPIRIT:") + Id;

        /// <summary>서버 객체 ID·배치 앵커·이름·단계·건물의 좌우 방향을 불변 배치로 보관합니다.</summary>
        public SnapshotPlacement(bool building, int id, string name, Vector2Int anchor, string stage = "AWAKENED", bool flipped = false)
        { IsBuilding = building; Id = id; Name = name; Anchor = anchor; Stage = stage; Flipped = building && flipped; }

        /// <summary>이 배치가 저장된 자리에서 그 칸을 차지하는지.</summary>
        public bool Covers(Vector2Int cell)
        {
            var size = Size;
            return cell.x >= Anchor.x && cell.y >= Anchor.y && cell.x < Anchor.x + size.x && cell.y < Anchor.y + size.y;
        }
    }
}
