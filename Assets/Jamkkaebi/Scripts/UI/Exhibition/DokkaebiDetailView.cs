using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비 상세 화면의 표시. 위에 뒤로 가기·이름·선명도 칩, 확대한 도깨비 머리 위에 말풍선, 아래 판에 친밀도 게이지·남은 시간 줄·선택지 버튼을 그린다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>시안이 없어 기존 그림으로 짓는다. 뒤로 가기는 배치 모드의 화살표, 이름은 작업대 정령 이름처럼 세종학당체 Bold에 시대색 외곽선,
    /// 칩은 작업대 선명도 칩, 아래 판은 배치 모드 서랍과 같은 작업대 패널이다.</item>
    /// <item>친밀도 게이지는 작업대 정령 상세의 것(<see cref="WorkbenchDetailView.BuildIntimacyGauge"/>)을 높이·글자만 키워 그리고,
    /// 남은 시간 줄은 작업대 글자(<see cref="WorkbenchDetailView.CountdownText"/>)를 외곽선 없이 줄여 쓴다. 선택지는 공용 버튼,
    /// 작업대로 가는 버튼은 작업대 정화 버튼 그림이다. 판 안의 내용은 판의 회색 장식선에 닿지 않게 가운데 좁은 폭에 둔다.</item>
    /// <item>말풍선은 작업대 말풍선 그림을 꼬리 가운데에서 둘로 나눠 9-slice한다. 꼬리와 모서리는 원래 비율 그대로 키우고 꼬리 양쪽 몸통만 늘인다.
    /// 꼬리 끝은 도깨비 머리 바로 위에 있고, 긴 대사는 말풍선을 위로 늘린다.</item>
    /// <item>시안 px(너비 1080)로 짓고 캔버스 너비에 맞춰 줄인다. 위쪽은 화면 안전 영역 아래에, 판은 화면 아래에 붙는다.
    /// 판은 화면 아래에서 <see cref="PanelHeight"/>만큼 올라온다. 도깨비가 설 자리(<see cref="FeetFromTop"/>)는 머리 위 말풍선과 몸통을 한 덩이로 보고
    /// 칩과 판 사이 가운데에 둔 자리다. 화면(<see cref="DokkaebiDetailScreen"/>)이 카메라를 그 자리에 맞춘다.</item>
    /// <item>태블릿처럼 화면이 낮아 칩과 판 사이에 가장 작은 말풍선과 몸통이 들어가지 않으면, 판 너비는 그대로 두고 판 높이와 판 안의 내용을
    /// 같은 비율(<see cref="PanelScale"/>, 가장 작게 <see cref="MinPanelScale"/>)로 줄여 자리를 낸다. 9:16보다 긴 폰은 줄이지 않는다.</item>
    /// <item>그림 묶음이 없으면(EditMode 테스트) 단색과 TMP 기본 글꼴로 그린다.</item>
    /// <item>친구 전시관의 도깨비는 손님으로 보므로(<see cref="RenderVisit"/>) 선명도 칩과 아래 판을 통째로 숨기고 뒤로 가기·이름·말풍선만 둔다.
    /// 도깨비는 판이 있던 자리까지 써서 칩 아래 무대와 화면 아래 사이 가운데에 선다. 인사는 화면이 도깨비를 누를 때 청한다.</item>
    /// </list>
    /// </remarks>
    public sealed class DokkaebiDetailView
    {
        public const float DesignWidth = 1080;

        /// <summary>대사를 기다리는 동안 말풍선에 띄우는 글자.</summary>
        public const string WaitingText = "…";

        /// <summary>작업대로 가는 버튼의 글자.</summary>
        public const string WorkbenchCaption = "작업대에서 돌보기";

        /// <summary>도깨비의 키(터치 영역 높이)가 화면 높이에서 차지하는 비율. 화면이 카메라 배율을 이것으로 정한다.</summary>
        public const float BodyFraction = .27f;

        // ---------- 위: 뒤로 가기·이름·선명도 칩 (화면 안전 영역 위 끝 기준) ----------
        // 뒤로 가기는 배치 모드(ArrangeModeView)와 같은 자리·크기의 블록 화살표다.
        private const float BackLeft = 51;
        private const float BackWidth = 91;
        private const float BackHeight = 84;
        private const float BackCenterY = (100 + 192) / 2f;
        private const float BackTouch = 150;
        // 이름: 세종학당체 Bold 72pt(배치 모드 제목 83.3pt보다 조금 작게). 긴 이름은 48pt까지 줄인다.
        private const float NameBaseline = 172;
        private const float NameSize = 72;
        private const float NameMinSize = 48;
        private const float NameWidth = 700;
        // 선명도 칩: 작업대 칩(123×50, 정령 카드에서는 높이 44에 글자 24pt)을 높이 60으로 같은 비율로 키운다.
        private const float ChipHeight = 60;
        private const float ChipWidth = 123f * ChipHeight / 50f;
        private const float ChipTop = 214;
        private const float ChipTextSize = 24 * ChipHeight / 44;
        private const float HeaderHeight = ChipTop + ChipHeight;
        // 말풍선이 늘어날 수 있는 위 끝(칩 아래 여백).
        private const float BubbleCeiling = HeaderHeight + 24;
        // 도깨비가 설 무대의 위 끝(칩 아래 여백).
        private const float StageTop = HeaderHeight + 30;

        // ---------- 말풍선 (작업대 WorkbenchBubble 274×156) ----------
        /// <summary>말풍선 너비(시안 px). 꼬리는 가운데(도깨비 머리 위)에 온다.</summary>
        public const float BubbleWidth = 760;
        /// <summary>말풍선의 가장 작은 높이(시안 px, 꼬리 포함). 대사가 짧으면 이 높이다.</summary>
        public const float BubbleMinHeight = 200;
        /// <summary>그림을 키우는 배율. 모서리·꼬리는 이 배율로만 커지고 원래 비율을 지킨다.</summary>
        public const float BubbleArtScale = 2;
        /// <summary>말풍선 글자 크기. 대사가 말풍선에 들어가는 동안은 이 크기다.</summary>
        public const int BubbleFontSize = 40;
        /// <summary>말풍선을 한도까지 늘려도 넘치는 대사에서 줄일 수 있는 가장 작은 글자 크기.</summary>
        public const int MinBubbleFontSize = 30;
        // 그림 px: 꼬리 가운데 x 131(그림 가운데 137보다 왼쪽), 몸통 아래 끝 141, 꼬리 끝 152. 모서리 반지름 약 28.
        // 꼬리 가운데에서 둘로 나누고, 꼬리 쪽 21px(꼬리 반쪽 12px + 여유)은 늘이지 않는다. 아래 테두리 44는 모서리와 꼬리를 담는다.
        private const float BubbleTailX = 131;
        private const float BubbleCorner = 30;
        private const float BubbleTailSide = 21;
        private const float BubbleTopBorder = 30;
        private const float BubbleBottomBorder = 44;
        // 글자 상자 여백(시안 px). 아래는 꼬리(그림 15px × 배율)만큼 더 띄운다.
        private const float BubblePadX = 50;
        private const float BubblePadTop = 34;
        private const float BubblePadBottom = 30 + 34;
        // 자리가 아주 모자랄 때 말풍선을 낮출 수 있는 한계. 가장 작은 글자 한 줄과 위아래 여백이 들어간다.
        private const float BubbleFloorHeight = BubblePadTop + BubblePadBottom + MinBubbleFontSize * 1.4f;
        // 꼬리 끝과 도깨비 머리 사이.
        private const float BubbleGap = 12;

        // ---------- 아래 판 (작업대 패널, 배치 모드 서랍과 같은 자리) ----------
        private const float PanelLeft = 15;
        private const float PanelWidth = 1051;
        /// <summary>판이 화면 아래 안전 영역 위로 보이는 높이(시안 px). 1080×2400 화면에서 판 위 끝이 위에서 1536이다.</summary>
        public const float PanelHeight = 864;
        /// <summary>화면이 낮을 때 판을 줄이는 가장 작은 배율.</summary>
        public const float MinPanelScale = .55f;
        // 도깨비 발과 판 위 끝 사이.
        private const float FeetClearance = 10;
        // 판의 회색 장식선은 판 안쪽 54~64px, 모서리 매듭은 160px까지다. 내용은 가운데에 좁게 두어 닿지 않게 한다.
        // 판 안의 크기와 세로 자리(판 위 끝 기준)는 2026-12-06 사용자가 캡처로 정해 준 대로다. 가로는 모두 화면 가운데다.
        // 친밀도 게이지: 작업대 정령 상세의 게이지(798×44, 글자 25pt)를 높이·글자만 키워(높이 57, 글자 약 32pt) 너비 755로 그린다.
        private const float GaugeHeight = 57;
        private const float GaugeScale = GaugeHeight / WorkbenchDetailView.IntimacyFrameHeight;
        private const float GaugeWidth = 755;
        private const float GaugeTop = 250;
        // 선택지: 공용 버튼(325×114)을 0.92배로 둘 나란히(사이 40 → 0.92배 약 37). 위 끝은 368.
        private const float ChoicesTop = 368;
        private const float ChoiceScale = .92f;
        private const float ChoiceGap = 40;
        // 남은 시간: 작업대와 같은 크기(33.33pt)로 작업대처럼 작업대 버튼 바로 위 줄에 둔다. 기준선은 568.
        private const float CountdownBaseline = 568;
        // 작업대로: 작업대 정화 버튼(747×154)을 0.98배로, 가운데 높이 664.
        private const float WorkbenchScale = .98f;
        private const float WorkbenchCenter = 664;
        private const float PurifyWidth = 747;
        private const float PurifyHeight = 154;
        // 강조할 때 작업대 버튼이 천천히 커졌다 돌아오는 정도와 주기(초).
        private const float PulseAmount = .04f;
        private const float PulsePeriod = 1.4f;

        private static readonly Color PanelFill = new Color32(244, 243, 243, 255);
        private static readonly Color BubbleInk = new Color32(56, 56, 56, 255); // #383838, 공용 팝업 글자와 같다
        private static readonly Color FloatingInk = new Color(.13f, .15f, .14f);
        private static readonly Color UnknownChip = new Color(.55f, .55f, .55f, 1);
        private static readonly Color PurifyFallback = new Color32(115, 173, 176, 255);

        private readonly RectTransform _canvas;
        private readonly RectTransform _root;
        private readonly RectTransform _design;
        private readonly CanvasGroup _group;
        private readonly RectTransform _header;
        private readonly Image _chip;
        private readonly RectTransform _bubbleRect;
        private readonly RectTransform _panel;
        // 판 안의 내용(게이지·선택지·남은 시간·작업대 버튼). 판이 줄 때 위 가운데를 기준으로 함께 준다.
        private readonly RectTransform _panelContent;
        private readonly RectTransform _choices;
        private readonly RectTransform _workbench;
        private readonly WorkbenchHomeArt _art;
        private readonly ArrangeModeArt _arrange;
        private readonly Sprite[] _bubbleHalves = new Sprite[2];
        private readonly Sprite _gaugeFrame;
        private RectTransform _gauge;
        private float _height = DesignUI.Height;
        private float _top;
        private float _bottom;
        private float _reveal = 1;
        private float _bubbleNeeded;
        private float _pulseTime;
        private Clarity _countdownNext;
        private DateTime? _countdownAt;

        public bool IsVisible => _root && _root.gameObject.activeSelf;
        public TMP_Text NameLabel { get; }
        public TMP_Text ClarityLabel { get; }
        public TMP_Text BubbleLabel { get; }
        /// <summary>다음 선명도까지 남은 시간(작업대 정령 상세와 같은 글). 재봉인이거나 모르면 빈 글이다.</summary>
        public TMP_Text CountdownLabel { get; }
        /// <summary>친밀도 게이지 안의 단계 글자("N단계", 모르면 "–").</summary>
        public TMP_Text IntimacyLevelLabel { get; private set; }
        /// <summary>친밀도 게이지 안의 관리 횟수 글자("현재/필요", 최고 단계면 "최고", 모르면 "–").</summary>
        public TMP_Text IntimacyCountLabel { get; private set; }
        /// <summary>왼쪽 위 뒤로 가기(닫기).</summary>
        public Button CloseButton { get; }
        public Button AskStatusButton { get; }
        public Button ListenStoryButton { get; }
        public Button WorkbenchButton { get; }

        /// <summary>친구 전시관의 도깨비를 손님으로 보고 있는지(<see cref="RenderVisit"/>). 주인으로 그리면(<see cref="Render"/>) false다.</summary>
        public bool Visiting { get; private set; }

        /// <summary>말풍선(꼬리 포함). 높이는 시안 px다.</summary>
        public RectTransform Bubble => _bubbleRect;
        /// <summary>아래 판.</summary>
        public RectTransform Panel => _panel;
        /// <summary>판 높이와 판 안 내용의 배율. 화면이 낮으면(태블릿) 1보다 작다.</summary>
        public float PanelScale { get; private set; } = 1;

        /// <summary>말풍선이 보이는지. 대사가 없는 반응이면 숨긴다.</summary>
        public bool BubbleVisible => _bubbleRect && _bubbleRect.gameObject.activeSelf;

        /// <summary>말풍선이 늘어날 수 있는 가장 큰 높이(시안 px). 칩 아래까지다.</summary>
        public float MaxBubbleHeight { get; private set; } = BubbleMinHeight;

        /// <summary>도깨비의 바닥 접점이 설 높이. 화면 위에서부터의 비율이며, 머리 위 가장 작은 말풍선과 몸통이 칩과 판 사이 가운데에 오도록 잡는다.</summary>
        public float FeetFromTop { get; private set; } = .6f;

        /// <summary>작업대로 가는 버튼을 강조하는지(흐려짐·재봉인). 강조하면 버튼이 천천히 커졌다 돌아온다.</summary>
        public bool WorkbenchEmphasized { get; private set; }

        public event Action CloseClicked;
        public event Action AskStatusClicked;
        public event Action ListenStoryClicked;
        public event Action WorkbenchClicked;

        /// <param name="canvas">홈의 카메라 캔버스(화면 전체).</param>
        /// <param name="art">홈 그림 묶음. 배치 모드·작업대·공용 팝업 그림과 글꼴을 가져온다. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public DokkaebiDetailView(RectTransform canvas, HomeHudArt art = null)
            : this(canvas, art ? art.Arrange : null, art ? art.Popup : null)
        {
        }

        /// <summary>홈 그림 묶음이 없는 씬(친구 탭)이 배치 모드 그림과 공용 팝업 그림을 따로 넘겨 짓는다.</summary>
        /// <param name="canvas">씬의 카메라 캔버스(화면 전체).</param>
        /// <param name="arrange">배치 모드 그림 묶음. 뒤로 가기·이름 글꼴·작업대 그림을 가져온다. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <param name="popup">공용 팝업 그림 묶음. 선택지 버튼을 그린다. 없으면(선택지를 보이지 않는 손님 화면) 단색으로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public DokkaebiDetailView(RectTransform canvas, ArrangeModeArt arrange, CommonPopupArt popup)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _arrange = arrange;
            _art = _arrange ? _arrange.Workbench : null;
            TMP_FontAsset titleFont = _arrange && _arrange.Font ? _arrange.Font : popup ? popup.NameFont : null;

            _root = UIFactory.Rect("Dokkaebi Detail", canvas, Vector2.zero, Vector2.one);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _design = UIFactory.Rect("Design", _root, Vector2.zero, Vector2.zero);
            _design.anchorMin = _design.anchorMax = new Vector2(0, 1);
            _design.pivot = new Vector2(0, 1);

            // 말풍선: 판·머리띠보다 먼저 만들어 그 아래에 그린다.
            _bubbleRect = DesignUI.Rect("Bubble", _design, (DesignWidth - BubbleWidth) / 2, 0, BubbleWidth, BubbleMinHeight);
            BuildBubble(_art ? _art.bubble : null);
            BubbleLabel = DesignUI.Text("Line", _bubbleRect, _art ? _art.bubbleFont : null, "", BubbleFontSize, BubbleInk, 0, 0, 10);
            var line = BubbleLabel.rectTransform;
            line.anchorMin = Vector2.zero;
            line.anchorMax = Vector2.one;
            line.offsetMin = new Vector2(BubblePadX, BubblePadBottom);
            line.offsetMax = new Vector2(-BubblePadX, -BubblePadTop);
            BubbleLabel.alignment = TextAlignmentOptions.Center;
            BubbleLabel.textWrappingMode = TextWrappingModes.Normal;
            // 대사는 일반 텍스트다. 닉네임에 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            BubbleLabel.richText = false;
            BubbleLabel.fontSizeMin = MinBubbleFontSize;
            BubbleLabel.fontSizeMax = BubbleFontSize;
            _bubbleRect.gameObject.SetActive(false);

            // 머리띠: 뒤로 가기·이름·선명도 칩. 배경 없이 전시관 위에 뜬다.
            _header = DesignUI.Rect("Header", _design, 0, 0, DesignWidth, HeaderHeight);
            CloseButton = BuildBack();
            NameLabel = DesignUI.Text("Name", _header, titleFont, "", NameSize, Color.white, DesignWidth / 2, NameBaseline, NameWidth);
            NameLabel.richText = false;
            NameLabel.enableAutoSizing = true;
            NameLabel.fontSizeMin = NameMinSize;
            NameLabel.fontSizeMax = NameSize;
            _chip = DesignUI.Fill("Clarity", _header, null, UnknownChip, (DesignWidth - ChipWidth) / 2, ChipTop, ChipWidth, ChipHeight);
            ClarityLabel = WorkbenchHomeView.Label("Label", _chip.rectTransform, _art ? _art.bodyFont : null, "", ChipTextSize,
                Color.white, TextAlignmentOptions.Center, 0, 0, ChipWidth, ChipHeight);

            // 아래 판: 배치 모드 서랍과 같은 작업대 패널. 판을 누르면 뒤의 전시관으로 넘어가지 않는다.
            _panel = DesignUI.Rect("Panel", _design, PanelLeft, 0, PanelWidth, PanelHeight);
            Sprite panelSprite = _art ? _art.panel : null;
            Image panel = DesignUI.Fill("Background", _panel, panelSprite, PanelFill, 0, 0, PanelWidth, PanelHeight);
            panel.type = panelSprite ? Image.Type.Sliced : Image.Type.Simple;
            panel.rectTransform.anchorMin = Vector2.zero;
            panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = Vector2.zero;
            panel.rectTransform.offsetMax = Vector2.zero;
            panel.raycastTarget = true;
            _panelContent = DesignUI.Rect("Content", _panel, 0, 0, PanelWidth, PanelHeight);
            _panelContent.pivot = new Vector2(.5f, 1);
            _panelContent.anchoredPosition = new Vector2(PanelWidth / 2, 0);

            // 게이지 테두리는 높이를 키우면서 너비를 따로 정하므로 양 끝 반원을 지키는 9-slice 그림을 만든다.
            Sprite frame = _art ? _art.intimacyFrame : null;
            if (frame) _gaugeFrame = WorkbenchDetailView.StretchableGaugeFrame(frame);

            // 밝은 판 위라 작업대 책상 위의 어두운 외곽선은 두르지 않는다.
            CountdownLabel = WorkbenchDetailView.CountdownText("Countdown", _panelContent, _art, "", DesignWidth / 2 - PanelLeft, 0, 900,
                outline: false);

            _choices = DesignUI.Rect("Choices", _panelContent, 0, 0, CommonPopup.ButtonWidth * 2 + ChoiceGap, CommonPopup.ButtonHeight);
            _choices.localScale = new Vector3(ChoiceScale, ChoiceScale, 1);
            AskStatusButton = CommonPopup.AddButton(_choices, popup, "Ask Status", "안부 묻기", CommonPopup.TextInk, 0, 0,
                () => AskStatusClicked?.Invoke());
            ListenStoryButton = CommonPopup.AddButton(_choices, popup, "Listen Story", "이야기 듣기", CommonPopup.TextInk,
                CommonPopup.ButtonWidth + ChoiceGap, 0, () => ListenStoryClicked?.Invoke());

            WorkbenchButton = BuildWorkbenchButton(out _workbench);

            _root.gameObject.SetActive(false);
        }

        /// <summary>값을 그리고 화면을 띄운다. 이미 떠 있으면 내용만 바꾼다. 말풍선은 건드리지 않는다.</summary>
        /// <param name="now">남은 시간을 셀 지금 시각(UTC). 그 뒤로는 <see cref="Tick"/>이 고친다.</param>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void Render(DokkaebiDetailData data, DateTime now)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            SetVisiting(false);
            NameLabel.text = data.Name;
            ApplyNameOutline(data.Era);
            ApplyChip(data.Clarity, data.ClarityLabel);
            BuildGauge(data);

            _countdownAt = data.Clarity.HasValue && data.Clarity != Clarity.Resealed ? data.ClarityChangesAt : null;
            if (_countdownAt.HasValue) _countdownNext = data.Clarity.Value.StepDown();
            UpdateCountdown(now);

            AskStatusButton.gameObject.SetActive(data.ShowAskStatus);
            ListenStoryButton.gameObject.SetActive(data.ShowListenStory);
            WorkbenchEmphasized = data.EmphasizeWorkbench;
            if (!WorkbenchEmphasized) _pulseTime = 0;
            Show();
        }

        /// <summary>
        /// 친구 전시관의 도깨비를 손님으로 보는 화면을 그리고 띄운다. 이미 떠 있으면 내용만 바꾼다. 말풍선은 건드리지 않는다.
        /// 선명도·친밀도·남은 시간은 친구에게 숨기는 정보이고 작업대는 내 도깨비만 돌보므로, 칩과 아래 판을 숨기고 이름과 말풍선만 둔다.
        /// </summary>
        /// <param name="name">도깨비 이름(친구가 지어 준 이름). 비었으면 <see cref="DokkaebiDetailDataBuilder.FallbackName"/>.</param>
        /// <param name="era">이름 외곽선의 시대 번호(<see cref="DokkaebiDetailDataBuilder.EraOf"/>). 모르면 -1.</param>
        public void RenderVisit(string name, int era)
        {
            SetVisiting(true);
            NameLabel.text = string.IsNullOrWhiteSpace(name) ? DokkaebiDetailDataBuilder.FallbackName : name;
            ApplyNameOutline(era);
            _countdownAt = null;
            CountdownLabel.text = "";
            AskStatusButton.gameObject.SetActive(false);
            ListenStoryButton.gameObject.SetActive(false);
            WorkbenchEmphasized = false;
            _pulseTime = 0;
            Show();
        }

        /// <summary>주인으로 볼 때만 보이는 부분(선명도 칩과 아래 판)을 보이거나 숨긴다.</summary>
        private void SetVisiting(bool visiting)
        {
            Visiting = visiting;
            _chip.gameObject.SetActive(!visiting);
            _panel.gameObject.SetActive(!visiting);
        }

        private void Show()
        {
            if (!IsVisible)
            {
                _root.SetAsLastSibling();
                // 캔버스의 지금 레이어를 따른다. 셸이 탭 레이어를 이 화면을 만든 뒤에 정할 수 있다.
                MirrorSceneRoot.SetLayer(_root, _canvas.gameObject.layer);
                _root.gameObject.SetActive(true);
            }
            Layout();
        }

        /// <summary>대사를 기다리는 동안 말줄임을 띄운다.</summary>
        public void ShowWaiting() => SetBubble(WaitingText);

        /// <summary>대사를 띄운다. 비었으면 말풍선을 숨긴다.</summary>
        public void ShowLine(string text) => SetBubble(text);

        /// <summary>대사를 요청하는 선택지(안부 묻기·이야기 듣기)를 누를 수 있게 하거나 잠근다. 닫기와 작업대로는 늘 누를 수 있다.</summary>
        public void SetChoicesInteractable(bool interactable)
        {
            CommonPopup.SetButtonEnabled(AskStatusButton, interactable);
            CommonPopup.SetButtonEnabled(ListenStoryButton, interactable);
        }

        /// <summary>등장 정도를 적용한다. 0이면 머리띠는 위로, 판은 아래로 밀려 투명하고 1이면 제자리에 다 보인다.</summary>
        public void SetReveal(float progress)
        {
            _reveal = Mathf.Clamp01(progress);
            _group.alpha = _reveal;
            Layout();
        }

        /// <summary>
        /// 남은 시간 줄을 고치고(글이 바뀔 때만), 강조된 작업대 버튼을 움직이고, 화면 크기에 맞춰 다시 놓는다. 화면이 매 프레임 부른다.
        /// </summary>
        /// <param name="now">지금 시각(UTC).</param>
        /// <param name="deltaTime">지난 프레임부터 흐른 시간(초). 게임 시간 배율과 상관없는 값을 준다.</param>
        public void Tick(DateTime now, float deltaTime)
        {
            if (!IsVisible) return;
            UpdateCountdown(now);
            if (WorkbenchEmphasized)
            {
                _pulseTime = (_pulseTime + deltaTime) % PulsePeriod;
                float pulse = 1 + PulseAmount * (1 - Mathf.Cos(_pulseTime / PulsePeriod * Mathf.PI * 2)) / 2;
                _workbench.localScale = new Vector3(WorkbenchScale * pulse, WorkbenchScale * pulse, 1);
            }
            else if (_workbench.localScale.x != WorkbenchScale)
            {
                _workbench.localScale = new Vector3(WorkbenchScale, WorkbenchScale, 1);
            }
            Layout();
        }

        public void Hide()
        {
            if (!_root) return;
            SetBubble(null);
            _root.gameObject.SetActive(false);
        }

        /// <summary>화면 오브젝트와 실행 중에 만든 그림(말풍선 조각, 게이지 테두리)을 없앤다.</summary>
        public void Destroy()
        {
            DestroyObject(_gaugeFrame);
            for (int i = 0; i < _bubbleHalves.Length; i++)
            {
                DestroyObject(_bubbleHalves[i]);
                _bubbleHalves[i] = null;
            }
            if (_root) DestroyObject(_root.gameObject);
        }

        // ---------- 짓기 ----------

        private Button BuildBack()
        {
            Image exit = DesignUI.Fill("Back", _header, null, Color.clear, BackLeft + BackWidth / 2 - BackTouch / 2,
                BackCenterY - BackTouch / 2, BackTouch, BackTouch);
            exit.color = Color.clear;
            Sprite backSprite = _arrange ? _arrange.Back : null;
            Image arrow = DesignUI.Fill("Arrow", exit.rectTransform, backSprite, Color.white, (BackTouch - BackWidth) / 2,
                (BackTouch - BackHeight) / 2, BackWidth, BackHeight);
            arrow.preserveAspect = true;
            if (!backSprite)
            {
                arrow.color = Color.clear;
                DesignUI.Text("Label", exit.rectTransform, null, "<", NameSize, FloatingInk, BackTouch / 2,
                    BackTouch / 2 + NameSize * .35f, BackTouch);
            }
            Button button = DesignUI.Button(exit, () => CloseClicked?.Invoke());
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(button, SoundEffect.UiBack);
            return button;
        }

        /// <summary>
        /// 말풍선 그림을 꼬리 가운데에서 둘로 나눠 두 장의 9-slice로 깐다. 왼쪽 장은 왼쪽 몸통만, 오른쪽 장은 오른쪽 몸통만 늘어나고
        /// 두 장이 만나는 꼬리는 그림 비율 그대로다. 그림이 없으면 흰 상자 두 장이다.
        /// </summary>
        private void BuildBubble(Sprite bubble)
        {
            if (bubble)
            {
                float width = bubble.rect.width;
                // Sprite 테두리 순서는 (왼, 아래, 오른, 위)다.
                _bubbleHalves[0] = Slice(bubble, "Left", 0, BubbleTailX,
                    new Vector4(BubbleCorner, BubbleBottomBorder, BubbleTailSide, BubbleTopBorder));
                _bubbleHalves[1] = Slice(bubble, "Right", BubbleTailX, width - BubbleTailX,
                    new Vector4(BubbleTailSide, BubbleBottomBorder, BubbleCorner, BubbleTopBorder));
            }
            for (int i = 0; i < 2; i++)
            {
                Image half = DesignUI.Fill(i == 0 ? "Left" : "Right", _bubbleRect, _bubbleHalves[i], Color.white, 0, 0, 0, 0);
                var rect = half.rectTransform;
                rect.anchorMin = new Vector2(i * .5f, 0);
                rect.anchorMax = new Vector2(.5f + i * .5f, 1);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                if (!half.sprite) continue;
                half.type = Image.Type.Sliced;
                // 테두리(모서리·꼬리)를 같은 배율로 키운다. 1보다 작을수록 테두리가 크게 그려진다.
                half.pixelsPerUnitMultiplier = 1 / BubbleArtScale;
            }
        }

        /// <summary>그림의 가로 한 조각을 테두리가 있는 새 스프라이트로 만든다. 텍스처는 읽을 수 없어도 된다.</summary>
        private static Sprite Slice(Sprite source, string part, float x, float width, Vector4 border)
        {
            Rect rect = source.rect;
            var sprite = Sprite.Create(source.texture, new Rect(rect.x + x, rect.y, width, rect.height), new Vector2(.5f, .5f),
                source.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            sprite.name = source.name + " " + part;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private Button BuildWorkbenchButton(out RectTransform holder)
        {
            // 정화 버튼 그림을 담는 칸. 가운데를 중심으로 줄이고(강조할 때 커졌다 돌아온다) Layout이 자리를 잡는다.
            holder = DesignUI.Rect("Workbench", _panelContent, 0, 0, PurifyWidth, PurifyHeight);
            holder.pivot = new Vector2(.5f, .5f);
            holder.localScale = new Vector3(WorkbenchScale, WorkbenchScale, 1);
            Image image = DesignUI.Fill("Button", holder, _art ? _art.purifyButton : null, PurifyFallback, 0, 0, PurifyWidth,
                PurifyHeight);
            Button button = DesignUI.Button(image, () => WorkbenchClicked?.Invoke());
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // 글자 자리는 작업대 정화 버튼과 같다(버튼 왼쪽 위에서 376.2, 기준선 95.5).
            TMP_Text caption = DesignUI.Text("Caption", image.rectTransform, _art ? _art.titleFont : null, WorkbenchCaption, 62.5f,
                Color.white, 376.2f, 95.5f, 700);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40;
            caption.fontSizeMax = 62.5f;
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;
            return button;
        }

        /// <summary>작업대 정령 상세의 친밀도 게이지를 높이·글자만 키워 판 위쪽 가운데에 둔다.</summary>
        private void BuildGauge(DokkaebiDetailData data)
        {
            if (_gauge) DestroyObject(_gauge.gameObject);
            _gauge = DesignUI.Rect("Intimacy", _panelContent, 0, 0, PanelWidth, DesignUI.Height);
            var frame = new Rect((DesignWidth - GaugeWidth) / 2 - PanelLeft, GaugeTop, GaugeWidth, GaugeHeight);
            (TMP_Text level, TMP_Text count) = WorkbenchDetailView.BuildIntimacyGauge(_gauge, _art, data.Intimacy, frame, GaugeScale,
                _gaugeFrame, DokkaebiDetailData.Unknown);
            IntimacyLevelLabel = level;
            IntimacyCountLabel = count;
        }

        private void ApplyNameOutline(int era)
        {
            // 작업대 정령 이름과 같은 시대색 외곽선. 시대를 모르면 배치 모드 제목의 먹색 외곽선.
            Material outline = _arrange ? _arrange.NameOutlineOf(era) : null;
            if (!outline && _arrange) outline = _arrange.TitleOutline;
            if (outline)
            {
                NameLabel.fontSharedMaterial = outline;
                NameLabel.color = Color.white;
            }
            else
            {
                if (NameLabel.font) NameLabel.fontSharedMaterial = NameLabel.font.material;
                NameLabel.color = FloatingInk;
            }
        }

        private void ApplyChip(Clarity? clarity, string caption)
        {
            ClarityLabel.text = caption;
            if (!clarity.HasValue)
            {
                _chip.sprite = WorkbenchUI.PillSprite;
                _chip.type = Image.Type.Sliced;
                _chip.color = UnknownChip;
                ClarityLabel.color = Color.white;
                ClarityLabel.fontWeight = FontWeight.SemiBold;
                return;
            }
            (Color fill, Color ink, FontWeight weight) = WorkbenchHomeView.ClarityChipStyle(clarity.Value);
            Sprite sprite = _art ? _art.ClarityChipOf(clarity.Value) : null;
            // 칩 그림이 없으면 흰 알약을 선명도 색으로 물들인다(작업대 정령 카드와 같다).
            _chip.sprite = sprite ? sprite : WorkbenchUI.PillSprite;
            _chip.type = sprite ? Image.Type.Simple : Image.Type.Sliced;
            _chip.color = sprite ? Color.white : fill;
            ClarityLabel.color = ink;
            ClarityLabel.fontWeight = weight;
        }

        private void UpdateCountdown(DateTime now)
        {
            string text = _countdownAt.HasValue ? WorkbenchText.ClarityCountdown(_countdownNext, _countdownAt.Value - now) : "";
            if (CountdownLabel.text != text) CountdownLabel.text = text;
        }

        private void SetBubble(string text)
        {
            bool visible = !string.IsNullOrEmpty(text);
            BubbleLabel.text = visible ? text : "";
            if (_bubbleRect.gameObject.activeSelf != visible) _bubbleRect.gameObject.SetActive(visible);
            // 원래 글자 크기로 몇 줄이 되는지 잰다. 너비는 늘 같아서 대사가 바뀔 때만 재면 된다.
            BubbleLabel.enableAutoSizing = false;
            BubbleLabel.fontSize = BubbleFontSize;
            float width = BubbleWidth - BubblePadX * 2;
            _bubbleNeeded = visible ? BubbleLabel.GetPreferredValues(BubbleLabel.text, width, 0).y + BubblePadTop + BubblePadBottom : 0;
            Layout();
        }

        // ---------- 놓기 ----------

        /// <summary>
        /// 캔버스 크기와 안전 영역에 맞춰 시안 판을 줄이고 머리띠·판·말풍선을 놓는다. 도깨비 자리(<see cref="FeetFromTop"/>)도 여기서 정한다.
        /// </summary>
        private void Layout()
        {
            Vector2 size = _canvas.rect.size;
            float unit = size.x > 0 ? size.x / DesignWidth : 1;
            _height = size.x > 0 && size.y > 0 ? size.y / unit : DesignUI.Height;
            _design.localScale = new Vector3(unit, unit, 1);
            _design.anchoredPosition = Vector2.zero;
            _design.sizeDelta = new Vector2(DesignWidth, _height);

            Rect safe = Screen.safeArea;
            float screenHeight = Mathf.Max(1, Screen.height);
            _top = Mathf.Clamp((screenHeight - safe.yMax) / screenHeight * _height, 0, _height * .2f);
            _bottom = Mathf.Clamp(safe.yMin / screenHeight * _height, 0, _height * .2f);

            float stageTop = _top + StageTop;
            float body = BodyFraction * _height;
            // 칩 아래 무대에 가장 작은 말풍선과 몸통이 들어가지 않으면(태블릿처럼 낮은 화면) 판을 줄여 자리를 낸다.
            float room = _height - _bottom - (stageTop + BubbleMinHeight + BubbleGap + body + FeetClearance);
            // 판을 가장 작게 줄여도 모자라면(짧은 폴더블) 가장 작은 말풍선을 한 줄이 들어가는 높이까지 낮춘다. 손님 화면에는 판이 없다.
            float shortfall = (Visiting ? 0 : PanelHeight * MinPanelScale) - room;
            float minBubble = shortfall > 0 ? Mathf.Max(BubbleFloorHeight, BubbleMinHeight - shortfall) : BubbleMinHeight;
            room += BubbleMinHeight - minBubble;
            float above = minBubble + BubbleGap;
            PanelScale = Mathf.Clamp(room / PanelHeight, MinPanelScale, 1);
            float panelHeight = PanelHeight * PanelScale;

            // 머리띠는 위로, 판은 아래로 밀려 있다가 들어온다.
            _header.anchoredPosition = new Vector2(0, -_top + (1 - _reveal) * 40);
            float panelTop = _height - _bottom - panelHeight;
            _panel.anchoredPosition = new Vector2(PanelLeft, -(panelTop + (1 - _reveal) * 60));
            // 손님 화면은 판을 숨기므로 도깨비가 판 자리까지 쓴다(무대 아래 끝은 화면 아래 안전 영역 위).
            if (Visiting) panelTop = _height - _bottom;
            _panel.sizeDelta = new Vector2(PanelWidth, panelHeight + _bottom + 40);
            _panelContent.localScale = new Vector3(PanelScale, PanelScale, 1);
            LayoutRows();

            // 도깨비: 머리 위의 가장 작은 말풍선과 몸통을 한 덩이로 보고 칩 아래 무대와 판(손님 화면은 화면 아래) 사이 가운데에 둔다.
            float headTop = (stageTop + panelTop - body - above) / 2 + above;
            headTop = Mathf.Max(headTop, stageTop + above);
            float feet = Mathf.Min(headTop + body, panelTop - FeetClearance);
            headTop = feet - body;
            FeetFromTop = Mathf.Clamp01(feet / _height);

            // 말풍선: 꼬리 끝이 머리 바로 위에 오고, 긴 대사는 위로(칩 아래까지) 늘어난다.
            float bubbleBottom = headTop - BubbleGap;
            MaxBubbleHeight = Mathf.Max(minBubble, bubbleBottom - (_top + BubbleCeiling));
            float height = Mathf.Clamp(_bubbleNeeded, minBubble, MaxBubbleHeight);
            bool overflow = _bubbleNeeded > MaxBubbleHeight + .5f;
            if (BubbleLabel.enableAutoSizing != overflow)
            {
                BubbleLabel.enableAutoSizing = overflow;
                if (!overflow) BubbleLabel.fontSize = BubbleFontSize;
            }
            _bubbleRect.anchoredPosition = new Vector2((DesignWidth - BubbleWidth) / 2, -(bubbleBottom - height));
            _bubbleRect.sizeDelta = new Vector2(BubbleWidth, height);
        }

        /// <summary>게이지 아래 줄들(선택지, 남은 시간, 작업대 버튼)을 정해 둔 자리에 둔다.</summary>
        private void LayoutRows()
        {
            bool ask = AskStatusButton.gameObject.activeSelf;
            bool listen = ListenStoryButton.gameObject.activeSelf;
            if (ask || listen)
            {
                // 하나만 남으면 가운데에 둔다.
                float full = CommonPopup.ButtonWidth * 2 + ChoiceGap;
                ((RectTransform)AskStatusButton.transform).anchoredPosition =
                    new Vector2(listen ? 0 : (full - CommonPopup.ButtonWidth) / 2, 0);
                ((RectTransform)ListenStoryButton.transform).anchoredPosition =
                    new Vector2(ask ? CommonPopup.ButtonWidth + ChoiceGap : (full - CommonPopup.ButtonWidth) / 2, 0);
                _choices.anchoredPosition = new Vector2((DesignWidth - full * ChoiceScale) / 2 - PanelLeft, -ChoicesTop);
            }

            // 글자 상자는 기준선이 가운데인 3배 높이다(DesignUI.Text).
            var countdown = CountdownLabel.rectTransform;
            countdown.anchoredPosition = new Vector2(countdown.anchoredPosition.x, -CountdownBaseline + countdown.sizeDelta.y / 2);

            // 선택지도 남은 시간도 없으면(재봉인) 작업대 버튼을 게이지 아래 빈칸의 가운데로 올린다.
            float center = WorkbenchCenter;
            if (!ask && !listen && CountdownLabel.text.Length == 0)
                center = (GaugeTop + GaugeHeight + WorkbenchCenter + PurifyHeight * WorkbenchScale / 2) / 2;
            _workbench.anchoredPosition = new Vector2(DesignWidth / 2 - PanelLeft, -center);
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (!target) return;
            // 에디터 테스트에서는 Destroy를 쓸 수 없다.
            if (Application.isPlaying) UnityEngine.Object.Destroy(target);
            else UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
