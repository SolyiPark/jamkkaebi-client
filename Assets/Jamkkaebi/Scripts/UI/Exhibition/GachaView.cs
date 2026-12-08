using System;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 전시관의 상자 아이콘, 상자 팝업, 상자를 여는 연출을 그린다. 무엇을 그릴지는 <see cref="GachaData"/>·<see cref="GachaRevealData"/>가
    /// 정하고 여기서는 판단하지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>배치·도깨비 상세와 같은 홈의 카메라 캔버스에 실행 중에 만든다. 씬 파일은 바꾸지 않는다.</item>
    /// <item>아이콘은 시안(Home.psd)의 레이어 23 그림이고, 다음 무료 상자까지 남은 시간을 그 아래쪽에 겹쳐 쓴다(시안 「24:00」).
    /// 그림은 바깥 흰 획까지 담은 170×194이고, 아이콘 자리는 그 시안 px로 그린 뒤 자리 크기에 맞춰 줄인다.</item>
    /// <item>열 것(무료·선물 상자, 결과를 받지 못한 요청, 아직 보지 않은 결과)이 있을 때만 원래 색에 빨간 점을 붙인다. 없으면(구매만 남음 등)
    /// 꺼진 버튼처럼 흐리게(<see cref="DesignUI.DisabledTint"/>) 그리고 점을 뗀다. 비활성 그림이 따로 없어 색을 곱한다.
    /// 흐려도 누를 수 있다(팝업에서 구매한다). 남은 시간 글자는 흐리게 하지 않는다.</item>
    /// <item>팝업은 공용 팝업(<see cref="CommonPopup"/>)이다. 화면 전체를 덮는 어두운 막이 입력을 받아 뒤의 전시관으로 넘기지 않는다.
    /// 그릴 때마다 팝업을 새로 짓는다. 틀은 시안 px로 짓고 캔버스 너비(시안 1080)에 맞춰 줄인다.</item>
    /// <item>상자를 고르는 팝업(<see cref="GachaData.Choices"/>)은 시안 HomeGachaPopup_integrated.psd 그대로다. 제목 띠 왼쪽에 선물 상자 수와
    /// 가진 정성 알약, 그 아래 안내(「다음 무료 상자까지」와 크게 쓴 남은 시간), 선물·카트 그림 버튼과 그 이름 글자 그림, 쓰는 값 알약이다.
    /// 그림 버튼은 그림·이름·알약을 한 덩어리로 누른다. 열 수 없으면 덩어리 전체를 꺼진 버튼처럼 흐리게 그리되 누르기는 받아,
    /// 누르면 열지 않고 이유(<see cref="GachaOption.Reason"/>, 정성이 부족해요 등)를 그 위에 흰 알약으로 잠깐 띄운다(작업대 건물 강화 버튼과 같은 안내).
    /// 선택지의 덧붙임(열 수 없는 이유·오늘 산 수)은 그리지 않는다.</item>
    /// <item>그 밖의 팝업(구매 확인, 결과 확인, 묻는 중)은 위에서부터 안내 문장, 선택지(이름·덧붙임·공용 버튼)와 따로 놓는 버튼이다.
    /// 버튼이 둘 이하면 한 줄에 나란히(따로 놓는 버튼이 왼쪽), 셋이면 따로 놓는 버튼을 아래 줄 가운데에 둔다.</item>
    /// <item>상자를 여는 연출(<see cref="GachaReveal"/>)은 셸의 바 아래까지 화면 전체에 그린다. 결과도 그 안에서 보인다.</item>
    /// </list>
    /// </remarks>
    public sealed class GachaView
    {
        /// <summary>팝업이 한 번에 그리는 선택지 수(선물 상자·상자 구매).</summary>
        public const int OptionCount = 2;

        /// <summary>아이콘 그림 크기(시안 px, 바깥 흰 획 8px 포함). <see cref="HomeHudView.GachaRect"/>와 같다.</summary>
        public const float IconWidth = 170;
        public const float IconHeight = 194;

        // 남은 시간: 시안의 글자 상자(900~1001, 373~401)를 아이콘(865, 224) 기준으로 옮긴 가운데와 기준선.
        private const float TimerCenter = 85.5f;
        private const float TimerBaseline = 177;
        private const float TimerSize = 33.9f;
        private const float TimerTracking = -2;   // 시안 자간 -20(1/1000em)을 TMP 단위(1/100em)로
        // 볼 것이 있다는 점: 마름모 오른쪽 위 변에 걸친 작은 빨간 원.
        private const float DotLeft = 120;
        private const float DotTop = 28;
        private const float DotSize = 32;

        // 팝업 안(시안 px, 틀 왼쪽 위 기준).
        private const float DesignWidth = 1080;
        private const float ContentTop = CommonPopup.HeaderHeight + 52;
        // 안내(구매 확인·실패 이유)는 공용 팝업의 문장형 본문과 같다(CommonPopup.AddMessage, 친구 탭 확인 창 기준).
        // 상자를 고르는 팝업의 띠 안내는 시안대로 작은 SemiBold(ChoiceNoticeSize)다.
        private const float NoticeGap = CommonPopup.MessageButtonGap;
        private const float ChoiceNoticeSize = 34;
        private const float OptionTitleSize = 44;
        private const float OptionTitleBaseline = 46;
        private const float OptionCaptionSize = 30;
        private const float OptionCaptionBaseline = 98;
        private const float OptionHeaderHeight = 132;
        // 버튼 줄: 공용 버튼과 간격(340 + 40). 선택지 제목·설명도 이 너비 안에 쓴다.
        private const float ColumnPitch = CommonPopup.ButtonWidth + CommonPopup.ButtonGap;
        private const float RowGap = 36;
        private const float BottomMargin = CommonPopup.MessageBottomMargin;
        private const float ScreenMargin = 60; // 틀이 캔버스 위아래에 남기는 최소 여백(시안 px)

        // 상자를 고르는 팝업(시안 HomeGachaPopup_integrated.psd의 px를 틀 왼쪽 위(48, 893.5) 기준으로 옮긴 값).
        private const float ChoicesHeight = 684;
        private const float HeaderPillLeft = 52;
        private const float HeaderPillTop = 22.5f;
        private const float HeaderPillPitch = 59;
        private const float PillWidth = 135;
        private const float PillHeight = 54;
        private const float PillTextSize = 29.17f;
        private const float PillTextRight = 120.1f;      // 알약 왼쪽에서 숫자 오른쪽 끝까지
        private const float PillTextBaseline = 37.7f;    // 알약 위에서 숫자 기준선까지
        private const float PillTextWidth = 80;
        private const float PillIconLeft = 14;
        private const float GiftSmallWidth = 41, GiftSmallHeight = 43, GiftSmallTop = 6;
        private const float HeartWidth = 38, HeartHeight = 34, HeartTop = 10, HeartLeft = 15;
        private const float CountdownLabelBaseline = 222.5f;
        private const float CountdownLabelSize = 33.33f;
        private const float CountdownBaseline = 283.5f;
        private const float CountdownSize = 54.17f;
        private const float NoticeBandCenter = 245;      // 남은 시간이 없을 때 안내를 놓는 띠의 가운데
        private const float NoticeBandTop = 172;
        private const float ChoiceTop = 325.5f;          // 선물·카트 그림의 위
        private const float ChoiceGap = 30;              // 안내가 길 때 안내와 그림 사이
        private const float ChoiceArtHeight = 191;
        private const float ChoiceLabelTop = 153;        // 그림 위에서 이름 글자 그림 위까지
        private const float ChoiceLabelHeight = 59;
        private const float ChoiceLabelSize = 41.67f;    // 이름 글자 그림이 없을 때 쓰는 글자 크기
        private const float ChoicePillTop = 228;         // 그림 위에서 알약 위까지
        private const float ChoiceHitWidth = 300;
        private const float ChoiceFooterGap = 40;
        // 열(선물, 구매)마다 그림·이름·알약의 왼쪽과 너비.
        private static readonly float[] ArtLeft = { 187, 572 };
        private static readonly float[] ArtWidth = { 185, 221 };
        private static readonly float[] LabelLeft = { 190, 603 };
        private static readonly float[] LabelWidth = { 173, 174 };
        private static readonly float[] PillLeft = { 212, 623 };
        private static readonly Color HeaderPillColor = new Color(1, 1, 1, .6f);
        private static readonly Color CountdownInk = new Color32(61, 115, 108, 255);
        private static readonly Color CostInk = new Color32(189, 63, 62, 255);
        private static readonly Color GiftFallback = new Color32(205, 58, 52, 255);
        private static readonly Color CartFallback = new Color32(52, 128, 205, 255);
        // 잠긴 선택지를 누르면 뜨는 안내: 작업대 상세의 안내(WorkbenchDetailView.ShowNotice)와 같은 모양·시간이다.
        private const float FloatHeight = 96;
        private const float FloatTextSize = 34;
        private const float FloatGap = 12;            // 그림 위에서 안내 아래까지
        private const float FloatRise = 40;
        private const float FloatDuration = 1.2f;
        private const float FloatHoldRatio = .5f;     // 이만큼 지난 뒤 서서히 투명해진다
        private static readonly Color FloatColor = new Color(1, 1, 1, .85f);

        private static readonly Color IconFallback = new Color(.75f, .49f, .19f, .96f);
        private static readonly Color DotColor = new Color32(219, 56, 51, 255);

        private readonly RectTransform _window;
        private readonly RectTransform _stage;
        private readonly RectTransform _iconDesign;
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly Color _iconColor;
        private readonly HomeHudArt _art;
        private readonly string[] _optionTitles = new string[OptionCount];
        private readonly string[] _optionCaptions = new string[OptionCount];
        private CommonPopup _popup;
        // 이번에 짓는 팝업이 팝 연출로 나타날지. 처음 뜰 때만 true다.
        private bool _popOnOpen = true;
        private float _popupHeight;
        private float _laidOutScale = -1;
        private Vector2 _laidOutWindow;
        private int? _timerMinutes;
        private readonly bool[] _optionEnabled = new bool[OptionCount];
        private RectTransform _float;
        private CanvasGroup _floatGroup;
        private Vector2 _floatStart;
        private float _floatElapsed;

        public Button IconButton { get; }
        /// <summary>아이콘 그림. 열 것이 없으면 흐리게 칠한다.</summary>
        public Image IconImage { get; }
        /// <summary>아이콘의 "볼 것이 있다" 점.</summary>
        public GameObject Dot { get; }
        /// <summary>아이콘 아래의 남은 시간 글자.</summary>
        public TMP_Text Timer { get; }

        /// <summary>팝업의 X. 팝업이 없으면 null.</summary>
        public Button CloseButton => _popup?.CloseButton;
        /// <summary>팝업 바깥의 어두운 막. 팝업이 없으면 null.</summary>
        public Button DimButton => _popup?.DimButton;
        /// <summary>팝업 제목 띠의 글자. 팝업이 없으면 null.</summary>
        public TMP_Text TitleLabel => _popup?.Title;
        /// <summary>팝업의 안내 문장. 없으면 null.</summary>
        public TMP_Text NoticeLabel { get; private set; }
        /// <summary>선택지 버튼. 그리지 않은 칸은 null.</summary>
        public Button[] OptionButtons { get; } = new Button[OptionCount];
        /// <summary>따로 놓는 버튼. 없으면 null.</summary>
        public Button FooterButton { get; private set; }
        /// <summary>상자를 고르는 팝업의 크게 쓴 남은 시간. 없으면 null.</summary>
        public TMP_Text CountdownLabel { get; private set; }
        /// <summary>제목 띠의 선물 상자 수 알약 숫자. 그리지 않았으면 null.</summary>
        public TMP_Text GiftCountLabel { get; private set; }
        /// <summary>제목 띠의 가진 정성 알약 숫자. 그리지 않았으면 null.</summary>
        public TMP_Text JeongseongLabel { get; private set; }
        /// <summary>그림 선택지의 값 알약 숫자. 그리지 않은 칸은 null.</summary>
        public TMP_Text[] CostLabels { get; } = new TMP_Text[OptionCount];
        /// <summary>잠긴 그림 선택지를 눌러 띄운 이유. 떠 있지 않으면 null.</summary>
        public string FloatingReason => _float ? _float.GetComponentInChildren<TMP_Text>(true).text : null;
        /// <summary>팝업 틀. 팝업이 없으면 null.</summary>
        public RectTransform Panel => _popup?.Panel;
        /// <summary>상자를 여는 연출과 결과 화면.</summary>
        public GachaReveal Reveal { get; }

        public bool IconVisible => IconButton && IconButton.gameObject.activeSelf;
        public bool WindowVisible => _window && _window.gameObject.activeSelf;
        public bool TimerVisible => Timer && Timer.gameObject.activeSelf;

        public event Action IconClicked;
        public event Action CloseClicked;
        /// <summary>선택지 버튼을 눌렀다. 값은 선택지 번호(0부터).</summary>
        public event Action<int> OptionClicked;
        public event Action FooterClicked;

        private CommonPopupArt PopupArt => _art ? _art.Popup : null;
        private GachaRevealArt ChoiceArt => _art ? _art.Reveal : null;

        /// <param name="canvas">팝업을 그릴 곳. 홈에서는 셸의 바가 덮지 않는 안전 영역이다.</param>
        /// <param name="font">그림이 없을 때 아이콘에 쓰는 글꼴.</param>
        /// <param name="iconSlot">아이콘을 채워 그릴 자리(홈 화면 버튼의 <see cref="HomeHudView.GachaSlot"/>).
        /// 없으면 canvas의 오른쪽 위 모서리에 그린다.</param>
        /// <param name="art">아이콘 그림·남은 시간 글꼴·공용 팝업 그림·연출 그림. 없으면 단색과 TMP 기본 글꼴로 그린다(EditMode 테스트).</param>
        /// <param name="stage">상자를 여는 연출을 그릴 화면 전체. 없으면 canvas에 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public GachaView(RectTransform canvas, Font font, RectTransform iconSlot = null, HomeHudArt art = null,
            RectTransform stage = null)
        {
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            _art = art;

            // 아이콘: 자리를 채운다. 자리가 없으면 오른쪽 위 모서리(상판과 겹치지 않는 자리)에 둔다.
            Sprite sprite = art ? art.Gacha : null;
            Image icon = iconSlot
                ? UIFactory.Image("Gacha Icon", iconSlot, sprite ? Color.white : IconFallback, Vector2.zero, Vector2.one)
                : UIFactory.Image("Gacha Icon", canvas, sprite ? Color.white : IconFallback, new Vector2(.81f, .83f),
                    new Vector2(.96f, .915f));
            icon.sprite = sprite;
            icon.preserveAspect = true;
            IconImage = icon;
            _iconColor = icon.color;
            IconButton = DesignUI.Button(icon, () => IconClicked?.Invoke());
            IconButton.navigation = new Navigation { mode = Navigation.Mode.None };
            if (!sprite) UIFactory.Label("Label", icon.rectTransform, font, "상자", 20, Color.white, Vector2.zero, Vector2.one);

            // 아이콘 위의 글자와 점은 시안 px로 짓고 아이콘 크기에 맞춰 줄인다(Relayout).
            _iconDesign = UIFactory.Rect("Design", icon.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            _iconDesign.sizeDelta = new Vector2(IconWidth, IconHeight);
            Image dot = DesignUI.Fill("Dot", _iconDesign, WorkbenchUI.PillSprite, DotColor, DotLeft, DotTop, DotSize, DotSize);
            dot.color = DotColor;
            dot.type = Image.Type.Sliced;
            Dot = dot.gameObject;
            Dot.SetActive(false);
            Timer = DesignUI.Text("Timer", _iconDesign, art ? art.TimerFont : null, "", TimerSize, Color.white, TimerCenter,
                TimerBaseline, IconWidth + 60);
            if (art && art.TimerOutline) Timer.fontSharedMaterial = art.TimerOutline;
            Timer.characterSpacing = TimerTracking;
            Timer.gameObject.SetActive(false);
            IconButton.gameObject.SetActive(false);

            _window = UIFactory.Rect("Gacha Window", canvas, Vector2.zero, Vector2.one);
            _window.gameObject.SetActive(false);
            _stage = stage ? stage : canvas;
            Reveal = new GachaReveal(_stage, art ? art.Reveal : null, PopupArt);
            Relayout();
        }

        /// <summary>아이콘을 보이거나 숨기고, 색·점과 남은 시간을 고친다.</summary>
        /// <param name="visible">아이콘을 보일지.</param>
        /// <param name="available">
        /// 열 것이 있는지(<see cref="GachaDataBuilder.HasSomethingToOpen"/>). 있으면 원래 색에 점을 켜고, 없으면 꺼진 버튼처럼 흐리게 그리고 점을 끈다.
        /// </param>
        /// <param name="minutes">다음 무료 상자까지 남은 분(<see cref="GachaDataBuilder.CountdownMinutes"/>). 무료 상자가 있거나 모르면 null.</param>
        public void SetIcon(bool visible, bool available, int? minutes = null)
        {
            if (!IconButton) return;
            if (IconButton.gameObject.activeSelf != visible) IconButton.gameObject.SetActive(visible);
            if (Dot.activeSelf != available) Dot.SetActive(available);
            // 누르기는 막지 않는다(구매는 팝업에서 한다). 그래서 interactable 대신 꺼진 버튼의 색을 그림에 곱한다.
            Color color = available ? _iconColor : _iconColor * DesignUI.DisabledTint;
            if (IconImage.color != color) IconImage.color = color;
            if (minutes == _timerMinutes) return;
            _timerMinutes = minutes;
            if (minutes.HasValue) Timer.text = GachaDataBuilder.FormatCountdown(minutes.Value);
            Timer.gameObject.SetActive(minutes.HasValue);
        }

        /// <summary>아이콘과 팝업의 배율을 자리·캔버스 크기에 맞춘다. 크기가 바뀌었을 때만 고친다. 매 프레임 불러도 된다.</summary>
        public void Relayout()
        {
            if (_iconDesign)
            {
                Rect icon = ((RectTransform)_iconDesign.parent).rect;
                float scale = icon.width > 0 ? Mathf.Min(icon.width / IconWidth, icon.height / IconHeight) : 1;
                if (!Mathf.Approximately(_iconDesign.localScale.x, scale)) _iconDesign.localScale = new Vector3(scale, scale, 1);
            }
            if (_popup == null || !_popup.Panel || !_window) return;
            CoverStage((RectTransform)_popup.DimButton.transform);
            Vector2 size = _window.rect.size;
            if (size == _laidOutWindow && _laidOutScale > 0) return;
            _laidOutWindow = size;
            float panelScale = size.x > 0 ? size.x / DesignWidth : 1;
            // 넓은 화면에서는 창이 시안보다 넓어도 팝업을 시안 배율(캔버스의 맞춤 배율)보다 키우지 않는다.
            Canvas canvas = _window.GetComponentInParent<Canvas>();
            if (canvas && canvas.rootCanvas.transform is RectTransform root && root.rect.width > 0 && root.rect.height > 0)
                panelScale = Mathf.Min(panelScale, root.rect.width / DesignUI.Width, root.rect.height / DesignUI.Height);
            float fit = size.y > 0 ? size.y / (_popupHeight + 2 * ScreenMargin) : panelScale;
            _laidOutScale = Mathf.Min(panelScale, fit);
            _popup.Panel.localScale = new Vector3(_laidOutScale, _laidOutScale, 1);
        }

        /// <summary>값을 그리고 팝업을 띄운다. 이미 떠 있으면 새로 짓는다.</summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void Render(GachaData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!_window) return;
            // 떠 있던 팝업을 다시 그릴 때(남은 시간·상태 갱신)는 팝 연출 없이 바꾼다. 처음 뜰 때만 튀어나온다.
            _popOnOpen = _popup == null || !_window.gameObject.activeSelf;
            ClearPopup();
            _window.gameObject.SetActive(true);
            if (data.Choices)
            {
                RenderChoices(data);
                return;
            }

            CommonPopupArt art = PopupArt;
            int options = Mathf.Min(data.Options.Count, OptionCount);
            bool footer = data.Footer != GachaFooter.None;
            bool footerInRow = footer && options + 1 <= OptionCount;
            int columns = options + (footerInRow ? 1 : 0);
            bool optionHeaders = false;
            for (int i = 0; i < options; i++)
                optionHeaders |= data.Options[i].Title.Length > 0 || data.Options[i].Caption.Length > 0;

            // 높이를 먼저 재고 틀을 띄운 뒤 그 안에 놓는다. 안내는 줄 수가 바뀌므로 글자를 지어 잰다.
            float y = ContentTop;
            float noticeTop = y;
            float noticeHeight = data.Notice.Length > 0 ? MeasureNotice(art, data.Notice, true) : 0;
            if (noticeHeight > 0)
            {
                // 문장형 확인 창과 같은 자리: 본문 위 끝 210, 두 줄 이하면 버튼 위 끝 354(선택지 제목이 있으면 그 아래로).
                noticeTop = CommonPopup.MessageTop;
                y = noticeTop + noticeHeight + NoticeGap;
                if (!optionHeaders) y = Mathf.Max(y, CommonPopup.MessageButtonTop);
            }
            // 선택지 제목이 없으면(구매 확인 등) 안내를 제목 띠 아래 끝과 버튼 줄 위 끝의 가운데에 둔다(위아래 간격이 같게).
            if (noticeHeight > 0 && !optionHeaders)
                noticeTop = CommonPopup.HeaderHeight + (y - CommonPopup.HeaderHeight - noticeHeight) / 2;
            float headerTop = y;
            if (optionHeaders) y += OptionHeaderHeight;
            float rowTop = y;
            if (columns > 0) y += CommonPopup.ButtonHeight;
            float secondRowTop = y + RowGap;
            if (footer && !footerInRow) y = secondRowTop + CommonPopup.ButtonHeight;
            _popupHeight = y + BottomMargin;

            // 선물상자 창은 팝업이지만 여는 소리 대신 누른 버튼의 소리만 낸다. 다시 그릴 때도 소리가 나지 않는다
            _popup = CommonPopup.Open(_window, art, "Gacha Popup", data.Title, _popupHeight, () => CloseClicked?.Invoke(),
                openSound: false, pop: _popOnOpen);
            RectTransform panel = _popup.Panel;
            const float center = CommonPopup.Width / 2;

            if (noticeHeight > 0)
                NoticeLabel = NoticeText(panel, art, data.Notice, noticeTop, noticeHeight, true);

            int column = 0;
            if (footerInRow) FooterButton = AddFooter(panel, art, data, ColumnLeft(column++, columns), rowTop);
            for (int i = 0; i < options; i++, column++)
            {
                int index = i;
                GachaOption option = data.Options[i];
                float left = ColumnLeft(column, columns);
                float middle = left + CommonPopup.ButtonWidth / 2;
                _optionTitles[i] = option.Title;
                _optionCaptions[i] = option.Caption;
                if (option.Title.Length > 0)
                {
                    TMP_Text title = DesignUI.Text("Option Title " + i, panel, art ? art.NameFont : null, option.Title,
                        OptionTitleSize, CommonPopup.TextInk, middle, headerTop + OptionTitleBaseline, ColumnPitch);
                    title.richText = false;
                }
                if (option.Caption.Length > 0)
                {
                    TMP_Text caption = DesignUI.Text("Option Caption " + i, panel, art ? art.BodyFont : null, option.Caption,
                        OptionCaptionSize, CommonPopup.HintInk, middle, headerTop + OptionCaptionBaseline, ColumnPitch);
                    caption.fontWeight = FontWeight.SemiBold;
                    caption.richText = false;
                }
                Button button = CommonPopup.AddButton(panel, art, "Option " + i, option.ButtonLabel, CommonPopup.ConfirmInk, left,
                    rowTop, () => OptionClicked?.Invoke(index));
                CommonPopup.SetButtonEnabled(button, option.Enabled);
                OptionButtons[i] = button;
                _optionEnabled[i] = option.Enabled;
            }
            if (footer && !footerInRow)
                FooterButton = AddFooter(panel, art, data, center - CommonPopup.ButtonWidth / 2, secondRowTop);

            _laidOutScale = -1;
            Relayout();
        }

        /// <summary>
        /// 상자를 고르는 팝업을 시안대로 그린다. 안내가 남은 시간 대신 여러 줄 문장이면 그 높이만큼 그림 버튼을 내리고,
        /// 따로 놓는 버튼(작업대로)이 있으면 알약 아래 가운데에 둔다.
        /// </summary>
        private void RenderChoices(GachaData data)
        {
            CommonPopupArt art = PopupArt;
            GachaRevealArt choiceArt = ChoiceArt;
            bool countdown = data.Countdown.Length > 0;

            // 안내: 남은 시간이 있으면 시안처럼 두 줄(작은 안내와 큰 시간), 없으면 띠 가운데에 문장을 놓는다.
            float noticeHeight = !countdown && data.Notice.Length > 0 ? MeasureNotice(art, data.Notice, false) : 0;
            float noticeTop = Mathf.Max(NoticeBandTop, NoticeBandCenter - noticeHeight / 2);
            float top = Mathf.Max(ChoiceTop, noticeHeight > 0 ? noticeTop + noticeHeight + ChoiceGap : 0);
            float shift = top - ChoiceTop;
            bool footer = data.Footer != GachaFooter.None;
            float footerTop = top + ChoicePillTop + PillHeight + ChoiceFooterGap;
            _popupHeight = ChoicesHeight + shift + (footer ? ChoiceFooterGap + CommonPopup.ButtonHeight : 0);

            // 선물상자 창은 팝업이지만 여는 소리 대신 누른 버튼의 소리만 낸다. 다시 그릴 때도 소리가 나지 않는다
            _popup = CommonPopup.Open(_window, art, "Gacha Popup", data.Title, _popupHeight, () => CloseClicked?.Invoke(),
                openSound: false, pop: _popOnOpen);
            RectTransform panel = _popup.Panel;
            const float center = CommonPopup.Width / 2;

            if (data.Gifts is int gifts)
                GiftCountLabel = HeaderPill(panel, art, choiceArt, "Gift Count", true, HeaderPillTop, gifts);
            if (data.Jeongseong is int jeongseong)
                JeongseongLabel = HeaderPill(panel, art, choiceArt, "Jeongseong", false, HeaderPillTop + HeaderPillPitch, jeongseong);

            if (countdown)
            {
                TMP_Text label = DesignUI.Text("Notice", panel, art ? art.BodyFont : null, data.Notice, CountdownLabelSize,
                    CommonPopup.TextInk, center, CountdownLabelBaseline, CommonPopup.Width - 2 * CommonPopup.SideMargin);
                label.fontWeight = FontWeight.SemiBold;
                label.richText = false;
                NoticeLabel = label;
                CountdownLabel = DesignUI.Text("Countdown", panel, art ? art.BodyFont : null, data.Countdown, CountdownSize,
                    CountdownInk, center, CountdownBaseline, CommonPopup.Width - 2 * CommonPopup.SideMargin);
                CountdownLabel.fontWeight = FontWeight.Bold;
                CountdownLabel.richText = false;
            }
            else if (noticeHeight > 0)
            {
                NoticeLabel = NoticeText(panel, art, data.Notice, noticeTop, noticeHeight, false);
            }

            int options = Mathf.Min(data.Options.Count, OptionCount);
            for (int i = 0; i < options; i++)
            {
                int index = i;
                GachaOption option = data.Options[i];
                _optionTitles[i] = option.Title;
                _optionCaptions[i] = option.Caption;
                _optionEnabled[i] = option.Enabled;
                float middle = ArtLeft[i] + ArtWidth[i] / 2;
                string reason = option.Reason;
                OptionButtons[i] = ChoiceButton(panel, art, choiceArt, i, option, top, () =>
                {
                    if (_optionEnabled[index]) OptionClicked?.Invoke(index);
                    else ShowFloat(panel, art, reason, middle, top - FloatGap);
                });
            }
            if (footer)
                FooterButton = AddFooter(panel, art, data, center - CommonPopup.ButtonWidth / 2, footerTop);

            _laidOutScale = -1;
            Relayout();
        }

        /// <summary>제목 띠 왼쪽의 반투명 흰 알약(선물 상자 수, 가진 정성)을 그리고 숫자 글자를 돌려준다.</summary>
        private static TMP_Text HeaderPill(RectTransform panel, CommonPopupArt art, GachaRevealArt choiceArt, string id, bool gift,
            float top, int value)
        {
            Image pill = Pill(panel, id, HeaderPillLeft, top, HeaderPillColor);
            PillIcon(pill.rectTransform, choiceArt, gift);
            return PillNumber(pill.rectTransform, art, GachaDataBuilder.Amount(value), CommonPopup.TextInk);
        }

        /// <summary>
        /// 그림 선택지 하나(그림, 이름, 쓰는 값 알약)를 한 덩어리 버튼으로 그린다. 열 수 없으면 덩어리를 꺼진 버튼처럼 흐리게 한다.
        /// </summary>
        private Button ChoiceButton(RectTransform panel, CommonPopupArt art, GachaRevealArt choiceArt, int column, GachaOption option,
            float top, Action click)
        {
            bool gift = option.Source == BoxSource.Gift;
            float middle = ArtLeft[column] + ArtWidth[column] / 2;
            // 누르는 자리: 그림 위부터 알약 아래까지. 투명한 판이 누르기를 받는다.
            Image hit = DesignUI.Fill("Option " + column, panel, null, Color.clear, middle - ChoiceHitWidth / 2, top,
                ChoiceHitWidth, ChoicePillTop + PillHeight);
            hit.color = Color.clear;
            Button button = DesignUI.Button(hit, click);
            RectTransform root = hit.rectTransform;
            float x0 = middle - ChoiceHitWidth / 2;

            Sprite artSprite = choiceArt ? gift ? choiceArt.PopupGift : choiceArt.PopupCart : null;
            Image picture = DesignUI.Fill("Art", root, artSprite, gift ? GiftFallback : CartFallback, ArtLeft[column] - x0, 0,
                ArtWidth[column], ChoiceArtHeight);
            picture.preserveAspect = true;
            // 누르면 그림이 조금 어두워진다. 투명한 판 대신 그림을 칠한다.
            button.targetGraphic = picture;

            Sprite labelSprite = choiceArt ? gift ? choiceArt.PopupGiftLabel : choiceArt.PopupBuyLabel : null;
            Graphic label;
            if (labelSprite)
                label = DesignUI.Fill("Label", root, labelSprite, Color.white, LabelLeft[column] - x0, ChoiceLabelTop,
                    LabelWidth[column], ChoiceLabelHeight);
            else
            {
                TMP_Text text = DesignUI.Text("Label", root, art ? art.NameFont : null, option.Title, ChoiceLabelSize,
                    CommonPopup.TextInk, middle - x0, ChoiceLabelTop + ChoiceLabelHeight * .75f, ChoiceHitWidth);
                text.richText = false;
                label = text;
            }

            Image pill = Pill(root, "Cost", PillLeft[column] - x0, ChoicePillTop, Color.white);
            PillIcon(pill.rectTransform, choiceArt, gift);
            CostLabels[column] = PillNumber(pill.rectTransform, art, option.Cost, CostInk);

            // 잠겨도 누르기는 받아 이유를 띄운다(interactable을 끄면 누르기를 받지 못한다). 그래서 꺼진 버튼의 색을
            // 그림·이름·알약에 직접 곱해 덩어리 전체를 흐리게 한다.
            if (!option.Enabled)
                foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
                    if (graphic != hit) graphic.color *= DesignUI.DisabledTint;
            return button;
        }

        /// <summary>
        /// (x, bottom) 위에 반투명한 흰 알약 안내를 띄운다. 떠오르며 사라지고, 다시 부르면 이전 것을 지우고 새로 띄운다. 틀 밖으로 나가지 않게 가운데를 옮긴다.
        /// </summary>
        private void ShowFloat(RectTransform panel, CommonPopupArt art, string message, float x, float bottom)
        {
            if (!panel || string.IsNullOrEmpty(message)) return;
            RemoveFloat();
            Image box = DesignUI.Fill("Reason", panel, WorkbenchUI.PillSprite, FloatColor, 0, 0, 10, FloatHeight);
            box.color = FloatColor;
            box.type = Image.Type.Sliced;
            // 알약 그림의 둥근 테두리를 높이의 절반까지 키워 양 끝이 반원인 캡슐로 만든다.
            if (WorkbenchUI.PillSprite) box.pixelsPerUnitMultiplier = WorkbenchUI.PillSprite.border.x / (FloatHeight / 2);
            _float = box.rectTransform;

            RectTransform textRect = UIFactory.Rect("Text", _float, Vector2.zero, Vector2.one);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (art && art.BodyFont) text.font = art.BodyFont;
            text.text = message;
            text.fontSize = FloatTextSize;
            text.fontWeight = FontWeight.Bold;
            text.color = CommonPopup.TextInk;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = false;
            text.raycastTarget = false;

            const float area = CommonPopup.Width;
            float width = Mathf.Clamp(text.GetPreferredValues(message).x + 80, 300, area - 40);
            float center = Mathf.Clamp(x, 20 + width / 2, area - 20 - width / 2);
            _float.pivot = new Vector2(.5f, 0);
            _float.sizeDelta = new Vector2(width, FloatHeight);
            _floatStart = new Vector2(center, -bottom);
            _float.anchoredPosition = _floatStart;
            _floatGroup = _float.gameObject.AddComponent<CanvasGroup>();
            _floatGroup.blocksRaycasts = false;
            _floatElapsed = 0;
            // 화면을 다 그린 뒤에 생기므로, 콘텐츠 카메라가 비추는 레이어를 직접 맞춘다.
            foreach (Transform child in _float.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = panel.gameObject.layer;
        }

        private void RemoveFloat()
        {
            if (_float)
            {
                _float.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_float.gameObject);
                else UnityEngine.Object.DestroyImmediate(_float.gameObject);
            }
            _float = null;
            _floatGroup = null;
        }

        private static Image Pill(RectTransform parent, string id, float left, float top, Color color)
        {
            Image pill = DesignUI.Fill(id, parent, WorkbenchUI.PillSprite, color, left, top, PillWidth, PillHeight);
            pill.color = color;
            pill.type = Image.Type.Sliced;
            return pill;
        }

        /// <summary>알약 왼쪽의 작은 선물 상자 또는 하트.</summary>
        private static void PillIcon(RectTransform pill, GachaRevealArt choiceArt, bool gift)
        {
            Sprite sprite = choiceArt ? gift ? choiceArt.PopupGiftSmall : choiceArt.PopupHeart : null;
            Color fallback = gift ? GiftFallback : CostInk;
            Image icon = gift
                ? DesignUI.Fill("Icon", pill, sprite, fallback, PillIconLeft, GiftSmallTop, GiftSmallWidth, GiftSmallHeight)
                : DesignUI.Fill("Icon", pill, sprite, fallback, HeartLeft, HeartTop, HeartWidth, HeartHeight);
            icon.preserveAspect = true;
        }

        /// <summary>알약 오른쪽에 맞춘 숫자.</summary>
        private static TMP_Text PillNumber(RectTransform pill, CommonPopupArt art, string value, Color ink)
        {
            TMP_Text number = DesignUI.Text("Number", pill, art ? art.BodyFont : null, value, PillTextSize, ink,
                PillTextRight - PillTextWidth / 2, PillTextBaseline, PillTextWidth);
            number.alignment = TextAlignmentOptions.BaselineRight;
            number.fontWeight = FontWeight.SemiBold;
            number.richText = false;
            return number;
        }

        /// <summary>
        /// 팝업의 어두운 막을 셸의 바 아래까지 화면 전체(<see cref="_stage"/>)로 늘린다. 틀은 바 사이(창 자리)에 그대로 둔다.
        /// 셸의 바는 막과 같은 세기로 어두워져, 바가 반투명한 곳도 고르게 어둡다.
        /// </summary>
        private void CoverStage(RectTransform dim)
        {
            if (!dim || !_stage || dim.parent is not RectTransform parent) return;
            _stage.GetWorldCorners(_corners);
            Vector2 min = parent.InverseTransformPoint(_corners[0]);
            Vector2 max = parent.InverseTransformPoint(_corners[2]);
            Rect rect = parent.rect;
            Vector2 offsetMin = min - rect.min, offsetMax = max - rect.max;
            if (dim.offsetMin == offsetMin && dim.offsetMax == offsetMax) return;
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.offsetMin = offsetMin;
            dim.offsetMax = offsetMax;
        }

        public void HideWindow()
        {
            ClearPopup();
            if (_window) _window.gameObject.SetActive(false);
        }

        /// <summary>
        /// 선택지를 열 수 있는지. 그림 선택지는 잠겨도 이유를 띄우려고 누르기를 받으므로(<see cref="Button.interactable"/>은 켜져 있다)
        /// 열 수 있는지는 이것으로 본다. 그리지 않은 칸이면 false.
        /// </summary>
        public bool OptionEnabled(int index) => OptionButtons[index] && _optionEnabled[index];

        /// <summary>떠 있는 안내를 움직이고 다 지나면 없앤다. 매 프레임 부른다.</summary>
        public void Tick(float deltaTime)
        {
            if (!_float) return;
            _floatElapsed += Mathf.Max(0, deltaTime);
            float t = _floatElapsed / FloatDuration;
            if (t >= 1)
            {
                RemoveFloat();
                return;
            }
            float eased = 1 - (1 - t) * (1 - t);
            _float.anchoredPosition = _floatStart + new Vector2(0, FloatRise * eased);
            _floatGroup.alpha = t < FloatHoldRatio ? 1 : 1 - (t - FloatHoldRatio) / (1 - FloatHoldRatio);
        }

        /// <summary>선택지의 이름. 그리지 않은 칸이면 null. 검증에서 무엇이 그려졌는지 볼 때 쓴다.</summary>
        public string RowTitle(int index) => OptionButtons[index] ? _optionTitles[index] : null;

        /// <summary>선택지의 덧붙임 글. 그리지 않은 칸이면 null.</summary>
        public string RowCaption(int index) => OptionButtons[index] ? _optionCaptions[index] : null;

        /// <summary>화면 오브젝트를 없앤다.</summary>
        public void Destroy()
        {
            ClearPopup();
            Reveal?.Destroy();
            if (IconButton) UnityEngine.Object.Destroy(IconButton.gameObject);
            if (_window) UnityEngine.Object.Destroy(_window.gameObject);
        }

        private void ClearPopup()
        {
            RemoveFloat();
            _popup?.Destroy();
            _popup = null;
            NoticeLabel = null;
            FooterButton = null;
            CountdownLabel = null;
            GiftCountLabel = null;
            JeongseongLabel = null;
            for (int i = 0; i < OptionCount; i++)
            {
                OptionButtons[i] = null;
                CostLabels[i] = null;
                _optionEnabled[i] = false;
                _optionTitles[i] = null;
                _optionCaptions[i] = null;
            }
        }

        private Button AddFooter(RectTransform panel, CommonPopupArt art, GachaData data, float left, float top)
        {
            Button button = CommonPopup.AddButton(panel, art, "Footer", data.FooterLabel, CommonPopup.HintInk, left, top,
                () => FooterClicked?.Invoke());
            // 그만두기(구매 확인에서 선택지로 돌아가기)는 뒤로 가기 소리다
            if (data.Footer == GachaFooter.Back) ButtonSound.Attach(button, SoundEffect.UiBack);
            return button;
        }

        /// <summary>버튼 줄의 column번째 버튼 왼쪽. 줄 전체가 틀 가운데에 온다.</summary>
        private static float ColumnLeft(int column, int columns) =>
            CommonPopup.Width / 2 + (column - (columns - 1) / 2f) * ColumnPitch - CommonPopup.ButtonWidth / 2;

        // 안내는 서버가 준 실패 이유를 그대로 실을 수 있어 길이를 모른다. 틀 안 너비로 줄을 바꾸고 높이는 글자가 잰다.
        // message: 문장형 본문(40, 보통 굵기). 아니면 상자를 고르는 팝업의 작은 SemiBold 안내다. 색은 둘 다 본문 색이다.
        private static TMP_Text NoticeText(RectTransform panel, CommonPopupArt art, string text, float top, float height, bool message)
        {
            const float width = CommonPopup.Width - 2 * CommonPopup.SideMargin;
            RectTransform rect = DesignUI.Rect("Notice", panel, CommonPopup.SideMargin, top, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            StyleNotice(label, art, text, message);
            return label;
        }

        private float MeasureNotice(CommonPopupArt art, string text, bool message)
        {
            const float width = CommonPopup.Width - 2 * CommonPopup.SideMargin;
            RectTransform probe = UIFactory.Rect("Notice Probe", _window, Vector2.zero, Vector2.zero);
            try
            {
                var label = probe.gameObject.AddComponent<TextMeshProUGUI>();
                StyleNotice(label, art, text, message);
                return Mathf.Ceil(label.GetPreferredValues(text, width, 0).y);
            }
            finally
            {
                probe.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(probe.gameObject);
                else UnityEngine.Object.DestroyImmediate(probe.gameObject);
            }
        }

        private static void StyleNotice(TextMeshProUGUI label, CommonPopupArt art, string text, bool message)
        {
            if (art && art.BodyFont) label.font = art.BodyFont;
            label.text = text;
            label.fontSize = message ? CommonPopup.MessageSize : ChoiceNoticeSize;
            label.fontWeight = message ? FontWeight.Regular : FontWeight.SemiBold;
            label.color = CommonPopup.TextInk;
            label.alignment = TextAlignmentOptions.Top;
            label.lineSpacing = CommonPopup.MessageLineSpacing;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = false;   // 서버의 실패 이유를 그대로 싣는다
            label.raycastTarget = false;
        }
    }
}
