using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈에 놓인 건물 한 채. 보유 건물(<see cref="ExhibitionPlaceable"/>)을 격자의 배치(<see cref="HousingPlacement"/>)와 묶는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>건물은 2×2 칸을 차지한다. 방향은 좌우 두 가지이고(<see cref="Flipped"/>) 뒤집어도 차지하는 칸은 같다. 서버의 배치 계약이 그렇다.</item>
    /// <item><see cref="Cell"/>은 차지하는 칸 가운데 두 축의 값이 가장 작은 칸이고, 서버 좌표(왼쪽 위 칸)로 그대로 나간다.</item>
    /// <item>같은 건물은 한 채만 놓는다. 서버가 buildingId마다 배치를 하나만 가진다.</item>
    /// <item>이름은 서버가 가진 값을 보여 주기만 한다. 레벨은 다루지 않는다(강화는 기획에서 뺐다).</item>
    /// <item>자리와 점유는 하우징의 격자 모델이 정한다. 이 컴포넌트는 그 값을 읽기만 한다.</item>
    /// </list>
    /// </remarks>
    public sealed class ExhibitionBuilding : MonoBehaviour
    {
        private HousingPlacement _placement;
        private Transform _visual;
        private BoxCollider2D _hitArea;
        private float _hitOffsetX;

        /// <summary>보유 건물의 buildingId.</summary>
        public int BuildingId { get; private set; }

        public string DisplayName { get; private set; }

        /// <summary>하우징 배치 인스턴스 ID. 전시물·도깨비와 같은 번호 공간이다.</summary>
        public int PlacementId => _placement != null ? _placement.Id : 0;

        /// <summary>기준 칸(서버 좌표의 왼쪽 위 칸).</summary>
        public Vector2Int Cell => _placement != null ? _placement.Cell : default;

        /// <summary>좌우로 뒤집어 놓았는지. 값의 주인은 격자 모델의 배치다.</summary>
        public bool Flipped => _placement != null && _placement.Flipped;

        /// <exception cref="ArgumentNullException">owned나 placement가 null인 경우.</exception>
        /// <exception cref="ArgumentException">owned가 건물이 아닌 경우.</exception>
        /// <param name="visual">그림의 뿌리. 뒤집으면 이것을 좌우로 뒤집어 그린다. 없으면 그림은 그대로 둔다.</param>
        public void Configure(ExhibitionPlaceable owned, HousingPlacement placement, Transform visual = null)
        {
            if (owned == null) throw new ArgumentNullException(nameof(owned));
            if (!owned.IsBuilding) throw new ArgumentException("건물만 받습니다: " + owned.Key, nameof(owned));
            _placement = placement ?? throw new ArgumentNullException(nameof(placement));
            BuildingId = owned.ServerId; DisplayName = owned.DisplayName;
            _visual = visual;
            _hitArea = GetComponent<BoxCollider2D>();
            _hitOffsetX = _hitArea ? _hitArea.offset.x : 0;
            RefreshFacing();
        }

        /// <summary>
        /// 배치의 방향대로 그림을 다시 맞춘다. 원점(차지하는 칸의 한가운데)을 축으로 그림과 터치 영역을 함께 좌우로 뒤집는다.
        /// </summary>
        public void RefreshFacing() => ShowFacing(Flipped);

        /// <summary>
        /// 배치는 그대로 두고 그림과 터치 영역만 이 방향으로 그린다. 배치 모드가 확정 전에 미리 보일 때 쓰고,
        /// 취소하면 <see cref="RefreshFacing"/>로 배치의 방향에 되돌린다.
        /// </summary>
        public void ShowFacing(bool flipped)
        {
            FlipVisual(_visual, flipped);
            if (_hitArea) _hitArea.offset = new Vector2(_hitOffsetX * (flipped ? -1 : 1), _hitArea.offset.y);
        }

        /// <summary>그림의 뿌리를 좌우로 뒤집거나 되돌린다. 없으면 아무것도 하지 않는다.</summary>
        public static void FlipVisual(Transform visual, bool flipped)
        {
            if (!visual) return;
            var scale = visual.localScale;
            visual.localScale = new Vector3(Mathf.Abs(scale.x) * (flipped ? -1 : 1), scale.y, scale.z);
        }
    }
}
