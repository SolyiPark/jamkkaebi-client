using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 상자 팝업의 선택지 그림과 상자를 여는 연출·「도깨비 발견!」 화면의 그림 묶음
    /// (시안 Design/Jamkkaebi/UI/Home/HomeGachaPopup_integrated.psd, HomeGacha.psd). 에디터 메뉴 Jamkkaebi/Home/Build Gacha Reveal Art가 채운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>상자·조각·실루엣·정성 칩·N 딱지는 HomeGacha.psd에서, 팝업의 선물·카트 그림과 이름 글자 그림, 알약의 작은 선물·하트는
    /// HomeGachaPopup_integrated.psd에서 시안 크기 그대로 내보낸 Art/Home/Gacha의 그림이다.</item>
    /// <item>도깨비 초상·실루엣·흰 빛, 시대 칩·닫기 버튼·정화하러 가기 버튼과 그 글꼴·외곽선은 작업대 그림 묶음(<see cref="WorkbenchHomeArt"/>)의 것을
    /// 그대로 쓴다. 같은 도깨비·시대·버튼이 화면마다 같게 보인다.</item>
    /// <item>빛·빛살·반짝이는 그림이 없어 코드로 만든다(<see cref="GachaRevealTextures"/>).</item>
    /// <item>비어 있는 칸은 단색 판으로 대신 그린다. 그래서 이 자산 없이도 연출은 돈다(EditMode 테스트).</item>
    /// </list>
    /// </remarks>
    [CreateAssetMenu(menuName = "Jamkkaebi/Exhibition/Gacha Reveal Art")]
    public sealed class GachaRevealArt : ScriptableObject
    {
        [Tooltip("닫힌 상자. 물음표 도깨비가 비치는 마름모(718×857).")]
        [SerializeField] private Sprite _crystal;
        [Tooltip("열린 상자의 위 조각(718×542).")]
        [SerializeField] private Sprite _crystalTop;
        [Tooltip("열린 상자의 아래 조각(718×494).")]
        [SerializeField] private Sprite _crystalBottom;
        [Tooltip("상자가 열릴 때 드러나는 정체 모를 도깨비 실루엣(414×440). 작업대 그림이 없는 새 도깨비의 결과 그림으로도 쓴다.")]
        [SerializeField] private Sprite _silhouette;
        [Tooltip("가진 정성 칩. 반투명 흰 알약과 하트(216×84). 숫자는 글자로 따로 쓴다.")]
        [SerializeField] private Sprite _jeongseongChip;
        [Tooltip("새 도깨비 실루엣의 왼쪽 위에 붙는 빨간 N 딱지(85×85).")]
        [SerializeField] private Sprite _newBadge;
        [Tooltip("팝업의 선물 열기 그림. 빨간 선물 상자(185×191).")]
        [SerializeField] private Sprite _popupGift;
        [Tooltip("팝업의 상자 구매 그림. 파란 카트(221×191).")]
        [SerializeField] private Sprite _popupCart;
        [Tooltip("「선물 열기」 글자 그림. 세종학당체 Bold에 세 겹 외곽선(173×59).")]
        [SerializeField] private Sprite _popupGiftLabel;
        [Tooltip("「상자 구매」 글자 그림(174×59).")]
        [SerializeField] private Sprite _popupBuyLabel;
        [Tooltip("알약 안의 작은 선물 상자(41×43).")]
        [SerializeField] private Sprite _popupGiftSmall;
        [Tooltip("알약 안의 정성 하트(38×34).")]
        [SerializeField] private Sprite _popupHeart;
        [Tooltip("도깨비 초상·시대 칩·닫기 버튼을 가져올 작업대 그림 묶음(Configuration/WorkbenchHomeArt).")]
        [SerializeField] private WorkbenchHomeArt _workbench;
        [Tooltip("도깨비 이름(세종학당체 Bold 62.5pt)의 #2b2b2b 바깥 5px 외곽선.")]
        [SerializeField] private Material _nameOutline;

        public Sprite Crystal => _crystal;
        public Sprite CrystalTop => _crystalTop;
        public Sprite CrystalBottom => _crystalBottom;
        public Sprite Silhouette => _silhouette;
        public Sprite JeongseongChip => _jeongseongChip;
        public Sprite NewBadge => _newBadge;
        public Material NameOutline => _nameOutline;
        public WorkbenchHomeArt Workbench => _workbench;
        public Sprite PopupGift => _popupGift;
        public Sprite PopupCart => _popupCart;
        public Sprite PopupGiftLabel => _popupGiftLabel;
        public Sprite PopupBuyLabel => _popupBuyLabel;
        public Sprite PopupGiftSmall => _popupGiftSmall;
        public Sprite PopupHeart => _popupHeart;

        /// <summary>닫기 버튼 그림(작업대 상세의 회색 「돌아가기」 버튼과 같은 261×92).</summary>
        public Sprite CloseButton => _workbench ? _workbench.closeButton : null;

        /// <summary>작업대 상세의 「유물 정화」 버튼 그림(747×154). 새 도깨비의 「유물 정화하러 가기」에 줄여 쓴다.</summary>
        public Sprite PurifyButton => _workbench ? _workbench.purifyButton : null;
        /// <summary>정화 버튼 글자의 글꼴(세종학당체 Bold)과 외곽선.</summary>
        public TMP_FontAsset PurifyFont => _workbench ? _workbench.titleFont : null;
        public Material PurifyOutline => _workbench ? _workbench.purifyOutline : null;
        /// <summary>작업대 안내 문장의 굵은 글꼴과 외곽선. 떠오르는 "+N"에 쓴다.</summary>
        public TMP_FontAsset NoticeFont => _workbench ? _workbench.boldFont : null;
        public Material NoticeOutline => _workbench ? _workbench.noticeOutline : null;

        /// <summary>봉인을 푼 도깨비를 흑백으로 그리는 작업대의 재질. 없으면 null이고 회색으로 칠한다.</summary>
        public Material Grayscale => _workbench ? _workbench.grayscale : null;

        /// <summary>유물 번호의 도깨비 초상. 없으면 null.</summary>
        public Sprite PortraitOf(int relicId) => _workbench ? _workbench.PortraitOf(relicId) : null;

        /// <summary>
        /// 유물 번호의 작업대 도깨비 그림 묶음(원본·틈을 메운 검은 실루엣·뒤에 깔 흰 빛). 새 도깨비는 작업대에서 봉인 해제 전에
        /// 보이는 모습(검은 실루엣과 흰 빛) 그대로, 이미 가진 도깨비는 작업대의 지금 모습대로 보인다. 없으면 false.
        /// </summary>
        public bool TryGetPortrait(int relicId, out WorkbenchHomeArt.Portrait portrait)
        {
            portrait = default;
            return _workbench && _workbench.TryGetPortrait(relicId, out portrait) && portrait.sprite;
        }

        /// <summary>시대 이름의 칩 그림. 모르는 시대이거나 그림이 없으면 null.</summary>
        public Sprite EraChipOf(string eraName) =>
            _workbench ? _workbench.EraChipOf(WorkbenchHomeView.EraIndexOf(eraName)) : null;

        /// <summary>상자 그림 넷을 한꺼번에 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureCrystal(Sprite crystal, Sprite top, Sprite bottom, Sprite silhouette)
        {
            _crystal = crystal;
            _crystalTop = top;
            _crystalBottom = bottom;
            _silhouette = silhouette;
        }

        /// <summary>상자 팝업의 선택지 그림(선물·카트), 이름 글자 그림, 알약의 작은 선물·하트를 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigurePopup(Sprite gift, Sprite cart, Sprite giftLabel, Sprite buyLabel, Sprite giftSmall, Sprite heart)
        {
            _popupGift = gift;
            _popupCart = cart;
            _popupGiftLabel = giftLabel;
            _popupBuyLabel = buyLabel;
            _popupGiftSmall = giftSmall;
            _popupHeart = heart;
        }

        /// <summary>결과 화면의 정성 칩·N 딱지·이름 외곽선과 초상을 가져올 작업대 그림 묶음을 넣는다. 에디터 메뉴와 테스트가 쓴다.</summary>
        public void ConfigureResult(Sprite jeongseongChip, Sprite newBadge, Material nameOutline, WorkbenchHomeArt workbench)
        {
            _jeongseongChip = jeongseongChip;
            _newBadge = newBadge;
            _nameOutline = nameOutline;
            _workbench = workbench;
        }
    }
}
