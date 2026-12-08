using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 배치 모드의 화면: 위쪽 「배치 모드」 제목, 왼쪽 아래 나가기 아이콘, 아래의 펼치고 접는 서랍(유물·건물 탭과 카드),
    /// 편집 대상 둘레의 동그란 메뉴(취소·확정·회수·회전). 언제 무엇을 보일지는 <see cref="ArrangeMode"/>가 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>시안 Design/Jamkkaebi/UI/Home/HomeArrange.psd(1080×2400)의 px로 짓고 캔버스 너비에 맞춰 줄인다. 제목은 위 안전 영역 아래에 둔다.</item>
    /// <item>서랍은 시안의 그룹 32다. 펼치면 판 위쪽이 화면 아래에서 <see cref="DrawerOpenHeight"/>만큼, 접으면 손잡이까지
    /// <see cref="DrawerClosedHeight"/>만큼 보인다. 탭·손잡이를 눌러 펼치고 접으며, 미끄러지듯 움직인다. 배치 모드를 켤 때는 접힌 채 시작한다.</item>
    /// <item>카드는 세 칸씩 줄을 지어 세로로 넘긴다. 카드 아래 파란 띠에 이름을 쓴다.</item>
    /// <item>동그란 메뉴는 시안의 onlyRef(예시) 대신 받은 레퍼런스처럼 고리 둘레에 둥근 버튼을 둔다. 위 왼쪽 취소, 위 오른쪽 확정,
    /// 아래 왼쪽 회수, 아래 오른쪽 회전이다. 새로 놓는 물건에는 회수가 없다.</item>
    /// <item>나가기 아이콘은 유물/건물 배치 아이콘(시안 레이어 26, 투명도 60%)이고, 서랍 탭 바로 위를 따라다닌다.</item>
    /// </list>
    /// </remarks>
    public sealed class ArrangeModeView
    {
        public const float DesignWidth = 1080;
        public const string RelicTabLabel = "유물";
        public const string BuildingTabLabel = "건물";
        /// <summary>도깨비 모드의 하나뿐인 탭.</summary>
        public const string SpiritTabLabel = "도깨비";

        // 제목(시안 「배치 모드」 83.3pt, 흰 글자에 어두운 외곽선). 글자 상자 위 99, 아래 179.
        private const float TitleBaseline = 172;
        private const float TitleSize = 83.3f;
        // 안내 한 줄: 제목 아래 어두운 반투명 알약에 흰 글자. 잠깐 보였다가 사라진다.
        private const float MessageTop = 222;
        private const float MessageHeight = 80;
        private const float MessageSize = 38;
        private const float MessageSeconds = 1.1f;
        // 뒤로 가기(왼쪽 위 블록 화살표, 그림 308×284). 세로 가운데를 실제로 그려진 제목 글자(외곽선 포함 위 100~아래 192)의 가운데에 맞춘다.
        // 시안 글자 상자(99~179)보다 세종학당체 글자가 아래로 더 내려오므로 시안 상자 대신 그려진 글자를 잰 값을 쓴다.
        private const float BackLeft = 51;
        private const float BackWidth = 91;
        private const float BackHeight = 84;
        private const float BackCenterY = (100 + 192) / 2f;
        private const float BackTouch = 150;
        // 서랍 판: 작업대 목록 패널(WorkbenchPanel: x 15, 너비 1051, 장식틀·모서리 매듭 포함)을 그대로 쓴다. 판 위는 시안처럼 1319.
        private const float DrawerLeft = 15;
        private const float DrawerWidth = 1051;
        public const float DrawerOpenHeight = 2400 - 1319;
        public const float DrawerClosedHeight = 160;
        private const float DrawerSlideSeconds = .22f;
        private static readonly Color DrawerFill = new Color32(244, 243, 243, 255);
        // 탭: 작업대 목록 탭(WorkbenchListTabOn·Off, 185×116, x 97·299). 고른 탭은 판에서 99 위로, 다른 탭은 79 위로 올라온다(작업대와 같다).
        private const float TabWidth = 185;
        private const float TabHeight = 116;
        private const float TabRelicX = 97 - DrawerLeft;
        private const float TabBuildingX = 299 - DrawerLeft;
        private const float TabRaised = 99;
        private const float TabLowered = 79;
        // 탭 글자: 작업대 탭 글자 그림(WorkbenchListLabelBuildings: 흰 글자 면이 탭 위 26~64, 너비 71)과 같은 자리·크기.
        // 그린 글자를 재서 맞춘 값이다(글자 면 아래 끝이 기준선보다 약 5 아래). 외곽선은 탭 테두리 색을 따른다.
        private const float TabTextSize = 43.5f;
        private const float TabTextBaseline = 59;
        private static readonly Color TabOnFallback = new Color32(124, 112, 107, 255);
        private static readonly Color TabOffFallback = new Color32(215, 203, 199, 255);
        // 손잡이: 작업대 꺾쇠(WorkbenchChevron ∧ 113×29, 판 위에서 x 468·y 110). 펼치면 뒤집혀 ∨가 된다. 누를 자리는 300×130(작업대와 같다).
        private const float HandleX = 468;
        private const float HandleY = 110;
        private const float HandleWidth = 113;
        private const float HandleHeight = 29;
        private const float HandleTouchX = 374;
        private const float HandleTouchY = 60;
        private const float HandleTouchWidth = 300;
        private const float HandleTouchHeight = 130;
        // 카드 목록. 첫 카드(사각형 12: 274×274)가 x 108, 판 위에서 183 아래. 세 칸, 가로 간격 295.
        private const float ListX = 64;
        private const float ListTop = 160;
        private const float ListWidth = 921;
        private const float CardX = 108 - DrawerLeft - ListX;
        private const float CardY = 1502 - 1319 - ListTop;
        private const float CardSize = 274;
        private const float ColumnPitch = 295;
        private const float RowPitch = ColumnPitch; // 이름 띠가 카드 안에 잘리므로 줄 간격도 칸 간격과 같게 둔다.
        public const int Columns = 3;
        // 건물 카드는 작업대 건물 목록과 같다(WorkbenchBuildingCard, 873×370). 한 줄에 한 장, 줄 간격 25.
        private const float BuildingRowPitch = WorkbenchBuildingCard.Height + 25;
        private const float BuildingCardX = (ListWidth - WorkbenchBuildingCard.Width) / 2;
        // 도깨비 카드는 작업대 정령 카드(278×370)를 선명도 칩 없이 쓴다. 칸 간격·줄 간격도 작업대와 같다(297.5, 370 + 25).
        private const float SpiritColumnPitch = 297.5f;
        private const float SpiritRowPitch = WorkbenchHomeView.CardHeight + 25;
        private const float SpiritCardX = (ListWidth - (Columns - 1) * SpiritColumnPitch - WorkbenchHomeView.CardWidth) / 2;
        // 놓인 도깨비 카드의 확인 표시: 작업대 선명도 칩 자리(왼쪽 위 14, 14)의 흰 원에 확정 아이콘.
        private const float PlacedBadgeInset = 14;
        private const float PlacedBadgeSize = 72;
        private const float PlacedIconSize = 42;
        // 서랍 위로 보이는 곳의 위 끝(제목·안내 아래).
        private const float OpenAreaTopInset = MessageTop + MessageHeight;
        // 카드 안 그림 상자와 이름 띠(레이어 31: 330×135를 290 너비로 줄여 카드 202 아래에).
        // 시안 그룹 29: 카드(사각형 12, 107,1500)에 유물 그림(매병)과 이름 띠(레이어 31)가 클리핑 마스크로 붙어 있다.
        // 그림은 카드 위 19px부터 아래 끝 가까이(높이 252)까지 차지하고 아래쪽은 띠 뒤로 들어간다.
        private const float PictureInset = 14;
        private const float PictureTop = 1519 - 1500;
        private const float PictureHeight = 1771 - 1519;
        private const float RibbonX = 78 - 107;
        private const float RibbonY = 1704 - 1500;
        private const float RibbonWidth = 330;
        private const float RibbonHeight = 135;
        private const float NameBaseline = 1753 - 1500;
        private const float NameSize = 33.3f;
        private const float NameMinSize = 22;
        private static readonly Color CardFallback = Color.white;
        private static readonly Color RibbonFallback = new Color32(72, 97, 154, 255);
        private static readonly Color EmptyInk = new Color32(112, 105, 105, 255);
        // 동그란 메뉴. 버튼은 흰 원(100)에 아이콘(56), 고리는 흰 선(지름 = 반지름 × 2)이고 80% 불투명하다.
        public const float MenuButtonSize = 100;
        private const float MenuIconSize = 56;
        private const float RingAlpha = .8f;
        /// <summary>버튼의 고리 위 각도(도, 오른쪽 0에서 시계 반대). 취소·확정·회수·회전 순서다.</summary>
        public static readonly float[] MenuAngles = { 150, 30, 210, 330 };
        private static readonly Color MenuInk = new Color32(55, 49, 47, 255);

        /// <summary>
        /// 서랍 카드 하나: 고를 때 돌려받을 키와 이름, 그림, 시대 번호(이름표 색), 건물이면 buildingId.
        /// 도깨비면 작업대 정령 카드의 내용과 놓였는지를 담는다.
        /// </summary>
        public readonly struct Item
        {
            public readonly string Key;
            public readonly string Name;
            /// <summary>유물 그림, 또는 건물이면 도감 카탈로그의 건물 그림.</summary>
            public readonly Sprite Sprite;
            /// <summary>삼국·고려·조선 = 0·1·2(<see cref="WorkbenchHomeView.EraIndexOf"/>). 모르면 -1.</summary>
            public readonly int Era;
            /// <summary>건물이면 서버 buildingId(1부터), 아니면 0. 건물은 작업대와 같은 건물 카드로 그린다.</summary>
            public readonly int BuildingId;

            /// <summary>도깨비면 작업대 정령 카드의 내용, 아니면 null.</summary>
            public readonly SpiritCardData Spirit;
            /// <summary>도깨비가 홈에 놓여 있는지. 카드에 확인 표시가 붙는다.</summary>
            public readonly bool Placed;

            public bool IsBuilding => BuildingId > 0;
            public bool IsSpirit => Spirit != null;

            public Item(string key, string name, Sprite sprite, int era = -1, int buildingId = 0)
            {
                Key = key; Name = name; Sprite = sprite; Era = era; BuildingId = buildingId; Spirit = null; Placed = false;
            }

            /// <exception cref="ArgumentNullException">spirit이 null인 경우.</exception>
            public Item(string key, SpiritCardData spirit, bool placed)
            {
                Spirit = spirit ?? throw new ArgumentNullException(nameof(spirit));
                Key = key; Name = spirit.SpiritName; Sprite = null; Era = WorkbenchHomeView.EraIndexOf(spirit.EraName); BuildingId = 0;
                Placed = placed;
            }
        }

        private readonly RectTransform _canvas;
        private readonly RectTransform _root;
        private readonly RectTransform _design;
        private readonly RectTransform _exit;
        private readonly RectTransform _drawer;
        private readonly RectTransform _messageBox;
        private readonly RectTransform _list;
        private readonly RectTransform _content;
        private readonly ScrollRect _scroll;
        private readonly RectTransform _ringRoot;
        private readonly Image _ring;
        private readonly RectTransform _handle;
        private readonly Image[] _tabs = new Image[2];
        private readonly RectTransform[] _menuButtons = new RectTransform[4];
        private readonly ArrangeModeArt _art;
        private readonly WorkbenchHomeArt _workbench;
        private readonly TMP_Text[] _tabLabels = new TMP_Text[2];
        private readonly TMP_FontAsset _font;
        private readonly List<Button> _cards = new List<Button>();
        private readonly List<TMP_Text> _cardNames = new List<TMP_Text>();
        private readonly List<bool> _cardPlaced = new List<bool>();
        private float _height = 2400;
        private float _top;
        private float _bottom;
        private Vector2 _laidOutCanvas;
        private Rect _laidOutSafe;
        private float _drawerT = 1;
        private float _messageLeft;
        private int _tab;
        // 다음 목록을 맨 위부터 보일지. 탭·모드를 바꾸거나 다시 켤 때만 켠다. 같은 목록을 새로 그릴 때는 보던 자리를 지킨다.
        private bool _scrollToTop = true;

        public TMP_Text Title { get; }
        public Button ExitButton { get; }
        public Button RelicTabButton { get; }
        public Button BuildingTabButton { get; }
        public Button HandleButton { get; }
        public Button CancelButton { get; }
        public Button ConfirmButton { get; }
        public Button RecallButton { get; }
        public Button RotateButton { get; }
        /// <summary>서랍이 비었거나 불러오는 중일 때의 안내.</summary>
        public TMP_Text Empty { get; }
        /// <summary>제목 아래 잠깐 뜨는 안내.</summary>
        public TMP_Text Message { get; }
        public IReadOnlyList<Button> Cards => _cards;
        public IReadOnlyList<TMP_Text> CardNames => _cardNames;
        /// <summary>카드마다 놓인 도깨비의 확인 표시가 붙었는지(<see cref="Cards"/>와 같은 순서).</summary>
        public IReadOnlyList<bool> CardPlaced => _cardPlaced;
        /// <summary>도깨비 모드인지(탭 하나, 도깨비 카드).</summary>
        public bool SpiritMode { get; private set; }

        /// <summary>서랍을 펼쳤을 때 그 위로 보이는 곳의 위 끝(제목·안내 아래, 시안 px 판, 아래로 +). 새 도깨비 자리를 잴 때 쓴다.</summary>
        public float OpenAreaTop => _top + OpenAreaTopInset;
        /// <summary>서랍을 펼쳤을 때 그 위로 보이는 곳의 아래 끝(펼친 서랍 판의 위, 시안 px 판, 아래로 +).</summary>
        public float OpenAreaBottom => _height - DrawerOpenHeight;

        public bool Visible => _root && _root.gameObject.activeSelf;
        /// <summary>서랍이 펼쳐져 있는지(움직이는 중이면 향하는 쪽).</summary>
        public bool DrawerOpen { get; private set; }
        /// <summary>서랍이 펼쳐진 정도. 0은 접힘, 1은 펼침.</summary>
        public float DrawerProgress => _drawerT;
        public int SelectedTab => _tab;
        public bool RingVisible => _ringRoot && _ringRoot.gameObject.activeSelf;
        /// <summary>동그란 메뉴의 가운데(시안 px 판, 왼쪽 위 원점, 아래로 +).</summary>
        public Vector2 RingCenter => _ringRoot ? new Vector2(_ringRoot.anchoredPosition.x, -_ringRoot.anchoredPosition.y) : Vector2.zero;
        public bool MessageVisible => _messageBox && _messageBox.gameObject.activeSelf;
        /// <summary>서랍 판. 위쪽 가장자리가 펼친 정도를 따라 움직인다.</summary>
        public RectTransform Drawer => _drawer;
        /// <summary>시안 px 판. 동그란 메뉴 자리를 잡을 때 쓴다.</summary>
        public RectTransform Design => _design;

        public event Action ExitClicked;
        public event Action<int> TabClicked;
        public event Action HandleClicked;
        public event Action<string> ItemChosen;
        public event Action CancelClicked;
        public event Action ConfirmClicked;
        public event Action RecallClicked;
        public event Action RotateClicked;

        /// <param name="canvas">홈의 카메라 캔버스(화면 전체).</param>
        /// <param name="art">홈 그림 묶음. 배치 모드 그림(작업대 그림 포함)·공용 팝업 글꼴을 가져온다. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public ArrangeModeView(RectTransform canvas, HomeHudArt art = null)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _art = art ? art.Arrange : null;
            // 서랍 판·손잡이·탭·카드 바탕·이름표 띠·건물 카드는 작업대 그림을 그대로 쓴다.
            _workbench = _art ? _art.Workbench : null;
            CommonPopupArt popup = art ? art.Popup : null;
            // 시안의 글자는 모두 세종학당체 Bold다. 그림 묶음에 없으면 공용 팝업의 이름 글꼴(같은 글꼴)을 쓴다.
            _font = _art && _art.Font ? _art.Font : popup ? popup.NameFont : null;

            _root = UIFactory.Rect("Arrange Mode", canvas, Vector2.zero, Vector2.one);
            _root.SetAsLastSibling();
            _design = UIFactory.Rect("Design", _root, Vector2.zero, Vector2.zero);
            _design.anchorMin = _design.anchorMax = new Vector2(0, 1);
            _design.pivot = new Vector2(0, 1);

            // 동그란 메뉴: 서랍보다 먼저 만들어 서랍 아래에 그린다(편집하는 동안 서랍은 접혀 있다).
            _ringRoot = DesignUI.Rect("Ring Menu", _design, 0, 0, 0, 0);
            _ringRoot.pivot = new Vector2(.5f, .5f);
            _ring = DesignUI.Fill("Ring", _ringRoot, _art ? _art.Ring : null, new Color(1, 1, 1, .5f), 0, 0, 240, 240);
            _ring.rectTransform.anchorMin = _ring.rectTransform.anchorMax = new Vector2(.5f, .5f);
            _ring.rectTransform.pivot = new Vector2(.5f, .5f);
            _ring.rectTransform.anchoredPosition = Vector2.zero;
            _ring.color = new Color(1, 1, 1, RingAlpha);
            CancelButton = MenuButton("Cancel", 0, _art ? _art.Cancel : null, "X", () => CancelClicked?.Invoke());
            ConfirmButton = MenuButton("Confirm", 1, _art ? _art.Confirm : null, "V", () => ConfirmClicked?.Invoke());
            RecallButton = MenuButton("Recall", 2, _art ? _art.Recall : null, "회수", () => RecallClicked?.Invoke());
            RotateButton = MenuButton("Rotate", 3, _art ? _art.Rotate : null, "회전", () => RotateClicked?.Invoke());
            // 버튼은 모두 버튼 소리를 낸다(DesignUI.Button). 취소만 뒤로 가기 소리다
            ButtonSound.Attach(CancelButton, SoundEffect.UiBack);
            _ringRoot.gameObject.SetActive(false);

            // 제목.
            Title = DesignUI.Text("Title", _design, _font, ArrangeMode.Title, TitleSize, Color.white,
                DesignWidth / 2, TitleBaseline, DesignWidth);
            if (_art && _art.TitleOutline) Title.fontSharedMaterial = _art.TitleOutline;
            Title.alignment = TextAlignmentOptions.Baseline;
            Title.richText = false;

            // 안내 알약.
            Image message = DesignUI.Fill("Message", _design, WorkbenchUI.PillSprite, new Color(0, 0, 0, .55f), 0, MessageTop, 600,
                MessageHeight);
            message.color = new Color(0, 0, 0, .55f);
            Capsule(message, MessageHeight);
            _messageBox = message.rectTransform;
            _messageBox.pivot = new Vector2(.5f, 1);
            Message = DesignUI.Text("Text", _messageBox, _font, "", MessageSize, Color.white, 300, MessageHeight * .68f, 600);
            Message.richText = false;
            _messageBox.gameObject.SetActive(false);

            // 서랍. 탭을 판보다 먼저 만들어 판의 획이 탭 아래쪽을 덮게 한다(시안과 같다).
            _drawer = DesignUI.Rect("Drawer", _design, DrawerLeft, 0, DrawerWidth, DrawerOpenHeight);
            RelicTabButton = Tab(0, RelicTabLabel, TabRelicX);
            BuildingTabButton = Tab(1, BuildingTabLabel, TabBuildingX);
            Sprite panelSprite = _workbench ? _workbench.panel : null;
            Image panel = DesignUI.Fill("Panel", _drawer, panelSprite, DrawerFill, 0, 0, DrawerWidth, DrawerOpenHeight);
            panel.type = panelSprite ? Image.Type.Sliced : Image.Type.Simple;
            panel.rectTransform.anchorMin = Vector2.zero;
            panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = Vector2.zero;
            panel.rectTransform.offsetMax = Vector2.zero;
            // 서랍 위를 누르면 전시관으로 새지 않게 막는다.
            panel.raycastTarget = true;
            Image handleTouch = DesignUI.Fill("Handle", _drawer, null, Color.clear, HandleTouchX, HandleTouchY, HandleTouchWidth,
                HandleTouchHeight);
            handleTouch.color = Color.clear;
            HandleButton = DesignUI.Button(handleTouch, () => HandleClicked?.Invoke());
            HandleButton.navigation = new Navigation { mode = Navigation.Mode.None };
            Image chevron = DesignUI.Fill("Chevron", handleTouch.rectTransform, _workbench ? _workbench.chevron : null,
                new Color(.85f, .85f, .85f), HandleX - HandleTouchX, HandleY - HandleTouchY, HandleWidth, HandleHeight);
            _handle = chevron.rectTransform;
            _handle.pivot = new Vector2(.5f, .5f);
            _handle.anchoredPosition += new Vector2(HandleWidth / 2, -HandleHeight / 2);

            // 카드 목록: 위아래로 넘긴다.
            _list = DesignUI.Rect("List", _drawer, ListX, ListTop, ListWidth, 10);
            _list.anchorMin = new Vector2(0, 0);
            _list.anchorMax = new Vector2(0, 1);
            _list.offsetMin = new Vector2(ListX, 0);
            _list.offsetMax = new Vector2(ListX + ListWidth, -ListTop);
            _list.gameObject.AddComponent<RectMask2D>();
            Image listTouch = _list.gameObject.AddComponent<Image>();
            listTouch.color = Color.clear;
            _content = DesignUI.Rect("Content", _list, 0, 0, ListWidth, 0);
            _scroll = _list.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = _list;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40;
            Empty = DesignUI.Text("Empty", _list, _font, "", 40, EmptyInk, ListWidth / 2, 220, ListWidth);
            Empty.richText = false;

            // 뒤로 가기: 왼쪽 위, 제목과 같은 높이의 블록 화살표. 작은 그림 둘레를 넓게 누를 수 있게 한다.
            Image exit = DesignUI.Fill("Exit", _design, null, Color.clear, 0, 0, BackTouch, BackTouch);
            exit.color = Color.clear;
            _exit = exit.rectTransform;
            _exit.pivot = new Vector2(.5f, .5f);
            Sprite backSprite = _art ? _art.Back : null;
            Image arrow = DesignUI.Fill("Arrow", _exit, backSprite, Color.white, (BackTouch - BackWidth) / 2, (BackTouch - BackHeight) / 2,
                BackWidth, BackHeight);
            arrow.preserveAspect = true;
            if (!backSprite)
            {
                arrow.color = Color.clear;
                DesignUI.Text("Label", _exit, _font, "<", TitleSize, Color.white, BackTouch / 2, BackTouch / 2 + TitleSize * .35f, BackTouch);
            }
            ExitButton = DesignUI.Button(exit, () => ExitClicked?.Invoke());
            ExitButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(ExitButton, SoundEffect.UiBack);

            SetTab(0);
            _root.gameObject.SetActive(false);
        }

        /// <summary>배치 모드 화면을 보이거나 숨긴다. 보일 때는 서랍을 접은 채 시작한다(탭·손잡이를 눌러야 올라온다).</summary>
        public void SetVisible(bool visible)
        {
            if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible)
            {
                HideRing();
                _messageBox.gameObject.SetActive(false);
                return;
            }
            _root.SetAsLastSibling();
            _drawerT = 0;
            DrawerOpen = false;
            _scrollToTop = true;
            Relayout(true);
        }

        /// <summary>서랍을 펼치거나 접는다. instant면 움직이지 않고 바로 그 자리에 둔다.</summary>
        public void SetDrawerOpen(bool open, bool instant = false)
        {
            DrawerOpen = open;
            if (instant) _drawerT = open ? 1 : 0;
            Relayout(true);
        }

        /// <summary>
        /// 도깨비 모드면 제목을 「도깨비 배치」로, 첫 탭을 「도깨비」로 쓰고 둘째 탭(건물)을 숨긴다. 아니면 「배치 모드」 제목에 「유물」·「건물」 두 탭이다.
        /// </summary>
        public void SetSpiritMode(bool spirits)
        {
            if (SpiritMode != spirits) _scrollToTop = true;
            SpiritMode = spirits;
            Title.text = spirits ? ArrangeMode.SpiritTitle : ArrangeMode.Title;
            if (_tabLabels[0]) _tabLabels[0].text = spirits ? SpiritTabLabel : RelicTabLabel;
            if (_tabs[1] && _tabs[1].gameObject.activeSelf == spirits) _tabs[1].gameObject.SetActive(!spirits);
        }

        /// <summary>고른 탭을 표시한다(색과 높이). 목록은 부르는 쪽이 <see cref="ShowItems"/>로 바꾼다.</summary>
        public void SetTab(int tab)
        {
            int next = tab == 1 ? 1 : 0;
            if (next != _tab) _scrollToTop = true;
            _tab = next;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool selected = i == _tab;
                Image image = _tabs[i];
                if (!image) continue;
                Sprite sprite = _workbench ? (selected ? _workbench.listTabOn : _workbench.listTabOff) : null;
                image.sprite = sprite;
                image.color = sprite ? Color.white : selected ? TabOnFallback : TabOffFallback;
                // 글자 외곽선은 작업대 탭 글자 그림처럼 탭 테두리 색을 따른다.
                Material outline = _art ? (selected ? _art.TabOnOutline : _art.TabOffOutline) : null;
                if (_tabLabels[i] && outline) _tabLabels[i].fontSharedMaterial = outline;
                var rect = image.rectTransform;
                // 아래쪽 가장자리 기준이다. 고른 탭은 판 위로 다 보이고, 다른 탭은 아래쪽이 판에 조금 가린다.
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, (selected ? TabRaised : TabLowered) - TabHeight);
            }
        }

        /// <summary>
        /// 서랍의 카드를 새로 짓는다. 카드가 없으면 message(없으면 빈칸)를 가운데에 쓴다.
        /// 탭·모드를 바꾼 뒤나 다시 켠 뒤에는 맨 위부터 보이고, 같은 목록을 새로 그릴 때(도깨비를 세우고 거둘 때 등)는 보던 자리를 지킨다.
        /// </summary>
        public void ShowItems(IReadOnlyList<Item> items, string message)
        {
            foreach (Button card in _cards)
                if (card) DestroyObject(card.gameObject);
            _cards.Clear();
            _cardNames.Clear();
            _cardPlaced.Clear();
            int count = items?.Count ?? 0;
            for (int i = 0; i < count; i++)
            {
                _cards.Add(Card(items[i], i));
                _cardPlaced.Add(items[i].IsSpirit && items[i].Placed);
            }
            float height = 0;
            if (count > 0 && items[0].IsSpirit)
                height = CardY + ((count + Columns - 1) / Columns - 1) * SpiritRowPitch + WorkbenchHomeView.CardHeight + 40;
            else if (count > 0 && items[0].IsBuilding)
                height = CardY + (count - 1) * BuildingRowPitch + WorkbenchBuildingCard.Height + 40;
            else if (count > 0)
                height = CardY + ((count + Columns - 1) / Columns - 1) * RowPitch + CardSize + 40;
            _content.sizeDelta = new Vector2(ListWidth, height);
            if (_scrollToTop)
            {
                _scroll.StopMovement();
                _content.anchoredPosition = Vector2.zero;
                _scrollToTop = false;
            }
            else
            {
                // 목록이 짧아졌으면 끝을 넘지 않게 당긴다.
                float max = Mathf.Max(0, height - _list.rect.height);
                _content.anchoredPosition = new Vector2(0, Mathf.Clamp(_content.anchoredPosition.y, 0, max));
            }
            Empty.text = count == 0 ? message ?? "" : "";
        }

        /// <summary>제목 아래에 안내를 잠깐 띄운다.</summary>
        public void ShowMessage(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Message.text = text;
            float width = Message.GetPreferredValues(text).x + 80;
            _messageBox.sizeDelta = new Vector2(width, MessageHeight);
            var label = (RectTransform)Message.transform;
            label.anchoredPosition = new Vector2(width / 2 - label.sizeDelta.x / 2, label.anchoredPosition.y);
            _messageBox.gameObject.SetActive(true);
            _messageLeft = MessageSeconds;
        }

        /// <summary>
        /// 동그란 메뉴를 시안 px 판의 center에 반지름 radius로 띄운다. 새로 놓는 물건이면 회수를 숨기고, 놓을 수 없는 자리면 확정을 흐리게 한다.
        /// </summary>
        public void ShowRing(Vector2 center, float radius, bool showRecall, bool canConfirm)
        {
            if (!_ringRoot.gameObject.activeSelf) _ringRoot.gameObject.SetActive(true);
            _ringRoot.anchoredPosition = new Vector2(center.x, -center.y);
            _ring.rectTransform.sizeDelta = Vector2.one * radius * 2;
            for (int i = 0; i < _menuButtons.Length; i++)
            {
                float angle = MenuAngles[i] * Mathf.Deg2Rad;
                _menuButtons[i].anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            if (RecallButton.gameObject.activeSelf != showRecall) RecallButton.gameObject.SetActive(showRecall);
            if (ConfirmButton.interactable != canConfirm) ConfirmButton.interactable = canConfirm;
        }

        public void HideRing()
        {
            if (_ringRoot && _ringRoot.gameObject.activeSelf) _ringRoot.gameObject.SetActive(false);
        }

        /// <summary>
        /// 카메라 화면의 비율 위치(왼쪽 아래 (0,0), 오른쪽 위 (1,1))를 시안 px 판의 자리(왼쪽 위 원점, 아래로 +)로 바꾼다.
        /// 캔버스가 카메라 화면 전체를 덮는다.
        /// </summary>
        public Vector2 ViewportToDesign(Vector2 viewport) => new Vector2(viewport.x * DesignWidth, (1 - viewport.y) * _height);

        /// <summary>서랍을 움직이고 안내를 거두고, 화면 크기가 바뀌었으면 자리를 다시 잡는다. 매 프레임 부른다.</summary>
        public void Tick(float deltaTime)
        {
            if (!Visible) return;
            float dt = Mathf.Max(0, deltaTime);
            float target = DrawerOpen ? 1 : 0;
            bool moved = !Mathf.Approximately(_drawerT, target);
            if (moved) _drawerT = Mathf.MoveTowards(_drawerT, target, dt / DrawerSlideSeconds);
            if (_messageLeft > 0)
            {
                _messageLeft -= dt;
                if (_messageLeft <= 0) _messageBox.gameObject.SetActive(false);
            }
            Relayout(moved);
        }

        /// <summary>캔버스 크기·안전 영역·서랍 펼친 정도에 맞춰 자리를 잡는다.</summary>
        private void Relayout(bool force)
        {
            Vector2 size = _canvas.rect.size;
            Rect safe = Screen.safeArea;
            if (!force && size == _laidOutCanvas && safe == _laidOutSafe) return;
            _laidOutCanvas = size;
            _laidOutSafe = safe;
            float unit = size.x > 0 ? size.x / DesignWidth : 1;
            _height = size.y > 0 ? size.y / unit : 2400;
            _design.localScale = new Vector3(unit, unit, 1);
            _design.anchoredPosition = Vector2.zero;
            _design.sizeDelta = new Vector2(DesignWidth, _height);

            float screenHeight = Mathf.Max(1, Screen.height);
            _top = (screenHeight - safe.yMax) / screenHeight * _height;
            _bottom = safe.yMin / screenHeight * _height;
            Title.rectTransform.anchoredPosition = new Vector2(Title.rectTransform.anchoredPosition.x,
                -(_top + TitleBaseline - TitleSize * 1.5f));
            _messageBox.anchoredPosition = new Vector2(DesignWidth / 2, -(_top + MessageTop));
            _exit.anchoredPosition = new Vector2(BackLeft + BackWidth / 2, -(_top + BackCenterY));

            // 서랍 위쪽 가장자리: 접힘과 펼침 사이를 부드럽게 오간다. 판은 화면 아래 끝까지 이어진다.
            float eased = Mathf.SmoothStep(0, 1, _drawerT);
            float visible = Mathf.Lerp(DrawerClosedHeight + _bottom, DrawerOpenHeight, eased);
            float drawerTop = _height - visible;
            _drawer.anchoredPosition = new Vector2(DrawerLeft, -drawerTop);
            _drawer.sizeDelta = new Vector2(DrawerWidth, Mathf.Max(DrawerOpenHeight, visible) + 40);
            // 손잡이(작업대 꺾쇠 ∧)는 펼칠수록 뒤집혀 펼치면 ∨(접기)가 된다(작업대와 같다).
            _handle.localScale = new Vector3(1, 1 - 2 * eased, 1);
        }

        private Button Tab(int index, string label, float x)
        {
            // 작업대 목록 탭 그림(고른 탭·고르지 않은 탭)을 그대로 쓴다. 그림은 SetTab이 바꾼다.
            Image tab = DesignUI.Fill(index == 0 ? "Relic Tab" : "Building Tab", _drawer, null, TabOffFallback, x, 0, TabWidth,
                TabHeight);
            var rect = tab.rectTransform;
            rect.pivot = new Vector2(0, 0);
            rect.anchoredPosition = new Vector2(x, TabLowered - TabHeight);
            _tabs[index] = tab;
            TMP_Text text = DesignUI.Text("Label", rect, _font, label, TabTextSize, Color.white, TabWidth / 2, TabTextBaseline,
                TabWidth);
            text.richText = false;
            _tabLabels[index] = text;
            Button button = DesignUI.Button(tab, () => TabClicked?.Invoke(index));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // 탭 그림은 SetTab이 정한다. 누를 때만 조금 어두워진다.
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            button.colors = colors;
            return button;
        }

        private Button Card(Item item, int index)
        {
            if (item.IsBuilding) return BuildingCard(item, index);
            if (item.IsSpirit) return SpiritCard(item, index);
            int column = index % Columns, row = index / Columns;
            float x = CardX + column * ColumnPitch, y = CardY + row * RowPitch;
            // 카드 바탕은 작업대 정령 카드 모양(WorkbenchCardBase 274×274)을 그대로 쓴다.
            Image card = DesignUI.Fill("Card " + item.Key, _content, _workbench ? _workbench.cardBase : null, CardFallback, x, y,
                CardSize, CardSize);
            if (card.sprite && card.sprite.border != Vector4.zero) card.type = Image.Type.Sliced;
            // 시안처럼 카드 모양으로 그림과 띠를 자른다(작업대 정령 카드와 같은 방식). 띠는 카드보다 넓어 양옆·아래가 잘린다.
            card.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            if (item.Sprite)
            {
                // preserveAspect는 그림을 피벗 쪽에 붙이므로 피벗을 가운데로 옮겨 칸 가운데에 놓는다.
                Image picture = DesignUI.Fill("Picture", card.rectTransform, item.Sprite, Color.clear, PictureInset, PictureTop,
                    CardSize - 2 * PictureInset, PictureHeight);
                picture.preserveAspect = true;
                RectTransform rect = picture.rectTransform;
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(CardSize / 2, -(PictureTop + PictureHeight / 2));
            }
            // 이름표 띠와 이름 외곽선은 작업대 정령 카드처럼 시대마다 다르다. 모르는 시대는 조선 띠를 회색으로 물들인다(작업대와 같다).
            Sprite ribbon = _workbench ? _workbench.BannerOf(item.Era) : null;
            Color tint = Color.white;
            if (!ribbon)
            {
                ribbon = _workbench ? _workbench.bannerJoseon : null;
                tint = ribbon ? new Color(.6f, .6f, .6f) : RibbonFallback;
            }
            DesignUI.Fill("Ribbon", card.rectTransform, ribbon, tint, RibbonX, RibbonY, RibbonWidth, RibbonHeight).color = tint;
            // 이름은 시안처럼 띠가 아니라 카드에 붙여(클리핑 밖) 카드 가운데에 쓴다.
            TMP_Text name = DesignUI.Text("Name", card.rectTransform, _font, item.Name ?? "", NameSize, Color.white,
                CardSize / 2, NameBaseline, CardSize - 30);
            Material outline = _art ? _art.NameOutlineOf(item.Era) : null;
            if (outline) name.fontSharedMaterial = outline;
            name.richText = false;
            name.enableAutoSizing = true;
            name.fontSizeMax = NameSize;
            name.fontSizeMin = NameMinSize;
            _cardNames.Add(name);
            string key = item.Key;
            Button button = DesignUI.Button(card, () => ItemChosen?.Invoke(key));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        /// <summary>건물 카드: 작업대 건물 목록과 같은 카드(<see cref="WorkbenchBuildingCard"/>)를 한 줄에 한 장 놓는다.</summary>
        private Button BuildingCard(Item item, int index)
        {
            Image card = WorkbenchBuildingCard.Build("Card " + item.Key, _content, _workbench, item.BuildingId,
                item.Era, item.Name ?? "", item.Sprite, BuildingCardX, CardY + index * BuildingRowPitch, out TMP_Text name);
            _cardNames.Add(name);
            string key = item.Key;
            Button button = DesignUI.Button(card, () => ItemChosen?.Invoke(key));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        /// <summary>
        /// 도깨비 카드: 작업대 정령 카드(<see cref="WorkbenchHomeView.BuildSpiritCard"/>)를 선명도 칩 없이 세 칸씩 놓는다.
        /// 놓인 도깨비는 칩 자리에 확인 표시를 붙인다.
        /// </summary>
        private Button SpiritCard(Item item, int index)
        {
            int column = index % Columns, row = index / Columns;
            Image card = WorkbenchHomeView.BuildSpiritCard("Card " + item.Key, _content, _workbench, item.Spirit,
                SpiritCardX + column * SpiritColumnPitch, CardY + row * SpiritRowPitch, false);
            var name = card.transform.Find("SpiritName");
            if (name) _cardNames.Add(name.GetComponent<TMP_Text>());
            if (item.Placed) PlacedBadge(card.rectTransform);
            string key = item.Key;
            Button button = DesignUI.Button(card, () => ItemChosen?.Invoke(key));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        /// <summary>놓인 도깨비 카드의 확인 표시: 동그란 메뉴의 흰 원 버튼 그림에 확정 아이콘.</summary>
        private void PlacedBadge(RectTransform card)
        {
            Image circle = DesignUI.Fill("Placed", card, _art ? _art.Button : WorkbenchUI.PillSprite, Color.white, PlacedBadgeInset,
                PlacedBadgeInset, PlacedBadgeSize, PlacedBadgeSize);
            circle.color = Color.white;
            circle.raycastTarget = false;
            if (!_art || !_art.Button) Capsule(circle, PlacedBadgeSize);
            float inset = (PlacedBadgeSize - PlacedIconSize) / 2;
            if (_art && _art.Confirm)
            {
                Image icon = DesignUI.Fill("Icon", circle.rectTransform, _art.Confirm, MenuInk, inset, inset, PlacedIconSize,
                    PlacedIconSize);
                icon.color = MenuInk;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                return;
            }
            TMP_Text label = DesignUI.Text("Label", circle.rectTransform, _font, "V", 34, MenuInk, PlacedBadgeSize / 2,
                PlacedBadgeSize * .66f, PlacedBadgeSize);
            label.richText = false;
            label.raycastTarget = false;
        }

        private Button MenuButton(string name, int index, Sprite icon, string fallback, Action click)
        {
            Image circle = DesignUI.Fill(name, _ringRoot, _art ? _art.Button : WorkbenchUI.PillSprite, Color.white, 0, 0,
                MenuButtonSize, MenuButtonSize);
            circle.color = Color.white;
            if (!_art || !_art.Button) Capsule(circle, MenuButtonSize);
            var rect = circle.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            _menuButtons[index] = rect;
            if (icon)
            {
                Image image = DesignUI.Fill("Icon", rect, icon, MenuInk, (MenuButtonSize - MenuIconSize) / 2,
                    (MenuButtonSize - MenuIconSize) / 2, MenuIconSize, MenuIconSize);
                image.preserveAspect = true;
            }
            else
            {
                TMP_Text label = DesignUI.Text("Label", rect, _font, fallback, 30, MenuInk, MenuButtonSize / 2, MenuButtonSize * .62f,
                    MenuButtonSize);
                label.richText = false;
            }
            Button button = DesignUI.Button(circle, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        /// <summary>알약 그림을 양 끝이 반원인 캡슐(정사각이면 원)로 늘린다.</summary>
        private static void Capsule(Image image, float height)
        {
            image.type = Image.Type.Sliced;
            Sprite pill = WorkbenchUI.PillSprite;
            if (pill && pill.border.x > 0) image.pixelsPerUnitMultiplier = pill.border.x / (height / 2);
        }

        private static void DestroyObject(GameObject obj)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        public void Destroy()
        {
            if (!_root) return;
            DestroyObject(_root.gameObject);
        }
    }
}
