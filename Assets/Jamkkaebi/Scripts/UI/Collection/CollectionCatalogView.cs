using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Collection
{
    /// <summary>
    /// Figma 시안(도감 탭)의 도감 화면입니다. 홈은 시대별로 유물 카드 3장과 건물 카드를 보이고, 유물 카드를 누르면
    /// 유물 상세(뒤집히는 카드, 유물 설명, 자료와 기록, 출처)를 엽니다. 시대 상세 화면은 없습니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>좌표는 시안(너비 1080) px이며 가운데 1080 띠(<see cref="DesignUI.Column"/>)에 그립니다.</item>
    /// <item>도감 탭은 셸 바 아래까지 그립니다(overlayBars). 위는 노치만큼 비키고, 내용 끝에는 하단 탭 줄 높이만큼 여백을 둡니다.</item>
    /// <item>잠긴 유물·건물은 틀은 그대로 두고 그림을 검은 실루엣으로, 이름을 "???"로 그립니다. 누르면 카드 위에 아직 획득하지 않았다는 문구가 떠올랐다 사라집니다(작업대 건물 강화의 꺼진 버튼 안내와 같은 모양).</item>
    /// <item>건물 카드는 상세가 없어 누르면 작업대의 건물 관리를 열어 달라고 요청합니다(<see cref="CollectionView.BuildingRequested"/>).</item>
    /// <item>도깨비 숨기기와 획득일은 그리지 않습니다.</item>
    /// </list>
    /// </remarks>
    public sealed class CollectionCatalogView : CollectionView
    {
        /// <summary>홈 바탕색(#ebeaea).</summary>
        public static readonly Color HomeBackground = new Color32(235, 234, 234, 255);
        /// <summary>유물 상세 바탕색(#4a4646).</summary>
        public static readonly Color DetailBackground = new Color32(74, 70, 70, 255);
        private static readonly Color Ink = new Color32(48, 48, 48, 255);         // #303030
        private static readonly Color Muted = new Color32(112, 105, 105, 255);    // #706969
        private static readonly Color RuleColor = new Color32(220, 216, 216, 255); // #dcd8d8
        private static readonly Color SourceInk = new Color32(106, 101, 101, 255); // #6a6565
        private static readonly Color Silhouette = Color.black;
        /// <summary>아직 해금하지 않은 유물·건물 카드의 틀(배경) 그림에 곱하는 색. 시대 색을 남긴 채 밝기 0.35로 어둡게 합니다.</summary>
        public static readonly Color LockedCardTint = new Color(.35f, .35f, .35f, 1);

        /// <summary>홈 위에 고정한 머리(제목·밑줄)의 높이. 그 아래부터 스크롤됩니다.</summary>
        public const float HeaderHeight = 261;
        /// <summary>홈의 안내 문구입니다.</summary>
        public const string IntroText = "같은 시대의 유물 3종을 모으면 건물을 획득할 수 있어요\n유물 카드를 클릭해 자세한 정보를 확인하세요";
        /// <summary>앞면일 때 카드 아래 안내입니다.</summary>
        public const string FrontHint = "카드를 뒤집어 상세 정보를 확인하세요";
        /// <summary>뒷면일 때 카드 아래 안내입니다.</summary>
        public const string BackHint = "카드를 터치하면 앞면을 볼 수 있어요";
        /// <summary>잠긴 유물·건물의 이름 자리입니다.</summary>
        public const string LockedName = "???";
        /// <summary>잠긴 유물 카드를 누르면 카드 위에 띄우는 문구입니다.</summary>
        public const string LockedRelicNotice = "아직 획득하지 않은 유물이에요.";
        /// <summary>잠긴 건물 카드를 누르면 카드 위에 띄우는 문구입니다.</summary>
        public const string LockedBuildingNotice = "아직 획득하지 않은 건물이에요.";
        // 떠오르는 문구: 작업대 건물 강화의 꺼진 버튼 안내와 같은 알약·시간·높이(WorkbenchDetailView.ShowNotice).
        private const float NoticeHeight = 96, NoticeTextSize = 34, NoticeGap = 12, NoticeRise = 40;
        private const float NoticeDuration = 1.2f, NoticeHoldRatio = .5f;
        private static readonly Color NoticeInk = new Color32(56, 56, 56, 255); // #383838

        // ---------- 홈 시안 수치(시안 y는 프레임 위 끝 기준, 스크롤 내용은 머리 높이를 뺀 값) ----------
        private const float IntroTop = 261, IntroLine = 42, IntroWidth = 648;
        private const float FirstSectionTop = 397;
        private const float ChipX = 322, ChipWidth = 437, ChipHeight = 104;
        private const float ChipTextCenterX = 322 + 117 + 197 / 2f, ChipTextCenterY = 24 + 51 / 2f;
        private const float EraDescriptionGap = 126, EraDescriptionLine = 35.8f, CardsGap = 33;
        private static readonly float[] CardLefts = { 45, 383.5f, 722 };
        private const float CardWidth = 314.5f, CardHeight = 390, CardShadow = 16;
        private const float CardNameCenterY = 347;
        // 유물·건물 이름: 자간 -2px. 긴 유물 이름은 시안처럼 35 대신 30으로 쓰고, 그래도 넘치면 폭에 맞춰 줄인다.
        private const float NameTracking = -2, CardNameSize = 35, CardNameLongSize = 30, CardNameMaxWidth = 265;
        private const float BuildingGap = 417, BuildingLeft = 45, BuildingWidth = 992, BuildingHeight = 390, BuildingShadow = 32;
        private const float BuildingNameCenterX = 541.5f, BuildingNameCenterY = 343;
        private const float SectionGap = 92, HomeBottomMargin = 71;

        // ---------- 상세 시안 수치 ----------
        private const float GradientHeight = 1080, GradientMix = .5f;
        private const float BackX = 40, BackY = 96, BackWidth = 100, BackHeight = 92;
        private const float DetailCardX = 180, DetailCardY = 281, DetailCardWidth = 721, DetailCardHeight = 890;
        // 앞면을 합친 그림이 없는 유물: 홈 카드를 이 배율로 키워 틀·그림·이름을 그린다(큰 틀 그림은 둘레 37px을 포함).
        private const float DetailScale = 2.289f, DetailCardShadow = 37;
        private const float FactsLeft = 59, FactsBottom = 755, FactsLine = 62, FactsWidth = 622;
        private const float SourceChipTop = 770, SourceChipWidth = 160, SourceChipHeight = 67, SourceTextLeft = 71;
        private const float HintCenterX = 539.5f, HintCenterY = 1240, HintLine = 62;
        private const float PanelLeft = 48, PanelTop = 1329, PanelGap = 58, PanelBodyTop = 178, PanelBodyLine = 67;
        private const float PanelSide = 79, PanelBodyWidth = 828, PanelTitleCenterY = 102, PanelBottomMargin = 75;
        private const float ReferencesGap = 49, ReferencesLine = 37, ReferencesWidth = 962, DetailBottomMargin = 62;
        private const float FlipSeconds = .12f;

        [Tooltip("카드·칩·건물 그림과 글꼴 묶음(Configuration/CollectionArt). Setup Collection Art 메뉴가 넣는다.")]
        [SerializeField] private CollectionArt _art;

        private readonly Dictionary<string, Button> _eraButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _relicButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _buildingButtons = new Dictionary<string, Button>();
        private readonly Dictionary<Color, Sprite> _gradients = new Dictionary<Color, Sprite>();
        private MirrorSceneRoot _root;
        private RectTransform _canvas;
        private Image _paper;
        private RectTransform _column;
        private CollectionViewData _data;
        private GameObject _back;
        private RectTransform _card;
        private Coroutine _flip;
        // 뒤집어 둔 유물. 같은 유물을 다시 그리면(기록 갱신) 보던 면을 지킨다.
        private string _backRelicId;
        // 잠긴 카드를 눌렀을 때 카드 위에 떠오르는 문구. 다시 그리면 카드와 함께 사라진다.
        private RectTransform _notice;
        private CanvasGroup _noticeGroup;
        private Vector2 _noticeStart;
        private float _noticeElapsed;

        public override IReadOnlyDictionary<string, Button> EraButtons => _eraButtons;
        public override IReadOnlyDictionary<string, Button> RelicButtons => _relicButtons;
        public override bool HasEraPage => false;
        public override bool ShowsSpiritVisibility => false;

        /// <summary>시대 ID로 현재 건물 카드 버튼을 찾습니다. 잠긴 건물은 interactable이 false입니다.</summary>
        public IReadOnlyDictionary<string, Button> BuildingButtons => _buildingButtons;
        /// <summary>유물 상세의 카드(누르면 뒤집힘)입니다. 상세가 아니거나 뒷면 자료가 없으면 null입니다.</summary>
        public Button CardButton { get; private set; }
        /// <summary>뒷면의 출처 버튼입니다. 출처 링크가 없으면 null입니다.</summary>
        public Button SourceButton { get; private set; }
        /// <summary>카드 아래 안내 문구입니다. 상세가 아니거나 뒷면 자료가 없으면 null입니다.</summary>
        public TMP_Text HintText { get; private set; }
        /// <summary>유물 상세 카드가 뒷면을 보이고 있으면 true입니다.</summary>
        public bool IsShowingBack => _back && _back.activeSelf;
        /// <summary>그림 묶음입니다. 없으면 색과 TMP 기본 글꼴로 그립니다(EditMode 검사).</summary>
        public CollectionArt Art => _art;

        /// <summary>떠 있는 문구입니다. 없으면 null입니다(검사용).</summary>
        internal string NoticeText => _notice ? _notice.GetComponentInChildren<TMP_Text>(true).text : null;

        /// <summary>출처 버튼이 주소를 여는 방법입니다. 검사가 바꿔 넣으며, null이면 <see cref="Application.OpenURL"/>입니다.</summary>
        internal Action<string> OpenUrl { get; set; }

        /// <summary>검사·설정 도구가 그림 묶음을 넣습니다. 이미 그린 화면은 다음 Render부터 따릅니다.</summary>
        public void SetArt(CollectionArt art) => _art = art;

        private CommonPopupArt Popup => _art ? _art.Popup : null;
        private TMP_FontAsset TitleFont => Popup ? Popup.TitleFont : null;
        private TMP_FontAsset NameFont => Popup ? Popup.NameFont : null;
        private TMP_FontAsset BodyFont => Popup ? Popup.BodyFont : null;
        private float TopInsetPx => _root && _canvas ? _root.TopInset * _canvas.rect.height : 0;
        private float BottomInsetPx => _root && _canvas ? _root.BottomInset * _canvas.rect.height : 0;

        /// <summary>탭 카메라에 그리는 캔버스와 바탕을 만듭니다. 페이지 내용은 Render가 짓습니다.</summary>
        public override void Initialize(MirrorSceneRoot root, Font font)
        {
            _root = root;
            var canvas = new GameObject("Collection UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = root ? root.sceneCamera : null;
            canvas.planeDistance = 5;
            // 셸의 바와 같은 배율로 그린다. 넓은 화면에서는 캔버스가 1080보다 넓어지므로 본문은 가운데 1080 띠에 둔다.
            ShellScaledCanvas.Attach(canvas);
            _canvas = (RectTransform)canvas.transform;
            _paper = UIFactory.Image("Paper", _canvas, HomeBackground, Vector2.zero, Vector2.one);
            if (root)
            {
                root.uiRaycasters = new[] { canvas.GetComponent<GraphicRaycaster>() };
                // 셸 바가 덮는 높이(노치·하단 탭 줄)가 바뀌면 그만큼 비켜 다시 그린다.
                root.InsetsChanged += OnInsetsChanged;
            }
            MirrorSceneRoot.SetLayer(_canvas, gameObject.layer);
        }

        private void Update() => AnimateNotice(Time.unscaledDeltaTime);

        /// <summary>
        /// 잠긴 카드를 눌렀다. 카드 위 가운데에 반투명 흰 알약 문구를 띄운다. 떠오르며 사라지고, 다시 누르면 앞의 것을 지우고 새로 띄운다.
        /// 스크롤 내용에 붙여 카드와 함께 움직인다.
        /// </summary>
        private void ShowLockedNotice(RectTransform card, string message)
        {
            if (!card || !card.parent) return;
            RemoveNotice();
            var parent = (RectTransform)card.parent;
            Image box = DesignUI.Fill("Locked Notice", parent, WorkbenchUI.PillSprite, Color.white, 0, 0, 10, NoticeHeight);
            box.color = new Color(1, 1, 1, .85f);
            if (WorkbenchUI.PillSprite)
            {
                box.type = Image.Type.Sliced;
                // 알약 그림의 둥근 테두리를 높이의 절반까지 키워 양 끝이 반원인 캡슐로 만든다.
                box.pixelsPerUnitMultiplier = WorkbenchUI.PillSprite.border.x / (NoticeHeight / 2);
            }
            box.raycastTarget = false;
            _notice = box.rectTransform;

            RectTransform textRect = UIFactory.Rect("Text", _notice, Vector2.zero, Vector2.one);
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (BodyFont) text.font = BodyFont;
            text.text = message;
            text.fontSize = NoticeTextSize;
            text.fontWeight = FontWeight.Bold;
            text.color = NoticeInk;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;

            // 글자 너비에 맞추고, 1080 띠 밖으로 나가지 않게 가운데를 옮긴다. 카드 윗변에서 조금 띄운 곳이 아래 끝이다.
            float width = Mathf.Clamp(text.GetPreferredValues(message).x + 80, 300, DesignUI.Width - 40);
            float cardCenter = card.anchoredPosition.x + card.rect.width / 2;
            float center = Mathf.Clamp(cardCenter, 20 + width / 2, DesignUI.Width - 20 - width / 2);
            _notice.pivot = new Vector2(.5f, 0);
            _notice.sizeDelta = new Vector2(width, NoticeHeight);
            _noticeStart = new Vector2(center, card.anchoredPosition.y + NoticeGap);
            _notice.anchoredPosition = _noticeStart;
            _notice.SetAsLastSibling();

            _noticeGroup = _notice.gameObject.AddComponent<CanvasGroup>();
            _noticeGroup.blocksRaycasts = false;
            _noticeElapsed = 0;
            MirrorSceneRoot.SetLayer(_notice, gameObject.layer);
        }

        /// <summary>떠오르는 문구: 처음에 빠르게 떠오르다 느려지고, 시간의 절반이 지나면 서서히 투명해진다.</summary>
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
            _notice.anchoredPosition = _noticeStart + new Vector2(0, NoticeRise * eased);
            _noticeGroup.alpha = t < NoticeHoldRatio ? 1 : 1 - (t - NoticeHoldRatio) / (1 - NoticeHoldRatio);
        }

        private void RemoveNotice()
        {
            if (!_notice) return;
            _notice.gameObject.SetActive(false);
            Release(_notice.gameObject);
            _notice = null;
        }

        /// <summary>지난 페이지를 지우고 홈이나 유물 상세를 새로 짓습니다. 시대 상세(Era)는 홈으로 그립니다.</summary>
        public override void Render(CollectionViewData data, float scrollPosition)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!_canvas) throw new InvalidOperationException("Initialize를 먼저 불러야 합니다.");
            _data = data;
            if (Scroll) Scroll.StopMovement();
            StopFlip();
            if (_column)
            {
                // Destroy는 프레임 끝에 지우므로 먼저 숨겨 지난 버튼이 입력을 받지 않게 한다.
                _column.gameObject.SetActive(false);
                Release(_column.gameObject);
            }
            _eraButtons.Clear();
            _relicButtons.Clear();
            _buildingButtons.Clear();
            Scroll = null;
            BackButton = null;
            CardButton = null;
            SourceButton = null;
            HintText = null;
            _back = null;
            _card = null;

            _column = DesignUI.Column("Column", _canvas);
            CollectionRelicDefinition relic = data.Page == CollectionPage.Relic && data.IsRestored(data.SelectedRelicId)
                ? data.Catalog.FindRelic(data.SelectedRelicId) : null;
            if (relic != null) BuildDetail(relic);
            else BuildHome();
            if (relic == null || relic.Id != _backRelicId) _backRelicId = null;

            MirrorSceneRoot.SetLayer(_canvas, gameObject.layer);
            Canvas.ForceUpdateCanvases();
            if (Scroll) Scroll.verticalNormalizedPosition = Mathf.Clamp01(scrollPosition);
        }

        /// <summary>노치·하단 탭 높이가 바뀌면 보던 페이지와 스크롤 위치를 지키며 다시 짓습니다.</summary>
        private void OnInsetsChanged()
        {
            if (_data != null && _canvas) Render(_data, ScrollPosition);
        }

        private void OnDestroy()
        {
            if (_root) _root.InsetsChanged -= OnInsetsChanged;
            foreach (Sprite sprite in _gradients.Values)
            {
                if (!sprite) continue;
                Release(sprite.texture);
                Release(sprite);
            }
            _gradients.Clear();
        }

        /// <summary>플레이 중이면 프레임 끝에, 아니면(EditMode 검사) 바로 지웁니다.</summary>
        private static void Release(UnityEngine.Object target)
        {
            if (!target) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        // ---------- 홈 ----------

        /// <summary>고정 머리(제목·밑줄)와, 그 아래에서 스크롤되는 안내 문구·시대 섹션을 짓습니다.</summary>
        private void BuildHome()
        {
            _paper.color = HomeBackground;
            float top = TopInsetPx;
            RectTransform header = DesignUI.Rect("Header", _column, 0, top, DesignUI.Width, HeaderHeight);
            Label("Title", header, TitleFont, "도감", 80, Ink, 60, 130.5f, 500, TextAlignmentOptions.Left);
            DesignUI.Fill("Rule", header, null, RuleColor, 55, 202, 971, 5);

            RectTransform content = MakeScroll(top + HeaderHeight);
            // 아래 좌표는 시안 y에서 머리 높이를 뺀 값이다.
            Paragraph("Intro", content, BodyFont, IntroText, 30, Muted, 540 - IntroWidth / 2, IntroTop - HeaderHeight,
                IntroWidth, IntroLine, TextAlignmentOptions.Center);

            float y = FirstSectionTop - HeaderHeight;
            IReadOnlyList<CollectionEraDefinition> eras = _data.Catalog.Eras;
            for (int i = 0; i < eras.Count; i++)
            {
                y = BuildSection(content, eras[i], y);
                if (i < eras.Count - 1) y += SectionGap;
            }
            SetContentHeight(content, y + HomeBottomMargin);
        }

        /// <summary>시대 칩·설명·유물 카드 3장·건물 카드를 짓습니다.</summary>
        /// <returns>건물 카드 아래 끝(스크롤 내용 좌표).</returns>
        private float BuildSection(RectTransform content, CollectionEraDefinition era, float top)
        {
            CollectionArt.EraArt look = _art ? _art.FindEra(era.Id) : null;
            Color stroke = look != null ? look.detailTint : Muted;
            Image chip = DesignUI.Fill($"Era {era.Id}", content, look?.chip, stroke, ChipX, top, ChipWidth, ChipHeight);
            TMP_Text chipText = Label("Name", chip.rectTransform, NameFont, era.Name + " 시대", 50, Color.white,
                ChipTextCenterX - ChipX, ChipTextCenterY, ChipWidth, TextAlignmentOptions.Center);
            if (look != null && look.chipOutline) chipText.fontSharedMaterial = look.chipOutline;

            TMP_Text description = Paragraph("Description", content, BodyFont, era.Description, 30, Muted, 40,
                top + EraDescriptionGap, DesignUI.Width - 80, EraDescriptionLine, TextAlignmentOptions.Center);
            float cardsTop = top + EraDescriptionGap + description.rectTransform.rect.height + CardsGap;

            int column = 0;
            foreach (CollectionRelicDefinition relic in _data.Catalog.Relics)
            {
                if (relic.EraId != era.Id || column >= CardLefts.Length) continue;
                BuildRelicCard(content, relic, look, CardLefts[column], cardsTop);
                column++;
            }
            return BuildBuildingCard(content, era, look, cardsTop + BuildingGap);
        }

        /// <summary>유물 카드 하나. 복원했으면 누르면 상세를 열고, 잠겼으면 어두운 틀에 검은 실루엣과 "???"로 그립니다.</summary>
        private void BuildRelicCard(RectTransform content, CollectionRelicDefinition relic, CollectionArt.EraArt look,
            float left, float top)
        {
            bool restored = _data.IsRestored(relic.Id);
            RectTransform card = DesignUI.Rect($"Relic {relic.Id}", content, left, top, CardWidth, CardHeight);
            Image hit = card.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            Image frame = DesignUI.Fill("Frame", card, look?.relicCard, look != null ? look.detailTint : Muted,
                -CardShadow, -CardShadow, CardWidth + CardShadow * 2, CardHeight + CardShadow * 2);
            if (!frame.sprite) frame.rectTransform.sizeDelta = new Vector2(CardWidth, CardHeight);
            if (!restored) frame.color *= LockedCardTint;

            CollectionArt.RelicArt art = _art ? _art.FindRelic(relic.Id) : null;
            if (art != null && art.image)
            {
                Rect rect = art.cardRect;
                Image image = DesignUI.Fill("Image", card, art.image, Color.clear, rect.x, rect.y, rect.width, rect.height);
                image.preserveAspect = true;
                if (!restored) image.color = Silhouette;
            }
            TMP_Text name = Label("Name", card, TitleFont, restored ? relic.Name : LockedName, CardNameSize, Color.white,
                CardWidth / 2, CardNameCenterY, CardWidth + 20, TextAlignmentOptions.Center);
            FitCardName(name, 1);
            if (look != null && look.nameOutline) name.fontSharedMaterial = look.nameOutline;

            Button button = restored
                ? DesignUI.Button(hit, () => RequestRelic(relic.Id))
                : LockedButton(hit, card, LockedRelicNotice);
            _relicButtons[relic.Id] = button;
        }

        /// <summary>건물 카드. 해금했으면 누르면 작업대의 건물 관리를 열어 달라고 요청하고, 잠겼으면 실루엣 그림을 어둡게 그립니다.</summary>
        /// <returns>카드 아래 끝(스크롤 내용 좌표).</returns>
        private float BuildBuildingCard(RectTransform content, CollectionEraDefinition era, CollectionArt.EraArt look,
            float top)
        {
            bool unlocked = _data.IsBuildingUnlocked(era.Id);
            RectTransform card = DesignUI.Rect($"Building {era.Id}", content, BuildingLeft, top, BuildingWidth, BuildingHeight);
            Image hit = card.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            // 바탕·건물·흰 덮개를 합친 그림. 잠기면 건물을 검은 실루엣으로 칠한 그림을 쓴다.
            Sprite sprite = look == null ? null : unlocked || !look.buildingCardLocked ? look.buildingCard : look.buildingCardLocked;
            Image frame = DesignUI.Fill("Frame", card, sprite, Color.white, -BuildingShadow, -BuildingShadow,
                BuildingWidth + BuildingShadow * 2, BuildingHeight + BuildingShadow * 2);
            if (!frame.sprite) frame.rectTransform.sizeDelta = new Vector2(BuildingWidth, BuildingHeight);
            if (!unlocked) frame.color *= LockedCardTint;
            TMP_Text name = Label("Name", card, TitleFont, unlocked ? era.BuildingName : LockedName, 55, Color.white,
                BuildingNameCenterX - BuildingLeft, BuildingNameCenterY, BuildingWidth, TextAlignmentOptions.Center);
            SetTracking(name, NameTracking);
            if (look != null && look.nameOutline) name.fontSharedMaterial = look.nameOutline;

            Button button = unlocked
                ? DesignUI.Button(hit, () => RequestBuilding(era.Id))
                : LockedButton(hit, card, LockedBuildingNotice);
            _buildingButtons[era.Id] = button;
            return top + BuildingHeight;
        }

        /// <summary>잠긴 카드: 상세·건물 관리를 열지 않고 카드 위에 아직 획득하지 않았다는 문구만 띄운다. 누를 때 틀 색은 바뀌지 않는다.</summary>
        private Button LockedButton(Image hit, RectTransform card, string notice)
        {
            Button button = DesignUI.Button(hit, () => ShowLockedNotice(card, notice));
            button.transition = Selectable.Transition.None;
            return button;
        }

        // ---------- 유물 상세 ----------

        /// <summary>시대 색 그라데이션 위에 뒤집히는 카드·안내·설명 상자 둘·출처 목록을 짓고, 뒤로 화살표를 위에 고정합니다.</summary>
        private void BuildDetail(CollectionRelicDefinition relic)
        {
            _paper.color = DetailBackground;
            CollectionArt.EraArt look = _art ? _art.FindEra(relic.EraId) : null;
            float inset = TopInsetPx;
            // 상세는 노치 뒤까지 스크롤된다(그라데이션이 위 끝까지 이어진다). 시안 좌표는 body 안에서 그대로 쓴다.
            // 캔버스가 1080보다 넓은 화면(19.5:9 등)에서도 그라데이션이 양옆 끝까지 이어지도록 스크롤을 1080 띠로 자르지 않고,
            // 그라데이션은 띠 밖으로 넉넉히(양옆 각각 시안 너비만큼) 넓힌다. 세로 그라데이션이라 가로로 늘려도 모양이 같다.
            RectTransform content = MakeScroll(0, false);
            RectTransform body = DesignUI.Rect("Body", content, 0, inset, DesignUI.Width, 0);
            Color tint = look != null ? look.detailTint : DetailBackground;
            Color top = Color.Lerp(DetailBackground, tint, GradientMix);
            const float bleed = DesignUI.Width;
            if (inset > 0) DesignUI.Fill("Notch", body, null, top, -bleed, -inset, DesignUI.Width + bleed * 2, inset);
            DesignUI.Fill("Gradient", body, GradientOf(tint), top, -bleed, 0, DesignUI.Width + bleed * 2, GradientHeight);

            BuildCard(body, relic, look);
            float y = Panel(body, "Description", "유물 설명", relic.Description, PanelTop);
            y = Panel(body, "Records", "자료와 기록", relic.ConservationNote, y + PanelGap);
            string references = relic.Facts.References;
            if (references.Length > 0)
            {
                TMP_Text list = Paragraph("References", body, BodyFont, references, 30, SourceInk, FactsLeft, y + ReferencesGap,
                    ReferencesWidth, ReferencesLine, TextAlignmentOptions.Left);
                y += ReferencesGap + list.rectTransform.rect.height;
            }
            SetContentHeight(content, inset + y + DetailBottomMargin);

            // 뒤로 화살표는 스크롤되지 않게 띠 위에 둔다(긴 상세를 내려 읽다가도 바로 돌아간다).
            Image back = DesignUI.Fill("Back", _column, _art ? _art.Back : null, Color.white, BackX, inset + BackY,
                BackWidth, BackHeight);
            back.preserveAspect = true;
            BackButton = DesignUI.Button(back, RequestBack);
            ButtonSound.Attach(BackButton, SoundEffect.UiBack);
        }

        /// <summary>
        /// 카드: 앞면(합친 그림, 없으면 틀·그림·이름)과 그 위에 켜고 끄는 뒷면(합친 뒷면 그림 또는 어두운 막, 정보, 출처).
        /// 뒷면 자료가 하나도 없는 유물은 뒤집지 않고 안내도 쓰지 않습니다.
        /// </summary>
        private void BuildCard(RectTransform body, CollectionRelicDefinition relic, CollectionArt.EraArt look)
        {
            _card = DesignUI.Rect("Card", body, DetailCardX, DetailCardY, DetailCardWidth, DetailCardHeight);
            // 가운데를 축으로 가로로 접었다 펴서 뒤집는다.
            _card.pivot = new Vector2(.5f, .5f);
            _card.anchoredPosition = new Vector2(DetailCardX + DetailCardWidth / 2, -(DetailCardY + DetailCardHeight / 2));
            Image hit = _card.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            BuildFront(_card, relic, look);

            CollectionRelicFacts facts = relic.Facts;
            bool flippable = facts.HasCardFacts || facts.SourceUrl.Length > 0;
            if (!flippable)
            {
                hit.raycastTarget = false;
                return;
            }
            _back = DesignUI.Rect("Back", _card, 0, 0, DetailCardWidth, DetailCardHeight).gameObject;
            var back = (RectTransform)_back.transform;
            CollectionArt.RelicArt art = _art ? _art.FindRelic(relic.Id) : null;
            Sprite merged = art?.detailBack;
            if (merged) DesignUI.Fill("Shade", back, merged, Color.clear, 0, 0, DetailCardWidth, DetailCardHeight);
            else if (_art && _art.DetailBackOverlay)
                DesignUI.Fill("Shade", back, _art.DetailBackOverlay, Color.clear, 0, 0, DetailCardWidth, DetailCardHeight);
            else DesignUI.Fill("Shade", back, null, new Color(0, 0, 0, .6f), 0, 0, DetailCardWidth, DetailCardHeight);
            BuildFacts(back, facts, merged);

            CardButton = DesignUI.Button(hit, Flip);
            CardButton.transition = Selectable.Transition.None;
            // 누르는 순간 낸다. 소리가 0.14초쯤 가장 커져 카드가 다 접혀 면이 바뀌는 순간(FlipSeconds)과 맞는다.
            ButtonSound.Attach(CardButton, SoundEffect.CollectionCardFlip);
            HintText = Label("Hint", body, BodyFont, FrontHint, 30, Color.white, HintCenterX, HintCenterY, DesignUI.Width,
                TextAlignmentOptions.Center);
            ShowSide(relic.Id == _backRelicId);
        }

        /// <summary>앞면. 합친 그림이 있으면 그것만, 없으면 큰 틀·유물 그림·이름을 홈 카드를 키운 자리에 그립니다.</summary>
        private void BuildFront(RectTransform card, CollectionRelicDefinition relic, CollectionArt.EraArt look)
        {
            CollectionArt.RelicArt art = _art ? _art.FindRelic(relic.Id) : null;
            if (art != null && art.detailFront)
            {
                DesignUI.Fill("Front", card, art.detailFront, Color.clear, 0, 0, DetailCardWidth, DetailCardHeight);
                return;
            }
            Image frame = DesignUI.Fill("Frame", card, look?.relicCardLarge, look != null ? look.detailTint : Muted,
                -DetailCardShadow, -DetailCardShadow, DetailCardWidth + DetailCardShadow * 2,
                DetailCardHeight + DetailCardShadow * 2);
            if (!frame.sprite) frame.rectTransform.sizeDelta = new Vector2(DetailCardWidth, DetailCardHeight);
            if (art != null && art.image)
            {
                Rect rect = art.cardRect;
                DesignUI.Fill("Image", card, art.image, Color.clear, rect.x * DetailScale, rect.y * DetailScale,
                    rect.width * DetailScale, rect.height * DetailScale).preserveAspect = true;
            }
            TMP_Text name = Label("Name", card, TitleFont, relic.Name, CardNameSize * DetailScale, Color.white,
                DetailCardWidth / 2, CardNameCenterY * DetailScale, DetailCardWidth, TextAlignmentOptions.Center);
            FitCardName(name, DetailScale);
            if (look != null && look.nameOutline) name.fontSharedMaterial = look.nameOutline;
        }

        /// <summary>
        /// 뒷면 정보(굵은 항목 이름 + 값, 빈 값은 줄을 뺀다)와 출처 버튼. 정보는 아래 끝을 시안 자리에 맞춥니다.
        /// 합친 뒷면 그림(merged)에는 출처 알약이 그려져 있으므로 그 자리에 투명한 누름 영역만 둡니다.
        /// </summary>
        private void BuildFacts(RectTransform back, CollectionRelicFacts facts, bool merged)
        {
            var lines = new List<string>();
            AddFact(lines, "명칭", facts.FormalName);
            AddFact(lines, "국적/시대", facts.Origin);
            AddFact(lines, "출토지", facts.FindSpot);
            AddFact(lines, "재질", facts.Material);
            AddFact(lines, "크기", facts.Size);
            if (lines.Count > 0)
            {
                TMP_Text text = Paragraph("Facts", back, BodyFont, string.Join("\n", lines), 35, Color.white, FactsLeft, 0,
                    FactsWidth, FactsLine, TextAlignmentOptions.Left);
                RectTransform rect = text.rectTransform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -(FactsBottom - rect.rect.height));
            }
            if (facts.SourceUrl.Length == 0) return;
            string url = facts.SourceUrl;
            Sprite chipSprite = merged || !_art ? null : _art.SourceChip;
            Image chip = DesignUI.Fill("Source", back, chipSprite, merged ? Color.clear : new Color(1, 1, 1, .4f), FactsLeft,
                SourceChipTop, SourceChipWidth, SourceChipHeight);
            Label("Label", chip.rectTransform, BodyFont, "출처", 35, Color.white, SourceTextLeft, SourceChipHeight / 2, 80,
                TextAlignmentOptions.Left);
            SourceButton = DesignUI.Button(chip, () => (OpenUrl ?? Application.OpenURL)(url));
        }

        private static void AddFact(List<string> lines, string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) lines.Add($"<b>{label}</b>  {value}");
        }

        /// <summary>카드를 뒤집습니다. 플레이 중이면 가로로 접었다 펴고, 아니면(EditMode) 바로 바꿉니다.</summary>
        public void Flip()
        {
            if (!_card || _back == null) return;
            bool toBack = !_back.activeSelf;
            _backRelicId = toBack ? _data?.SelectedRelicId : null;
            if (!Application.isPlaying || !isActiveAndEnabled)
            {
                ShowSide(toBack);
                return;
            }
            StopFlip();
            _flip = StartCoroutine(FlipRoutine(toBack));
        }

        private IEnumerator FlipRoutine(bool toBack)
        {
            RectTransform card = _card;
            for (float t = 0; t < FlipSeconds; t += Time.unscaledDeltaTime)
            {
                if (!card) yield break;
                card.localScale = new Vector3(Mathf.Cos(t / FlipSeconds * Mathf.PI / 2), 1, 1);
                yield return null;
            }
            if (!card) yield break;
            ShowSide(toBack);
            for (float t = 0; t < FlipSeconds; t += Time.unscaledDeltaTime)
            {
                if (!card) yield break;
                card.localScale = new Vector3(Mathf.Sin(t / FlipSeconds * Mathf.PI / 2), 1, 1);
                yield return null;
            }
            if (card) card.localScale = Vector3.one;
            _flip = null;
        }

        private void StopFlip()
        {
            if (_flip != null) StopCoroutine(_flip);
            _flip = null;
            if (_card) _card.localScale = Vector3.one;
        }

        /// <summary>뒷면을 켜거나 끄고 아래 안내 문구를 그 면에 맞춥니다.</summary>
        private void ShowSide(bool back)
        {
            if (_back) _back.SetActive(back);
            if (HintText) HintText.text = back ? BackHint : FrontHint;
        }

        /// <summary>
        /// 공용 팝업 틀의 설명 상자(제목 + 본문). 본문 줄 수만큼 높이를 늘립니다. 본문이 비면 그리지 않습니다.
        /// </summary>
        /// <returns>상자 아래 끝(본문이 없으면 top 그대로).</returns>
        private float Panel(RectTransform body, string name, string title, string text, float top)
        {
            if (string.IsNullOrWhiteSpace(text)) return top - PanelGap;
            Image frame = DesignUI.Fill(name, body, Popup ? Popup.Frame : null, Color.white, PanelLeft, top,
                CommonPopup.Width, 0);
            if (frame.sprite) frame.type = Image.Type.Sliced;
            TMP_Text heading = Label("Title", frame.rectTransform, NameFont, title, 50, Color.white, PanelSide,
                PanelTitleCenterY, PanelBodyWidth, TextAlignmentOptions.Left);
            if (_art && _art.PanelTitleOutline) heading.fontSharedMaterial = _art.PanelTitleOutline;
            TMP_Text paragraph = Paragraph("Body", frame.rectTransform, BodyFont, text, 35, Ink, PanelSide, PanelBodyTop,
                PanelBodyWidth, PanelBodyLine, TextAlignmentOptions.Left);
            float height = PanelBodyTop + paragraph.rectTransform.rect.height + PanelBottomMargin;
            frame.rectTransform.sizeDelta = new Vector2(CommonPopup.Width, height);
            return top + height;
        }

        /// <summary>시대 색에서 #4a4646으로 내려가는 세로 그라데이션(시안처럼 시대 색을 50%만 섞는다). 색마다 한 번 만든다.</summary>
        private Sprite GradientOf(Color tint)
        {
            if (_gradients.TryGetValue(tint, out Sprite cached) && cached) return cached;
            const int height = 256;
            var texture = new Texture2D(2, height, TextureFormat.RGBA32, false)
            {
                name = "Collection Detail Gradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color[2 * height];
            for (int row = 0; row < height; row++)
            {
                // 텍스처 0행이 아래 끝이다. 아래(t=1)에서 바탕색, 위(t=0)에서 시대 색을 절반 섞은 색.
                float t = 1 - row / (height - 1f);
                Color color = Color.Lerp(DetailBackground, tint, GradientMix * (1 - t));
                pixels[row * 2] = pixels[row * 2 + 1] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, height), new Vector2(.5f, .5f), 100);
            sprite.hideFlags = HideFlags.DontSave;
            _gradients[tint] = sprite;
            return sprite;
        }

        // ---------- 스크롤·글자 도우미 ----------

        /// <summary>띠의 top 아래를 채우는 세로 스크롤을 만들고 내용(위 끝 기준)을 돌려줍니다. 가로 드래그는 탭 전환에 맡깁니다.</summary>
        /// <param name="clip">
        /// 띠 밖과 머리 아래로 나간 내용을 자를지. 위 끝부터 채우는 유물 상세는 자르지 않아 바탕 그라데이션이 넓은 화면의 양옆까지 보인다
        /// (위아래는 캔버스 끝에서 잘린다).
        /// </param>
        private RectTransform MakeScroll(float top, bool clip = true)
        {
            RectTransform viewport = UIFactory.Rect("Scroll", _column, Vector2.zero, Vector2.one, Vector2.zero,
                new Vector2(0, -top));
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            if (clip) viewport.gameObject.AddComponent<RectMask2D>();
            Scroll = viewport.gameObject.AddComponent<CollectionScrollRect>();
            Scroll.horizontal = false;
            Scroll.vertical = true;
            Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 35;
            Scroll.decelerationRate = .08f;
            RectTransform content = UIFactory.Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            Scroll.viewport = viewport;
            Scroll.content = content;
            // 띠 맨 뒤에 만들었으므로 머리·뒤로 화살표보다 아래 층이 되도록 앞으로 보낸다.
            viewport.SetAsFirstSibling();
            return content;
        }

        /// <summary>스크롤 내용 높이. 셸 하단 탭 줄이 덮는 만큼 아래 여백을 더합니다.</summary>
        private void SetContentHeight(RectTransform content, float height) =>
            content.sizeDelta = new Vector2(0, height + BottomInsetPx);

        /// <summary>
        /// 유물 카드 이름을 시안처럼 맞춘다: 자간 -2px, 폭(265 × scale)을 넘는 긴 이름은 35 대신 30, 그래도 넘치면 폭에 맞게 줄인다.
        /// </summary>
        internal static void FitCardName(TMP_Text name, float scale)
        {
            float maxWidth = CardNameMaxWidth * scale;
            name.fontSize = CardNameSize * scale;
            SetTracking(name, NameTracking * scale);
            if (name.GetPreferredValues(name.text).x <= maxWidth) return;
            name.fontSize = CardNameLongSize * scale;
            SetTracking(name, NameTracking * scale);
            float width = name.GetPreferredValues(name.text).x;
            if (width > maxWidth) name.fontSize *= maxWidth / width;
        }

        /// <summary>자간을 px로 준다. TMP의 자간 단위는 글자 크기의 1/100이다.</summary>
        private static void SetTracking(TMP_Text label, float pixels) => label.characterSpacing = pixels * 100 / label.fontSize;

        /// <summary>
        /// 한 줄 글자. centerY는 글자 줄의 세로 가운데다. x는 왼쪽 정렬이면 왼쪽 끝, 오른쪽 정렬이면 오른쪽 끝, 가운데 정렬이면 가운데다.
        /// </summary>
        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float centerY, float width, TextAlignmentOptions alignment)
        {
            float height = size * 2;
            float left = alignment == TextAlignmentOptions.Center ? x - width / 2
                : alignment == TextAlignmentOptions.Right ? x - width : x;
            RectTransform rect = DesignUI.Rect(name, parent, left, centerY - height / 2, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        /// <summary>
        /// 여러 줄 글자. 시안의 줄 높이(lineHeight)로 줄 간격을 맞추고, 상자 높이를 줄 수 × 줄 높이로 둡니다.
        /// 각 줄의 글자는 줄 높이 칸의 가운데에 놓여 시안(Figma)과 같은 자리가 됩니다. 한글은 글자 단위로 줄을 바꿉니다.
        /// </summary>
        private static TMP_Text Paragraph(string name, RectTransform parent, TMP_FontAsset font, string text, float size,
            Color color, float x, float top, float width, float lineHeight, TextAlignmentOptions alignment)
        {
            RectTransform rect = DesignUI.Rect(name, parent, x, top, width, lineHeight);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            // 세로 가운데 정렬: 글자 묶음이 줄 높이 칸들의 가운데에 온다.
            label.alignment = alignment == TextAlignmentOptions.Center ? TextAlignmentOptions.Center
                : alignment == TextAlignmentOptions.Right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            label.text = text ?? string.Empty;
            SetLineHeight(label, lineHeight);
            label.ForceMeshUpdate();
            int lines = Mathf.Max(1, label.textInfo.lineCount);
            rect.sizeDelta = new Vector2(width, lines * lineHeight);
            return label;
        }

        /// <summary>
        /// 줄 간격을 시안의 줄 높이(px)에 맞춥니다. TMP는 글꼴의 기본 줄 높이에 lineSpacing(글자 크기의 1/100 단위)을 더해 줄을 내립니다.
        /// </summary>
        private static void SetLineHeight(TMP_Text label, float lineHeight)
        {
            TMP_FontAsset font = label.font;
            if (!font || font.faceInfo.pointSize <= 0) return;
            float natural = font.faceInfo.lineHeight * label.fontSize / font.faceInfo.pointSize * font.faceInfo.scale;
            label.lineSpacing = (lineHeight - natural) / (label.fontSize * .01f);
        }
    }
}
