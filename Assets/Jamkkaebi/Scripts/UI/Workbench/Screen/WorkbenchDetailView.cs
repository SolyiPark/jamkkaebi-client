using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 유물 상세, 정화 중(임시 결과 버튼), 정산 결과, 요청 실패 화면을 그린다.
    /// 홈과 같은 캔버스를 쓰며, 그릴 때마다 이전 화면을 지운다. 버튼은 이벤트로 알린다.
    /// </summary>
    /// <remarks>
    /// 최초 정화 중인 유물 상세(<see cref="RenderRelic"/>)는 시안 WorkbenchDetail_intergrated.psd대로,
    /// 정령 상세(<see cref="RenderSpirit"/>)는 시안 WorkbenchRelicDetail_integrated.psd대로 캔버스 전체에 그리고,
    /// 셸의 바가 그 위에 겹친다. 나머지 화면은 바가 덮지 않는 자리(생성자의 root)에 그린다.
    /// </remarks>
    public sealed class WorkbenchDetailView
    {
        // ---------- 유물 상세(시안 좌표, 1080×2400, 왼쪽 위 원점) ----------
        private const float DesignWidth = 1080;
        private const float DesignHeight = 2400;

        // 진행 단계 패널. 상단 바(시안 0~250) 아래 119에 있다. 화면이 짧아도 상단 바 밑으로 들어가지 않게 내린다.
        private const float CardTop = 369;
        private const float CardTopMargin = 16;

        // 단계 매듭의 가운데(x)와 세로 가운데. 이번 단계는 134×134, 나머지는 113×111(잠김 112×111).
        private static readonly float[] StepCenters = { 391.5f, 540, 690 };
        private const float StepCenterY = 707.5f;
        // 매듭 사이 선(46×11)의 왼쪽 위. 시안 그대로 둔다.
        private static readonly Vector2[] LinePositions = { new Vector2(437, 702), new Vector2(596, 701) };
        // 단계 이름의 기준선. 이번 단계는 33.3pt로 더 아래, 나머지는 25pt.
        private const float StepNameBaseline = 793.4f;
        private const float CurrentNameBaseline = 814.4f;
        // 마친 단계 매듭 위의 도장(매듭 왼쪽 위에서 5,5, 65×65).
        private const float StampInset = 5;
        private const float StampSize = 65;

        // 도깨비: 시안처럼 발 너비 178로, 발 가운데를 (540, 1541)에 둔다(책상 위).
        private const float DokkaebiFeetX = 540;
        private const float DokkaebiFeetY = 1541;
        private const float DokkaebiFeetWidth = 178;
        // 실루엣 뒤 흰 빛의 불투명도(시안 drop-shadow의 60%).
        private const float GlowAlpha = .6f;

        // ---------- 정령 상세(시안 WorkbenchRelicDetail_integrated.psd, 같은 좌표계) ----------
        // 패널은 유물 상세보다 40 위(329)에 있다. 선명도 매듭·선·이름은 유물 상세의 단계 매듭과 같은 그림·간격이고 44 아래에 있다.
        // (시안은 58 아래지만, 양옆 매듭이 클 때 이름이 패널 아래 테두리에 붙어서 14 올렸다. 친밀도 게이지는 매듭과 가깝도록 6만 올렸다.)
        private const float SpiritCardTop = 329;
        private const float SpiritStepOffset = 44;
        // 친밀도 게이지: 테두리(141, 625, 798×44) 안쪽 3px에 채움(높이 39)을 친밀도만큼 늘인다.
        private const float GaugeLeft = 144;
        private const float GaugeTop = 628;
        private const float GaugeWidth = 792;
        private const float GaugeHeight = 39;
        // 채움이 이보다 짧으면 "N단계" 흰 글자가 흰 바탕에 놓이므로 글자를 녹색으로 칠한다(글자 오른쪽 끝 218 - 144 + 여유).
        private const float GaugeLevelCover = 90;
        // 도깨비: 시안의 거북이(발 너비 0.432)가 432×455로 (324, 1048)에 있다 → 발 너비 186.7, 발 가운데 (540, 1501).
        private const float SpiritFeetY = 1501;
        private const float SpiritFeetWidth = 186.7f;
        private const float FadedAlpha = .6f;

        // ---------- 성공 연출 ----------
        // 방 위를 검은 반투명으로 가리고, 도깨비를 상세 화면보다 크게 가운데에 둔다(발 가운데 (540, 1560), 발 너비 260).
        private const float SuccessDimAlpha = .72f;
        private const float SuccessFeetY = 1560;
        private const float SuccessFeetWidth = 260;
        // 어둡게 가리며 이전 모습이 나타나는 시간, 잠시 멈춤, 성공 후 모습으로 바뀌는 시간(초).
        private const float SuccessFadeIn = .4f;
        private const float SuccessHold = .6f;
        private const float SuccessMorph = 1.6f;
        // 다 바뀐 뒤 제목·문장·확인 버튼이 나타나는 시간(초).
        private const float SuccessInfoFade = .4f;
        // 도장 연출: 도깨비보다 먼저, 상세의 매듭 줄을 따로 새로 그려 보이는 화면 가운데에서 크게 확대하고
        // 지금 매듭에 도장을 찍은 뒤 다음 매듭으로 옮겨 가 그 매듭을 진행 중 그림으로 바꾼다. 매듭 줄이 사라지면 도깨비가 나타난다.
        private const float KnotZoom = 1.8f; // 확대 배율
        private const float KnotZoomIn = .5f; // 줄 전체에서 지금 매듭으로 확대하는 시간
        private const float StampDrop = .25f; // 도장이 크게 떠 있다가 내려찍히는 시간
        private const float StampDropScale = 2.6f; // 내려찍기 시작할 때 도장 크기 배율
        private const float StampSettle = .1f; // 찍힌 도장이 끝난 매듭 그림으로 바뀌는 시간
        private const float StampPunch = .04f; // 찍힐 때 줄이 살짝 커졌다 돌아오는 비율
        private const float StampHold = .35f; // 찍고 멈추는 시간
        private const float KnotPan = .5f; // 다음 매듭으로 옮겨 가는 시간
        private const float KnotSwap = .25f; // 다음 매듭이 진행 중 그림으로 바뀌는 시간
        private const float KnotSwapHold = .4f; // 바꾸고 멈추는 시간
        private const float KnotsOut = .4f; // 매듭 줄이 사라지는 시간
        // 도깨비 아래: 「정화 성공」 제목(세종학당체 62.5pt), 도깨비에게 생긴 변화 한 줄(Pretendard Bold 33.3pt, 경과일 줄과 같은 외곽선),
        // 확인 버튼(상세의 닫기 그림).
        private const float SuccessTitleBaseline = 1675;
        private const float SuccessLineBaseline = 1752;
        private const float SuccessConfirmTop = 1850;
        // 연출 중 아래에 깜빡이는 건너뛰기 안내. 미니게임 족자 연출(PhaseIntroPanel)과 같은 모양이다:
        // Pretendard Medium 36pt 흰색, 글자 가운데 높이 1700(기준선 1713), 0.2초 동안 나타난 뒤 1.2초 주기로 투명도 0.4~1을 오간다.
        private const float SkipHintBaseline = 1713;
        private const float SkipHintSize = 36;
        private const float SkipHintAppear = .2f;
        private const float SkipHintPeriod = 1.2f;
        private const float SkipHintMinAlpha = .4f;
        // 난이도 버튼 157×82(쉬움·보통·어려움). 시안 그림의 바깥 흰 띠 2px를 지운 그림이라 시안보다 사방 2px 작다.
        // 이웃 버튼의 어두운 테두리(4px)를 겹쳐 사이 선이 바깥 테두리와 같은 굵기가 되게 한다.
        // 글자 기준선은 시안(1697.6)보다 8 위다(난이도 묶음 전체를 8 올렸다). 글자의 가운데 x는 버튼 묶음 가운데(540.5)에서 좌우 148.5씩으로 맞췄다
        // (양 끝 버튼의 둥근 쪽을 피해 안쪽으로 모은다).
        private static readonly float[] DifficultyLefts = { 309, 462, 615 };
        private static readonly float[] DifficultyLabelX = { 392, 540.5f, 689 };
        private const float DifficultyTop = 1639;
        private const float DifficultyWidth = 157;
        private const float DifficultyHeight = 82;
        private const float DifficultyBaseline = 1689.6f;
        // 세 버튼 뒤의 흰 캡슐(사방 2px 크다). 버튼 밝기와 상관없이 흰 바깥 테두리가 일정하게 보인다.
        private const float DifficultyFrameLeft = 307;
        private const float DifficultyFrameTop = 1637;
        private const float DifficultyFrameWidth = 467;
        private const float DifficultyFrameHeight = 86;
        // 고를 수 있지만 고르지 않은 난이도는 어둡게, 고를 수 없는 난이도는 흑백 재질로 회색이면서 훨씬 어둡게 한다.
        private static readonly Color UnselectedTint = new Color(.7f, .7f, .7f, 1);
        private static readonly Color UnselectedLabel = new Color(.85f, .85f, .85f, 1);
        private static readonly Color DisabledTint = new Color(.42f, .42f, .42f, 1);
        private static readonly Color DisabledLabel = new Color(.6f, .6f, .6f, 1);
        private static readonly Color DisabledFallback = new Color32(170, 170, 170, 255);
        // 고른 난이도의 효과("한 단계 복구")를 버튼 아래에 쓴다. 남은 시간 줄과 같은 글꼴·외곽선이다.
        private const float EffectBaseline = 1756;
        private const float EffectSize = 25;
        // 돌아가기 버튼은 유물 상세보다 69 아래(시안 그대로)다. 정화 버튼은 효과 글자 자리만큼 더 내려 97 아래다.
        private const float SpiritPurifyOffset = 97;
        private const float SpiritCloseOffset = 69;
        // 요청 결과 알약: 돌아가기(아래 끝 2060)와 하단 바(위 끝 2136) 사이에 들어가게 낮게 둔다.
        private const float SpiritStatusTop = 2064;
        private const float SpiritStatusHeight = 70;
        // 고를 수 없는 난이도를 눌렀을 때 버튼 위에 뜨는 안내(미니게임의 "이미 열린 칸이에요"와 같은 움직임).
        private const float NoticeGap = 10;
        private const float NoticeHeight = 96;
        private const float NoticeRise = 90;
        private const float NoticeDuration = 1.2f;
        private const float NoticeHoldRatio = .5f;

        private static readonly Color DesignWall = new Color32(213, 207, 203, 255);
        private static readonly Color DeskFallback = new Color32(60, 52, 50, 255);
        private static readonly Color PanelFallback = new Color32(242, 242, 242, 255);
        private static readonly Color TextInk = new Color32(56, 56, 56, 255);      // #383838
        private static readonly Color StepInk = new Color32(112, 105, 105, 255);   // #706969
        private static readonly Color CurrentInk = new Color32(161, 96, 96, 255);  // #a16060
        private static readonly Color LineReached = new Color32(161, 96, 96, 255); // #a16060
        private static readonly Color LineLocked = new Color32(211, 209, 209, 255); // #d3d1d1
        private static readonly Color PurifyFallback = new Color32(115, 173, 176, 255);
        private static readonly Color CloseFallback = new Color32(146, 146, 146, 255);
        private static readonly Color GaugeInk = new Color32(61, 115, 108, 255);      // #3d736c
        private static readonly Color GaugeFillFallback = new Color32(145, 188, 179, 255); // #91bcb3
        private static readonly Color CountdownInk = new Color32(201, 65, 65, 255);   // #c94141
        private static readonly Color PencilInk = new Color32(188, 188, 188, 255);    // #bcbcbc
        // 난이도 버튼 색(그림이 없을 때). 쉬움·보통·어려움.
        private static readonly Color[] DifficultyFallback =
        {
            new Color32(146, 172, 125, 255), new Color32(113, 152, 184, 255), new Color32(183, 113, 113, 255)
        };
        // 시대 칩 색(그림이 없을 때). 삼국·고려·조선 띠의 옅은 색.
        private static readonly Color[] EraChipFallback =
        {
            new Color32(191, 162, 87, 255), new Color32(115, 173, 176, 255), new Color32(108, 131, 182, 255)
        };

        private readonly RectTransform _root;
        private readonly RectTransform _fullRoot;
        private readonly Font _font;
        private readonly WorkbenchHomeArt _art;
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        private Text _status;
        private TMP_Text _relicStatus;
        private RectTransform _relicStatusBox;
        private RectTransform _card;
        private float _cardTop = CardTop;
        private float _topInset;
        // 정령 상세의 남은 시간(1초마다 Tick이 고친다)과 난이도 안내 말풍선.
        private TMP_Text _countdown;
        private Clarity _countdownNext;
        private DateTime _countdownAt;
        private RectTransform _design;
        private RectTransform _notice;
        private CanvasGroup _noticeGroup;
        private Vector2 _noticeStart;
        private float _noticeElapsed;
        private float _noticeRise;
        // 성공 연출
        private Image _successDim;
        private CanvasGroup _successGroup;
        private Image _successGlow;
        private Image _successBefore;
        private Image _successAfter;
        private float _successAfterAlpha;
        private float _successElapsed;
        private float _successTotal;
        private CanvasGroup _successInfo;
        private TMP_Text _successHint;
        // 도장 연출: 매듭 줄 층, 확대·이동하는 줄 묶음, 도장 차례, 매듭 줄이 사라지는 시각(도깨비가 나타나기 시작하는 시각)
        private CanvasGroup _knotLayer;
        private RectTransform _knotRig;
        private readonly List<CanvasGroup> _knotRows = new List<CanvasGroup>();
        private readonly List<KnotBeat> _knotBeats = new List<KnotBeat>();
        private float _knotsEnd;

        /// <summary>도장 하나: 찍기 시작하는 시각, 찍는 매듭·다음 매듭 순번, 찍기 전·찍은 뒤·다음 매듭이 바뀐 뒤 줄, 내려찍는 도장.</summary>
        private sealed class KnotBeat
        {
            public float Start;
            public int Stamp;
            public int Next;
            public CanvasGroup From;
            public CanvasGroup Stamped;
            public CanvasGroup To;
            public Image Flying;
        }

        public IReadOnlyDictionary<string, Button> Buttons => _buttons;

        public event Action BackClicked;
        public event Action PurifyClicked;
        public event Action RetryClicked;
        public event Action<MinigameDifficulty> DifficultySelected;
        public event Action RenameClicked;
        public event Action<string> RenameSubmitted;
        public event Action RenameCancelled;
        public event Action Rebuilt;

        /// <summary>성공 화면의 확인을 누르면 알린다(연출이 끝난 뒤에만 누를 수 있다).</summary>
        public event Action SuccessFinished;

        /// <summary>성공 연출이 바뀌는 중이거나 끝 모습에서 누르기를 기다리는지.</summary>
        public bool SuccessShowing => _successDim;

        /// <summary>성공 연출이 끝 모습까지 갔는지.</summary>
        public bool SuccessDone => _successDim && _successElapsed >= _successTotal;

        /// <summary>고를 수 없는 난이도를 눌러 띄운 안내 문장. 떠 있지 않으면 null.</summary>
        public string DifficultyNotice => _notice ? _notice.GetComponentInChildren<TMP_Text>(true).text : null;

        /// <summary>이름 바꾸기 입력칸. 열려 있을 때만 값이 있다.</summary>
        public InputField RenameInput { get; private set; }

        /// <param name="root">바가 덮지 않는 자리. 정령 상세·정화 중·결과·재전송 화면을 그린다.</param>
        /// <param name="font">root에 그리는 화면의 글꼴.</param>
        /// <param name="fullRoot">캔버스 전체. 유물 상세를 그린다. 생략하면 root에 그린다.</param>
        /// <param name="art">유물 상세의 그림·글꼴. 생략하면 단색 상자와 TMP 기본 글꼴로 그린다(EditMode 테스트).</param>
        public WorkbenchDetailView(RectTransform root, Font font, RectTransform fullRoot = null, WorkbenchHomeArt art = null)
        {
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            _font = font ? font : throw new ArgumentNullException(nameof(font));
            _fullRoot = fullRoot ? fullRoot : root;
            _art = art;
        }

        /// <summary>
        /// 셸의 바가 화면을 덮는 높이(화면 높이에 대한 비율). 유물 상세의 단계 패널이 상단 바 밑으로 들어가지 않게 한다.
        /// </summary>
        public void SetInsets(float top, float bottom)
        {
            _topInset = Mathf.Clamp01(top);
            PlaceCard();
        }

        public void RenderLoading()
        {
            Begin();
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            _status = WorkbenchUI.Fill("Message", _root, _font, "불러오는 중…", 34, WorkbenchUI.Ink);
            End();
        }

        /// <summary>
        /// 최초 정화 중인 유물 상세(시안 WorkbenchDetail_intergrated.psd). 위에서부터 시대 칩·제목 띠·세 단계 매듭·안내가 든 패널,
        /// 책상 위의 도깨비, 정화 버튼과 닫기 버튼이 있다.
        /// </summary>
        /// <remarks>
        /// 도깨비는 봉인을 풀기 전에는 검은 실루엣에 흰 빛을 두르고, 봉인을 풀면 흑백, 기억을 되찾으면 원래 색이다.
        /// 닫기는 <see cref="BackClicked"/>를 알린다.
        /// </remarks>
        public void RenderRelic(RelicDetailData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            RectTransform design = BuildDesign();
            BuildRoom(design);
            BuildDokkaebi(design, data);
            BuildCard(design, data);

            Image purify = Fill("Purify", design, _art ? _art.purifyButton : null, PurifyFallback, 167, 1685, 747, 154);
            WorkbenchHomeView.Press(purify, () => PurifyClicked?.Invoke());
            Register("Purify", purify.GetComponent<Button>());
            TMP_Text caption = DesignText("PurifyCaption", design, _art ? _art.titleFont : null, data.PurifyButton, 62.5f, Color.white,
                543.2f, 1780.5f, 700);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40;
            caption.fontSizeMax = 62.5f;
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;

            Image close = Fill("Close", design, _art ? _art.closeButton : null, CloseFallback, 409, 1899, 261, 92);
            WorkbenchHomeView.Press(close, () => BackClicked?.Invoke());
            Register("Close", close.GetComponent<Button>());
            TMP_Text closeCaption = DesignText("CloseCaption", design, _art ? _art.titleFont : null, "닫기", 41.67f, Color.white,
                540.7f, 1957.8f, 240);
            closeCaption.characterSpacing = -3.3f;

            BuildRelicStatus(design, 2004);
            PlaceCard();
            End();
        }

        /// <summary>벽·창문·책상과 책상 아래쪽을 어둡게 하는 그라데이션. 유물 상세와 정령 상세가 같다.</summary>
        private void BuildRoom(RectTransform design)
        {
            Fill("Wall", design, _art ? _art.wall : null, DesignWall, 0, 0, DesignWidth, DesignHeight);
            Fill("Window", design, _art ? _art.detailWindow : null, Color.clear, 0, 122, DesignWidth, 1052);
            Fill("Desk", design, _art ? _art.detailDesk : null, DeskFallback, 0, 1350, DesignWidth, 1050);
            Fill("Shade", design, _art ? _art.shade : null, Color.clear, 0, 1201, DesignWidth, 1199);
        }

        /// <summary>책상 위의 도깨비. 발을 기준으로 시안과 같은 크기·자리에 놓고 공개 단계에 맞춰 칠한다.</summary>
        private void BuildDokkaebi(RectTransform design, RelicDetailData data)
        {
            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, DokkaebiFeetY, DokkaebiFeetWidth);
                if (data.RevealLevel == RevealLevel.Silhouette && portrait.glow)
                {
                    // 빛 그림은 원본보다 사방이 GlowMargin(원본 px)만큼 크다. 같은 배율로 키워 윤곽을 맞춘다.
                    float margin = WorkbenchHomeArt.GlowMargin * at.width / portrait.sprite.rect.width;
                    Image glow = Fill("Glow", design, portrait.glow, Color.white, at.x - margin, at.y - margin,
                        at.width + margin * 2, at.height + margin * 2);
                    glow.color = new Color(1, 1, 1, GlowAlpha);
                }
                Image dokkaebi = Fill("Dokkaebi", design, portrait.SpriteFor(data.RevealLevel), Color.white, at.x, at.y,
                    at.width, at.height);
                ApplyReveal(dokkaebi, data.RevealLevel);
                return;
            }
            // 그림이 없으면 시안의 도깨비 자리를 상자로 채운다.
            ApplyReveal(Fill("Dokkaebi", design, null, Color.white, 278, 1045, 524, 498), data.RevealLevel);
        }

        /// <summary>봉인 중에는 검은 실루엣, 봉인을 풀면 흑백(재질이 없으면 회색), 기억을 되찾으면 원래 색.</summary>
        private void ApplyReveal(Image image, RevealLevel level) => ApplyLook(image, WorkbenchViewDataBuilder.LookOf(level));

        /// <summary>
        /// 도깨비 모습대로 칠한다. 실루엣은 검게, 흑백은 흑백 재질(없으면 회색), 흐려짐은 반투명, 재봉인은 흑백 반투명이다.
        /// 흑백 재질은 그림이 있을 때만 쓴다(상자에 쓰면 색이 사라진다).
        /// </summary>
        private void ApplyLook(Image image, DokkaebiLook look)
        {
            image.material = null;
            switch (look)
            {
                case DokkaebiLook.Silhouette:
                    image.color = Color.black;
                    break;
                case DokkaebiLook.Form:
                case DokkaebiLook.Resealed:
                    if (_art && _art.grayscale && image.sprite)
                    {
                        image.material = _art.grayscale;
                        image.color = Color.white;
                    }
                    else image.color = new Color(.6f, .6f, .6f);
                    if (look == DokkaebiLook.Resealed) image.color = new Color(image.color.r, image.color.g, image.color.b, FadedAlpha);
                    break;
                case DokkaebiLook.Faded:
                    image.color = new Color(1, 1, 1, FadedAlpha);
                    break;
                default:
                    image.color = Color.white;
                    break;
            }
        }

        /// <summary>진행 단계 패널: 시대 칩, 제목 띠, 세 단계 매듭과 이름, 안내 문구.</summary>
        private void BuildCard(RectTransform design, RelicDetailData data)
        {
            // 패널과 그 안의 것은 한 층에 시안 좌표 그대로 놓고, 층을 내려 상단 바를 피한다(PlaceCard).
            _card = WorkbenchHomeView.Rect("Card", design, 0, 0, DesignWidth, DesignHeight);
            _cardTop = CardTop;
            Fill("Panel", _card, _art ? _art.detailPanel : null, PanelFallback, 86, CardTop, 909, 642);

            int era = WorkbenchHomeView.EraIndexOf(data.EraName);
            Sprite chipSprite = _art ? _art.EraChipOf(era) : null;
            Fill("Era", _card, chipSprite, era >= 0 ? EraChipFallback[era] : CloseFallback, 478, 471, 123, 50);
            TMP_Text eraLabel = DesignText("EraName", _card, _art ? _art.bodyFont : null, data.EraName, 29.17f, Color.white,
                539.2f, 506.3f, 110);
            eraLabel.fontWeight = FontWeight.SemiBold;

            Fill("TitleBar", _card, _art ? _art.titleBar : null, Color.white, 273, 545, 535, 66);
            TMP_Text title = DesignText("Title", _card, _art ? _art.titleFont : null, data.Title, 33.33f, TextInk,
                539.2f, 587.9f, 500);
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 33.33f;

            BuildSteps(_card, data.Steps.Select(step => (step.Phase.ToString(), step.Name, step.State)).ToList(), 0);

            TMP_Text notice = DesignText("Notice", _card, _art ? _art.bodyFont : null, data.Notice, 29.17f, TextInk, 540.3f, 887.2f, 800);
            notice.fontWeight = FontWeight.Regular;
        }

        /// <summary>
        /// 세 단계 매듭. 마친 단계는 옅은 매듭에 '完' 도장, 이번 단계는 크고 진한 매듭, 잠긴 단계는 회색 매듭이다.
        /// 사이의 선은 다다른 단계 쪽이면 붉은색, 잠긴 단계 쪽이면 회색이다. 정령 상세의 선명도 매듭도 같은 그림이다.
        /// </summary>
        /// <param name="steps">왼쪽부터 매듭의 이름(오브젝트 이름 Step_{Id}·Name_{Id})·화면 이름·상태.</param>
        /// <param name="offsetY">유물 상세의 매듭 자리에서 아래로 내릴 거리.</param>
        private void BuildSteps(RectTransform card, IReadOnlyList<(string Id, string Name, PhaseStepState State)> steps,
            float offsetY)
        {
            int count = Mathf.Min(steps.Count, StepCenters.Length);
            for (int i = 1; i < count; i++)
            {
                Vector2 at = LinePositions[i - 1];
                Fill("Line_" + i, card, null, steps[i].State == PhaseStepState.Locked ? LineLocked : LineReached,
                    at.x, at.y + offsetY, 46, 11);
            }

            for (int i = 0; i < count; i++)
            {
                var step = steps[i];
                (Sprite sprite, Vector2 size, Color fallback) = step.State switch
                {
                    PhaseStepState.Done => (_art ? _art.stepDone : null, new Vector2(113, 111), new Color32(232, 224, 224, 255)),
                    PhaseStepState.Current => (_art ? _art.stepCurrent : null, new Vector2(134, 134), new Color32(248, 248, 248, 255)),
                    _ => (_art ? _art.stepLocked : null, new Vector2(112, 111), new Color32(216, 216, 216, 255))
                };
                float left = StepCenters[i] - size.x / 2;
                float top = StepCenterY + offsetY - size.y / 2;
                Image knot = Fill("Step_" + step.Id, card, sprite, fallback, left, top, size.x, size.y);
                if (step.State == PhaseStepState.Done)
                    Fill("Stamp", knot.rectTransform, _art ? _art.stepStamp : null, LineReached, StampInset, StampInset,
                        StampSize, StampSize);

                bool current = step.State == PhaseStepState.Current;
                TMP_Text name = DesignText("Name_" + step.Id, card, _art ? _art.titleFont : null, step.Name,
                    current ? 33.33f : 25, current ? CurrentInk : StepInk, StepCenters[i],
                    (current ? CurrentNameBaseline : StepNameBaseline) + offsetY, 180);
                if (_art && _art.stepOutline) name.fontSharedMaterial = _art.stepOutline;
            }
        }

        /// <summary>요청 결과를 알릴 문장. 닫기 버튼 아래(시안 y = top, 높이 height)의 반투명 알약 안에 보이고, 비어 있으면 감춘다.</summary>
        private void BuildRelicStatus(RectTransform design, float top, float height = 96)
        {
            Image box = Fill("Status", design, WorkbenchUI.PillSprite, new Color(1, 1, 1, .88f), 70, top, 940, height);
            box.color = new Color(1, 1, 1, .88f);
            box.type = Image.Type.Sliced;
            _relicStatusBox = box.rectTransform;
            RectTransform text = WorkbenchHomeView.Rect("Text", _relicStatusBox, 30, 0, 880, height);
            _relicStatus = text.gameObject.AddComponent<TextMeshProUGUI>();
            if (_art && _art.bubbleFont) _relicStatus.font = _art.bubbleFont;
            _relicStatus.fontSize = 30;
            _relicStatus.enableAutoSizing = true;
            _relicStatus.fontSizeMin = 22;
            _relicStatus.fontSizeMax = 30;
            _relicStatus.color = TextInk;
            _relicStatus.alignment = TextAlignmentOptions.Center;
            _relicStatus.textWrappingMode = TextWrappingModes.Normal;
            _relicStatus.raycastTarget = false;
            _relicStatus.text = string.Empty;
            _relicStatusBox.gameObject.SetActive(false);
        }

        /// <summary>
        /// 단계 패널을 시안 자리에 두되, 화면이 시안보다 짧아 상단 바 밑으로 들어가면 바 아래로 내린다.
        /// 시안 영역은 캔버스 아래에 붙어 있어, 화면이 짧을수록 패널이 위로 올라간다.
        /// </summary>
        private void PlaceCard()
        {
            if (!_card) return;
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float top = _cardTop - (DesignHeight - height);
            float limit = _topInset * height + CardTopMargin;
            float shift = Mathf.Max(0, limit - top);
            _card.anchoredPosition = new Vector2(_card.anchoredPosition.x, -shift);
        }

        /// <summary>시안 영역(1080×2400)을 캔버스 아래쪽 가운데에 붙인다. 위쪽 빈 곳은 벽 색으로 채운다.</summary>
        private RectTransform BuildDesign()
        {
            UIFactory.Image("Backdrop", _fullRoot, DesignWall, Vector2.zero, Vector2.one);
            _design = DesignLayer("Design");
            return _design;
        }

        /// <summary>캔버스 아래쪽 가운데에 붙인 시안 크기(1080×2400)의 빈 층. 지금까지 그린 것보다 위에 놓인다.</summary>
        private RectTransform DesignLayer(string name)
        {
            RectTransform layer = UIFactory.Rect(name, _fullRoot, new Vector2(.5f, 0), new Vector2(.5f, 0));
            layer.pivot = new Vector2(.5f, 0);
            layer.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            return layer;
        }

        private static Image Fill(string name, RectTransform parent, Sprite sprite, Color fallback, float x, float y,
            float width, float height) =>
            WorkbenchHomeView.Fill(name, parent, sprite, fallback, x, y, width, height);

        /// <summary>
        /// 한 줄 TMP 글자를 시안의 기준선에 맞춰 놓는다. (x, baseline)은 시안 글자의 가운데 정렬 기준점이다.
        /// 상자 높이는 글자 크기의 3배로 넉넉히 잡아(기준선이 상자 가운데) 줄 높이 때문에 글자가 지워지지 않게 한다.
        /// </summary>
        private static TMP_Text DesignText(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float baseline, float width)
        {
            float height = size * 3;
            RectTransform rect = WorkbenchHomeView.Rect(name, parent, x - width / 2, baseline - height / 2, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Baseline;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        /// <summary>
        /// 최초 정화를 마친 정령의 상세(시안 WorkbenchRelicDetail_integrated.psd). 위에서부터 시대 칩·이름 띠(누르면 이름 바꾸기)·
        /// "○○의 도깨비"·친밀도 게이지·선명도 매듭이 든 패널, 책상 위의 도깨비, 다음 선명도까지 남은 시간과 경과일,
        /// 난이도 버튼 셋, 정화 버튼과 돌아가기 버튼이 있다.
        /// </summary>
        /// <remarks>
        /// 난이도 버튼은 늘 셋 다 보인다. 고른 것은 원래 색, 고르지 않은 것은 어둡게, 고를 수 없는 것은 회색이다.
        /// 회색 버튼을 누르면 <see cref="DifficultySelected"/> 대신 버튼 위에 이유를 띄운다.
        /// 도깨비는 선명이면 원래 색, 흐려짐이면 반투명, 재봉인이면 흑백 반투명이다. 돌아가기는 <see cref="BackClicked"/>를 알린다.
        /// </remarks>
        /// <param name="selected">지금 고른 난이도. 고를 수 없는 난이도면 아무것도 고르지 않은 것으로 그린다.</param>
        /// <param name="now">남은 시간을 셀 지금 시각(UTC). 생략하면 기기 시각. 그 뒤로는 <see cref="Tick"/>이 고친다.</param>
        public void RenderSpirit(SpiritDetailData data, MinigameDifficulty selected, DateTime? now = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            RectTransform design = BuildDesign();
            BuildRoom(design);
            BuildSpiritDokkaebi(design, data);
            BuildSpiritCard(design, data);
            BuildClarityLines(design, data, now ?? DateTime.UtcNow);
            BuildDifficulties(design, data, selected);

            Image purify = Fill("Purify", design, _art ? _art.purifyButton : null, PurifyFallback, 167,
                1685 + SpiritPurifyOffset, 747, 154);
            WorkbenchHomeView.Press(purify, () => PurifyClicked?.Invoke());
            Register("Purify", purify.GetComponent<Button>());
            TMP_Text caption = DesignText("PurifyCaption", design, _art ? _art.titleFont : null, data.PurifyButton, 62.5f,
                Color.white, 543.2f, 1780.5f + SpiritPurifyOffset, 700);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 40;
            caption.fontSizeMax = 62.5f;
            if (_art && _art.purifyOutline) caption.fontSharedMaterial = _art.purifyOutline;

            Image close = Fill("Close", design, _art ? _art.closeButton : null, CloseFallback, 409, 1899 + SpiritCloseOffset,
                261, 92);
            WorkbenchHomeView.Press(close, () => BackClicked?.Invoke());
            Register("Close", close.GetComponent<Button>());
            TMP_Text closeCaption = DesignText("CloseCaption", design, _art ? _art.titleFont : null, "돌아가기", 41.67f,
                Color.white, 540.7f, 1957.8f + SpiritCloseOffset, 240);
            closeCaption.characterSpacing = -3.3f;

            BuildRelicStatus(design, SpiritStatusTop, SpiritStatusHeight);
            PlaceCard();
            End();
        }

        /// <summary>
        /// 남은 시간과 난이도 안내 말풍선을 움직인다. 컨트롤러가 매 프레임 부른다.
        /// 남은 시간은 글자가 바뀔 때(1초마다)만 고친다.
        /// </summary>
        /// <param name="now">지금 시각(UTC).</param>
        /// <param name="deltaTime">지난 프레임부터 흐른 시간(초). 게임 시간 배율과 상관없는 값을 준다.</param>
        public void Tick(DateTime now, float deltaTime)
        {
            if (_countdown)
            {
                string text = WorkbenchText.ClarityCountdown(_countdownNext, _countdownAt - now);
                if (_countdown.text != text) _countdown.text = text;
            }
            AnimateNotice(deltaTime);
            if (_successDim && _successElapsed < _successTotal) SetSuccessTime(_successElapsed + deltaTime);
        }

        /// <summary>책상 위의 도깨비. 선명도에 따라 원래 색·반투명·흑백 반투명으로 칠한다.</summary>
        private void BuildSpiritDokkaebi(RectTransform design, SpiritDetailData data)
        {
            Image dokkaebi;
            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, SpiritFeetY, SpiritFeetWidth);
                dokkaebi = Fill("Dokkaebi", design, portrait.sprite, Color.white, at.x, at.y, at.width, at.height);
            }
            else
            {
                // 그림이 없으면 시안의 도깨비 자리를 상자로 채운다.
                dokkaebi = Fill("Dokkaebi", design, null, Color.white, 324, 1048, 432, 455);
            }

            ApplyLook(dokkaebi, WorkbenchViewDataBuilder.LookOf(data.Clarity));
        }

        /// <summary>정령 상세의 패널: 시대 칩, 이름 띠와 연필(이름 바꾸기), 유물 이름, 친밀도 게이지, 선명도 매듭.</summary>
        private void BuildSpiritCard(RectTransform design, SpiritDetailData data)
        {
            _card = WorkbenchHomeView.Rect("Card", design, 0, 0, DesignWidth, DesignHeight);
            _cardTop = SpiritCardTop;
            Fill("Panel", _card, _art ? _art.detailPanel : null, PanelFallback, 86, SpiritCardTop, 909, 642);

            // 시대 칩은 유물 상세와 같은 그림·크기이고, 가운데가 (540, 446.5)다.
            int era = WorkbenchHomeView.EraIndexOf(data.EraName);
            Fill("Era", _card, _art ? _art.EraChipOf(era) : null, era >= 0 ? EraChipFallback[era] : CloseFallback,
                478.5f, 421.5f, 123, 50);
            TMP_Text eraLabel = DesignText("EraName", _card, _art ? _art.bodyFont : null, data.EraName, 29.17f, Color.white,
                539.2f, 456.8f, 110);
            eraLabel.fontWeight = FontWeight.SemiBold;

            // 이름 띠와 연필을 한 버튼으로 누른다. 연필·글자는 누름을 가로채지 않는다.
            Image nameBar = Fill("Rename", _card, _art ? _art.spiritNameBar : null, Color.white, 325, 484, 430, 68);
            WorkbenchHomeView.Press(nameBar, () => RenameClicked?.Invoke());
            Register("Rename", nameBar.GetComponent<Button>());
            TMP_Text title = DesignText("Title", _card, _art ? _art.titleFont : null, data.SpiritName, 33.33f, TextInk,
                539.2f, 527.9f, 300);
            title.enableAutoSizing = true;
            title.fontSizeMin = 24;
            title.fontSizeMax = 33.33f;
            Image pencil = Fill("Pencil", _card, _art ? _art.pencilIcon : null, PencilInk, 700, 500, 36, 36);
            pencil.color = PencilInk;
            pencil.raycastTarget = false;

            TMP_Text relicName = DesignText("RelicName", _card, _art ? _art.bodyFont : null, $"<b>{data.RelicName}</b>의 도깨비",
                29.17f, TextInk, 539.3f, 591.2f, 800);
            relicName.fontWeight = FontWeight.Regular;

            BuildIntimacy(_card, data.Intimacy);
            BuildSteps(_card, data.ClaritySteps.Select(step => (step.Clarity.ToString(), step.Name, step.State)).ToList(),
                SpiritStepOffset);
        }

        /// <summary>
        /// 친밀도 게이지. 위에 "친밀도"·"관리 정화 횟수", 막대 안 왼쪽에 단계, 오른쪽에 이번 단계의 관리 횟수(현재/필요)를 쓴다.
        /// 최고 단계면 막대를 가득 채우고 오른쪽에 "최고"라고 쓴다.
        /// </summary>
        private void BuildIntimacy(RectTransform card, IntimacyGauge gauge)
        {
            TMP_FontAsset font = _art ? _art.bodyFont : null;
            DesignText("IntimacyLabel", card, font, "친밀도", 25, GaugeInk, 188.6f, 617.9f, 200).fontWeight = FontWeight.Regular;
            DesignText("CareLabel", card, font, "관리 정화 횟수", 25, GaugeInk, 852.5f, 617.9f, 300).fontWeight =
                FontWeight.Regular;

            Fill("IntimacyFrame", card, _art ? _art.intimacyFrame : null, Color.white, 141, 625, 798, 44);
            float width = GaugeWidth * Mathf.Clamp01(gauge.Fill);
            if (width > 0)
            {
                // 양 끝 반원(지름 39)이 찌그러지지 않게 너비는 높이보다 작게 하지 않는다.
                Image fill = Fill("IntimacyFill", card, _art ? _art.intimacyFill : null, GaugeFillFallback, GaugeLeft, GaugeTop,
                    Mathf.Max(width, GaugeHeight + 1), GaugeHeight);
                if (fill.sprite) fill.type = Image.Type.Sliced;
            }

            TMP_Text level = DesignText("IntimacyLevel", card, font, $"{gauge.Level}단계", 25,
                width >= GaugeLevelCover ? Color.white : GaugeInk, 162 + 100, 656.2f, 200);
            level.fontWeight = FontWeight.SemiBold;
            level.alignment = TextAlignmentOptions.BaselineLeft;

            TMP_Text count = DesignText("IntimacyCount", card, font, gauge.IsMax ? "최고" : $"{gauge.Current}/{gauge.Max}", 25,
                GaugeInk, 916 - 100, 656.2f, 200);
            count.fontWeight = FontWeight.SemiBold;
            count.alignment = TextAlignmentOptions.BaselineRight;
        }

        /// <summary>
        /// 책상 앞의 두 줄: 다음 선명도까지 남은 시간(붉은 글자, 재봉인이면 감춘다)과 마지막 정화로부터 지난 날.
        /// </summary>
        private void BuildClarityLines(RectTransform design, SpiritDetailData data, DateTime now)
        {
            TMP_FontAsset font = _art ? _art.boldFont : null;
            Material outline = _art ? _art.noticeOutline : null;

            if (data.ClarityChangesAt.HasValue && data.Clarity != Clarity.Resealed)
            {
                _countdownNext = data.Clarity.StepDown();
                _countdownAt = data.ClarityChangesAt.Value;
                _countdown = DesignText("Countdown", design, font,
                    WorkbenchText.ClarityCountdown(_countdownNext, _countdownAt - now), 33.33f, CountdownInk, 540.3f, 1570.2f,
                    900);
                if (outline) _countdown.fontSharedMaterial = outline;
            }

            TMP_Text days = DesignText("Days", design, font, data.DaysSincePurified, 33.33f, Color.white, 540.3f, 1613.2f, 900);
            if (outline) days.fontSharedMaterial = outline;
        }

        /// <summary>난이도 버튼 셋. 고른 것은 원래 색, 고르지 않은 것은 어둡게, 고를 수 없는 것은 회색이다.</summary>
        private void BuildDifficulties(RectTransform design, SpiritDetailData data, MinigameDifficulty selected)
        {
            if (data.Difficulties.Count == 0) return;

            // 알약 그림(반지름 31)을 높이 86의 반원(반지름 43)으로 늘인다.
            Image frame = Fill("DifficultyFrame", design, WorkbenchUI.PillSprite, Color.white, DifficultyFrameLeft,
                DifficultyFrameTop, DifficultyFrameWidth, DifficultyFrameHeight);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 31f / (DifficultyFrameHeight / 2);
            frame.raycastTarget = false;

            foreach (DifficultyOption option in data.Difficulties)
            {
                int index = (int)option.Difficulty - (int)MinigameDifficulty.Easy;
                if (index < 0 || index >= DifficultyLefts.Length) continue;

                float left = DifficultyLefts[index];
                Image button = Fill("Difficulty_" + option.Difficulty, design,
                    _art ? _art.DifficultyButtonOf(option.Difficulty) : null, DifficultyFallback[index], left, DifficultyTop,
                    DifficultyWidth, DifficultyHeight);
                TMP_Text label = DesignText("Label", button.rectTransform, _art ? _art.titleFont : null, option.Name, 33.33f,
                    Color.white, DifficultyLabelX[index] - left, DifficultyBaseline - DifficultyTop, DifficultyWidth);

                if (!option.Enabled)
                {
                    if (_art && _art.grayscale && button.sprite) button.material = _art.grayscale;
                    else button.color = DisabledFallback;
                    if (_art && _art.difficultyDisabledOutline) label.fontSharedMaterial = _art.difficultyDisabledOutline;
                }
                else if (_art && _art.DifficultyOutlineOf(option.Difficulty))
                {
                    label.fontSharedMaterial = _art.DifficultyOutlineOf(option.Difficulty);
                }

                // 고른 난이도만 밝다. 고를 수 없는 회색 버튼은 고르지 않은 버튼보다 더 어둡게 해 가장 뒤로 물린다.
                if (!option.Enabled)
                {
                    button.color *= DisabledTint;
                    label.color = DisabledLabel;
                }
                else if (option.Difficulty != selected)
                {
                    button.color *= UnselectedTint;
                    label.color = UnselectedLabel;
                }

                DifficultyOption chosen = option;
                float centerX = left + DifficultyWidth / 2;
                WorkbenchHomeView.Press(button, () =>
                {
                    if (chosen.Enabled) DifficultySelected?.Invoke(chosen.Difficulty);
                    else ShowNotice(chosen.DisabledReason, centerX, DifficultyFrameTop - NoticeGap);
                });
                Register("Difficulty_" + option.Difficulty, button.GetComponent<Button>());
            }

            // 고른(고를 수 있는) 난이도가 없으면 효과 글자도 없다.
            if (!data.Difficulties.Any(option => option.Enabled && option.Difficulty == selected)) return;
            DifficultyOption selectedOption = data.Difficulties.First(option => option.Difficulty == selected);
            TMP_Text effect = DesignText("DifficultyEffect", design, _art ? _art.boldFont : null, selectedOption.EffectText,
                EffectSize, Color.white, 540.3f, EffectBaseline, 900);
            if (_art && _art.noticeOutline) effect.fontSharedMaterial = _art.noticeOutline;
        }

        /// <summary>
        /// (x, bottom) 위에 반투명한 흰 알약 안내를 띄운다. 위로 떠오르며 사라지고, 연달아 누르면 이전 것을 지우고 새로 띄운다.
        /// </summary>
        /// <summary>
        /// 화면 가운데(보이는 높이의 가운데)에 반투명 흰 캡슐을 잠깐 띄운다. 난이도 안내 말풍선과 같은 시간에 사라지지만
        /// 떠오르지 않고 그 자리에서 투명해진다. 상세를 그린 뒤에 부른다(정화 실패 등).
        /// </summary>
        public void ShowCenterNotice(string message)
        {
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float center = DesignHeight - height / 2;
            ShowNotice(message, DesignWidth / 2, center + NoticeHeight / 2, "CenterNotice", 0);
        }

        private void ShowNotice(string message, float x, float bottom, string name = "DifficultyNotice", float rise = NoticeRise)
        {
            if (!_design || string.IsNullOrEmpty(message)) return;
            RemoveNotice();

            Image box = Fill(name, _design, WorkbenchUI.PillSprite, Color.white, 0, 0, 10, NoticeHeight);
            box.color = new Color(1, 1, 1, .85f);
            box.type = Image.Type.Sliced;
            // 알약 그림의 둥근 테두리(31)를 높이의 절반까지 키워 양 끝이 반원인 캡슐로 만든다.
            box.pixelsPerUnitMultiplier = WorkbenchUI.PillSprite.border.x / (NoticeHeight / 2);
            box.raycastTarget = false;
            _notice = box.rectTransform;

            RectTransform textRect = UIFactory.Rect("Text", _notice, Vector2.zero, Vector2.one);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_art && _art.bodyFont) text.font = _art.bodyFont;
            text.text = message;
            text.fontSize = 34;
            text.fontWeight = FontWeight.Bold;
            text.color = TextInk;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            // 글자 너비에 맞추고, 화면(시안 너비) 밖으로 나가지 않게 가운데를 옮긴다.
            float width = Mathf.Clamp(text.GetPreferredValues(message).x + 80, 300, DesignWidth - 40);
            float center = Mathf.Clamp(x, 20 + width / 2, DesignWidth - 20 - width / 2);
            _notice.pivot = new Vector2(.5f, 0);
            _notice.sizeDelta = new Vector2(width, NoticeHeight);
            _noticeStart = new Vector2(center, -bottom);
            _notice.anchoredPosition = _noticeStart;

            _noticeGroup = _notice.gameObject.AddComponent<CanvasGroup>();
            _noticeGroup.blocksRaycasts = false;
            _noticeElapsed = 0;
            _noticeRise = rise;

            // 화면을 다 그린 뒤에 생기므로, 콘텐츠 카메라가 비추는 레이어를 직접 맞춘다.
            foreach (Transform child in _notice.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = _design.gameObject.layer;
        }

        /// <summary>안내 말풍선: 처음에 빠르게 떠오르다 느려지고, 시간의 절반이 지나면 서서히 투명해진다.</summary>
        private void AnimateNotice(float deltaTime)
        {
            if (!_notice) return;
            _noticeElapsed += Mathf.Max(0, deltaTime);
            float t = _noticeElapsed / NoticeDuration;
            if (t >= 1)
            {
                RemoveNotice();
                return;
            }
            float eased = 1 - (1 - t) * (1 - t);
            _notice.anchoredPosition = _noticeStart + new Vector2(0, _noticeRise * eased);
            _noticeGroup.alpha = t < NoticeHoldRatio ? 1 : 1 - (t - NoticeHoldRatio) / (1 - NoticeHoldRatio);
        }

        private void RemoveNotice()
        {
            if (_notice)
            {
                _notice.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_notice.gameObject);
                else UnityEngine.Object.DestroyImmediate(_notice.gameObject);
            }
            _notice = null;
            _noticeGroup = null;
        }

        /// <summary>이름 바꾸기 입력창을 지금 화면 위에 띄운다. 비워 두면 기본 이름으로 되돌린다.</summary>
        /// <param name="current">지금 이름. 입력칸의 처음 값.</param>
        /// <param name="defaultName">기본 이름. 입력칸을 비우면 흐리게 보여 "비우고 저장하면 이 이름"임을 알린다.</param>
        public void ShowRenameSheet(string current, string defaultName)
        {
            // 정령 상세는 캔버스 전체(fullRoot)에 그려져 root보다 위에 보이므로, 창도 fullRoot의 맨 위에 띄운다.
            RectTransform shade = UIFactory.Image("Rename Shade", _fullRoot, new Color(0, 0, 0, .4f), Vector2.zero, Vector2.one).rectTransform;
            shade.GetComponent<Image>().raycastTarget = true;
            Image sheet = WorkbenchUI.Box("Rename Sheet", shade, WorkbenchUI.Panel, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, 120), new Vector2(940, 520));
            WorkbenchUI.Label("Title", sheet.transform, _font, "정령 이름 바꾸기", 36, WorkbenchUI.Ink, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -36), new Vector2(880, 56)).fontStyle = FontStyle.Bold;
            WorkbenchUI.Label("Hint", sheet.transform, _font,
                $"{SpiritNameRule.MinLength}~{SpiritNameRule.MaxLength}자. 비워 두면 기본 이름으로 돌아가요.", 24,
                WorkbenchUI.Muted, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -100), new Vector2(880, 40));

            Image field = WorkbenchUI.Box("Name Input", sheet.transform, WorkbenchUI.Backdrop, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -160), new Vector2(800, 96));
            field.raycastTarget = true;
            RenameInput = field.gameObject.AddComponent<InputField>();
            Text inputText = WorkbenchUI.Fill("Input Text", field.transform, _font, "", 34, WorkbenchUI.Ink, TextAnchor.MiddleLeft, 20);
            inputText.supportRichText = false;
            RenameInput.textComponent = inputText;
            RenameInput.placeholder = WorkbenchUI.Fill("Placeholder", field.transform, _font, defaultName, 34, WorkbenchUI.Muted,
                TextAnchor.MiddleLeft, 20);
            RenameInput.lineType = InputField.LineType.SingleLine;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이 검사는 SpiritNameRule이 코드포인트로 한다.
            RenameInput.characterLimit = SpiritNameRule.MaxLength * 2;
            RenameInput.text = current;

            Text error = WorkbenchUI.Label("Error", sheet.transform, _font, "", 24, new Color32(200, 60, 60, 255),
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -268), new Vector2(880, 40));
            RenameInput.onValueChanged.AddListener(value =>
            {
                error.text = SpiritNameRule.TryNormalize(value, out _, out string message) ? "" : message;
                if (_buttons.TryGetValue("RenameSave", out Button save)) save.interactable = message == null;
            });

            Image cancel = WorkbenchUI.Box("RenameCancel", sheet.transform, WorkbenchUI.Card, new Vector2(.5f, 0),
                new Vector2(1, 0), new Vector2(-12, 36), new Vector2(300, 96));
            Register("RenameCancel", WorkbenchUI.Button(cancel, () => RenameCancelled?.Invoke()));
            WorkbenchUI.Fill("Caption", cancel.transform, _font, "취소", 30, WorkbenchUI.Ink);
            Image save = WorkbenchUI.Box("RenameSave", sheet.transform, WorkbenchUI.Ink, new Vector2(.5f, 0),
                new Vector2(0, 0), new Vector2(12, 36), new Vector2(300, 96));
            Register("RenameSave", WorkbenchUI.Button(save, () => RenameSubmitted?.Invoke(RenameInput.text)));
            WorkbenchUI.Fill("Caption", save.transform, _font, "저장", 30, Color.white);
            _status = error;
            End();
        }

        public void HideRenameSheet()
        {
            Transform shade = _fullRoot.Find("Rename Shade");
            if (shade)
            {
                shade.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(shade.gameObject);
                else UnityEngine.Object.DestroyImmediate(shade.gameObject);
            }
            _buttons.Remove("RenameSave");
            _buttons.Remove("RenameCancel");
            RenameInput = null;
        }

        /// <summary>정화 중. 미니게임이 셸을 가리는 동안에는 보이지 않고, 미니게임이 내려간 뒤 보고 응답을 기다리는 동안 보인다.</summary>
        public void RenderPlaying(string title, string detail)
        {
            Begin();
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            WorkbenchUI.Label("Title", _root, _font, title, 40, WorkbenchUI.Ink, new Vector2(.5f, .72f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(940, 70)).fontStyle = FontStyle.Bold;
            WorkbenchUI.Label("Detail", _root, _font, detail, 28, WorkbenchUI.Muted, new Vector2(.5f, .72f),
                new Vector2(.5f, .5f), new Vector2(0, -80), new Vector2(940, 100));
            _status = WorkbenchUI.Label("Status", _root, _font, "", 26, WorkbenchUI.Muted, new Vector2(.5f, .19f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(940, 60));
            End();
        }

        /// <summary>
        /// 성공 화면(성공한 판의 결과. 실패하면 컨트롤러가 바로 상세로 돌아간다). 작업대 방을 검은 반투명으로 가리고, 가운데의 도깨비가 이전 모습에서
        /// 성공 후 모습으로 서서히 바뀐 뒤, 도깨비 아래에 제목·정산 문장·확인 버튼이 나타난다. <see cref="Tick"/>이 시간을 흘리고,
        /// 연출 중에 화면을 누르면 끝 모습으로 건너뛴다. 확인을 누르면 <see cref="SuccessFinished"/>를 알린다.
        /// </summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void RenderSuccess(SuccessShowData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();
            RectTransform design = BuildDesign();
            BuildRoom(design);

            _successDim = UIFactory.Image("SuccessDim", _fullRoot, Color.black, Vector2.zero, Vector2.one);
            RectTransform stage = DesignLayer("SuccessStage"); // 어둡게 가린 층보다 위, 시안 좌표는 방과 같다.
            _successGroup = stage.gameObject.AddComponent<CanvasGroup>();
            _successGroup.blocksRaycasts = false;

            if (_art && _art.TryGetPortrait(data.RelicId, out WorkbenchHomeArt.Portrait portrait))
            {
                Rect at = WorkbenchHomeView.PortraitRect(portrait, DokkaebiFeetX, SuccessFeetY, SuccessFeetWidth);
                if (data.Before == DokkaebiLook.Silhouette && portrait.glow)
                {
                    float margin = WorkbenchHomeArt.GlowMargin * at.width / portrait.sprite.rect.width;
                    _successGlow = Fill("SuccessGlow", stage, portrait.glow, Color.white, at.x - margin, at.y - margin,
                        at.width + margin * 2, at.height + margin * 2);
                }
                _successBefore = Fill("SuccessBefore", stage, SpriteOf(portrait, data.Before), Color.white, at.x, at.y,
                    at.width, at.height);
                _successAfter = Fill("SuccessAfter", stage, SpriteOf(portrait, data.After), Color.white, at.x, at.y,
                    at.width, at.height);
            }
            else
            {
                // 그림이 없으면 도깨비 자리를 상자로 채운다.
                _successBefore = Fill("SuccessBefore", stage, null, Color.white, 290, 1000, 500, 560);
                _successAfter = Fill("SuccessAfter", stage, null, Color.white, 290, 1000, 500, 560);
            }
            ApplyLook(_successBefore, data.Before);
            ApplyLook(_successAfter, data.After);
            _successAfterAlpha = _successAfter.color.a;

            _successHint = DesignText("SuccessSkipHint", DesignLayer("SuccessHint"), _art ? _art.bodyFont : null,
                WorkbenchText.SkipHint, SkipHintSize, Color.white, DesignWidth / 2, SkipHintBaseline, 900);

            // 연출 중 화면 어디를 눌러도 받는 투명한 판. 확인 버튼은 이 판보다 위에 둔다.
            Image tap = UIFactory.Image("SuccessTap", _fullRoot, Color.clear, Vector2.zero, Vector2.one);
            tap.raycastTarget = true;
            Register("SuccessTap", WorkbenchUI.Button(tap, OnSuccessTap));

            BuildSuccessKnots(data.KnotStates);
            _successTotal = _knotsEnd + SuccessFadeIn + SuccessHold + SuccessMorph + SuccessInfoFade;
            BuildSuccessInfo(data.Line);
            SetSuccessTime(0);
            End();
        }

        private static Sprite SpriteOf(WorkbenchHomeArt.Portrait portrait, DokkaebiLook look) =>
            portrait.SpriteFor(look == DokkaebiLook.Silhouette ? RevealLevel.Silhouette : RevealLevel.Named);

        /// <summary>도깨비 아래의 제목·정산 문장·확인 버튼. 연출이 끝날 때 나타나고, 그 전에는 누를 수 없다.</summary>
        private void BuildSuccessInfo(string message)
        {
            RectTransform info = DesignLayer("SuccessInfo");
            _successInfo = info.gameObject.AddComponent<CanvasGroup>();

            TMP_Text title = DesignText("SuccessTitle", info, _art ? _art.titleFont : null, WorkbenchText.SuccessTitle, 62.5f,
                Color.white, 540, SuccessTitleBaseline, 900);
            if (_art && _art.successTitleOutline) title.fontSharedMaterial = _art.successTitleOutline;

            if (!string.IsNullOrEmpty(message))
            {
                TMP_Text line = DesignText("SuccessLine", info, _art ? _art.boldFont : null, message, 33.33f, Color.white, 540,
                    SuccessLineBaseline, 1000);
                if (_art && _art.noticeOutline) line.fontSharedMaterial = _art.noticeOutline;
            }

            Image confirm = Fill("SuccessConfirm", info, _art ? _art.closeButton : null, CloseFallback, 409, SuccessConfirmTop, 261, 92);
            WorkbenchHomeView.Press(confirm, () => SuccessFinished?.Invoke());
            Register("SuccessConfirm", confirm.GetComponent<Button>());
            TMP_Text caption = DesignText("SuccessConfirmCaption", info, _art ? _art.titleFont : null, "확인", 41.67f, Color.white,
                540.7f, SuccessConfirmTop + 58.8f, 240);
            caption.characterSpacing = -3.3f;
        }

        private void OnSuccessTap()
        {
            if (_successDim && _successElapsed < _successTotal) SetSuccessTime(_successTotal);
        }

        /// <summary>
        /// 성공 연출을 time초 지점의 모습으로 놓는다. 어둡게 가리며 이전 모습이 나타나고, 잠시 멈춘 뒤
        /// 성공 후 모습이 이전 모습 위에 서서히 겹쳐진다(둘을 함께 옅게 하면 가운데에서 뒤가 비친다). 다 바뀌면 이전 모습을 숨긴다.
        /// </summary>
        private void SetSuccessTime(float time)
        {
            _successElapsed = Mathf.Clamp(time, 0, _successTotal);
            float dim = Mathf.SmoothStep(0, 1, _successElapsed / SuccessFadeIn);
            // 도깨비는 매듭 줄이 사라진 뒤(도장 연출이 없으면 처음부터) 나타난다.
            float shown = _successElapsed - _knotsEnd;
            float fade = Mathf.SmoothStep(0, 1, shown / SuccessFadeIn);
            float morph = Mathf.SmoothStep(0, 1, (shown - SuccessFadeIn - SuccessHold) / SuccessMorph);

            _successDim.color = new Color(0, 0, 0, SuccessDimAlpha * dim);
            _successGroup.alpha = fade;
            if (_successGlow) _successGlow.color = new Color(1, 1, 1, GlowAlpha * (1 - morph));
            Color after = _successAfter.color;
            _successAfter.color = new Color(after.r, after.g, after.b, _successAfterAlpha * morph);
            _successBefore.gameObject.SetActive(morph < 1);
            SetKnotTime(_successElapsed);
            float info = Mathf.SmoothStep(0, 1, (_successElapsed - _successTotal + SuccessInfoFade) / SuccessInfoFade);
            if (_successInfo)
            {
                _successInfo.alpha = info;
                _successInfo.blocksRaycasts = _successElapsed >= _successTotal;
                _successInfo.interactable = _successInfo.blocksRaycasts;
            }
            if (_successHint)
            {
                // 코사인은 1에서 시작하므로 또렷한 상태에서 흐려지기 시작한다. 글자·버튼이 나타나는 동안 같이 사라진다.
                float pulse = Mathf.Lerp(SkipHintMinAlpha, 1,
                    .5f + .5f * Mathf.Cos(_successElapsed * Mathf.PI * 2 / SkipHintPeriod));
                float alpha = Mathf.Clamp01(_successElapsed / SkipHintAppear) * pulse * (1 - info);
                _successHint.color = new Color(1, 1, 1, alpha);
                _successHint.gameObject.SetActive(_successElapsed < _successTotal);
            }
        }

        /// <summary>
        /// 도장 연출의 매듭 줄을 그린다. 상세 화면의 매듭이 아니라 이 화면에 따로 새로 그린 줄이다.
        /// 차례마다 찍기 전·찍은 뒤·다음 매듭이 바뀐 뒤 줄을 겹쳐 두고, 시각에 따라 하나씩 비춘다.
        /// </summary>
        private void BuildSuccessKnots(IReadOnlyList<IReadOnlyList<KnotStep>> states)
        {
            _knotsEnd = 0;
            if (states == null || states.Count < 2) return;

            RectTransform layer = DesignLayer("SuccessKnots");
            _knotLayer = layer.gameObject.AddComponent<CanvasGroup>();
            _knotLayer.blocksRaycasts = false;
            _knotRig = WorkbenchHomeView.Rect("KnotRig", layer, 0, 0, DesignWidth, DesignHeight);

            CanvasGroup from = KnotRow("Knots_0", states[0]);
            float start = SuccessFadeIn + KnotZoomIn;
            for (int i = 0; i + 1 < states.Count; i++)
            {
                int stamp = CurrentKnot(states[i]);
                if (stamp < 0) break;
                int next = CurrentKnot(states[i + 1]);

                // 찍은 뒤 줄: 찍기 전 줄에서 찍은 매듭만 끝난 매듭. 다음 매듭이 없으면 성공 후 줄과 같다.
                CanvasGroup stamped = null;
                if (next >= 0)
                    stamped = KnotRow($"Knots_{i}_Stamped", states[i]
                        .Select((step, index) => index == stamp
                            ? new KnotStep(step.Id, step.Name, PhaseStepState.Done)
                            : step)
                        .ToList());
                CanvasGroup to = KnotRow($"Knots_{i + 1}", states[i + 1]);

                // 내려찍는 도장: 끝난 매듭 그림의 도장 자리(가운데 기준)에 놓고 크기를 바꾼다.
                float center = StepCenters[Mathf.Min(stamp, StepCenters.Length - 1)];
                Image flying = UIFactory.Image("StampDrop_" + i, _knotRig, _art && _art.stepStamp ? Color.white : LineReached,
                    Vector2.zero, Vector2.zero);
                flying.sprite = _art ? _art.stepStamp : null;
                flying.raycastTarget = false;
                WorkbenchUI.Place(flying.rectTransform, new Vector2(0, 1), new Vector2(.5f, .5f),
                    new Vector2(center - 113 / 2f + StampInset + StampSize / 2,
                        -(StepCenterY - 111 / 2f + StampInset + StampSize / 2)),
                    new Vector2(StampSize, StampSize));
                flying.gameObject.SetActive(false);

                _knotBeats.Add(new KnotBeat
                {
                    Start = start, Stamp = stamp, Next = next, From = from, Stamped = stamped ?? to, To = to,
                    Flying = flying
                });
                start += StampDrop + StampSettle + StampHold + (next >= 0 ? KnotPan + KnotSwap + KnotSwapHold : 0);
                from = to;
            }
            _knotsEnd = _knotBeats.Count > 0 ? start + KnotsOut : 0;
            if (_knotBeats.Count == 0)
            {
                layer.gameObject.SetActive(false);
                _knotLayer = null;
            }
        }

        private CanvasGroup KnotRow(string name, IReadOnlyList<KnotStep> steps)
        {
            RectTransform row = WorkbenchHomeView.Rect(name, _knotRig, 0, 0, DesignWidth, DesignHeight);
            CanvasGroup group = row.gameObject.AddComponent<CanvasGroup>();
            BuildSteps(row, steps.Select(step => (step.Id, step.Name, step.State)).ToList(), 0);
            _knotRows.Add(group);
            return group;
        }

        private static int CurrentKnot(IReadOnlyList<KnotStep> steps)
        {
            for (int i = 0; i < steps.Count; i++)
                if (steps[i].State == PhaseStepState.Current) return i;
            return -1;
        }

        /// <summary>
        /// 도장 연출을 time초 지점의 모습으로 놓는다. 가리며 줄 전체가 나타나고, 지금 매듭을 화면 가운데로 크게 확대한 뒤
        /// 차례마다 도장을 내려찍고(찍은 매듭이 끝난 매듭 그림으로), 다음 매듭으로 옮겨 가 그 매듭을 진행 중 그림으로 바꾼다.
        /// 마지막 차례 뒤 줄이 사라진다.
        /// </summary>
        private void SetKnotTime(float time)
        {
            if (!_knotLayer) return;
            float leave = Mathf.SmoothStep(0, 1, (time - _knotsEnd + KnotsOut) / KnotsOut);
            _knotLayer.alpha = Mathf.SmoothStep(0, 1, time / SuccessFadeIn) * (1 - leave);
            _knotLayer.gameObject.SetActive(leave < 1);

            foreach (CanvasGroup row in _knotRows) row.alpha = 0;
            foreach (KnotBeat beat in _knotBeats) beat.Flying.gameObject.SetActive(false);

            float zoom = Mathf.SmoothStep(0, 1, (time - SuccessFadeIn) / KnotZoomIn);
            float focus = Mathf.Lerp(StepCenters[1], KnotCenter(_knotBeats[0].Stamp), zoom);
            float punch = 0;
            CanvasGroup shown = _knotBeats[0].From;
            shown.alpha = 1;
            foreach (KnotBeat beat in _knotBeats)
            {
                float drop = Mathf.Clamp01((time - beat.Start) / StampDrop);
                float settle = Mathf.Clamp01((time - beat.Start - StampDrop) / StampSettle);
                if (drop > 0 && settle < 1)
                {
                    // 크게 떠 있던 도장이 점점 빨리 내려와 매듭에 닿는다.
                    beat.Flying.gameObject.SetActive(true);
                    float scale = Mathf.Lerp(StampDropScale, 1, drop * drop);
                    beat.Flying.rectTransform.localScale = new Vector3(scale, scale, 1);
                    Color color = beat.Flying.color;
                    beat.Flying.color = new Color(color.r, color.g, color.b, drop);
                }
                if (settle <= 0) break;
                punch = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - beat.Start - StampDrop) / (StampSettle * 2)));
                shown.alpha = 1 - settle;
                beat.Stamped.alpha = settle;
                shown = beat.Stamped;
                if (settle < 1 || beat.Next < 0) continue;

                float panStart = beat.Start + StampDrop + StampSettle + StampHold;
                float pan = Mathf.SmoothStep(0, 1, (time - panStart) / KnotPan);
                focus = Mathf.Lerp(KnotCenter(beat.Stamp), KnotCenter(beat.Next), pan);
                float swap = Mathf.Clamp01((time - panStart - KnotPan) / KnotSwap);
                if (swap <= 0) break;
                shown.alpha = 1 - swap;
                beat.To.alpha = swap;
                shown = beat.To;
                if (swap < 1) break;
            }

            // 묶음의 왼쪽 위가 시안 (0, 0)이다. 초점 매듭의 가운데가 보이는 화면의 가운데에 오도록 옮긴다.
            float size = Mathf.Lerp(1, KnotZoom, zoom) * (1 + StampPunch * punch);
            float height = _fullRoot.rect.height > 1 ? _fullRoot.rect.height : DesignHeight;
            float screenCenter = DesignHeight - height / 2;
            _knotRig.localScale = new Vector3(size, size, 1);
            _knotRig.anchoredPosition = new Vector2(DesignWidth / 2 - size * focus, -screenCenter + size * StepCenterY);
        }

        private static float KnotCenter(int index) => StepCenters[Mathf.Clamp(index, 0, StepCenters.Length - 1)];

        /// <summary>보고처럼 다시 보내도 되는 요청이 실패했을 때. 같은 내용으로 다시 보내거나 홈으로 간다.</summary>
        public void RenderRetry(string message)
        {
            Begin();
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            WorkbenchUI.Label("Message", _root, _font, message, 32, WorkbenchUI.Ink, new Vector2(.5f, .62f),
                new Vector2(.5f, .5f), Vector2.zero, new Vector2(940, 200));
            ActionButton(_root, "Retry", "다시 보내기", new Vector2(.5f, .45f), () => RetryClicked?.Invoke());
            ActionButton(_root, "Home", "홈으로", new Vector2(.5f, .37f), () => BackClicked?.Invoke());
            End();
        }

        public void ShowStatus(string message)
        {
            if (_status) _status.text = message;
            if (_relicStatus)
            {
                _relicStatus.text = message;
                _relicStatusBox.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        private void Begin()
        {
            WorkbenchUI.ClearChildren(_root);
            if (_fullRoot != _root) WorkbenchUI.ClearChildren(_fullRoot);
            _buttons.Clear();
            _status = null;
            _relicStatus = null;
            _relicStatusBox = null;
            _card = null;
            _cardTop = CardTop;
            _countdown = null;
            _design = null;
            _notice = null;
            _noticeGroup = null;
            _successDim = null;
            _successGroup = null;
            _successGlow = null;
            _successBefore = null;
            _successAfter = null;
            _successInfo = null;
            _successHint = null;
            _successElapsed = 0;
            _successTotal = 0;
            _knotLayer = null;
            _knotRig = null;
            _knotRows.Clear();
            _knotBeats.Clear();
            _knotsEnd = 0;
            RenameInput = null;
        }

        private void End() => Rebuilt?.Invoke();

        private void ActionButton(RectTransform parent, string id, string caption, Vector2 anchor, Action click)
        {
            Image background = WorkbenchUI.Box(id, parent, WorkbenchUI.Card, anchor, new Vector2(.5f, .5f),
                Vector2.zero, new Vector2(560, 100));
            Register(id, WorkbenchUI.Button(background, click));
            WorkbenchUI.Fill("Caption", background.transform, _font, caption, 32, WorkbenchUI.Ink);
        }

        private void Register(string id, Button button) => _buttons[id] = button;
    }
}
