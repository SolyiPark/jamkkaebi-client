using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 상자를 여는 연출과 「도깨비 발견!」 화면(시안 HomeGacha.psd). 무엇을 보일지는 <see cref="GachaRevealData"/>가 정하고,
    /// 언제 넘어갈지는 누르기와 <see cref="Tick"/>이 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><see cref="Stage.Waiting"/>: 화면 전체가 어두워지고 닫힌 상자가 천천히 흔들리며 누르기를 기다린다(「터치하세요」). 결과가 오기 전에 누르면
    /// 안내를 거두고 상자가 잘게 떨다가 결과가 오는 대로 열린다.</item>
    /// <item><see cref="Stage.Opening"/>: 위아래 조각이 벌어지며 빛과 빛 조각이 터지고 정체 모를 도깨비 실루엣이 드러난다.
    /// 번쩍이면 결과로 넘어간다. 누르면 바로 결과로 넘어간다(「터치하면 바로 넘어가요」).</item>
    /// <item><see cref="Stage.Result"/>: 실루엣 자리에서 도깨비가 튀어 올라 시안 자리에 앉고 글자와 버튼이 차례로 떠오른다.
    /// 새 도깨비는 정화하기 전이라 뽑은 직후 작업대에서 보이는 모습(검은 실루엣과 뒤의 흰 빛)에 N 딱지가 붙고
    /// 시대·별칭·「유물 정화하러 가기」·닫기를, 이미 가진 도깨비는 작업대에서 보이는 모습(최초 정화 중이면 그 공개 단계의 모습,
    /// 마쳤으면 선명도와 상관없이 원래 색의 초상)과 시대·이름·가진 정성·안내·닫기를 보인다. 가진 정성은 작업대 정화 성공의 알약처럼 받기 전 값에서 세어 올린 뒤 한 번 튀고,
    /// 받은 만큼 "+N"이 옆에서 떠올라 사라진다. 누르면 남은 등장을 끝낸다. 닫기와 정화하러 가기만 화면을 닫는다.</item>
    /// <item>시안(1080×2400) px로 짓고, 화면 비율이 달라도 시안 전체가 들어오게 줄여 가운데에 둔다. 어두운 막은 화면 전체를 덮는다.</item>
    /// <item>각 단계의 모습은 그 단계에 들어온 뒤 흐른 시간만으로 정한다. 빛 조각만 따로 움직인다.</item>
    /// </list>
    /// </remarks>
    public sealed class GachaReveal
    {
        public enum Stage { Hidden, Waiting, Opening, Result }

        public const float DesignWidth = 1080;
        public const float DesignHeight = 2400;
        /// <summary>어두운 막의 세기(시안 레이어 29, 검정 70%). 셸의 바도 이만큼 어둡게 한다.</summary>
        public const float MaxDim = .7f;

        /// <summary>결과의 글자·버튼이 다 떠올라 누를 수 있게 되는 시간(초).</summary>
        public const float ResultEntrance = .95f;
        /// <summary>가진 정성을 세기 시작하는 시간(초). 칩이 다 떠오른 뒤다.</summary>
        public const float CountStart = .75f;
        /// <summary>세어 올리는 시간(초). 작업대 정화 성공의 가진 정성 알약과 같다.</summary>
        public const float CountLength = .9f;
        /// <summary>다 세면 칩이 커졌다 돌아오는 시간(초)과 비율. 작업대와 같다.</summary>
        public const float PunchLength = .25f;
        private const float Punch = .12f;
        /// <summary>"+N"이 떠올라 사라지기까지의 시간(초). 세기와 함께 시작한다(<see cref="JeongseongGainFloat"/>).</summary>
        public const float GainLength = JeongseongGainFloat.Length;

        // 단계 시간(초).
        private const float WaitingIntro = .45f;
        private const float DimStart = .05f;          // 막이 떠오르기 시작하는 세기(최대의 비율). 0이면 첫 프레임에 셸이 연출을 모른다.
        private const float SplitAt = .12f;
        private const float FlashStart = 1f;
        private const float OpeningLength = 1.15f;   // 번쩍임이 가장 밝을 때 결과로 넘어간다
        private const float FlashFade = .45f;
        private const float FlashPeak = .9f;
        // 기다리는 상자의 흔들림: 느린 좌우 흔들림에 가끔 덜컹임을 더한다. 결과를 기다리며 눌렀으면 잘게 떤다.
        private const float SwayAngle = 3f, SwayPeriod = 2f;
        private const float RattleEvery = 2.6f, RattleLength = .5f, RattleAngle = 3.5f, RattleWaves = 5f, RattleLift = 9f;
        private const float EagerAngle = 2.5f, EagerWaves = 9f;   // 초당 반 주기 수

        // 시안 자리(왼쪽 위 원점, px).
        private static readonly Rect CrystalRect = new Rect(181, 724, 718, 857);
        private static readonly Rect TopRect = new Rect(181, 563, 718, 542);
        private const float TopClosedY = 724;       // 닫힌 상자에서 위 조각의 윗변(적도 y 1158 - 434)
        private static readonly Rect BottomRect = new Rect(181, 1344, 718, 494);
        private const float BottomClosedY = 1085;   // 닫힌 상자에서 아래 조각의 윗변(적도 y 1158 - 73)
        private static readonly Rect SilhouetteRect = new Rect(333, 1020, 414, 440);
        private const float SilhouetteClosedCenterY = 1152;   // 닫힌 상자 안에 비치는 실루엣의 가운데
        private static readonly Rect PortraitRect = new Rect(333, 849, 442, 440);
        private static readonly Vector2 OpeningCenter = new Vector2(540, 1200);
        private const float TitleCenter = 542.3f, TitleBaseline = 757.8f, TitleSize = 83.33f;
        // 시대 칩은 작업대 도깨비 상세의 칩을 그대로 쓴다: 같은 그림·크기(123×50)·글자(29.17pt SemiBold)·칩 안 글자 자리.
        // 작업대 칩 (478.5, 421.5)에 글자 가운데 539.2·기준선 456.8이므로, 칩을 시안 자리로 내린 만큼 글자도 내린다.
        private static readonly Rect EraChipRect = new Rect(478.5f, 1324.5f, 123, 50);   // 시안 칩(120×47)과 같은 가운데
        private const float EraTextSize = 29.17f, EraTextCenter = 539.2f, EraTextBaseline = 1324.5f + (456.8f - 421.5f);
        private const float EraTextWidth = 110;
        private const float NameCenter = 540.4f, NameBaseline = 1445.6f, NameSize = 62.5f;
        private static readonly Rect ChipRect = new Rect(432, 1517, 216, 84);
        private const float AmountRight = 615.1f, AmountBaseline = 1577.7f, AmountSize = 54.17f;
        private const float NoteCenter = 540.5f, NoteBaseline = 1660.9f, NoteSize = 33.33f;
        private static readonly Rect CloseRect = new Rect(409, 1729, 261, 92);
        private const float CloseTextCenter = 539.5f, CloseTextBaseline = 1787.8f, CloseTextSize = 41.67f;
        private const float HintCenter = 539f, HintBaseline = 1997.7f, HintSize = 33.56f;
        // 새 도깨비(시안의 새 도깨비 결과): 실루엣에 N 딱지, 칩·안내 대신 정화하러 가기. 제목·시대·이름은 10px 아래, 닫기는 7px 위다.
        private const float NewShift = 10, NewCloseShift = -7;
        private static readonly Rect NewSilhouetteRect = new Rect(333, 860, 414, 440);   // 그림이 없을 때의 공통 실루엣
        // 작업대 실루엣은 초상과 같은 틀(442×440)에 넣고, 시안의 새 도깨비 실루엣과 같은 가운데(540, 1080)에 둔다.
        private static readonly Rect NewPortraitRect = new Rect(319, 860, 442, 440);
        // N 딱지 가운데: 공통 실루엣(414×440)의 (98.5, 93.5)를 그림 크기에 대한 비율로 옮겨 어느 도깨비든 왼쪽 위에 붙인다.
        private static readonly Vector2 BadgeAt = new Vector2(98.5f / 414, 93.5f / 440);
        private const float BadgeSize = 85;
        private const float BadgeStart = .45f, BadgePop = .35f;
        // 작업대 상세의 「유물 정화」 버튼(747×154, 62.5pt)을 시안 크기로 줄여 쓴다.
        private static readonly Rect PurifyRect = new Rect(220, 1556, 640, 135);
        private const float PurifyTextSize = 52, PurifyTextBaseline = 1638;
        // 떠오르는 "+N": 칩 오른쪽 옆에서 떠올라 사라진다(작업대 정화 성공과 같은 JeongseongGainFloat).
        private const float GainLeft = 648 + JeongseongGainFloat.Gap, GainBaseline = 1575;
        private const float Tracking = -3.3f;   // 시안 자간 -33(1/1000em)을 TMP 단위(1/100em)로

        private static readonly Color AmountInk = new Color32(56, 56, 56, 255);         // #383838
        private static readonly Color CrystalFallback = new Color(.78f, .86f, 1f, .95f);
        private static readonly Color SilhouetteFallback = new Color32(28, 39, 110, 255);
        private static readonly Color FormFallback = new Color(.6f, .6f, .6f);   // 흑백 재질이 없을 때(작업대와 같은 회색)
        private static readonly Color ChipFallback = new Color(1, 1, 1, .6f);
        private static readonly Color CloseFallback = new Color32(146, 146, 146, 255);
        private static readonly Color PurifyFallback = new Color32(115, 173, 176, 255);   // 작업대 정화 버튼과 같은 대신할 색
        private static readonly Color BadgeFallback = new Color32(224, 64, 52, 255);
        private static readonly Color GlowColor = new Color(.82f, .9f, 1f);
        private static readonly Color RaysColor = new Color(1f, .96f, .84f);
        private static readonly Color[] ParticleColors =
        {
            Color.white, new Color(.78f, .88f, 1f), new Color(.47f, .63f, .98f), new Color(1f, .86f, .47f)
        };

        private readonly RectTransform _root;
        private readonly RectTransform _frame;
        private readonly RectTransform _front;
        private readonly RectTransform _particleLayer;
        private readonly Image _dim;
        private readonly Image _flash;
        private readonly Image _glow;
        private readonly Image _rays;
        private readonly RectTransform _crystalPivot;
        private readonly RectTransform _silhouettePivot;
        private readonly RectTransform _portraitPivot;
        private readonly RectTransform _titlePivot;
        private readonly RectTransform _badgePivot;
        private readonly RectTransform _chipPivot;
        private readonly CanvasGroup[] _items;
        // 결과 모양마다 각 항목이 떠오르는 차례(-1이면 숨김)와 세로로 옮길 거리(px). 차례: 시대, 이름, 칩, 안내, 정화, 닫기.
        private static readonly int[] DuplicateOrder = { 0, 1, 2, 3, -1, 4 };
        private static readonly int[] NewOrder = { 0, 1, -1, -1, 2, 3 };
        private static readonly float[] NoShift = new float[6];
        private static readonly float[] NewShifts = { NewShift, NewShift, 0, 0, 0, NewCloseShift };
        private int[] _order = DuplicateOrder;
        private float[] _shifts = NoShift;
        private Vector2 _portraitTarget = PortraitRect.center;
        private readonly Image[] _twinkles = new Image[5];
        private readonly GachaRevealArt _art;
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Stack<Image> _pool = new Stack<Image>();
        private readonly System.Random _random = new System.Random(7);
        private float _time;
        private bool _openWhenReady;
        private bool _openingBurst;
        private bool _resultBurst;
        private float _dimLevel;

        public Stage Current { get; private set; }
        /// <summary>보일 결과. 결과가 오기 전이면 null.</summary>
        public GachaRevealData Data { get; private set; }
        /// <summary>지금 단계에 들어온 뒤 흐른 시간(초).</summary>
        public float StageTime => _time;
        /// <summary>
        /// 지금 어두운 막의 세기(0~<see cref="MaxDim"/>). 셸의 바에 같은 세기를 건다.
        /// 떠 있는 동안은 첫 프레임부터 0보다 커서, 셸이 연출이 떠 있음을 바로 안다.
        /// </summary>
        public float DimLevel => Current == Stage.Hidden || !_dim ? 0 : _dimLevel;
        /// <summary>결과가 오기 전에 눌러, 오는 대로 열기로 했는지.</summary>
        public bool OpenWhenReady => _openWhenReady;
        /// <summary>
        /// 지금 결과의 등장이 다 끝나는 시간(초). 가진 정성을 다 세어 칩이 튀고 "+N"이 사라질 때까지이며, 결과에서 누르면 여기로 건너뛴다.
        /// </summary>
        public float ResultEnd
        {
            get
            {
                float end = ResultEntrance;
                if (Data?.Balance != null) end = Mathf.Max(end, CountStart + CountLength + PunchLength);
                if (Data != null && Data.Gained > 0) end = Mathf.Max(end, CountStart + GainLength);
                return end;
            }
        }

        public RectTransform Root => _root;
        /// <summary>시안 1080×2400 크기의 그림 틀. 화면에 맞춰 줄인다.</summary>
        public RectTransform Frame => _frame;
        public Image Crystal { get; }
        public Image CrystalTop { get; }
        public Image CrystalBottom { get; }
        public Image Silhouette { get; }
        public Image Portrait { get; }
        /// <summary>새 도깨비의 검은 실루엣 뒤에 까는 흰 빛(작업대와 같은 그림·투명도). 그림이 없으면 숨긴다.</summary>
        public Image PortraitGlow { get; }
        /// <summary>새 도깨비 실루엣의 왼쪽 위 N 딱지.</summary>
        public Image NewBadge { get; }
        public TMP_Text Title { get; }
        public Image EraChip { get; }
        public TMP_Text EraLabel { get; }
        public TMP_Text NameLabel { get; }
        public Image JeongseongChip { get; }
        public TMP_Text AmountLabel { get; }
        /// <summary>떠오르는 받은 정성("+5").</summary>
        public TMP_Text GainLabel { get; }
        public TMP_Text NoteLabel { get; }
        public TMP_Text Hint { get; }
        public Button CloseButton { get; }
        /// <summary>새 도깨비의 「유물 정화하러 가기」.</summary>
        public Button PurifyButton { get; }
        /// <summary>화면 어디든 누르는 자리. 닫기·정화하러 가기 버튼 아래에 깔린다.</summary>
        public Button TapButton { get; }
        public bool Visible => _root && _root.gameObject.activeSelf;
        public int ParticleCount => _particles.Count;

        /// <summary>닫기를 눌렀다.</summary>
        public event Action CloseClicked;
        /// <summary>새 도깨비의 「유물 정화하러 가기」를 눌렀다. 그 유물 번호를 준다.</summary>
        public event Action<int> PurifyClicked;

        /// <param name="parent">연출을 덮어 그릴 곳. 홈에서는 셸의 바 아래까지 그리는 화면 전체다.</param>
        /// <param name="art">상자·결과 그림. 없으면 단색 판으로 그린다.</param>
        /// <param name="popupArt">글꼴(제목·이름·본문). 없으면 TMP 기본 글꼴.</param>
        /// <exception cref="ArgumentNullException">parent가 null인 경우.</exception>
        public GachaReveal(RectTransform parent, GachaRevealArt art, CommonPopupArt popupArt)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));
            _art = art;
            TMP_FontAsset titleFont = popupArt ? popupArt.TitleFont : null;
            TMP_FontAsset nameFont = popupArt ? popupArt.NameFont : null;
            TMP_FontAsset bodyFont = popupArt ? popupArt.BodyFont : null;

            _root = UIFactory.Rect("Gacha Reveal", parent, Vector2.zero, Vector2.one);
            _dim = UIFactory.Image("Dim", _root, new Color(0, 0, 0, 0), Vector2.zero, Vector2.one);
            _dim.raycastTarget = false;
            _frame = DesignFrame("Frame");

            // 뒤에서 앞으로: 빛살, 빛, 닫힌 상자, 아래 조각, 실루엣, 위 조각, 초상, 빛 조각, 글자.
            _rays = CenteredImage("Rays", _frame, GachaRevealTextures.Rays, RaysColor, 1500);
            _glow = CenteredImage("Glow", _frame, GachaRevealTextures.Glow, GlowColor, 1000);
            for (int i = 0; i < _twinkles.Length; i++)
                _twinkles[i] = CenteredImage("Twinkle " + i, _frame, GachaRevealTextures.Sparkle, Color.white, 56);

            _crystalPivot = Pivot("Crystal", CrystalRect, new Vector2(.5f, 0));
            Crystal = Stretch("Image", _crystalPivot, art ? art.Crystal : null, CrystalFallback);
            CrystalBottom = Stretch("Crystal Bottom", DesignUI.Rect("Crystal Bottom", _frame, BottomRect.x, BottomClosedY,
                BottomRect.width, BottomRect.height), art ? art.CrystalBottom : null, CrystalFallback);
            _silhouettePivot = Pivot("Silhouette", SilhouetteRect, new Vector2(.5f, .5f));
            Silhouette = Stretch("Image", _silhouettePivot, art ? art.Silhouette : null, SilhouetteFallback);
            CrystalTop = Stretch("Crystal Top", DesignUI.Rect("Crystal Top", _frame, TopRect.x, TopClosedY, TopRect.width,
                TopRect.height), art ? art.CrystalTop : null, CrystalFallback);
            _portraitPivot = Pivot("Portrait", PortraitRect, new Vector2(.5f, .5f));
            // 빛은 실루엣보다 사방이 넓어 가운데를 맞춰 놓는다.
            RectTransform glow = UIFactory.Rect("Glow", _portraitPivot, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            glow.pivot = new Vector2(.5f, .5f);
            glow.anchoredPosition = Vector2.zero;
            PortraitGlow = glow.gameObject.AddComponent<Image>();
            PortraitGlow.raycastTarget = false;
            glow.gameObject.SetActive(false);
            Portrait = Stretch("Image", _portraitPivot, null, SilhouetteFallback);
            Portrait.preserveAspect = true;
            // N 딱지는 실루엣의 왼쪽 위에 붙어 함께 움직이고, 실루엣이 앉은 뒤 튀어나온다.
            _badgePivot = DesignUI.Rect("New Badge", _portraitPivot, 0, 0, BadgeSize, BadgeSize);
            _badgePivot.pivot = new Vector2(.5f, .5f);
            NewBadge = Stretch("Image", _badgePivot, art ? art.NewBadge : null, BadgeFallback);
            _badgePivot.gameObject.SetActive(false);
            _particleLayer = DesignUI.Rect("Particles", _frame, 0, 0, DesignWidth, DesignHeight);

            _titlePivot = Pivot("Title", new Rect(TitleCenter - 400, TitleBaseline - 125, 800, 250), new Vector2(.5f, .5f));
            Title = DesignUI.Text("Label", _titlePivot, titleFont, GachaDataBuilder.RevealTitle, TitleSize, Color.white, 400,
                125, 800);
            Title.characterSpacing = Tracking;

            CanvasGroup era = Item("Era");
            EraChip = DesignUI.Fill("Chip", (RectTransform)era.transform, null, CloseFallback, EraChipRect.x, EraChipRect.y,
                EraChipRect.width, EraChipRect.height);
            TMP_FontAsset eraFont = art && art.Workbench && art.Workbench.bodyFont ? art.Workbench.bodyFont : bodyFont;
            EraLabel = DesignUI.Text("Label", (RectTransform)era.transform, eraFont, "", EraTextSize, Color.white,
                EraTextCenter, EraTextBaseline, EraTextWidth);
            EraLabel.fontWeight = FontWeight.SemiBold;
            EraLabel.richText = false;

            CanvasGroup name = Item("Name");
            NameLabel = DesignUI.Text("Label", (RectTransform)name.transform, nameFont, "", NameSize, Color.white, NameCenter,
                NameBaseline, 900);
            if (art && art.NameOutline) NameLabel.fontSharedMaterial = art.NameOutline;
            NameLabel.richText = false;   // 카탈로그 글이다. 꺾쇠가 있어도 서식으로 읽지 않는다.
            // 새 도깨비의 별칭("조선, 참새를 올려다보는 눈")은 길어서 한 줄에 들도록 줄인다.
            NameLabel.enableAutoSizing = true;
            NameLabel.fontSizeMin = 36;
            NameLabel.fontSizeMax = NameSize;

            // 정성 칩은 가운데를 축으로 튄다. 숫자는 칩과 함께 커진다.
            CanvasGroup chip = Item("Jeongseong");
            _chipPivot = DesignUI.Rect("Pill", (RectTransform)chip.transform, ChipRect.x, ChipRect.y, ChipRect.width,
                ChipRect.height);
            _chipPivot.pivot = new Vector2(.5f, .5f);
            _chipPivot.anchoredPosition = new Vector2(ChipRect.center.x, -ChipRect.center.y);
            JeongseongChip = Stretch("Chip", _chipPivot, art ? art.JeongseongChip : null, ChipFallback);
            const float amountWidth = 200;
            AmountLabel = DesignUI.Text("Amount", _chipPivot, bodyFont, "", AmountSize, AmountInk,
                AmountRight - ChipRect.x - amountWidth / 2, AmountBaseline - ChipRect.y, amountWidth);
            AmountLabel.alignment = TextAlignmentOptions.BaselineRight;
            AmountLabel.fontWeight = FontWeight.SemiBold;
            bool noticeFont = art && art.NoticeFont;
            GainLabel = JeongseongGainFloat.Create((RectTransform)chip.transform, noticeFont ? art.NoticeFont : bodyFont,
                noticeFont ? art.NoticeOutline : null, "", GainLeft, GainBaseline, true);

            CanvasGroup note = Item("Note");
            NoteLabel = DesignUI.Text("Label", (RectTransform)note.transform, bodyFont, GachaDataBuilder.RevealNote, NoteSize,
                Color.white, NoteCenter, NoteBaseline, 900);
            NoteLabel.fontWeight = FontWeight.Regular;

            Hint = DesignUI.Text("Hint", _frame, bodyFont, GachaDataBuilder.RevealTapHint, HintSize, Color.white, HintCenter,
                HintBaseline, 900);
            Hint.fontWeight = FontWeight.Regular;
            Hint.characterSpacing = Tracking;

            // 누르는 자리는 화면 전체이고, 닫기 버튼만 그 위에 둔다.
            Image tap = UIFactory.Image("Tap", _root, new Color(0, 0, 0, 0), Vector2.zero, Vector2.one);
            tap.raycastTarget = true;   // 투명해도 누르기는 받는다(UIFactory.Image는 끈다)
            TapButton = tap.gameObject.AddComponent<Button>();
            TapButton.targetGraphic = tap;
            TapButton.transition = Selectable.Transition.None;
            TapButton.navigation = new Navigation { mode = Navigation.Mode.None };
            TapButton.onClick.AddListener(Tap);

            _front = DesignFrame("Front");
            CanvasGroup purify = Item("Purify", _front);
            Image purifyImage = DesignUI.Fill("Purify", (RectTransform)purify.transform, art ? art.PurifyButton : null,
                PurifyFallback, PurifyRect.x, PurifyRect.y, PurifyRect.width, PurifyRect.height);
            PurifyButton = DesignUI.Button(purifyImage, () =>
            {
                if (Data != null && !Data.Duplicate) PurifyClicked?.Invoke(Data.RelicId);
            });
            PurifyButton.navigation = new Navigation { mode = Navigation.Mode.None };
            bool purifyArt = art && art.PurifyFont;
            TMP_Text purifyLabel = DesignUI.Text("Label", purifyImage.rectTransform, purifyArt ? art.PurifyFont : nameFont,
                GachaDataBuilder.PurifyLabel, PurifyTextSize, Color.white, PurifyRect.width / 2,
                PurifyTextBaseline - PurifyRect.y, PurifyRect.width - 40);
            // 외곽선 재질은 정화 버튼 글꼴의 것이라 그 글꼴일 때만 쓴다.
            if (purifyArt && art.PurifyOutline) purifyLabel.fontSharedMaterial = art.PurifyOutline;

            CanvasGroup close = Item("Close", _front);
            Image closeImage = DesignUI.Fill("Close", (RectTransform)close.transform, art ? art.CloseButton : null,
                CloseFallback, CloseRect.x, CloseRect.y, CloseRect.width, CloseRect.height);
            CloseButton = DesignUI.Button(closeImage, () => CloseClicked?.Invoke());
            CloseButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(CloseButton, SoundEffect.UiBack);
            TMP_Text closeLabel = DesignUI.Text("Label", closeImage.rectTransform, nameFont, GachaDataBuilder.CloseLabel,
                CloseTextSize, Color.white, CloseTextCenter - CloseRect.x, CloseTextBaseline - CloseRect.y, CloseRect.width);
            closeLabel.characterSpacing = Tracking;
            _items = new[] { era, name, chip, note, purify, close };

            _flash = UIFactory.Image("Flash", _root, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one);
            _flash.raycastTarget = false;

            Current = Stage.Hidden;
            _root.gameObject.SetActive(false);
        }

        /// <summary>닫힌 상자를 띄우고 누르기를 기다린다. 이미 떠 있으면 처음부터 다시 한다.</summary>
        /// <param name="data">이미 받은 결과(닫혀 있던 사이에 온 결과). 아직 없으면 null이고 <see cref="SetOutcome"/>으로 준다.</param>
        public void Begin(GachaRevealData data = null)
        {
            ClearParticles();
            Data = data;
            _openWhenReady = false;
            _openingBurst = false;
            _resultBurst = false;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Enter(Stage.Waiting);
        }

        /// <summary>결과가 왔다. 그 전에 눌러 두었으면 바로 연다.</summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void SetOutcome(GachaRevealData data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            if (Current == Stage.Result)
            {
                Show(Data);
                Apply();
            }
            else if (Current == Stage.Waiting && _openWhenReady) Enter(Stage.Opening);
        }

        /// <summary>화면을 누른 것과 같다. 기다리는 중이면 열고, 여는 중이면 결과로 건너뛰고, 결과면 남은 등장을 끝낸다.</summary>
        public void Tap()
        {
            switch (Current)
            {
                case Stage.Waiting:
                    if (Data != null) Enter(Stage.Opening);
                    else
                    {
                        _openWhenReady = true;
                        Apply();   // 「터치하세요」를 바로 거둔다
                    }
                    break;
                case Stage.Opening:
                    Enter(Stage.Result);
                    break;
                case Stage.Result:
                    if (_time < ResultEnd) _time = ResultEnd;
                    Apply();
                    break;
            }
        }

        /// <summary>연출을 감춘다.</summary>
        public void Hide()
        {
            ClearParticles();
            Current = Stage.Hidden;
            Data = null;
            _openWhenReady = false;
            if (_root) _root.gameObject.SetActive(false);
        }

        /// <summary>시간을 흘린다. 화면에 맞춰 줄이고, 여는 단계가 끝나면 결과로 넘어간다.</summary>
        /// <param name="deltaTime">지난 프레임에서 흐른 시간(초). 멈췄다 돌아온 프레임이 한꺼번에 건너뛰지 않게 0.1초로 자른다.</param>
        public void Tick(float deltaTime)
        {
            if (Current == Stage.Hidden || !_root) return;
            float dt = Mathf.Clamp(deltaTime, 0, .1f);
            _time += dt;
            if (Current == Stage.Waiting && RattleStarts(_time - dt, _time)) SoundManager.Play(SoundEffect.GachaShake);
            if (Current == Stage.Opening && _time >= OpeningLength) Enter(Stage.Result);
            Relayout();
            Apply();
            StepParticles(dt);
        }

        /// <summary>시안 틀을 화면 크기에 맞춰 줄인다. 시안 전체가 들어오도록 가로·세로 가운데 작은 배율을 쓴다.</summary>
        public void Relayout()
        {
            if (!_root) return;
            Vector2 size = _root.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(size.x / DesignWidth, size.y / DesignHeight) : 1;
            var vector = new Vector3(scale, scale, 1);
            if (_frame.localScale != vector) _frame.localScale = vector;
            if (_front.localScale != vector) _front.localScale = vector;
        }

        /// <summary>화면 오브젝트를 없앤다.</summary>
        public void Destroy()
        {
            _particles.Clear();
            _pool.Clear();
            if (_root) UnityEngine.Object.Destroy(_root.gameObject);
        }

        /// <summary>
        /// 기다리는 상자가 (from, to] 사이에 크게 덜컹이기 시작하는지. 덜컹임은 등장이 끝난 순간부터 <see cref="RattleEvery"/>초마다 시작한다.
        /// 덜컹임(0.5초, 반 주기 5번)과 흔들림 소리(0.5초, 탁탁 4번)의 길이가 같아 시작에 맞추면 끝까지 맞는다.
        /// </summary>
        /// <param name="from">지난 프레임의 기다림 시간(초).</param>
        /// <param name="to">이번 프레임의 기다림 시간(초).</param>
        internal static bool RattleStarts(float from, float to)
        {
            if (to < WaitingIntro || to <= from) return false;
            if (from < WaitingIntro) return true;
            return Mathf.FloorToInt((to - WaitingIntro) / RattleEvery) > Mathf.FloorToInt((from - WaitingIntro) / RattleEvery);
        }

        private void Enter(Stage stage)
        {
            Current = stage;
            _time = 0;
            if (stage == Stage.Opening) SoundManager.Play(SoundEffect.GachaStart);
            // 상자가 벌어지는 순간 쿵 한 번 떤다(설정의 진동이 꺼져 있으면 떨지 않는다).
            if (stage == Stage.Opening) Haptics.Play(HapticPattern.Heavy);
            if (stage == Stage.Result) SoundManager.Play(SoundEffect.GachaReveal);
            if (stage == Stage.Result && Data != null) Show(Data);
            if (stage == Stage.Result && !_resultBurst)
            {
                _resultBurst = true;
                Burst(PortraitStart, 18, false);
            }
            Apply();
        }

        private void Show(GachaRevealData data)
        {
            WorkbenchHomeArt.Portrait relic = default;
            // 작업대에서 보이는 모습 그대로 그린다(작업대 상세와 같은 칠하기). 새 도깨비는 정화하기 전이라 틈을 메운 검은 실루엣과
            // 뒤의 흰 빛이다. 이미 가진 도깨비도 최초 정화 중이면 그 공개 단계의 모습(실루엣·흑백·원래 색)이고, 최초 정화를 마쳤으면
            // 원래 색이다(data.Look). 작업대 그림이 없는 도깨비는 공통 실루엣으로 둔다.
            bool fresh = !data.Duplicate;
            bool drawn = _art && _art.TryGetPortrait(data.RelicId, out relic);
            DokkaebiLook look = drawn ? data.Look : DokkaebiLook.Color;
            Sprite portrait = drawn ? relic.SpriteFor(look == DokkaebiLook.Silhouette ? RevealLevel.Silhouette : RevealLevel.Named)
                : _art ? _art.Silhouette : null;
            Material grayscale = _art ? _art.Grayscale : null;
            Portrait.sprite = portrait;
            Portrait.material = portrait && look == DokkaebiLook.Form ? grayscale : null;
            Portrait.color = !portrait ? SilhouetteFallback
                : look == DokkaebiLook.Silhouette ? Color.black
                : look == DokkaebiLook.Form && !grayscale ? FormFallback
                : Color.white;
            Rect portraitRect = !fresh ? PortraitRect : drawn ? NewPortraitRect : NewSilhouetteRect;
            _portraitPivot.sizeDelta = portraitRect.size;
            _portraitTarget = portraitRect.center;

            // 그림이 틀 안에 비율을 지켜 들어간 크기. 빛과 N 딱지는 이 크기에 맞춘다.
            Vector2 shown = portraitRect.size;
            float scale = 1;
            if (portrait && portrait.rect.width > 0 && portrait.rect.height > 0)
            {
                scale = Mathf.Min(shown.x / portrait.rect.width, shown.y / portrait.rect.height);
                shown = portrait.rect.size * scale;
            }
            bool glow = look == DokkaebiLook.Silhouette && relic.glow;
            PortraitGlow.gameObject.SetActive(glow);
            if (glow)
            {
                // 빛 그림은 원본보다 사방이 GlowMargin(원본 px)만큼 크다. 같은 배율로 키워 윤곽을 맞춘다(작업대 상세와 같다).
                PortraitGlow.sprite = relic.glow;
                PortraitGlow.rectTransform.sizeDelta = shown + Vector2.one * (WorkbenchHomeArt.GlowMargin * 2 * scale);
                PortraitGlow.color = new Color(1, 1, 1, WorkbenchDetailView.GlowAlpha);
            }
            _badgePivot.gameObject.SetActive(fresh);
            Vector2 corner = (portraitRect.size - shown) / 2;
            _badgePivot.anchoredPosition = new Vector2(corner.x + shown.x * BadgeAt.x, -(corner.y + shown.y * BadgeAt.y));
            _order = fresh ? NewOrder : DuplicateOrder;
            _shifts = fresh ? NewShifts : NoShift;
            SetCenter(_titlePivot, TitleCenter, TitleBaseline + (fresh ? NewShift : 0));

            // 작업대 칩을 그대로 쓴다. 그림이 없으면 작업대와 같은 시대 색, 모르는 시대면 작업대처럼 회색.
            Sprite chip = data.Known && _art ? _art.EraChipOf(data.EraName) : null;
            int era = WorkbenchHomeView.EraIndexOf(data.EraName);
            EraChip.sprite = chip;
            EraChip.color = chip ? Color.white : era >= 0 ? WorkbenchDetailView.EraChipFallback[era] : CloseFallback;
            EraChip.gameObject.SetActive(data.EraName.Length > 0);
            EraLabel.text = data.EraName;
            NameLabel.text = data.Name;

            // 가진 정성을 모르면 칩을 그리지 않는다. 받은 만큼은 그래도 떠오른다.
            _chipPivot.gameObject.SetActive(data.Balance.HasValue);
            _chipPivot.localScale = Vector3.one;
            AmountLabel.text = data.Balance is { } range ? ProfileBar.FormatJeongseong(range.From) : "";
            GainLabel.text = data.GainedText;
            GainLabel.gameObject.SetActive(false);
        }

        // 단계와 그 단계의 시간으로 모든 것의 자리·크기·투명도를 정한다.
        private void Apply()
        {
            float t = _time;
            bool waiting = Current == Stage.Waiting, opening = Current == Stage.Opening, result = Current == Stage.Result;

            _dimLevel = waiting ? MaxDim * Mathf.Lerp(DimStart, 1, Smooth(t / .25f)) : MaxDim;
            SetAlpha(_dim, BlendAlpha(_dimLevel));
            float flash = opening ? FlashPeak * Smooth((t - FlashStart) / (OpeningLength - FlashStart))
                : result ? FlashPeak * (1 - Smooth(t / FlashFade)) : 0;
            SetAlpha(_flash, flash);

            // 닫힌 상자: 등장한 뒤 바닥 꼭짓점을 축으로 흔들리고, 가끔 크게 덜컹인다. 결과를 기다리며 눌렀으면 계속 떤다.
            bool closed = waiting || (opening && t < SplitAt);
            _crystalPivot.gameObject.SetActive(closed);
            if (closed)
            {
                float angle = 0, lift = 0, sx = 1, sy = 1, alpha = 1;
                if (waiting)
                {
                    float intro = Mathf.Clamp01(t / WaitingIntro);
                    float scale = Mathf.LerpUnclamped(.6f, 1, EaseOutBack(intro));
                    sx = sy = scale;
                    alpha = Mathf.Clamp01(t / .2f);
                    if (t > WaitingIntro)
                    {
                        float sway = t - WaitingIntro;
                        angle = SwayAngle * Mathf.Sin(sway * Mathf.PI * 2 / SwayPeriod);
                        float rattle = sway % RattleEvery;
                        if (rattle < RattleLength)
                        {
                            float k = 1 - rattle / RattleLength;
                            angle += RattleAngle * Mathf.Sin(rattle / RattleLength * Mathf.PI * RattleWaves) * k;
                            lift = RattleLift * Mathf.Sin(Mathf.PI * rattle / RattleLength);
                        }
                        if (_openWhenReady) angle += EagerAngle * Mathf.Sin(t * Mathf.PI * EagerWaves);
                    }
                }
                else
                {
                    // 열리기 직전에 살짝 눌렸다 편다.
                    float squash = .07f * Mathf.Sin(Mathf.PI * t / SplitAt);
                    sx = 1 + squash;
                    sy = 1 - squash;
                }
                _crystalPivot.anchoredPosition = new Vector2(CrystalRect.center.x, -(CrystalRect.yMax - lift));
                _crystalPivot.localEulerAngles = new Vector3(0, 0, angle);
                _crystalPivot.localScale = new Vector3(sx, sy, 1);
                SetAlpha(Crystal, alpha);
            }

            // 열린 상자: 위 조각은 올라가고 아래 조각은 내려가며 실루엣이 커진다. 번쩍일 때 흐려진다.
            bool split = opening && t >= SplitAt;
            CrystalTop.transform.parent.gameObject.SetActive(split);
            CrystalBottom.transform.parent.gameObject.SetActive(split);
            _silhouettePivot.gameObject.SetActive(split);
            if (split)
            {
                float open = EaseOutBack(Mathf.Clamp01((t - SplitAt) / .5f));
                float fade = 1 - Smooth((t - FlashStart) / (OpeningLength - FlashStart));
                SetTop((RectTransform)CrystalTop.transform.parent, Mathf.LerpUnclamped(TopClosedY, TopRect.y, open));
                SetTop((RectTransform)CrystalBottom.transform.parent, Mathf.LerpUnclamped(BottomClosedY, BottomRect.y, open));
                SetAlpha(CrystalTop, fade);
                SetAlpha(CrystalBottom, fade);
                float rise = EaseOutBack(Mathf.Clamp01((t - SplitAt) / .55f));
                float y = Mathf.LerpUnclamped(SilhouetteClosedCenterY, SilhouetteRect.center.y, rise)
                          + 8 * Mathf.Sin((t - SplitAt) * Mathf.PI * 2);
                SetCenter(_silhouettePivot, SilhouetteRect.center.x, y);
                float size = Mathf.LerpUnclamped(.8f, 1, rise);
                _silhouettePivot.localScale = new Vector3(size, size, 1);
                if (!_openingBurst)
                {
                    _openingBurst = true;
                    Burst(OpeningCenter, 30, true);
                }
            }

            // 결과: 실루엣 자리에서 초상이 튀어 올라 시안 자리에 앉는다.
            _portraitPivot.gameObject.SetActive(result);
            Vector2 portraitCenter = PortraitRect.center;
            if (result)
            {
                float pop = EaseOutBack(Mathf.Clamp01(t / .55f));
                portraitCenter = Vector2.LerpUnclamped(PortraitStart, _portraitTarget, pop);
                if (t > .6f) portraitCenter.y += 6 * Mathf.Sin((t - .6f) * Mathf.PI * 2 / 2.2f);
                SetCenter(_portraitPivot, portraitCenter.x, portraitCenter.y);
                float size = Mathf.LerpUnclamped(.75f, 1, pop);
                _portraitPivot.localScale = new Vector3(size, size, 1);
                // N 딱지: 실루엣이 앉을 즈음 기울어진 채 튀어나와 바로 선다.
                float badge = Mathf.Clamp01((t - BadgeStart) / BadgePop);
                float badgeSize = EaseOutBack(badge);
                _badgePivot.localScale = new Vector3(badgeSize, badgeSize, 1);
                _badgePivot.localEulerAngles = new Vector3(0, 0, 20 * (1 - badge));
            }

            // 빛과 빛살: 기다리는 동안은 은은하게, 열릴 때 크게 번지고, 결과에서는 초상 뒤에 조금 남는다.
            Vector2 lightCenter;
            float glowAlpha, glowSize, raysAlpha, raysSize = 1500;
            if (waiting)
            {
                lightCenter = new Vector2(540, 1158);
                glowAlpha = (.22f + .08f * Mathf.Sin(t * Mathf.PI * 2 / 1.6f)) * Smooth(t / WaitingIntro);
                glowSize = 900;
                raysAlpha = 0;
            }
            else if (opening)
            {
                lightCenter = OpeningCenter;
                float k = Smooth((t - SplitAt) / .25f);
                glowAlpha = Mathf.Lerp(.3f, .95f, k);
                glowSize = Mathf.Lerp(500, 1150, Smooth((t - SplitAt) / .5f));
                raysAlpha = .55f * Smooth((t - SplitAt) / .35f);
            }
            else
            {
                lightCenter = portraitCenter;
                glowAlpha = Mathf.Lerp(.95f, .45f, Smooth(t / .8f));
                glowSize = 820;
                raysAlpha = Mathf.Lerp(.55f, .28f, Smooth(t / 1f));
                raysSize = 1350;
            }
            SetCenter((RectTransform)_glow.transform, lightCenter.x, lightCenter.y);
            ((RectTransform)_glow.transform).sizeDelta = new Vector2(glowSize, glowSize);
            SetAlpha(_glow, glowAlpha);
            SetCenter((RectTransform)_rays.transform, lightCenter.x, lightCenter.y);
            ((RectTransform)_rays.transform).sizeDelta = new Vector2(raysSize, raysSize);
            _rays.transform.localEulerAngles = new Vector3(0, 0, -(opening ? 25 * t : 12 * t));
            SetAlpha(_rays, raysAlpha);

            // 반짝이: 상자나 초상 둘레에서 번갈아 반짝인다.
            for (int i = 0; i < _twinkles.Length; i++)
            {
                float phase = (t / 1.4f + i * .37f) % 1f;
                float pulse = Mathf.Pow(Mathf.Max(0, Mathf.Sin(phase * Mathf.PI * 2)), 3);
                float angle = i * 1.9f + .6f;
                float radius = waiting ? 380 : 300;
                Vector2 around = (waiting ? new Vector2(540, 1158) : lightCenter) +
                                 new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                SetCenter((RectTransform)_twinkles[i].transform, around.x, around.y);
                _twinkles[i].transform.localScale = Vector3.one * (.4f + .8f * pulse);
                SetAlpha(_twinkles[i], opening ? 0 : pulse * (waiting ? Smooth(t / WaitingIntro) : 1));
            }

            // 글자: 제목은 커지며 한 글자씩 나타나고, 나머지는 차례로 떠오른다.
            _titlePivot.gameObject.SetActive(result);
            if (result)
            {
                float k = Mathf.Clamp01((t - .15f) / .4f);
                float scale = Mathf.LerpUnclamped(.5f, 1, EaseOutBack(k));
                _titlePivot.localScale = new Vector3(scale, scale, 1);
                SetAlpha(Title, Mathf.Clamp01((t - .15f) / .15f));
                int letters = GachaDataBuilder.RevealTitle.Length;
                Title.maxVisibleCharacters = Mathf.CeilToInt(letters * Mathf.Clamp01((t - .15f) / .35f));
            }
            for (int i = 0; i < _items.Length; i++)
            {
                CanvasGroup item = _items[i];
                int order = _order[i];
                bool shown = result && order >= 0;
                item.gameObject.SetActive(shown);
                if (!shown) continue;
                float k = Smooth((t - (.35f + order * .07f)) / .25f);
                item.alpha = k;
                item.interactable = k >= 1;
                item.blocksRaycasts = k > 0;
                ((RectTransform)item.transform).anchoredPosition = new Vector2(0, -(_shifts[i] + (1 - k) * 28));
            }
            if (result && Data != null) ApplyJeongseong(t);

            // 안내: 기다리는 동안 「터치하세요」, 여는 동안 「터치하면 바로 넘어가요」이고 천천히 숨 쉰다.
            // 결과가 오기 전에 이미 눌렀으면(열기로만 해 둠) 더 누를 일이 없어 거둔다. 결과에서도 거둔다.
            bool hint = opening || waiting && !_openWhenReady;
            Hint.gameObject.SetActive(hint);
            if (hint)
            {
                string text = opening ? GachaDataBuilder.RevealHint : GachaDataBuilder.RevealTapHint;
                if (Hint.text != text) Hint.text = text;
                float shown = waiting ? Smooth((t - .6f) / .3f) : 1;
                SetAlpha(Hint, shown * (.8f + .2f * Mathf.Sin(t * Mathf.PI * 2 / 1.6f)));
            }
        }

        private static Vector2 PortraitStart => SilhouetteRect.center;

        // 가진 정성: 작업대 정화 성공의 가진 정성 알약과 같게 처음에는 빠르게, 끝에 가까울수록 천천히 세고 다 세면 칩이 한 번 튄다.
        // 받은 만큼은 "+N"이 칩 옆에서 떠올라 사라진다.
        private void ApplyJeongseong(float t)
        {
            if (Data.Balance is { } range && _chipPivot.gameObject.activeSelf)
            {
                float count = Mathf.Clamp01((t - CountStart) / CountLength);
                float eased = 1 - Mathf.Pow(1 - count, 3);
                int amount = Mathf.RoundToInt(Mathf.Lerp(range.From, range.To, eased));
                string text = ProfileBar.FormatJeongseong(amount);
                if (AmountLabel.text != text) AmountLabel.text = text;
                float punch = Mathf.Clamp01((t - CountStart - CountLength) / PunchLength);
                float scale = 1 + Punch * Mathf.Sin(Mathf.PI * punch);
                _chipPivot.localScale = new Vector3(scale, scale, 1);
            }

            JeongseongGainFloat.Apply(GainLabel, t - CountStart, GainBaseline);
        }

        // 빛 조각: 한 점에서 위쪽으로 많이 퍼져 튀고 중력으로 떨어지며 사라진다.
        private void Burst(Vector2 from, int count, bool shards)
        {
            for (int i = 0; i < count; i++)
            {
                bool shard = shards && i % 3 != 0;
                float angle = i % 4 == 0 ? Range(0, Mathf.PI * 2) : Range(-Mathf.PI * .9f, -Mathf.PI * .1f);
                float speed = Range(450, 1150);
                Image image = _pool.Count > 0 ? _pool.Pop() : CenteredImage("Particle", _particleLayer, null, Color.white, 1);
                image.gameObject.SetActive(true);
                image.sprite = shard ? GachaRevealTextures.Shard : GachaRevealTextures.Sparkle;
                float size = shard ? Range(16, 30) : Range(30, 60);
                ((RectTransform)image.transform).sizeDelta = new Vector2(size, shard ? size * 1.4f : size);
                image.color = ParticleColors[_random.Next(ParticleColors.Length)];
                _particles.Add(new Particle
                {
                    Image = image,
                    Position = from + new Vector2(Range(-60, 60), Range(-40, 40)),
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Spin = Range(-360, 360),
                    Life = Range(.8f, 1.4f)
                });
            }
        }

        private void StepParticles(float dt)
        {
            const float gravity = 1400;
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Life || !p.Image)
                {
                    if (p.Image)
                    {
                        p.Image.gameObject.SetActive(false);
                        _pool.Push(p.Image);
                    }
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Velocity.y += gravity * dt;
                p.Velocity *= 1 - .8f * dt;
                p.Position += p.Velocity * dt;
                p.Rotation += p.Spin * dt;
                SetCenter((RectTransform)p.Image.transform, p.Position.x, p.Position.y);
                p.Image.transform.localEulerAngles = new Vector3(0, 0, p.Rotation);
                SetAlpha(p.Image, 1 - Smooth((p.Age / p.Life - .6f) / .4f));
            }
        }

        private void ClearParticles()
        {
            foreach (Particle p in _particles)
            {
                if (!p.Image) continue;
                p.Image.gameObject.SetActive(false);
                _pool.Push(p.Image);
            }
            _particles.Clear();
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private RectTransform DesignFrame(string name)
        {
            RectTransform frame = UIFactory.Rect(name, _root, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            frame.pivot = new Vector2(.5f, .5f);
            frame.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            frame.anchoredPosition = Vector2.zero;
            return frame;
        }

        // 시안 사각형에 놓되 회전·크기의 축(pivot)을 정한다.
        private RectTransform Pivot(string name, Rect rect, Vector2 pivot)
        {
            RectTransform transform = DesignUI.Rect(name, _frame, rect.x, rect.y, rect.width, rect.height);
            transform.pivot = pivot;
            transform.anchoredPosition = new Vector2(rect.x + rect.width * pivot.x, -(rect.y + rect.height * (1 - pivot.y)));
            return transform;
        }

        private CanvasGroup Item(string name, RectTransform parent = null)
        {
            RectTransform rect = DesignUI.Rect(name, parent ? parent : _frame, 0, 0, DesignWidth, DesignHeight);
            return rect.gameObject.AddComponent<CanvasGroup>();
        }

        private static Image Stretch(string name, RectTransform parent, Sprite sprite, Color fallback)
        {
            Image image = UIFactory.Image(name, parent, sprite ? Color.white : fallback, Vector2.zero, Vector2.one);
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Image CenteredImage(string name, RectTransform parent, Sprite sprite, Color color, float size)
        {
            RectTransform rect = DesignUI.Rect(name, parent, 0, 0, size, size);
            rect.pivot = new Vector2(.5f, .5f);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(color.r, color.g, color.b, 0);
            image.raycastTarget = false;
            return image;
        }

        private static void SetCenter(RectTransform rect, float x, float y) => rect.anchoredPosition = new Vector2(x, -y);

        private static void SetTop(RectTransform rect, float y) => rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            if (Mathf.Approximately(color.a, alpha)) return;
            color.a = alpha;
            graphic.color = color;
        }

        /// <summary>
        /// 시안(포토샵, 감마 공간에서 섞음)의 검정 막 세기를 이 프로젝트에서 같은 어둡기로 보일 투명도로 바꾼다.
        /// 검정을 덮는 것은 (1 - 세기)를 곱하는 것과 같고, 섞기는 색 공간에서 일어나므로 Linear 프로젝트에서는 곱할 값을 선형으로 바꾼다
        /// (작업대의 잠긴 줄과 같은 방식). 셸의 바는 색(sRGB)에 (1 - 세기)를 곱해 이미 시안과 같게 어두워진다.
        /// </summary>
        internal static float BlendAlpha(float level) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 - Mathf.GammaToLinearSpace(1 - level) : level;

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3 - 2 * x);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            float u = x - 1;
            return 1 + c3 * u * u * u + c1 * u * u;
        }

        private sealed class Particle
        {
            public Image Image;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Rotation;
            public float Spin;
            public float Age;
            public float Life;
        }
    }
}
