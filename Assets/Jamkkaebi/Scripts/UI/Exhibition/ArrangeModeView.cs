using System;
using System.Collections.Generic;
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
    /// <see cref="DrawerClosedHeight"/>만큼 보인다. 탭·손잡이를 눌러 펼치고 접으며, 미끄러지듯 움직인다.</item>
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

        // 제목(시안 「배치 모드」 83.3pt, 흰 글자에 어두운 외곽선). 글자 상자 위 99, 아래 179.
        private const float TitleBaseline = 172;
        private const float TitleSize = 83.3f;
        // 안내 한 줄: 제목 아래 어두운 반투명 알약에 흰 글자. 잠깐 보였다가 사라진다.
        private const float MessageTop = 222;
        private const float MessageHeight = 80;
        private const float MessageSize = 38;
        private const float MessageSeconds = 2.2f;
        // 나가기 아이콘(시안 레이어 26: 135×135, 왼쪽 51, 투명도 60%).
        private const float ExitSize = 135;
        private const float ExitLeft = 51;
        private const float ExitAlpha = .6f;
        private const float ExitGap = 24;
        // 서랍 판(시안 사각형 2: x 29~1050, 위 1319). 판 위쪽에서 잰 자리다.
        private const float DrawerLeft = 29;
        private const float DrawerWidth = 1021;
        public const float DrawerOpenHeight = 2400 - 1319;
        public const float DrawerClosedHeight = 160;
        private const float DrawerSlideSeconds = .22f;
        private static readonly Color DrawerFill = new Color32(244, 243, 243, 255);
        // 탭(167×98, 위쪽 둥근 모서리). 고른 탭은 판에서 105 위로, 다른 탭은 85 위로 올라온다.
        private const float TabWidth = 167;
        private const float TabHeight = 98;
        private const float TabRelicX = 105 - DrawerLeft;
        private const float TabBuildingX = 307 - DrawerLeft;
        private const float TabRaised = 105;
        private const float TabLowered = 85;
        private const float TabTextSize = 41.7f;
        private static readonly Color TabSelected = new Color32(122, 112, 108, 255);
        private static readonly Color TabIdle = new Color32(213, 203, 200, 255);
        // 손잡이(∨ 118×32, 판 위에서 98 아래). 누르기 쉬운 넓은 터치 영역을 둔다.
        private const float HandleX = 481 - DrawerLeft;
        private const float HandleY = 98;
        private const float HandleWidth = 118;
        private const float HandleHeight = 32;
        private const float HandleTouchWidth = 360;
        private const float HandleTouchHeight = 110;
        // 장식틀(레이어 29: x 68~1010, 판 위에서 40 아래).
        private const float FrameX = 68 - DrawerLeft;
        private const float FrameY = 40;
        private const float FrameWidth = 942;
        // 카드 목록. 첫 카드(사각형 12: 274×274)가 x 108, 판 위에서 183 아래. 세 칸, 가로 간격 295.
        private const float ListX = 50;
        private const float ListTop = 160;
        private const float ListWidth = 921;
        private const float CardX = 108 - DrawerLeft - ListX;
        private const float CardY = 1502 - 1319 - ListTop;
        private const float CardSize = 274;
        private const float ColumnPitch = 295;
        private const float RowPitch = ColumnPitch; // 이름 띠가 카드 안에 잘리므로 줄 간격도 칸 간격과 같게 둔다.
        public const int Columns = 3;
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
        private static readonly Color RibbonFallback = new Color32(65, 98, 158, 255);
        private static readonly Color EmptyInk = new Color32(112, 105, 105, 255);
        // 동그란 메뉴. 버튼은 흰 원(100)에 아이콘(56), 고리는 흰 선(지름 = 반지름 × 2)이고 80% 불투명하다.
        public const float MenuButtonSize = 100;
        private const float MenuIconSize = 56;
        private const float RingAlpha = .8f;
        /// <summary>버튼의 고리 위 각도(도, 오른쪽 0에서 시계 반대). 취소·확정·회수·회전 순서다.</summary>
        public static readonly float[] MenuAngles = { 150, 30, 210, 330 };
        private static readonly Color MenuInk = new Color32(55, 49, 47, 255);

        /// <summary>서랍 카드 하나: 고를 때 돌려받을 키와 이름, 그림, 시대 번호(이름표 색).</summary>
        public readonly struct Item
        {
            public readonly string Key;
            public readonly string Name;
            public readonly Sprite Sprite;
            /// <summary>삼국·고려·조선 = 0·1·2(<see cref="WorkbenchHomeView.EraIndexOf"/>). 모르면 -1.</summary>
            public readonly int Era;

            public Item(string key, string name, Sprite sprite, int era = -1)
            {
                Key = key; Name = name; Sprite = sprite; Era = era;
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
        private readonly RectTransform _ringRoot;
        private readonly Image _ring;
        private readonly RectTransform _handle;
        private readonly Image[] _tabs = new Image[2];
        private readonly RectTransform[] _menuButtons = new RectTransform[4];
        private readonly ArrangeModeArt _art;
        private readonly TMP_FontAsset _font;
        private readonly List<Button> _cards = new List<Button>();
        private readonly List<TMP_Text> _cardNames = new List<TMP_Text>();
        private float _height = 2400;
        private float _top;
        private float _bottom;
        private Vector2 _laidOutCanvas;
        private Rect _laidOutSafe;
        private float _drawerT = 1;
        private float _messageLeft;
        private int _tab;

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

        public bool Visible => _root && _root.gameObject.activeSelf;
        /// <summary>서랍이 펼쳐져 있는지(움직이는 중이면 향하는 쪽).</summary>
        public bool DrawerOpen { get; private set; } = true;
        /// <summary>서랍이 펼쳐진 정도. 0은 접힘, 1은 펼침.</summary>
        public float DrawerProgress => _drawerT;
        public int SelectedTab => _tab;
        public bool RingVisible => _ringRoot && _ringRoot.gameObject.activeSelf;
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
        /// <param name="art">홈 그림 묶음. 배치 모드 그림·공용 팝업 글꼴·나가기 아이콘을 가져온다. 없으면 단색과 TMP 기본 글꼴로 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public ArrangeModeView(RectTransform canvas, HomeHudArt art = null)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _art = art ? art.Arrange : null;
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
            Image panel = DesignUI.Fill("Panel", _drawer, _art ? _art.Drawer : null, DrawerFill, 0, 0, DrawerWidth, DrawerOpenHeight);
            panel.type = _art && _art.Drawer ? Image.Type.Sliced : Image.Type.Simple;
            panel.rectTransform.anchorMin = Vector2.zero;
            panel.rectTransform.anchorMax = Vector2.one;
            panel.rectTransform.offsetMin = Vector2.zero;
            panel.rectTransform.offsetMax = Vector2.zero;
            // 서랍 위를 누르면 전시관으로 새지 않게 막는다.
            panel.raycastTarget = true;
            Image frame = DesignUI.Fill("Frame", _drawer, _art ? _art.Frame : null, Color.clear, FrameX, FrameY, FrameWidth, 10);
            frame.type = Image.Type.Sliced;
            frame.rectTransform.anchorMin = new Vector2(0, 0);
            frame.rectTransform.anchorMax = new Vector2(0, 1);
            frame.rectTransform.offsetMin = new Vector2(FrameX, 0);
            frame.rectTransform.offsetMax = new Vector2(FrameX + FrameWidth, -FrameY);

            Image handleTouch = DesignUI.Fill("Handle", _drawer, null, Color.clear, HandleX + HandleWidth / 2 - HandleTouchWidth / 2,
                HandleY + HandleHeight / 2 - HandleTouchHeight / 2, HandleTouchWidth, HandleTouchHeight);
            handleTouch.color = Color.clear;
            HandleButton = DesignUI.Button(handleTouch, () => HandleClicked?.Invoke());
            HandleButton.navigation = new Navigation { mode = Navigation.Mode.None };
            Image chevron = DesignUI.Fill("Chevron", handleTouch.rectTransform, _art ? _art.Handle : null, new Color32(217, 216, 216, 255),
                (HandleTouchWidth - HandleWidth) / 2, (HandleTouchHeight - HandleHeight) / 2, HandleWidth, HandleHeight);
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
            var scroll = _list.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.viewport = _list;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            Empty = DesignUI.Text("Empty", _list, _font, "", 40, EmptyInk, ListWidth / 2, 220, ListWidth);
            Empty.richText = false;

            // 나가기 아이콘.
            Sprite exitSprite = art ? art.BuildingPlacement : null;
            Image exit = DesignUI.Fill("Exit", _design, exitSprite, new Color(1, 1, 1, ExitAlpha), ExitLeft, 0, ExitSize, ExitSize);
            exit.color = new Color(1, 1, 1, ExitAlpha);
            exit.preserveAspect = true;
            _exit = exit.rectTransform;
            ExitButton = DesignUI.Button(exit, () => ExitClicked?.Invoke());
            ExitButton.navigation = new Navigation { mode = Navigation.Mode.None };

            SetTab(0);
            _root.gameObject.SetActive(false);
        }

        /// <summary>배치 모드 화면을 보이거나 숨긴다. 보일 때는 서랍을 접은 채 시작해 펼친다.</summary>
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
            DrawerOpen = true;
            Relayout(true);
        }

        /// <summary>서랍을 펼치거나 접는다. instant면 움직이지 않고 바로 그 자리에 둔다.</summary>
        public void SetDrawerOpen(bool open, bool instant = false)
        {
            DrawerOpen = open;
            if (instant) _drawerT = open ? 1 : 0;
            Relayout(true);
        }

        /// <summary>고른 탭을 표시한다(색과 높이). 목록은 부르는 쪽이 <see cref="ShowItems"/>로 바꾼다.</summary>
        public void SetTab(int tab)
        {
            _tab = tab == 1 ? 1 : 0;
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool selected = i == _tab;
                Image image = _tabs[i];
                if (!image) continue;
                image.color = selected ? TabSelected : TabIdle;
                var rect = image.rectTransform;
                // 아래쪽 가장자리 기준이다. 고른 탭은 판 위로 다 보이고, 다른 탭은 아래쪽이 판에 조금 가린다.
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, (selected ? TabRaised : TabLowered) - TabHeight);
            }
        }

        /// <summary>서랍의 카드를 새로 짓는다. 카드가 없으면 message(없으면 빈칸)를 가운데에 쓴다.</summary>
        public void ShowItems(IReadOnlyList<Item> items, string message)
        {
            foreach (Button card in _cards)
                if (card) DestroyObject(card.gameObject);
            _cards.Clear();
            _cardNames.Clear();
            int count = items?.Count ?? 0;
            for (int i = 0; i < count; i++) _cards.Add(Card(items[i], i));
            int rows = (count + Columns - 1) / Columns;
            _content.sizeDelta = new Vector2(ListWidth, rows == 0 ? 0 : CardY + (rows - 1) * RowPitch + CardSize + 40);
            _content.anchoredPosition = Vector2.zero;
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

            // 서랍 위쪽 가장자리: 접힘과 펼침 사이를 부드럽게 오간다. 판은 화면 아래 끝까지 이어진다.
            float eased = Mathf.SmoothStep(0, 1, _drawerT);
            float visible = Mathf.Lerp(DrawerClosedHeight + _bottom, DrawerOpenHeight, eased);
            float drawerTop = _height - visible;
            _drawer.anchoredPosition = new Vector2(DrawerLeft, -drawerTop);
            _drawer.sizeDelta = new Vector2(DrawerWidth, Mathf.Max(DrawerOpenHeight, visible) + 40);
            // 손잡이는 펼치면 ∨(접기), 접으면 ∧(펼치기)다.
            _handle.localScale = new Vector3(1, _drawerT >= .5f ? 1 : -1, 1);
            _exit.anchoredPosition = new Vector2(ExitLeft, -(drawerTop - TabRaised - ExitGap - ExitSize));
        }

        private Button Tab(int index, string label, float x)
        {
            Image tab = DesignUI.Fill(index == 0 ? "Relic Tab" : "Building Tab", _drawer, _art ? _art.Tab : null, TabIdle, x, 0,
                TabWidth, TabHeight);
            tab.type = _art && _art.Tab ? Image.Type.Sliced : Image.Type.Simple;
            var rect = tab.rectTransform;
            rect.pivot = new Vector2(0, 0);
            rect.anchoredPosition = new Vector2(x, TabLowered - TabHeight);
            _tabs[index] = tab;
            TMP_Text text = DesignUI.Text("Label", rect, _font, label, TabTextSize, Color.white, TabWidth / 2, 64, TabWidth);
            text.richText = false;
            Button button = DesignUI.Button(tab, () => TabClicked?.Invoke(index));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // 탭 색은 SetTab이 정한다. 누를 때만 조금 어두워진다.
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            button.colors = colors;
            return button;
        }

        private Button Card(Item item, int index)
        {
            int column = index % Columns, row = index / Columns;
            float x = CardX + column * ColumnPitch, y = CardY + row * RowPitch;
            Image card = DesignUI.Fill("Card " + item.Key, _content, _art ? _art.Card : null, CardFallback, x, y, CardSize, CardSize);
            card.type = _art && _art.Card ? Image.Type.Sliced : Image.Type.Simple;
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
            // 이름표 띠와 이름 외곽선은 작업대 정령 카드처럼 시대마다 다르다.
            DesignUI.Fill("Ribbon", card.rectTransform, _art ? _art.RibbonOf(item.Era) : null, RibbonFallback, RibbonX, RibbonY,
                RibbonWidth, RibbonHeight);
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
