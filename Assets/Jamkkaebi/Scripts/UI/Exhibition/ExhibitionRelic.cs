using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈에 놓인 유물 하나. 받침대 위에 복원한 유물 그림을 올려 한 칸(1×1)을 차지한다. 보유 유물(<see cref="ExhibitionPlaceable"/>)을
    /// 격자의 배치(<see cref="HousingPlacement"/>)와 묶는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>방향은 건물처럼 좌우 두 가지다(<see cref="Flipped"/>). 뒤집어도 차지하는 칸은 같다.</item>
    /// <item>같은 유물은 하나만 놓는다(relicId마다 하나).</item>
    /// <item>서버 배치의 RELIC(받침대)이다. 같은 유물의 도깨비와 따로 놓이며, 받침대를 아는 서버면 도깨비·건물과 함께 불러오고 보낸다
    /// (<see cref="ExhibitionServerSync"/>). 받침대 목록을 주지 않는 옛 서버와 모의 모드에서는 놓은 자리가 Play 세션 동안만 남는다.</item>
    /// <item>자리와 점유는 하우징의 격자 모델이 정한다. 이 컴포넌트는 그 값을 읽기만 한다.</item>
    /// </list>
    /// </remarks>
    public sealed class ExhibitionRelic : MonoBehaviour
    {
        private HousingPlacement _placement;
        private Transform _visual;

        /// <summary>복원한 유물의 relicId.</summary>
        public int RelicId { get; private set; }

        public string DisplayName { get; private set; }

        /// <summary>하우징 배치 인스턴스 ID. 전시물·도깨비·건물과 같은 번호 공간이다.</summary>
        public int PlacementId => _placement != null ? _placement.Id : 0;

        public Vector2Int Cell => _placement != null ? _placement.Cell : default;

        /// <summary>좌우로 뒤집어 놓았는지. 값의 주인은 격자 모델의 배치다.</summary>
        public bool Flipped => _placement != null && _placement.Flipped;

        /// <exception cref="ArgumentNullException">owned나 placement가 null인 경우.</exception>
        /// <exception cref="ArgumentException">owned가 유물이 아닌 경우.</exception>
        /// <param name="visual">그림의 뿌리. 뒤집으면 이것을 좌우로 뒤집어 그린다.</param>
        public void Configure(ExhibitionPlaceable owned, HousingPlacement placement, Transform visual = null)
        {
            if (owned == null) throw new ArgumentNullException(nameof(owned));
            if (!owned.IsRelic) throw new ArgumentException("유물만 받습니다: " + owned.Key, nameof(owned));
            _placement = placement ?? throw new ArgumentNullException(nameof(placement));
            RelicId = owned.ServerId; DisplayName = owned.DisplayName;
            _visual = visual;
            RefreshFacing();
        }

        /// <summary>배치의 방향대로 그림을 다시 맞춘다.</summary>
        public void RefreshFacing() => ShowFacing(Flipped);

        /// <summary>배치는 그대로 두고 그림만 이 방향으로 그린다. 배치 모드가 확정 전에 미리 보일 때 쓴다.</summary>
        public void ShowFacing(bool flipped) => ExhibitionBuilding.FlipVisual(_visual, flipped);
    }
}
