using System.Collections.Generic;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 건물 레벨별 강화 비용(정성)의 기획값(2026-12-05). 2레벨은 상자 구매와 같은 보통 4판, 3레벨은 6판 값이다.
    /// </summary>
    /// <remarks>
    /// 실제 비용은 서버가 정한다. 서버는 다음 레벨 비용만 알려 주므로(<see cref="BuildingNextLevel.Cost"/>),
    /// 강화 팝업은 다음 레벨 줄에는 서버 비용을, 이미 올린 레벨과 그 뒤 레벨 줄에는 이 표를 보여 준다. 모의 백엔드도 이 표로 강화한다.
    /// 1레벨은 건물을 얻을 때 생기므로 비용이 0이다.
    /// </remarks>
    public static class BuildingLevelCosts
    {
        /// <summary>서버 BuildingMaster.MAX_LEVEL과 같다.</summary>
        public const int MaxLevel = 3;

        private static readonly IReadOnlyDictionary<int, int> Costs = new Dictionary<int, int> { [1] = 0, [2] = 20, [3] = 30 };

        /// <summary>그 레벨까지 올리는 비용. 표에 없는 레벨이면 null.</summary>
        public static int? CostOf(int level) => Costs.TryGetValue(level, out int cost) ? cost : (int?)null;
    }
}
