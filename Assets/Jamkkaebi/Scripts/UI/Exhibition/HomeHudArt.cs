using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 화면 버튼 그림 묶음(시안 Design/Jamkkaebi/UI/Home/Home.psd). 에디터 메뉴 Jamkkaebi/Home/Apply Home Design이 채운다.
    /// </summary>
    /// <remarks>비어 있는 칸은 화면이 반투명 흰 판으로 대신 그린다. 그래서 이 자산 없이도 홈은 열린다(EditMode 테스트).</remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/Exhibition/Home Hud Art")]
    public sealed class HomeHudArt : ScriptableObject
    {
        [Tooltip("도깨비 배치 아이콘. 시안의 레이어 28.")]
        [SerializeField] private Sprite _dokkaebiPlacement;
        [Tooltip("유물·건물 배치 아이콘(십자 화살표). 시안의 레이어 26.")]
        [SerializeField] private Sprite _buildingPlacement;
        [Tooltip("스크린샷 모드 아이콘(카메라). 시안의 레이어 27.")]
        [SerializeField] private Sprite _screenshot;
        [Tooltip("상자 팝업이 쓰는 공용 팝업 그림(Configuration/CommonPopupArt).")]
        [SerializeField] private CommonPopupArt _popup;

        public Sprite DokkaebiPlacement => _dokkaebiPlacement;
        public Sprite BuildingPlacement => _buildingPlacement;
        public Sprite Screenshot => _screenshot;
        public CommonPopupArt Popup => _popup;

        /// <summary>세 그림을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void Configure(Sprite dokkaebiPlacement, Sprite buildingPlacement, Sprite screenshot)
        {
            _dokkaebiPlacement = dokkaebiPlacement;
            _buildingPlacement = buildingPlacement;
            _screenshot = screenshot;
        }

        /// <summary>상자 팝업이 쓸 공용 팝업 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigurePopup(CommonPopupArt popup) => _popup = popup;
    }
}
