using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈에 놓인 건물 한 채. 보유 건물(<see cref="ExhibitionPlaceable"/>)을 격자의 배치(<see cref="HousingPlacement"/>)와 묶는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>건물은 2×2 칸을 차지하고 돌리지 않는다. 서버의 배치 계약이 그렇다.</item>
    /// <item><see cref="Cell"/>은 차지하는 칸 가운데 두 축의 값이 가장 작은 칸이고, 서버 좌표(왼쪽 위 칸)로 그대로 나간다.</item>
    /// <item>같은 건물은 한 채만 놓는다. 서버가 buildingId마다 배치를 하나만 가진다.</item>
    /// <item>이름은 서버가 가진 값을 보여 주기만 한다. 레벨은 다루지 않고 상세 화면도 없다.</item>
    /// <item>자리와 점유는 하우징의 격자 모델이 정한다. 이 컴포넌트는 그 값을 읽기만 한다.</item>
    /// </list>
    /// </remarks>
    public sealed class ExhibitionBuilding : MonoBehaviour
    {
        private HousingPlacement _placement;

        /// <summary>보유 건물의 buildingId.</summary>
        public int BuildingId { get; private set; }

        public string DisplayName { get; private set; }

        /// <summary>하우징 배치 인스턴스 ID. 전시물·도깨비와 같은 번호 공간이다.</summary>
        public int PlacementId => _placement != null ? _placement.Id : 0;

        /// <summary>기준 칸(서버 좌표의 왼쪽 위 칸).</summary>
        public Vector2Int Cell => _placement != null ? _placement.Cell : default;

        /// <exception cref="ArgumentNullException">owned나 placement가 null인 경우.</exception>
        /// <exception cref="ArgumentException">owned가 건물이 아닌 경우.</exception>
        public void Configure(ExhibitionPlaceable owned, HousingPlacement placement)
        {
            if (owned == null) throw new ArgumentNullException(nameof(owned));
            if (!owned.IsBuilding) throw new ArgumentException("건물만 받습니다: " + owned.Key, nameof(owned));
            _placement = placement ?? throw new ArgumentNullException(nameof(placement));
            BuildingId = owned.ServerId; DisplayName = owned.DisplayName;
        }
    }
}
