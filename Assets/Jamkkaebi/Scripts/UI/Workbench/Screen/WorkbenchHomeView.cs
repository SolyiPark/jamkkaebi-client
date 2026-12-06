using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈 화면(시안 Workbench.psd·Workbench0.psd). 위쪽 작업대에는 정화 중인 유물의 도깨비와 말풍선, 빈 슬롯이 있고,
    /// 아래 패널에는 도깨비·건물 탭과 정령 카드 목록이 있다. 꺾쇠를 누르면 패널이 올라와 책상을 덮으며 목록이 넓어지고, 다시 누르면 내려간다.
    /// 벽·창문·아래쪽 그림자는 배경이라 그대로 둔다.
    /// 그리기만 하고, 사용자의 선택은 이벤트로 알린다(백엔드 호출은 컨트롤러가 한다).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>좌표는 1080×2400 시안 기준이고 왼쪽 위가 원점이다. 시안 영역은 캔버스 아래쪽 가운데에 붙인다.
    /// 화면이 시안보다 짧으면 위쪽(창문)이 잘리고, 길면 위쪽을 벽 색으로 채운다.</item>
    /// <item>그림(<see cref="WorkbenchHomeArt"/>)이 없으면 같은 자리에 단색 상자와 기본 글꼴로 그린다(EditMode 테스트).</item>
    /// <item>새 유물 뽑기는 홈(전시관)의 상자에서 한다. 빈 슬롯을 누르면 <see cref="RegisterClicked"/>로 알려 컨트롤러가 그리로 넘긴다.</item>
    /// <item>보내지 못한 정화 결과가 있으면 안내 문구 아래에 다시 보내기·버리기 상자를 띄운다(<see cref="ShowUnsent"/>).</item>
    /// <item>셸의 바가 덮는 높이(<see cref="SetInsets"/>)만큼 목록 아래를 비우고, 펼칠 때 작업대가 상단 바 밑으로 들어가지 않게 한다.</item>
    /// <item>도깨비 그림은 크기가 저마다 달라도 몸통은 같다. 발 자리(<see cref="WorkbenchHomeArt.Portrait"/>)를 기준으로 몸통 크기와 자리를 맞추고,
    /// 장식은 카드 모양에 잘려도 둔다(<see cref="PortraitRect"/>).</item>
    /// </list>
    /// </remarks>
    public sealed class WorkbenchHomeView
    {
        public enum ListTab
        {
            Spirits = 0,
            Buildings = 1
        }

        private const float DesignWidth = 1080;
        private const float DesignHeight = 2400;

        // 창문 그림 윗변(시안 y). 2026-12-05 시안에서 70에서 44 내렸다.
        private const float WindowTop = 114;

        // 무대(책상과 슬롯)를 통째로 내린 거리. 2026-12-05 시안에서 88 내렸다. 무대 안 좌표(책상 1140, 슬롯 783)는 그대로다.
        private const float StageDrop = 88;

        // 보내지 못한 결과의 안내 상자(안내 문구 아래).
        private const float UnsentWidth = 940;
        private const float UnsentHeight = 150;

        // 슬롯 칸(무대 안 x 34·380·726, y 783부터 말풍선, 801부터 카드).
        private const float SlotTop = 783;
        private const float SlotWidth = 319;
        private const float SlotHeight = 442;
        private const float SlotGap = 27;

        private const float SlotSide = 34;

        // 슬롯 도깨비: 시안(SlotSpiritRef)처럼 원래 크기(발 너비 102)로, 발 가운데를 슬롯 가운데·슬롯 위에서 441에 둔다.
        private const float SlotFeetWidth = 102;
        private const float SlotFeetY = 441;
        private const float BubbleHeight = 156; // 슬롯 말풍선 높이(슬롯 칸 맨 위에 붙음)

        // 목록 패널(시트). 시트 맨 위는 선택한 탭의 윗변이다. 무대(책상과 슬롯)는 움직이지 않는다.
        // 펼치면 패널 윗변이 슬롯 말풍선 위(StageDrop + SlotTop - CoverMargin)까지 올라와 책상과 슬롯 도깨비를 모두 가린다.
        // 숨김(진행도 0)에서는 패널이 꺾쇠까지만 하단 바 위로 보이게 내려간다(HiddenPeek).
        private const float CoverMargin = 24; // 말풍선이 떠다니는 폭(6)보다 넉넉히
        private const float TopBarMargin = 16; // 화면이 짧아도 탭이 상단 바 밑으로 들어가지 않게 남기는 간격
        private const float HiddenPeek = 160; // 숨김에서 하단 바 위로 보이는 패널 높이(꺾쇠 아래 끝 139 + 여유)
        // 탭(인덱스): 숨김에서는 TabHide만큼 내려 패널 뒤에 숨기고, 진행도 TabPopStart부터 끝까지 튀어나온다(살짝 넘쳤다 돌아옴).
        private const float TabHide = 125;
        private const float TabPopStart = .6f;
        private const float TabOvershoot = 1.6f;
        // 목록(카드)은 진행도 0~ListFadeEnd 사이에 나타난다. 숨김에서 하단 바 그라데이션 너머로 비치지 않게 한다.
        private const float ListFadeEnd = .3f;
        private const float PanelTop = 101; // 시트 위에서 패널까지(시안 y 1541)
        private const float PanelLeft = 15;
        private const float PanelWidth = 1051;

        private const float ListTop = 180; // 패널 위에서 목록까지(시안 y 1721)

        // 목록 탭 버튼(시안 x 97·299, 185×116). 고른 탭은 시트 위에서 2 아래, 고르지 않은 탭은 20 더 내려가 패널 뒤에 숨는다.
        private const float TabWidth = 185;
        private const float TabHeight = 116;
        private const float TabTop = 2;
        private const float TabLowered = 20;
        private const float TabLabelTop = 20; // 탭 위에서 글자 그림까지

        // 정령 카드(시안 x 107·404·702, 278 너비, 줄 간격 25). 세로는 너비의 4/3인 세로로 긴 카드다.
        private const int Columns = 3; // 시안의 칸 수. 넓은 화면에서는 늘어난다(_columns).
        private const float CardWidth = 278;
        private const float CardHeight = 370;
        private const float CardPitchX = 297.5f;
        private const float CardPitchY = CardHeight + 25;
        private const float CardLeft = 92; // 목록 왼쪽(패널 왼쪽)에서 첫 카드까지
        private const float ListPaddingTop = 16;

        private const float ListPaddingBottom = 32;

        // 카드 아래의 시대 색 이름표: 카드 위에서 BannerTop부터 아래 끝까지 보인다(띠 그림은 아래로 넘쳐 카드 모양에 잘린다).
        private const float BannerTop = 244;
        private const float BannerHeight = 160;
        // 이름표 글자(시안): 정령 이름 45pt·유물 이름 30pt Bold, 둘 다 카드 가로 가운데. 글자 몸의 세로 가운데가 카드 위에서 281·331이다.
        private const float SpiritNameSize = 45;
        private const float RelicNameSize = 30;
        private const float SpiritNameMid = 281;
        private const float RelicNameMid = 331;
        private const float NameWidth = 260;
        // 건물 카드는 정령 카드 세 칸을 차지한다(첫 칸 왼쪽 끝 ~ 셋째 칸 오른쪽 끝). 한 줄에 한 장이다.
        private const float BuildingCardWidth = (Columns - 1) * CardPitchX + CardWidth;
        private const float BuildingNameWidth = BuildingCardWidth - 80;
        // 건물 카드 시안: 물결 바탕 위에 건물 그림을 크게 두고, 아래의 곡선 띠(901×153)가 그림 아랫단을 덮는다.
        // 건물 그림은 원본 픽셀에 배율을 곱해 가로 가운데에 놓는다. 배율·세로 자리는 건물마다 WorkbenchHomeArt.buildingFramings에서 고른다.
        // 기본값은 시안의 경복궁(1939×1108)이다: 0.503배(976×557), 그림 가운데가 카드 위에서 171.5. 위쪽 병풍 끝과 아래 기단 모서리는 카드 모양과 띠에 가린다.
        private const float BuildingPictureScale = .503f;
        private const float BuildingPictureCenterY = 171.5f;
        private const float BuildingBannerTop = 258; // 띠 그림 윗변(양 끝이 가장 높다)
        private const float BuildingBannerWidth = 901;
        private const float BuildingBannerHeight = 153;
        private const float BuildingNameMid = 325; // 이름 글자 몸의 세로 가운데
        private static readonly Color BuildingBackdropFallback = new Color32(250, 250, 250, 255);

        // 카드 도깨비: 시안(CardPortraitRef)처럼 0.96배(발 너비 98)로, 발 가운데를 카드 가운데·카드 위에서 295에 둔다(발은 이름표에 가린다).
        private const float CardFeetWidth = 98;

        private const float CardFeetY = 295;

        // 도깨비 그림(Art/Characters/Portraits)의 발 너비(px). 발을 재지 않은 그림은 이 너비로 보고 크기를 맞춘다.
        private const float PortraitFeetWidth = 102;

        // 흐려짐·재봉인 도깨비의 불투명도.
        private const float DimmedAlpha = .6f;

        // 선명도별 카드 가장자리 연출: 흐려짐은 비네트, 재봉인은 더 진한 비네트에 검은 반투명 오버레이.
        // 선명도 칩: 시대 칩 그림(123×50)을 높이 44로 줄인 크기. 세 글자(재봉인)까지 한 줄에 들어간다.
        private const float ClarityChipHeight = 44;
        private const float ClarityChipWidth = 123f * ClarityChipHeight / 50f;
        private const float FadedVignetteAlpha = .6f;
        private const float ResealedVignetteAlpha = 1f;
        private static readonly Color ResealedOverlay = new Color(0, 0, 0, .6f); // 깜깜은 확실히 어둡게

        private static readonly Color WallTop = new Color32(213, 207, 203, 255);
        private static readonly Color WallFallback = new Color32(202, 194, 188, 255);
        private static readonly Color DeskFallback = new Color32(150, 112, 84, 255);
        private static readonly Color PanelFallback = new Color32(246, 241, 236, 255);
        private static readonly Color TabOnFallback = new Color32(122, 112, 108, 255); // #7a706c
        private static readonly Color TabOffFallback = new Color32(213, 203, 200, 255); // #d5cbc8
        private static readonly Color BubbleInk = new Color32(56, 56, 56, 255); // #383838
        private static readonly Color PipDone = new Color32(56, 56, 56, 255); // #383838
        private static readonly Color PipCurrent = new Color32(133, 171, 166, 255); // #85aba6
        private static readonly Color PipLocked = new Color32(163, 163, 163, 255); // #a3a3a3
        private static readonly Color ChipInk = new Color32(51, 51, 51, 255); // #333333
        private static readonly Color ChipClear = new Color32(61, 115, 108, 255); // #3d736c
        private static readonly Color ChipFaded = new Color32(255, 182, 0, 255); // #ffb600
        private static readonly Color ChipResealed = new Color32(158, 68, 71, 255); // #9e4447
        private static readonly Color MutedInk = new Color32(110, 104, 100, 255);

        private static readonly Color BackdropFallback = new Color32(217, 217, 217, 255);

        // 시대 띠 색(그림이 없을 때). 삼국·고려·조선 순서.
        private static readonly Color[] EraFallback =
        {
            new Color32(165, 131, 51, 255), new Color32(80, 144, 147, 255), new Color32(72, 97, 154, 255)
        };

        private static readonly string[] EraNames = { "삼국", "고려", "조선" };

        private readonly RectTransform _root;
        private readonly WorkbenchHomeArt _art;
        private readonly WorkbenchSheetMotion _motion = new WorkbenchSheetMotion();
        private WorkbenchHomeData _data;
        private TMP_Text _status;
        private RectTransform _statusBox;
        private RectTransform _unsentBox; // 보내지 못한 결과의 안내 상자. 보이지 않으면 null.
        private RectTransform _stage;
        private RectTransform _sheet;
        // 시트를 담는 자리(세로는 시안 영역, 가로는 캔버스 전체).
        private RectTransform _sheetArea;
        // 시트를 지을 때의 캔버스 너비와, 그 너비에서 정한 정령 카드 칸 수·패널이 시안보다 한쪽으로 넓어진 길이·카드 줄을 옮긴 거리.
        private float _builtWidth;
        private int _columns = Columns;
        private float _panelExtra;
        private float _gridShift;
        private RectTransform _chevron;
        private RectTransform _listContent;
        private CanvasGroup _listGroup; // 목록(카드 또는 건물 안내). 숨김에서 투명하다.
        private readonly List<(RectTransform Tab, float Top)> _tabs = new List<(RectTransform, float)>();
        private float _topInset;

        private float _bottomInset;

        // 마지막으로 화면에 반영한 패널 상태. 바뀌었을 때만 다시 배치한다.
        private float _appliedProgress = -1;
        private bool _appliedExpanded;

        public ListTab Tab { get; private set; } = ListTab.Spirits;
        public CollectionScrollRect Scroll { get; private set; }

        /// <summary>목록 패널의 펼침·접힘. 다시 그려도 유지한다.</summary>
        public WorkbenchSheetMotion Sheet => _motion;

        /// <summary>정화 중인 유물(슬롯)을 눌렀다(relicId).</summary>
        public event Action<int> SlotSelected;

        /// <summary>정령 카드를 눌렀다(relicId).</summary>
        public event Action<int> SpiritSelected;

        /// <summary>건물 카드를 눌렀다(buildingId).</summary>
        public event Action<int> BuildingSelected;

        /// <summary>건물 번호로 건물 그림을 찾는다(도감의 건물 그림). 없거나 찾지 못하면 그림 없이 그린다.</summary>
        public Func<int, Sprite> BuildingIllustration { get; set; }

        /// <summary>빈 슬롯을 눌렀다. 새 유물은 전시관의 상자에서 얻는다.</summary>
        public event Action RegisterClicked;

        /// <summary>보내지 못한 결과의 "다시 보내기"를 눌렀다.</summary>
        public event Action ResendClicked;

        /// <summary>보내지 못한 결과의 "버리기"를 눌렀다.</summary>
        public event Action DiscardClicked;

        /// <summary>보내지 못한 결과의 버튼. 안내를 보이지 않으면 null이다.</summary>
        public Button ResendButton { get; private set; }
        public Button DiscardButton { get; private set; }

        /// <summary>화면을 새로 만들었다. 새 오브젝트에 콘텐츠 레이어를 입히는 데 쓴다.</summary>
        public event Action Rebuilt;

        /// <param name="root">화면을 그릴 곳. 캔버스를 꽉 채우는 사각형이어야 한다.</param>
        /// <param name="art">그림·글꼴 묶음. null이면 단색 상자와 기본 글꼴로 그린다.</param>
        public WorkbenchHomeView(RectTransform root, WorkbenchHomeArt art = null)
        {
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            _art = art;
        }

        /// <summary>그린 적이 있는지(불러오는 중 안내를 포함).</summary>
        public bool HasContent => _root.childCount > 0;

        /// <summary>작업대 목록까지 그렸는지. 배경과 안내만 보이는 상태(<see cref="RenderMessage"/>)면 false.</summary>
        public bool HasData => _data != null;

        /// <summary>
        /// 셸의 바가 이 화면을 덮는 높이를 화면 높이에 대한 비율로 받는다. 목록 아래 여백과 펼칠 때 작업대가 올라가는 거리를 다시 맞춘다.
        /// </summary>
        public void SetInsets(float top, float bottom)
        {
            _topInset = Mathf.Clamp01(top);
            _bottomInset = Mathf.Clamp01(bottom);
            LayoutList();
            ApplyMotion();
            PlaceStatus();
            PlaceUnsent();
        }

        /// <summary>불러오는 중이거나 실패했을 때 배경과 안내 문구만 보인다.</summary>
        public void RenderMessage(string message)
        {
            Clear();
            _data = null;
            RectTransform design = BuildDesign();
            Fill("Wall", Room(design, "Room"), _art ? _art.wall : null, WallFallback, 0, 0, DesignWidth, DesignHeight);
            BuildStatus();
            _status.text = message;
            _status.gameObject.name = "Message";
            _statusBox.gameObject.SetActive(!string.IsNullOrEmpty(message));
            PlaceStatus();
            Rebuilt?.Invoke();
        }

        public void Render(WorkbenchHomeData data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            Clear();

            RectTransform design = BuildDesign();
            // 방 그림(벽·창·책상). 넓은 화면에서는 책상 윗면을 중심으로 함께 커져 양옆을 채운다.
            RectTransform room = Room(design, "Room");
            Fill("Wall", room, _art ? _art.wall : null, WallFallback, 0, 0, DesignWidth, DesignHeight);
            Fill("Window", room, _art ? _art.window : null, Color.clear, 0, WindowTop, DesignWidth, 990);
            Fill("Desk", room, _art ? _art.desk : null, DeskFallback, 0, StageDrop + 1140, DesignWidth, 807);

            // 무대(슬롯). 펼쳐도 움직이지 않고 목록 패널이 덮는다. 슬롯 칸과 도깨비는 방 그림과 함께 커지고, 글자(말풍선·안내)는 그대로다.
            _stage = Rect("Stage", Room(design, "Slots"), 0, StageDrop, DesignWidth, DesignHeight);
            BuildSlots(_stage, data);
            Fill("Shade", Room(design, "Shade Layer"), _art ? _art.shade : null, Color.clear, 0, 1201, DesignWidth, 1199);

            BuildSheet(data);
            BuildStatus();
            _statusBox.gameObject.SetActive(false);
            PlaceStatus();
            ApplyMotion();
            Rebuilt?.Invoke();
        }

        /// <summary>요청 결과처럼 잠깐 알릴 문장을 화면 위쪽에 보인다. 다시 그리면 사라진다. 빈 문장이면 감춘다.</summary>
        public void ShowStatus(string message)
        {
            if (!_status) return;
            _status.text = message;
            _statusBox.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        /// <summary>
        /// 보내지 못한 정화 결과가 있음을 안내 문구 아래에 알리고 다시 보내기·버리기 버튼을 둔다. 홈을 다시 그리면 사라지므로
        /// 그릴 때마다 부른다. 홈을 그리지 않은 상태(불러오는 중·실패)에서는 아무것도 하지 않는다. 두 번 불러도 하나만 둔다.
        /// </summary>
        public void ShowUnsent(string caption)
        {
            if (_data == null || !_statusBox || ResendButton) return;
            Image box = UIFactory.Image("Unsent", _root, new Color(1, 1, 1, .94f), new Vector2(.5f, 1), new Vector2(.5f, 1));
            box.sprite = WorkbenchUI.PillSprite;
            box.type = Image.Type.Sliced;
            box.raycastTarget = true; // 상자 안을 눌러도 뒤의 작업대로 새지 않는다.
            _unsentBox = box.rectTransform;
            _unsentBox.pivot = new Vector2(.5f, 1);
            _unsentBox.sizeDelta = new Vector2(UnsentWidth, UnsentHeight);
            TMP_Text text = Label("Caption", _unsentBox, _art ? _art.bubbleFont : null, caption, 28, BubbleInk,
                TextAlignmentOptions.Left, 40, 0, 500, UnsentHeight);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 20;
            text.fontSizeMax = 28;
            ResendButton = UnsentButton("Resend", WorkbenchText.UnsentResend, 560, 200, () => ResendClicked?.Invoke());
            DiscardButton = UnsentButton("Discard", WorkbenchText.UnsentDiscard, 776, 128, () => DiscardClicked?.Invoke());
            PlaceUnsent();
            Rebuilt?.Invoke();
        }

        private Button UnsentButton(string id, string caption, float x, float width, Action click)
        {
            Image image = Fill(id, _unsentBox, WorkbenchUI.PillSprite, TabOnFallback, x, (UnsentHeight - 84) / 2, width, 84);
            image.type = Image.Type.Sliced;
            Press(image, click);
            Label("Caption", image.rectTransform, _art ? _art.bubbleFont : null, caption, 28, Color.white,
                TextAlignmentOptions.Center, 0, 0, width, 84);
            return image.GetComponent<Button>();
        }

        public void SelectTab(ListTab tab)
        {
            Tab = tab;
            if (_data != null) Render(_data);
        }

        /// <summary>패널 움직임을 시간만큼 진행하고 화면에 반영한다. 패널의 Update가 부른다.</summary>
        public void Advance(float deltaTime)
        {
            // 캔버스 너비가 바뀌면(폴드를 펼침 등) 목록의 칸 수와 가운데 자리가 달라지므로 시트만 다시 짓는다.
            if (_data != null && _sheet && !Mathf.Approximately(CanvasWidth(), _builtWidth))
            {
                RebuildSheet();
                return;
            }
            _motion.Step(deltaTime);
            if (Mathf.Approximately(_appliedProgress, _motion.Progress) &&
                _appliedExpanded == _motion.IsExpanded) return;
            ApplyMotion();
        }

        /// <summary>시대 이름의 번호(삼국 0, 고려 1, 조선 2). 모르면 -1.</summary>
        public static int EraIndexOf(string eraName) => Array.IndexOf(EraNames, eraName);

        /// <summary>
        /// 도깨비 그림을 발 너비가 <paramref name="feetWidth"/>가 되게 키우고, 발 가운데 바닥 점이 (<paramref name="feetX"/>,
        /// <paramref name="feetY"/>)에 오게 놓을 사각형. 모든 도깨비가 같은 몸통에 장식만 다르므로 그림 크기가 달라도 몸통은 같은 크기·자리에 온다.
        /// </summary>
        /// <returns>부모 왼쪽 위 기준 시안 좌표의 사각형(x, y, 너비, 높이). 그림이 없으면 크기가 0이다.</returns>
        public static Rect PortraitRect(WorkbenchHomeArt.Portrait portrait, float feetX, float feetY, float feetWidth)
        {
            Vector2 size = portrait.sprite ? portrait.sprite.rect.size : Vector2.zero;
            // 발을 재지 않은 그림은 가운데 아래를 발로 보고 표준 발 너비로 크기를 맞춘다.
            Vector2 feet = portrait.HasFeet ? portrait.feet : new Vector2(.5f, 1);
            float measured = portrait.HasFeet ? portrait.feetWidth * size.x : PortraitFeetWidth;
            Vector2 scaled = size * (feetWidth / Mathf.Max(1, measured));
            return new Rect(feetX - feet.x * scaled.x, feetY - feet.y * scaled.y, scaled.x, scaled.y);
        }

        // ---------- 무대(작업대) ----------

        private void BuildSlots(RectTransform stage, WorkbenchHomeData data)
        {
            int count = Math.Max(1, data.Capacity);
            float total = count * SlotWidth + (count - 1) * SlotGap;
            // 슬롯이 많아 한 줄에 다 들어가지 않으면 함께 줄인다.
            float scale = Mathf.Min(1, (DesignWidth - SlotSide * 2) / total);
            float left = (DesignWidth - total * scale) / 2;
            for (int i = 0; i < count; i++)
            {
                float x = left + i * (SlotWidth + SlotGap) * scale;
                if (i < data.Slots.Count) BuildSlot(stage, data.Slots[i], i, x, scale);
                else BuildEmptySlot(stage, i, x, scale);
            }
        }

        /// <summary>정화 중인 유물: 작업대 위의 도깨비와, 이름과 진행 단계를 적은 말풍선.</summary>
        private void BuildSlot(RectTransform stage, SlotCardData slot, int index, float x, float scale)
        {
            Image hit = Fill("Slot_" + slot.RelicId, stage, null, Color.clear, x, SlotTop, SlotWidth, SlotHeight);
            hit.rectTransform.localScale = Vector3.one * scale;
            int relicId = slot.RelicId;
            Press(hit, () => SlotSelected?.Invoke(relicId));

            Image dokkaebi;
            if (_art && _art.TryGetPortrait(slot.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = PortraitRect(portrait, SlotWidth / 2, SlotFeetY, SlotFeetWidth);
                dokkaebi = Fill("Dokkaebi", hit.rectTransform, portrait.SpriteFor(slot.RevealLevel), Color.white, at.x,
                    at.y, at.width, at.height);
            }
            else
            {
                // 그림이 없으면 시안의 도깨비 자리를 상자로 채운다.
                dokkaebi = Fill("Dokkaebi", hit.rectTransform, null, Color.white, 13, 170, 286, 272);
            }

            ApplyReveal(dokkaebi, slot.RevealLevel);

            Image bubble = Fill("Bubble", hit.rectTransform, _art ? _art.bubble : null, Color.white, 27, 0, 274, 156);
            // 말풍선은 글자라 커지지 않는다. 아래 가운데(꼬리 끝)를 중심으로 크기를 지켜 커진 도깨비 머리 위에 그대로 붙는다.
            // 떠다니는 움직임이 처음 자리를 기억하기 전에 중심을 옮긴다.
            bubble.rectTransform.pivot = new Vector2(.5f, 0);
            bubble.rectTransform.anchoredPosition = new Vector2(27 + 274 / 2f, -156);
            DesignUI.KeepSize(bubble.rectTransform);
            var floating = bubble.gameObject.AddComponent<WorkbenchFloat>();
            floating.phase = index * 0.37f % 1;
            // 말풍선 제목은 굵은 세종학당체(Bold)로 쓴다. 굵은 글꼴이 없으면 말풍선 글꼴(Regular)로 대신한다.
            TMP_FontAsset titleFont = _art ? _art.titleFont ? _art.titleFont : _art.bubbleFont : null;
            TMP_Text title = Label("Title", bubble.rectTransform, titleFont, slot.Title, 33,
                BubbleInk,
                TextAlignmentOptions.Center, 19, 16, 236, 84);
            title.textWrappingMode = TextWrappingModes.Normal;
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 33;
            title.lineSpacing = -15;
            title.characterSpacing = -1;

            // 진행 단계 세 칸: 마친 단계, 이번 단계, 잠긴 단계.
            PhaseStepState[] states = PhaseStates(slot.NextPhase);
            for (int i = 0; i < states.Length; i++)
            {
                (Sprite sprite, Color color) = states[i] switch
                {
                    PhaseStepState.Done => (_art ? _art.pipDone : null, PipDone),
                    PhaseStepState.Current => (_art ? _art.pipCurrent : null, PipCurrent),
                    _ => (_art ? _art.pipLocked : null, PipLocked)
                };
                Fill("Pip_" + i, bubble.rectTransform, sprite, color, 78 + i * 40, 110, 37, 10);
            }
        }

        /// <summary>빈 슬롯. 누르면 <see cref="RegisterClicked"/>로 알린다(뽑기는 홈(전시관)의 상자에서 한다).</summary>
        private void BuildEmptySlot(RectTransform stage, int index, float x, float scale)
        {
            Image card = Fill("EmptySlot_" + index, stage, _art ? _art.slotEmpty : null, new Color(1, 1, 1, .6f),
                x - 6, SlotTop + 12, 331, 420);
            card.rectTransform.localScale = Vector3.one * scale;
            Press(card, () => RegisterClicked?.Invoke());
            if (!_art || !_art.slotEmpty)
            {
                TMP_Text caption = Label("Caption", card.rectTransform, null, EmptyCaptionText, 34, BubbleInk,
                    TextAlignmentOptions.Center, EmptyCaption.x, EmptyCaption.y, EmptyCaption.width, EmptyCaption.height);
                KeepCentered(caption.rectTransform);
                return;
            }
            KeepEmptyCaption(card);
        }

        /// <summary>빈 슬롯 그림에 그려진 안내 글자 자리(그림 px, 왼쪽 위 기준. 글자 50~279 × 177~261에 4씩 여유).</summary>
        private static readonly Rect EmptyCaption = new Rect(46, 173, 238, 93);

        /// <summary>글자 자리를 메울 빈 바탕 자리(그림 px). 글자 자리 바로 아래의 같은 크기 빈칸이다.</summary>
        private static readonly Rect EmptyBlank = new Rect(46, 266, 238, 93);

        private const string EmptyCaptionText = "새로운 유물을\n뽑아보세요";

        /// <summary>그림에 박힌 안내 글자에 맞춘 TMP 글자(세종학당체 Regular 41, 줄 간격 46px, #303030).</summary>
        private const float EmptyCaptionSize = 41;
        private const float EmptyCaptionLineSpacing = -21.3f;
        private static readonly Color EmptyCaptionInk = new Color32(48, 48, 48, 255);

        /// <summary>
        /// 넓은 화면에서 빈 슬롯 칸은 방 그림과 함께 커지지만 안내 글자는 그대로 둔다.
        /// 그림에 글자가 박혀 있어서, 그림을 글자 자리만 빼고 다섯 조각(위·아래·왼쪽·오른쪽·빈 바탕)으로 그리고
        /// 글자는 원래 크기의 TMP로 다시 쓴다. 버튼의 누름 색은 조각 모두에 넘긴다.
        /// 아틀라스에 돌려·촘촘히 묶인 그림이면 그대로 둔다(글자도 함께 커진다).
        /// </summary>
        private void KeepEmptyCaption(Image card)
        {
            Sprite sprite = card.sprite;
            if (!sprite || !sprite.texture) return;
            if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None))
                return;
            Vector2 size = card.rectTransform.sizeDelta;
            RectTransform pieces = Rect("Pieces", card.rectTransform, 0, 0, size.x, size.y);
            var tint = pieces.gameObject.AddComponent<GraphicTintGroup>();
            Rect caption = EmptyCaption;
            Piece(pieces, sprite, "Top", new Rect(0, 0, size.x, caption.yMin), null);
            Piece(pieces, sprite, "Bottom", new Rect(0, caption.yMax, size.x, size.y - caption.yMax), null);
            Piece(pieces, sprite, "Left", new Rect(0, caption.y, caption.xMin, caption.height), null);
            Piece(pieces, sprite, "Right", new Rect(caption.xMax, caption.y, size.x - caption.xMax, caption.height), null);
            Piece(pieces, sprite, "Blank", caption, EmptyBlank);
            // 원본 그림은 누르는 자리로만 남긴다(투명해도 눌린다).
            card.color = new Color(1, 1, 1, 0);
            if (card.TryGetComponent(out Button button)) button.targetGraphic = tint;

            TMP_Text label = Label("Caption", pieces, _art ? _art.bubbleFont : null, EmptyCaptionText, EmptyCaptionSize,
                EmptyCaptionInk, TextAlignmentOptions.Center, caption.x, caption.y, caption.width, caption.height);
            label.lineSpacing = EmptyCaptionLineSpacing;
            label.overflowMode = TextOverflowModes.Overflow;
            KeepCentered(label.rectTransform);
        }

        /// <summary>그림의 한 부분(source, 그림 px)을 카드의 dest 자리에 그린다. source가 없으면 같은 자리를 쓴다.</summary>
        private static void Piece(RectTransform parent, Sprite sprite, string name, Rect dest, Rect? source)
        {
            Rect from = source ?? dest;
            var image = Rect(name, parent, dest.x, dest.y, dest.width, dest.height).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            Texture texture = sprite.texture;
            Rect area = sprite.textureRect;
            // 그림 px(왼쪽 위 기준)을 텍스처 UV(왼쪽 아래 기준)로 바꾼다.
            image.texture = texture;
            image.uvRect = new Rect((area.xMin + from.x) / texture.width, (area.yMax - from.yMax) / texture.height,
                from.width / texture.width, from.height / texture.height);
        }

        /// <summary>사각형의 가운데를 중심으로 크기를 지킨다(방 그림 층이 커져도 그대로).</summary>
        private static void KeepCentered(RectTransform rect)
        {
            Vector2 size = rect.sizeDelta;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition += new Vector2(size.x / 2, -size.y / 2);
            DesignUI.KeepSize(rect);
        }

        /// <summary>단계별 모습: 봉인 중에는 검은 실루엣, 봉인을 풀면 흑백, 기억을 되찾으면 원래 색.</summary>
        private void ApplyReveal(Image image, RevealLevel level)
        {
            switch (level)
            {
                case RevealLevel.Silhouette:
                    image.color = Color.black;
                    break;
                case RevealLevel.Form:
                    if (_art && _art.grayscale) image.material = _art.grayscale;
                    else image.color = new Color(.6f, .6f, .6f);
                    break;
                default:
                    image.color = Color.white;
                    break;
            }
        }

        private static PhaseStepState[] PhaseStates(Phase current)
        {
            Phase[] phases = { Phase.Unseal, Phase.Recall, Phase.Guard };
            int at = Array.IndexOf(phases, current);
            var states = new PhaseStepState[phases.Length];
            for (int i = 0; i < phases.Length; i++)
                states[i] = at < 0 ? PhaseStepState.Locked
                    : i < at ? PhaseStepState.Done
                    : i == at ? PhaseStepState.Current
                    : PhaseStepState.Locked;
            return states;
        }

        // ---------- 목록 패널 ----------

        private void BuildSheet(WorkbenchHomeData data)
        {
            MeasureList();
            // 시트 자리: 세로는 시안 영역과 같고(아래 붙임, 높이 2400) 가로는 캔버스 전체다. 넓은 화면에서 패널이 양옆까지 넓어진다.
            _sheetArea = UIFactory.Rect("Sheet Area", _root, Vector2.zero, new Vector2(1, 0));
            _sheetArea.pivot = new Vector2(.5f, 0);
            _sheetArea.sizeDelta = new Vector2(0, DesignHeight);
            // 시트: 선택한 탭 윗변에서 시안 아래 끝까지. 펼치면 위로 올라가며 패널이 늘어난다. 끌기는 받지 않고 꺾쇠로만 움직인다.
            _sheet = UIFactory.Rect("Sheet", _sheetArea, Vector2.zero, new Vector2(1, 1));
            _sheet.offsetMin = Vector2.zero;
            _sheet.offsetMax = new Vector2(0, -HiddenSheetTop());
            _sheet.gameObject.AddComponent<WorkbenchSheetTicker>().Initialize(Advance);

            // 탭은 패널 뒤에 있다. 고른 탭이 위로 올라와 보인다.
            // 탭은 정령 카드 첫 칸 위에 둔다(시안 x 97·299). 넓은 화면에서는 카드 줄과 함께 옮긴다.
            BuildTab(_sheet, "Tab_Spirits", ListTab.Spirits, 97 + _gridShift, _art ? _art.labelSpirits : null, "도깨비");
            BuildTab(_sheet, "Tab_Buildings", ListTab.Buildings, 299 + _gridShift, _art ? _art.labelBuildings : null, "건물");

            // 패널은 양옆 여백(시안 15·14)만 두고 캔버스 너비로 넓어진다.
            Image panel = UIFactory.Image("Panel", _sheet, PanelFallback, Vector2.zero, Vector2.one);
            panel.rectTransform.pivot = new Vector2(.5f, 1);
            panel.rectTransform.offsetMin = new Vector2(PanelLeft, 0);
            panel.rectTransform.offsetMax = new Vector2(-(DesignWidth - PanelLeft - PanelWidth), -PanelTop);
            if (_art && _art.panel)
            {
                panel.sprite = _art.panel;
                panel.type = Image.Type.Sliced;
                panel.color = Color.white;
            }

            // 패널 바탕이 누르기를 받아 뒤의 책상·슬롯이 눌리지 않게 한다.
            panel.raycastTarget = true;

            Image chevron = Fill("Chevron", panel.rectTransform, _art ? _art.chevron : null,
                new Color(.85f, .85f, .85f),
                468 + _panelExtra, 110, 113, 29);
            _chevron = chevron.rectTransform;
            _chevron.pivot = new Vector2(.5f, .5f);
            _chevron.anchoredPosition += new Vector2(113 / 2f, -29 / 2f);
            // 꺾쇠는 작아서 누를 자리를 넓게 둔다.
            Image chevronHit = Fill("Chevron Hit", panel.rectTransform, null, Color.clear, 374 + _panelExtra, 60, 300, 130);
            Press(chevronHit, _motion.Toggle);

            _listContent = MakeScroll(panel.rectTransform);
            _listGroup = Scroll.gameObject.AddComponent<CanvasGroup>();
            if (Tab == ListTab.Buildings)
            {
                BuildBuildings(_listContent, data.Buildings);
                LayoutList();
                return;
            }

            if (data.Spirits.Count == 0)
            {
                Label("Empty", _listContent, _art ? _art.bodyFont : null, "정화를 모두 마친 정령이 여기에 모여요.", 32,
                    MutedInk, TextAlignmentOptions.Center, _panelExtra, 40, PanelWidth, 80);
            }
            for (int i = 0; i < data.Spirits.Count; i++)
                BuildCard(_listContent, data.Spirits[i], CardLeft + _gridShift + i % _columns * CardPitchX,
                    ListPaddingTop + i / _columns * CardPitchY);
            LayoutList();
        }

        private void BuildTab(RectTransform sheet, string name, ListTab tab, float x, Sprite label, string caption)
        {
            bool selected = Tab == tab;
            Sprite background = _art ? (selected ? _art.listTabOn : _art.listTabOff) : null;
            float top = selected ? TabTop : TabTop + TabLowered;
            Image image = Fill(name, sheet, background, selected ? TabOnFallback : TabOffFallback,
                x, top, TabWidth, TabHeight);
            Press(image, () => SelectTab(tab));
            _tabs.Add((image.rectTransform, top));
            if (label)
            {
                Image picture = Fill("Label", image.rectTransform, label, Color.white,
                    (TabWidth - label.rect.width) / 2, TabLabelTop,
                    label.rect.width, label.rect.height);
                picture.preserveAspect = true;
            }
            else
            {
                Label("Label", image.rectTransform, _art ? _art.titleFont : null, caption, 40, Color.white,
                    TextAlignmentOptions.Center, 0, 16, TabWidth, 60);
            }
        }

        /// <summary>정령 카드: 매개체 바탕 위의 도깨비, 시대 색 띠 위의 정령·유물 이름, 왼쪽 위의 선명도 칩. 바탕과 도깨비는 선명도를 따른다.</summary>
        private void BuildCard(RectTransform content, SpiritCardData spirit, float x, float y)
        {
            int era = EraIndexOf(spirit.EraName);
            Image card = Fill("Spirit_" + spirit.RelicId, content, _art ? _art.cardBase : null, Color.white, x, y,
                CardWidth, CardHeight);
            // 둥근 모서리를 지키며 세로로 늘인다(테두리는 UiArtTextureImporter가 넣는다).
            if (card.sprite && card.sprite.border != Vector4.zero) card.type = Image.Type.Sliced;
            // 카드 모양으로 안의 그림을 자른다.
            card.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            int relicId = spirit.RelicId;
            Press(card, () => SpiritSelected?.Invoke(relicId));

            BuildBackdrop(card.rectTransform, spirit.SealMedium, spirit.Clarity);

            if (_art && _art.TryGetPortrait(spirit.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                // 몸통을 카드 가운데에 같은 크기로 놓는다. 장식이 카드 밖으로 나가면 카드 모양에 잘린다.
                Rect at = PortraitRect(portrait, CardWidth / 2, CardFeetY, CardFeetWidth);
                Image dokkaebi = Fill("Dokkaebi", card.rectTransform, portrait.sprite, Color.white, at.x, at.y,
                    at.width, at.height);
                ApplyClarity(dokkaebi, spirit.Clarity);
            }

            // 바탕·도깨비만 어둡게 하고 띠·이름·선명도 칩은 그대로 읽히게 그 아래에 둔다.
            BuildClarityShade(card.rectTransform, spirit.Clarity);

            // 시대 색 띠. 모르는 시대는 조선 띠를 회색으로 물들이고, 그림이 없으면 시대 색으로 채운다.
            Sprite banner = _art ? _art.BannerOf(era) : null;
            Color tint = Color.white;
            if (!banner)
            {
                banner = _art ? _art.bannerJoseon : null;
                tint = banner ? new Color(.6f, .6f, .6f) : era >= 0 ? EraFallback[era] : new Color(.45f, .45f, .45f);
            }

            Fill("Banner", card.rectTransform, banner, tint, -28, BannerTop, 330, BannerHeight).color = tint;

            // 세종학당체 Bold는 45pt에서 줄 높이가 60을 조금 넘는다. 상자가 줄보다 낮으면 TMP가 글자를 모두 줄임표로 지우므로 넉넉히 잡는다.
            TMP_Text spiritName = Label("SpiritName", card.rectTransform, _art ? _art.titleFont : null,
                spirit.SpiritName, SpiritNameSize, Color.white, TextAlignmentOptions.Midline, (CardWidth - NameWidth) / 2,
                SpiritNameMid - 32, NameWidth, 64);
            Material outline = _art ? _art.NameOutlineOf(era) : null;
            if (outline) spiritName.fontSharedMaterial = outline;
            TMP_Text relic = Label("RelicName", card.rectTransform, _art ? _art.bodyFont : null, spirit.RelicName,
                RelicNameSize, Color.white, TextAlignmentOptions.Midline, (CardWidth - NameWidth) / 2, RelicNameMid - 20,
                NameWidth, 40);
            relic.fontWeight = FontWeight.Bold;

            BuildChip(card.rectTransform, spirit.Clarity, spirit.ClarityName);
        }

        /// <summary>건물 탭 목록. 모르면(null) 불러오지 못했다고, 비었으면 얻는 법을 알린다.</summary>
        private void BuildBuildings(RectTransform content, IReadOnlyList<BuildingCardData> buildings)
        {
            if (buildings == null || buildings.Count == 0)
            {
                Label("Empty", content, _art ? _art.bodyFont : null,
                    buildings == null ? WorkbenchText.BuildingsUnknown : WorkbenchText.BuildingsEmpty, 32,
                    MutedInk, TextAlignmentOptions.Center, _panelExtra, 40, PanelWidth, 80);
                return;
            }
            // 건물 카드는 정령 세 칸 너비 그대로 패널 가운데에 둔다.
            for (int i = 0; i < buildings.Count; i++)
                BuildBuildingCard(content, buildings[i], CardLeft + _panelExtra, ListPaddingTop + i * CardPitchY);
        }

        /// <summary>
        /// 건물 카드: 흰 물결 바탕 위의 건물 그림, 시대 색 곡선 띠 위의 건물 이름, 왼쪽 위의 레벨 칩.
        /// 가로로 정령 카드 세 칸을 차지한다. 건물 그림이 옆으로 넓기 때문이다.
        /// </summary>
        private void BuildBuildingCard(RectTransform content, BuildingCardData building, float x, float y)
        {
            int era = EraIndexOf(building.EraName);
            Image card = Fill("Building_" + building.BuildingId, content, _art ? _art.cardBase : null, Color.white, x, y,
                BuildingCardWidth, CardHeight);
            if (card.sprite && card.sprite.border != Vector4.zero) card.type = Image.Type.Sliced;
            card.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            int buildingId = building.BuildingId;
            Press(card, () => BuildingSelected?.Invoke(buildingId));

            Sprite backdrop = _art ? _art.buildingBackdrop : null;
            Image back = Fill("Backdrop", card.rectTransform, backdrop, BuildingBackdropFallback, 0, 0, BuildingCardWidth, CardHeight);
            if (backdrop) Envelope(back, backdrop);

            Sprite illustration = BuildingIllustration?.Invoke(building.BuildingId);
            if (illustration)
            {
                // 원본 픽셀 크기에 배율을 곱해 가운데를 맞춘다. 카드 밖으로 나간 부분은 카드 모양에 잘린다.
                float scale = BuildingPictureScale, centerY = BuildingPictureCenterY;
                if (_art && _art.TryGetBuildingFraming(building.BuildingId, out WorkbenchHomeArt.BuildingFraming framing))
                {
                    scale = framing.scale;
                    centerY = framing.centerY;
                }
                Vector2 size = illustration.rect.size * scale;
                Image picture = Fill("Illustration", card.rectTransform, illustration, Color.white,
                    (BuildingCardWidth - size.x) / 2, centerY - size.y / 2, size.x, size.y);
                picture.raycastTarget = false;
            }

            // 시대 색 곡선 띠. 그림이 없으면 시대 색으로 채운 사각형 띠를 쓴다. 아래쪽은 카드 모양에 잘린다.
            Sprite banner = _art ? _art.BuildingBannerOf(era) : null;
            Color tint = Color.white;
            if (!banner)
            {
                banner = _art ? _art.BuildingBannerOf(2) : null;
                tint = banner ? new Color(.6f, .6f, .6f) : era >= 0 ? EraFallback[era] : new Color(.45f, .45f, .45f);
            }
            Fill("Banner", card.rectTransform, banner, tint, (BuildingCardWidth - BuildingBannerWidth) / 2, BuildingBannerTop,
                BuildingBannerWidth, BuildingBannerHeight).color = tint;

            TMP_Text name = Label("BuildingName", card.rectTransform, _art ? _art.titleFont : null, building.Name,
                SpiritNameSize, Color.white, TextAlignmentOptions.Midline, (BuildingCardWidth - BuildingNameWidth) / 2,
                BuildingNameMid - 32, BuildingNameWidth, 64);
            // 서버가 준 이름이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            name.richText = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 28;
            name.fontSizeMax = SpiritNameSize;
            Material outline = _art ? _art.NameOutlineOf(era) : null;
            if (outline) name.fontSharedMaterial = outline;
            // 레벨은 카드에 쓰지 않는다(2026-12-06). 카드를 누르면 뜨는 강화 팝업의 별로 보인다.
        }

        /// <summary>
        /// 카드 바탕: 매개체의 봉인된 배경에 페이즈 밝기를 곱하고, 그 위에 깨어난(밝은) 배경을 페이즈 비율만큼 겹친다.
        /// 재봉인은 페이즈 1(봉인된 배경), 흐려짐은 2(반쯤 섞음), 선명은 3(깨어난 배경)이다. 그림이 없으면 회색으로 채운다.
        /// </summary>
        private void BuildBackdrop(RectTransform card, SealMedium? medium, Clarity clarity)
        {
            (Sprite dormant, Sprite awakened) = _art ? _art.BackdropsOf(medium) : (null, null);
            Image back = Fill("Backdrop", card, dormant, BackdropFallback, 0, 0, CardWidth, CardHeight);
            if (!dormant) return;
            (Color tint, float awakening) = _art.BackdropToneOf(clarity);
            back.color = tint;
            Envelope(back, dormant);
            if (!awakened || awakening <= 0) return;
            Image glow = Fill("AwakenedBackdrop", card, awakened, Color.white, 0, 0, CardWidth, CardHeight);
            glow.color = new Color(1, 1, 1, awakening);
            Envelope(glow, awakened);
        }

        /// <summary>바탕 그림이 비율을 지키며 카드를 덮게 한다.</summary>
        private static void Envelope(Image image, Sprite sprite)
        {
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / Mathf.Max(1, sprite.rect.height);
        }

        /// <summary>선명도별 도깨비 모습: 선명은 그대로, 흐려짐은 조금 투명하게, 재봉인은 조금 투명한 흑백(재질이 없으면 회색).</summary>
        private void ApplyClarity(Image image, Clarity clarity)
        {
            switch (clarity)
            {
                case Clarity.Faded:
                    image.color = new Color(1, 1, 1, DimmedAlpha);
                    break;
                case Clarity.Resealed:
                    if (_art && _art.grayscale)
                    {
                        image.material = _art.grayscale;
                        image.color = new Color(1, 1, 1, DimmedAlpha);
                    }
                    else
                    {
                        image.color = new Color(.6f, .6f, .6f, DimmedAlpha);
                    }

                    break;
                default:
                    image.color = Color.white;
                    break;
            }
        }

        /// <summary>
        /// 선명도별 카드 가장자리 연출: 선명은 없음, 흐려짐은 비네트, 재봉인은 검은 반투명 오버레이 위에 더 진한 비네트.
        /// 카드 마스크 안에 놓여 둥근 카드 모양으로 잘리고, 누름은 카드가 받는다. 비네트 그림이 없으면 오버레이만 깐다.
        /// </summary>
        private void BuildClarityShade(RectTransform card, Clarity clarity)
        {
            if (clarity == Clarity.Clear) return;
            if (clarity == Clarity.Resealed)
            {
                Image overlay = Fill("Overlay", card, null, ResealedOverlay, 0, 0, CardWidth, CardHeight);
                overlay.raycastTarget = false;
            }

            Sprite vignette = _art ? _art.cardVignette : null;
            if (!vignette) return;
            Image edge = Fill("Vignette", card, vignette, Color.white, 0, 0, CardWidth, CardHeight);
            edge.color = new Color(1, 1, 1, clarity == Clarity.Resealed ? ResealedVignetteAlpha : FadedVignetteAlpha);
            edge.raycastTarget = false;
        }

        private void BuildChip(RectTransform card, Clarity clarity, string caption)
        {
            // 선형 색 공간에서 밝은 바탕의 어두운 글자는 어두운 바탕의 흰 글자보다 가늘어 보인다.
            // 노란 칩(흐려짐)만 한 단계 굵게 써서 다른 칩과 같은 굵기로 보이게 한다.
            (Color fill, Color ink, FontWeight weight) = clarity switch
            {
                Clarity.Faded => (ChipFaded, ChipInk, FontWeight.Bold),
                Clarity.Resealed => (ChipResealed, Color.white, FontWeight.SemiBold),
                _ => (ChipClear, Color.white, FontWeight.SemiBold)
            };
            Sprite art = _art ? _art.ClarityChipOf(clarity) : null;
            if (art)
            {
                // 시대 칩을 선명도 색으로 칠한 그림. 시안 칩(123×50)을 높이 44에 맞춰 같은 비율로 줄인다.
                Image tag = Fill("Clarity", card, art, fill, 14, 14, ClarityChipWidth, ClarityChipHeight);
                TMP_Text text = Label("Label", tag.rectTransform, _art.bodyFont, caption, 24, ink,
                    TextAlignmentOptions.Center, 0, 0, ClarityChipWidth, ClarityChipHeight);
                text.fontWeight = weight;
                return;
            }

            // 칩 그림이 없으면 흰 알약을 선명도 색으로 물들이고(Fill은 그림이 있으면 흰색으로 둔다) 글자 길이에 맞춘다.
            Image chip = Fill("Clarity", card, WorkbenchUI.PillSprite, fill, 14, 14, 100, 44);
            chip.color = fill;
            chip.type = Image.Type.Sliced;
            TMP_Text label = Label("Label", chip.rectTransform, _art ? _art.bodyFont : null, caption, 24, ink,
                TextAlignmentOptions.Center, 0, 0, 100, 44);
            label.fontWeight = weight;
            // 글자 길이에 맞춰 칩 너비를 잡는다(양옆 여백 18).
            float width = Mathf.Max(72, label.GetPreferredValues(caption).x + 36);
            chip.rectTransform.sizeDelta = new Vector2(width, 44);
            label.rectTransform.sizeDelta = new Vector2(width, 44);
        }

        /// <summary>세로 스크롤 목록. 가로 끌기는 CollectionScrollRect가 무시한다. 접혀 있는 동안에는 꺼 둔다(목록이 보이지 않는다).</summary>
        private RectTransform MakeScroll(RectTransform panel)
        {
            RectTransform viewport = UIFactory.Rect("Spirit Scroll", panel, Vector2.zero, Vector2.one,
                Vector2.zero, new Vector2(0, -ListTop));
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            Scroll = viewport.gameObject.AddComponent<CollectionScrollRect>();
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 35;
            Scroll.decelerationRate = .08f;

            RectTransform content = UIFactory.Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, 400);
            Scroll.viewport = viewport;
            Scroll.content = content;
            return content;
        }

        /// <summary>목록 높이를 카드 줄 수와 하단 탭 줄이 덮는 높이에 맞춘다.</summary>
        private void LayoutList()
        {
            if (!_listContent || _data == null) return;
            // 건물은 한 줄에 한 장, 정령은 한 줄에 세 장.
            int rows = Tab == ListTab.Buildings ? _data.Buildings?.Count ?? 0
                : (_data.Spirits.Count + _columns - 1) / _columns;
            float cards = rows > 0 ? (rows - 1) * CardPitchY + CardHeight : 120;
            _listContent.sizeDelta =
                new Vector2(0, ListPaddingTop + cards + ListPaddingBottom + _bottomInset * CanvasHeight());
        }

        // ---------- 펼침·접힘 ----------

        /// <summary>
        /// 진행도에 맞춰 패널을 숨김 자리에서 펼침 자리로 올리고, 꺾쇠를 뒤집고, 탭을 튀어나오게 하고, 목록을 나타낸다.
        /// 무대(책상과 슬롯)는 움직이지 않고 패널이 그 위를 덮는다. 펼친 채 멈춰 있을 때만 목록을 스크롤한다.
        /// </summary>
        private void ApplyMotion()
        {
            float expandedTop = ExpandedSheetTop();
            float hiddenTop = HiddenSheetTop();
            float t = _motion.Progress;
            _appliedProgress = t;
            _appliedExpanded = _motion.IsExpanded;

            float sheetTop = Mathf.Lerp(hiddenTop, expandedTop, t);
            if (_sheet) _sheet.offsetMax = new Vector2(0, -sheetTop);
            if (_chevron) _chevron.localScale = new Vector3(1, 1 - 2 * t, 1);

            float tabOffset = TabHide * (1 - TabPop(t));
            foreach ((RectTransform tab, float top) in _tabs)
                if (tab) tab.anchoredPosition = new Vector2(tab.anchoredPosition.x, -(top + tabOffset));
            if (_listGroup) _listGroup.alpha = Mathf.SmoothStep(0, 1, t / ListFadeEnd);

            if (Scroll)
            {
                bool scrollable = _motion.IsExpanded;
                if (Scroll.enabled != scrollable)
                {
                    Scroll.enabled = scrollable;
                    // 접으면 첫 줄이 보이게 맨 위로 돌린다.
                    if (!scrollable && Scroll.content) Scroll.content.anchoredPosition = Vector2.zero;
                }
            }
        }

        /// <summary>
        /// 숨김일 때 시트 맨 위(시안 y). 패널이 꺾쇠까지만 하단 바 위로 보인다. 하단 바 높이는 화면마다 달라 셸이 알려 준 여백으로 센다.
        /// 펼침 자리보다 위로 가지는 않는다.
        /// </summary>
        private float HiddenSheetTop()
        {
            float barTop = DesignHeight - _bottomInset * CanvasHeight();
            return Mathf.Max(ExpandedSheetTop() + 1, barTop - HiddenPeek - PanelTop);
        }

        /// <summary>
        /// 펼쳤을 때 시트 맨 위(시안 y). 패널 윗변이 슬롯 말풍선보다 위에 와서 책상과 슬롯을 가린다.
        /// 화면이 짧으면 탭이 상단 바 밑으로 들어가지 않을 만큼만 올린다.
        /// </summary>
        private float ExpandedSheetTop()
        {
            float height = CanvasHeight();
            float topBarBottom = DesignHeight - height + _topInset * height; // 시안 y로 센 상단 바 아래 끝
            return Mathf.Max(SlotVisualTop() - CoverMargin - PanelTop, topBarBottom + TopBarMargin);
        }

        /// <summary>탭이 튀어나온 정도(0 숨김 ~ 1 제자리). 진행도 TabPopStart부터 살짝 넘쳤다가(back ease-out) 제자리에 붙는다.</summary>
        public static float TabPop(float progress)
        {
            float u = Mathf.Clamp01((progress - TabPopStart) / (1 - TabPopStart));
            float v = u - 1;
            return 1 + (TabOvershoot + 1) * v * v * v + TabOvershoot * v * v;
        }

        // ---------- 안내 문구 ----------

        private void BuildStatus()
        {
            Image box = UIFactory.Image("Status", _root, new Color(1, 1, 1, .88f), new Vector2(.5f, 1),
                new Vector2(.5f, 1));
            box.sprite = WorkbenchUI.PillSprite;
            box.type = Image.Type.Sliced;
            _statusBox = box.rectTransform;
            _statusBox.pivot = new Vector2(.5f, 1);
            _statusBox.sizeDelta = new Vector2(940, 96);
            _status = Label("Text", _statusBox, _art ? _art.bubbleFont : null, string.Empty, 32, BubbleInk,
                TextAlignmentOptions.Center, 30, 0, 880, 96);
            _status.textWrappingMode = TextWrappingModes.Normal;
            _status.enableAutoSizing = true;
            _status.fontSizeMin = 22;
            _status.fontSizeMax = 32;
        }

        /// <summary>안내 문구를 상단 바 바로 아래에 둔다.</summary>
        private void PlaceStatus()
        {
            if (_statusBox) _statusBox.anchoredPosition = new Vector2(0, -(_topInset * CanvasHeight() + 24));
        }

        /// <summary>보내지 못한 결과의 안내 상자를 안내 문구 자리 아래에 둔다. 안내 문구가 떠도 겹치지 않는다.</summary>
        private void PlaceUnsent()
        {
            if (_unsentBox) _unsentBox.anchoredPosition = new Vector2(0, -(_topInset * CanvasHeight() + 24 + 96 + 16));
        }

        // ---------- 공통 ----------

        private void Clear()
        {
            WorkbenchUI.ClearChildren(_root);
            Scroll = null;
            _status = null;
            _statusBox = null;
            _unsentBox = null;
            ResendButton = null;
            DiscardButton = null;
            _stage = null;
            _sheet = null;
            _sheetArea = null;
            _chevron = null;
            _listContent = null;
            _listGroup = null;
            _tabs.Clear();
        }

        /// <summary>캔버스 너비. 아직 배치 전이면 시안 너비로 본다.</summary>
        private float CanvasWidth()
        {
            float width = _root.rect.width;
            return width > 1 ? width : DesignWidth;
        }

        /// <summary>방 그림·슬롯 층의 배율(<see cref="DesignCoverZoom"/>와 같은 값). 캔버스가 시안보다 넓을 때만 1보다 크다.</summary>
        private float RoomZoom() => Mathf.Max(1, CanvasWidth() / DesignWidth);

        /// <summary>
        /// 슬롯이 보이는 위 끝(시안 y). 넓은 화면에서 방 그림과 함께 커진 칸까지 펼친 패널이 덮도록 한다.
        /// </summary>
        private float SlotVisualTop()
        {
            // 슬롯 칸(누르는 자리)의 위 끝. 칸은 방 그림과 함께 커지고 말풍선은 크기를 지키므로, 커진 칸 위 끝이 가장 높다.
            return RoomFocus.y - (RoomFocus.y - (StageDrop + SlotTop)) * RoomZoom();
        }

        /// <summary>
        /// 목록 패널의 너비에 맞춰 정령 카드 칸 수와 가로 자리를 정한다. 시안(패널 1051)에서는 3칸·시안 자리이고,
        /// 넓어진 만큼 카드 간격(297.5)이 들어가면 칸을 늘리고 카드 줄을 패널 가운데에 둔다.
        /// </summary>
        private void MeasureList()
        {
            _builtWidth = CanvasWidth();
            float panelWidth = Mathf.Max(PanelWidth, _builtWidth - (DesignWidth - PanelWidth));
            _panelExtra = (panelWidth - PanelWidth) / 2;
            int extra = Mathf.Max(0, Mathf.FloorToInt((panelWidth - PanelWidth) / CardPitchX));
            _columns = Columns + extra;
            _gridShift = _panelExtra - extra * CardPitchX / 2;
        }

        /// <summary>시트(탭·패널·목록)만 다시 짓는다. 방·슬롯·안내 문구는 그대로다.</summary>
        private void RebuildSheet()
        {
            if (Scroll) Scroll.StopMovement();
            if (_sheetArea)
            {
                GameObject old = _sheetArea.gameObject;
                old.SetActive(false);
                // EditMode 테스트에서는 Destroy를 쓸 수 없다.
                if (Application.isPlaying) UnityEngine.Object.Destroy(old);
                else UnityEngine.Object.DestroyImmediate(old);
            }
            _sheetArea = null;
            _sheet = null;
            _chevron = null;
            _listContent = null;
            _listGroup = null;
            Scroll = null;
            _tabs.Clear();
            BuildSheet(_data);
            // 안내 문구·보내지 못한 결과 상자보다 아래에 그린다(방 다음).
            int design = _root.Find("Design") is Transform room ? room.GetSiblingIndex() : 0;
            _sheetArea.SetSiblingIndex(design + 1);
            ApplyMotion();
            Rebuilt?.Invoke();
        }

        /// <summary>캔버스 높이. 아직 배치 전이면 시안 높이로 본다.</summary>
        private float CanvasHeight()
        {
            float height = _root.rect.height;
            return height > 1 ? height : DesignHeight;
        }

        /// <summary>
        /// 시안 영역(1080×2400)을 아래쪽 가운데에 붙인다. 위쪽 빈 곳은 벽 색으로 채운다. 캔버스는 시안 전체가 들어오는 배율이라
        /// 넓은 화면에서는 양옆이 남는데, 벽·창·책상·그늘은 <see cref="Room"/> 층에 그려 책상 윗면을 중심으로 키워 채운다.
        /// </summary>
        private RectTransform BuildDesign()
        {
            UIFactory.Image("Backdrop", _root, WallTop, Vector2.zero, Vector2.one);
            RectTransform design = UIFactory.Rect("Design", _root, new Vector2(.5f, 0), new Vector2(.5f, 0));
            design.pivot = new Vector2(.5f, 0);
            design.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            return design;
        }

        /// <summary>책상 윗면 가운데(시안 좌표). 넓은 화면에서 방 그림을 이 점을 중심으로 키워 슬롯이 책상 위에 그대로 앉는다.</summary>
        private static readonly Vector2 RoomFocus = new Vector2(DesignWidth / 2, StageDrop + 1140 + 2);

        /// <summary>방 그림을 그릴 층. 넓은 화면에서 책상 윗면을 중심으로 캔버스 너비까지 커진다(<see cref="DesignUI.ZoomLayer"/>).</summary>
        private static RectTransform Room(RectTransform design, string name) => DesignUI.ZoomLayer(name, design, RoomFocus);

        /// <summary>부모의 왼쪽 위를 원점으로 시안 좌표(x, y, 너비, 높이)에 빈 사각형을 놓는다.</summary>
        internal static RectTransform Rect(string name, RectTransform parent, float x, float y, float width,
            float height) =>
            DesignUI.Rect(name, parent, x, y, width, height);

        /// <summary>시안 좌표에 그림을 놓는다. 그림이 없으면 대신할 색으로 채운다.</summary>
        internal static Image Fill(string name, RectTransform parent, Sprite sprite, Color fallback, float x, float y,
            float width, float height) =>
            DesignUI.Fill(name, parent, sprite, fallback, x, y, width, height);

        /// <summary>시안 좌표에 TMP 글자를 놓는다. 글꼴이 없으면 TMP 기본 글꼴을 쓴다.</summary>
        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, TextAlignmentOptions alignment, float x, float y, float width, float height)
        {
            RectTransform rect = Rect(name, parent, x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>그림을 누를 수 있게 한다. 누를 때 살짝 어두워진다.</summary>
        internal static void Press(Image image, Action click)
        {
            Button button = WorkbenchUI.Button(image, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
        }
    }
}
