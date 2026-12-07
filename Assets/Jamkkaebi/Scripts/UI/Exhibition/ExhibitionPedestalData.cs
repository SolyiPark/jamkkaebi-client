using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 유물 받침대의 불변 배치 정보. ServerId는 복원을 마친 유물의 relicId이고, 같은 유물의 도깨비(SPIRIT) 배치와 따로 놓인다.
    /// 한 칸(1×1)을 차지하고 좌우 방향을 가진다.
    /// </summary>
    public sealed class ExhibitionPedestalData : ExhibitionObjectData
    {
        public override string Type => ExhibitionPlaceable.RelicType;

        /// <summary>로컬 인스턴스와 relicId를 분리한 받침대 배치 정보를 만든다.</summary>
        public ExhibitionPedestalData(string localId, int relicId, bool placed, Vector2Int cell, int quarterTurns = 0, bool flipped = false)
            : base(localId, relicId, placed, cell, Vector2Int.one, quarterTurns, flipped) { }
    }
}
