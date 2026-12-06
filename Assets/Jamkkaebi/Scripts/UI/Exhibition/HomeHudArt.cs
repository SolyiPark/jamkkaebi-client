using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 화면 버튼 그림 묶음(시안 Design/Jamkkaebi/UI/Home/Home.psd). 에디터 메뉴 Jamkkaebi/Home/Apply Home Design이 채운다.
    /// </summary>
    /// <remarks>비어 있는 칸은 화면이 반투명 흰 판·단색 상자·TMP 기본 글꼴로 대신 그린다. 그래서 이 자산 없이도 홈은 열린다(EditMode 테스트).</remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/Exhibition/Home Hud Art")]
    public sealed class HomeHudArt : ScriptableObject
    {
        [Tooltip("도깨비 배치 아이콘. 시안의 레이어 28.")]
        [SerializeField] private Sprite _dokkaebiPlacement;
        [Tooltip("유물·건물 배치 아이콘(십자 화살표). 시안의 레이어 26.")]
        [SerializeField] private Sprite _buildingPlacement;
        [Tooltip("스크린샷 모드 아이콘(카메라). 시안의 레이어 27.")]
        [SerializeField] private Sprite _screenshot;
        [Tooltip("오른쪽 위 상자(가챠) 아이콘. 시안의 레이어 23(물음표 도깨비가 든 마름모, 154×178).")]
        [SerializeField] private Sprite _gacha;
        [Tooltip("상자 아이콘 아래의 다음 무료 상자까지 남은 시간 글꼴(Pretendard SemiBold).")]
        [SerializeField] private TMP_FontAsset _timerFont;
        [Tooltip("남은 시간 글자의 외곽선(#182547, 바깥 4px).")]
        [SerializeField] private Material _timerOutline;
        [Tooltip("상자 팝업이 쓰는 공용 팝업 그림(Configuration/CommonPopupArt).")]
        [SerializeField] private CommonPopupArt _popup;
        [Tooltip("상자를 여는 연출과 「도깨비 발견!」 화면의 그림(Configuration/GachaRevealArt). 글꼴은 공용 팝업 그림의 것을 쓴다.")]
        [SerializeField] private GachaRevealArt _reveal;
        [Tooltip("배치 모드의 서랍·동그란 메뉴·받침대·유물 그림(Configuration/ArrangeModeArt).")]
        [SerializeField] private ArrangeModeArt _arrange;
        [Tooltip("흐려짐·재봉인 도깨비를 한 덩어리로 흐리게(재봉인은 흑백으로) 그리는 셰이더(Shaders/SpriteClarity).")]
        [SerializeField] private Shader _dokkaebiClarity;

        public Sprite DokkaebiPlacement => _dokkaebiPlacement;
        public Sprite BuildingPlacement => _buildingPlacement;
        public Sprite Screenshot => _screenshot;
        public Sprite Gacha => _gacha;
        public TMP_FontAsset TimerFont => _timerFont;
        public Material TimerOutline => _timerOutline;
        public CommonPopupArt Popup => _popup;
        public GachaRevealArt Reveal => _reveal;
        public ArrangeModeArt Arrange => _arrange;
        public Shader DokkaebiClarity => _dokkaebiClarity;

        /// <summary>왼쪽 아래 세 그림을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void Configure(Sprite dokkaebiPlacement, Sprite buildingPlacement, Sprite screenshot)
        {
            _dokkaebiPlacement = dokkaebiPlacement;
            _buildingPlacement = buildingPlacement;
            _screenshot = screenshot;
        }

        /// <summary>상자 아이콘 그림과 남은 시간 글꼴·외곽선을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureGacha(Sprite icon, TMP_FontAsset timerFont, Material timerOutline)
        {
            _gacha = icon;
            _timerFont = timerFont;
            _timerOutline = timerOutline;
        }

        /// <summary>상자 팝업이 쓸 공용 팝업 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigurePopup(CommonPopupArt popup) => _popup = popup;

        /// <summary>상자를 여는 연출의 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureReveal(GachaRevealArt reveal) => _reveal = reveal;

        /// <summary>배치 모드 그림을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureArrange(ArrangeModeArt arrange) => _arrange = arrange;

        /// <summary>도깨비 선명도 셰이더를 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureDokkaebiClarity(Shader shader) => _dokkaebiClarity = shader;
    }
}
