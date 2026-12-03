using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Collection;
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
    /// 최초 정화 중인 유물 상세(<see cref="RenderRelic"/>)는 시안 WorkbenchDetail_intergrated.psd대로 캔버스 전체에 그리고,
    /// 셸의 바가 그 위에 겹친다. 나머지 화면은 바가 덮지 않는 자리(생성자의 root)에 그린다.
    /// </remarks>
    public sealed class WorkbenchDetailView
    {
        private const float PanelTop = .47f;
        private const float ResultPanelHeight = 620;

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
        private float _topInset;

        public IReadOnlyDictionary<string, Button> Buttons => _buttons;

        /// <summary>
        /// 상세·결과 패널의 세로 스크롤. 세로가 짧은 화면에서도 버튼과 안내 문구까지 내려 볼 수 있다.
        /// 가로 드래그는 CollectionScrollRect가 공통 탭 전환에 넘긴다. 패널이 없는 화면에서는 null.
        /// </summary>
        public CollectionScrollRect Scroll { get; private set; }

        public event Action BackClicked;
        public event Action PurifyClicked;
        public event Action ConfirmClicked;
        public event Action RetryClicked;
        public event Action<MinigameDifficulty> DifficultySelected;
        public event Action RenameClicked;
        public event Action<string> RenameSubmitted;
        public event Action RenameCancelled;
        public event Action Rebuilt;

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
            Fill("Wall", design, _art ? _art.wall : null, DesignWall, 0, 0, DesignWidth, DesignHeight);
            Fill("Window", design, _art ? _art.detailWindow : null, Color.clear, 0, 122, DesignWidth, 1052);
            Fill("Desk", design, _art ? _art.detailDesk : null, DeskFallback, 0, 1350, DesignWidth, 1050);
            Fill("Shade", design, _art ? _art.shade : null, Color.clear, 0, 1201, DesignWidth, 1199);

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

            BuildRelicStatus(design);
            PlaceCard();
            End();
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

        /// <summary>진행 단계 패널: 시대 칩, 제목 띠, 세 단계 매듭과 이름, 안내 문구.</summary>
        private void BuildCard(RectTransform design, RelicDetailData data)
        {
            // 패널과 그 안의 것은 한 층에 시안 좌표 그대로 놓고, 층을 내려 상단 바를 피한다(PlaceCard).
            _card = WorkbenchHomeView.Rect("Card", design, 0, 0, DesignWidth, DesignHeight);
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

            BuildSteps(_card, data.Steps);

            TMP_Text notice = DesignText("Notice", _card, _art ? _art.bodyFont : null, data.Notice, 25, TextInk, 540.3f, 887.2f, 800);
            notice.fontWeight = FontWeight.Regular;
        }

        /// <summary>
        /// 세 단계 매듭. 마친 단계는 옅은 매듭에 '完' 도장, 이번 단계는 크고 진한 매듭, 잠긴 단계는 회색 매듭이다.
        /// 사이의 선은 다다른 단계 쪽이면 붉은색, 잠긴 단계 쪽이면 회색이다.
        /// </summary>
        private void BuildSteps(RectTransform card, IReadOnlyList<PhaseStep> steps)
        {
            int count = Mathf.Min(steps.Count, StepCenters.Length);
            for (int i = 1; i < count; i++)
            {
                Vector2 at = LinePositions[i - 1];
                Fill("Line_" + i, card, null, steps[i].State == PhaseStepState.Locked ? LineLocked : LineReached,
                    at.x, at.y, 46, 11);
            }

            for (int i = 0; i < count; i++)
            {
                PhaseStep step = steps[i];
                (Sprite sprite, Vector2 size, Color fallback) = step.State switch
                {
                    PhaseStepState.Done => (_art ? _art.stepDone : null, new Vector2(113, 111), new Color32(232, 224, 224, 255)),
                    PhaseStepState.Current => (_art ? _art.stepCurrent : null, new Vector2(134, 134), new Color32(248, 248, 248, 255)),
                    _ => (_art ? _art.stepLocked : null, new Vector2(112, 111), new Color32(216, 216, 216, 255))
                };
                float left = StepCenters[i] - size.x / 2;
                float top = StepCenterY - size.y / 2;
                Image knot = Fill("Step_" + step.Phase, card, sprite, fallback, left, top, size.x, size.y);
                if (step.State == PhaseStepState.Done)
                    Fill("Stamp", knot.rectTransform, _art ? _art.stepStamp : null, LineReached, StampInset, StampInset,
                        StampSize, StampSize);

                bool current = step.State == PhaseStepState.Current;
                TMP_Text name = DesignText("Name_" + step.Phase, card, _art ? _art.titleFont : null, step.Name,
                    current ? 33.33f : 25, current ? CurrentInk : StepInk, StepCenters[i],
                    current ? CurrentNameBaseline : StepNameBaseline, 180);
                if (_art && _art.stepOutline) name.fontSharedMaterial = _art.stepOutline;
            }
        }

        /// <summary>요청 결과를 알릴 문장. 닫기 버튼 아래의 반투명 알약 안에 보이고, 비어 있으면 감춘다.</summary>
        private void BuildRelicStatus(RectTransform design)
        {
            Image box = Fill("Status", design, WorkbenchUI.PillSprite, new Color(1, 1, 1, .88f), 70, 2004, 940, 96);
            box.color = new Color(1, 1, 1, .88f);
            box.type = Image.Type.Sliced;
            _relicStatusBox = box.rectTransform;
            RectTransform text = WorkbenchHomeView.Rect("Text", _relicStatusBox, 30, 0, 880, 96);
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
            float top = CardTop - (DesignHeight - height);
            float limit = _topInset * height + CardTopMargin;
            float shift = Mathf.Max(0, limit - top);
            _card.anchoredPosition = new Vector2(_card.anchoredPosition.x, -shift);
        }

        /// <summary>시안 영역(1080×2400)을 캔버스 아래쪽 가운데에 붙인다. 위쪽 빈 곳은 벽 색으로 채운다.</summary>
        private RectTransform BuildDesign()
        {
            UIFactory.Image("Backdrop", _fullRoot, DesignWall, Vector2.zero, Vector2.one);
            RectTransform design = UIFactory.Rect("Design", _fullRoot, new Vector2(.5f, 0), new Vector2(.5f, 0));
            design.pivot = new Vector2(.5f, 0);
            design.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            return design;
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

        /// <summary>최초 정화를 마친 정령의 상세(시안 3번, 성장 대신 친밀도).</summary>
        /// <param name="selected">지금 고른 난이도. 고를 수 없는 계획이면 무시한다.</param>
        public void RenderSpirit(SpiritDetailData data, MinigameDifficulty selected)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();

            RectTransform top = UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one).rectTransform;
            BackButton(top);
            Image artwork = WorkbenchUI.Box("Artwork", top, WorkbenchUI.NamedTone, new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(0, -120), new Vector2(380, 420));
            WorkbenchUI.Fill("Clarity", artwork.transform, _font, data.ClarityName, 30, Color.white);

            float buttonY = data.DifficultySelectable ? -696 : -584;
            RectTransform panel = Panel(.6f, -(buttonY - 118 - 44) + 30);
            WorkbenchUI.Label("Title", panel, _font, data.SpiritName, 40, WorkbenchUI.Ink, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(700, 60)).fontStyle = FontStyle.Bold;
            Image rename = WorkbenchUI.Box("Rename", panel, WorkbenchUI.Card, new Vector2(.5f, 1), new Vector2(0, 1),
                new Vector2(300, -36), new Vector2(150, 56));
            Register("Rename", WorkbenchUI.Button(rename, () => RenameClicked?.Invoke()));
            WorkbenchUI.Fill("Caption", rename.transform, _font, "이름 바꾸기", 22, WorkbenchUI.Ink, TextAnchor.MiddleCenter, 2);
            WorkbenchUI.Label("RelicName", panel, _font, data.RelicName, 26, WorkbenchUI.Muted, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -96), new Vector2(900, 40));
            EraChip(panel, data.EraName, -142);

            WorkbenchUI.Label("IntimacyLabel", panel, _font, IntimacyText(data), 28, WorkbenchUI.Ink, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -204), new Vector2(900, 44));
            Image bar = WorkbenchUI.Box("IntimacyBar", panel, WorkbenchUI.Card, new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(0, -252), new Vector2(620, 26));
            UIFactory.Image("Fill", bar.transform, new Color32(255, 150, 40, 255), Vector2.zero,
                new Vector2(Mathf.Clamp01(data.Intimacy.Fill), 1));

            StepRow(panel, data.ClaritySteps.Select(step => ("Step_" + step.Clarity, step.Name, step.State)).ToList(),
                -302, 110, 120, "지금");
            WorkbenchUI.Label("Days", panel, _font, data.DaysSincePurified, 28, WorkbenchUI.Ink, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -480), new Vector2(900, 44));
            if (data.ClarityNotice != null)
            {
                WorkbenchUI.Label("ClarityNotice", panel, _font, data.ClarityNotice, 26, WorkbenchUI.Muted, new Vector2(.5f, 1),
                    new Vector2(.5f, 1), new Vector2(0, -524), new Vector2(940, 44));
            }

            if (data.DifficultySelectable) DifficultyRow(panel, data, selected, -584);
            ActionButton(panel, "Purify", data.PurifyButton, buttonY, () => PurifyClicked?.Invoke());
            _status = WorkbenchUI.Label("Status", panel, _font, "", 26, WorkbenchUI.Muted, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, buttonY - 118), new Vector2(940, 44));
            End();
        }

        /// <summary>이름 바꾸기 입력창을 지금 화면 위에 띄운다. 비워 두면 기본 이름으로 되돌린다.</summary>
        /// <param name="current">지금 이름. 입력칸의 처음 값.</param>
        /// <param name="defaultName">기본 이름. 입력칸을 비우면 흐리게 보여 "비우고 저장하면 이 이름"임을 알린다.</param>
        public void ShowRenameSheet(string current, string defaultName)
        {
            RectTransform shade = UIFactory.Image("Rename Shade", _root, new Color(0, 0, 0, .4f), Vector2.zero, Vector2.one).rectTransform;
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
            Transform shade = _root.Find("Rename Shade");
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

        /// <summary>정산 결과. 확인을 누르면 컨트롤러가 다음 화면을 정한다.</summary>
        public void RenderResult(SettlementData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Begin();
            UIFactory.Image("Backdrop", _root, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            RectTransform panel = Panel(PanelTop, ResultPanelHeight);
            WorkbenchUI.Label("Title", panel, _font, data.Title, 44, WorkbenchUI.Ink, new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, -60), new Vector2(900, 70)).fontStyle = FontStyle.Bold;
            WorkbenchUI.Label("Lines", panel, _font, string.Join("\n", data.Lines), 30, WorkbenchUI.Ink,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(940, 260));
            ActionButton(panel, "Confirm", "확인", -470, () => ConfirmClicked?.Invoke());
            End();
        }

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
            RenameInput = null;
            Scroll = null;
        }

        private void End() => Rebuilt?.Invoke();

        /// <summary>
        /// 아래쪽 흰 패널과 그 안의 세로 스크롤을 만들고, 내용을 놓을 Content를 돌려준다.
        /// 내용은 Content 위쪽 기준 좌표로 놓으며, 높이가 패널보다 크면 스크롤된다.
        /// </summary>
        private RectTransform Panel(float top, float contentHeight)
        {
            RectTransform panel = UIFactory.Image("Panel", _root, WorkbenchUI.Panel, Vector2.zero, new Vector2(1, top),
                new Vector2(30, 0), new Vector2(-30, 0)).rectTransform;

            RectTransform viewport = UIFactory.Rect("Panel Scroll", panel, Vector2.zero, Vector2.one);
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
            content.sizeDelta = new Vector2(0, contentHeight);
            Scroll.viewport = viewport;
            Scroll.content = content;
            return content;
        }

        private static string IntimacyText(SpiritDetailData data)
        {
            string progress = data.Intimacy.IsMax ? "최고 단계" : $"{data.Intimacy.Current}/{data.Intimacy.Max}";
            return $"친밀도 Lv.{data.Intimacy.Level} · {progress}";
        }

        /// <summary>관리 플레이 난이도 선택. 고른 난이도는 진하게 칠한다.</summary>
        private void DifficultyRow(RectTransform parent, SpiritDetailData data, MinigameDifficulty selected, float y)
        {
            const float width = 260;
            const float gap = 20;
            int count = data.Difficulties.Count;
            float x = -(count * width + (count - 1) * gap) / 2 + width / 2;
            foreach (DifficultyOption option in data.Difficulties)
            {
                bool chosen = option.Difficulty == selected;
                Image background = WorkbenchUI.Box("Difficulty_" + option.Difficulty, parent,
                    chosen ? WorkbenchUI.Ink : WorkbenchUI.Card, new Vector2(.5f, 1), new Vector2(.5f, 1),
                    new Vector2(x, y), new Vector2(width, 96));
                MinigameDifficulty difficulty = option.Difficulty;
                Register("Difficulty_" + option.Difficulty, WorkbenchUI.Button(background, () => DifficultySelected?.Invoke(difficulty)));
                WorkbenchUI.Fill("Caption", background.transform, _font, option.Name + "\n" + option.EffectText, 24,
                    chosen ? Color.white : WorkbenchUI.Ink, TextAnchor.MiddleCenter, 4);
                x += width + gap;
            }
        }

        private void BackButton(RectTransform parent)
        {
            Image back = WorkbenchUI.Box("Back", parent, Color.clear, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(24, -24), new Vector2(110, 110));
            Register("Back", WorkbenchUI.Button(back, () => BackClicked?.Invoke()));
            WorkbenchUI.Fill("Arrow", back.transform, _font, "←", 56, WorkbenchUI.Ink);
        }

        private void EraChip(RectTransform parent, string era, float y)
        {
            Image chip = WorkbenchUI.Box("Era", parent, new Color32(210, 225, 250, 255), new Vector2(.5f, 1),
                new Vector2(.5f, 1), new Vector2(0, y), new Vector2(130, 46));
            WorkbenchUI.Fill("Label", chip.transform, _font, era, 24, WorkbenchUI.Ink, TextAnchor.MiddleCenter, 2);
        }

        /// <summary>단계 표시 한 줄(동그라미와 이름). 페이즈 진행과 선명도 진행이 같이 쓴다.</summary>
        /// <param name="currentMark">지금 칸의 동그라미 글자.</param>
        private void StepRow(RectTransform parent, IReadOnlyList<(string Id, string Name, PhaseStepState State)> steps,
            float y, float size, float gap, string currentMark)
        {
            float x = -(steps.Count * size + (steps.Count - 1) * gap) / 2 + size / 2;
            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (i > 0)
                {
                    WorkbenchUI.Box("Line_" + i, parent, WorkbenchUI.Ink, new Vector2(.5f, 1), new Vector2(.5f, .5f),
                        new Vector2(x - (size + gap) / 2, y - size / 2), new Vector2(gap, 3));
                }
                Image circle = WorkbenchUI.Box(step.Id, parent,
                    step.State == PhaseStepState.Current ? WorkbenchUI.Card : new Color32(200, 200, 200, 255),
                    new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(x, y), new Vector2(size, size));
                string mark = step.State switch
                {
                    PhaseStepState.Done => "완료",
                    PhaseStepState.Locked => "잠김",
                    _ => currentMark
                };
                WorkbenchUI.Fill("State", circle.transform, _font, mark, 28,
                    step.State == PhaseStepState.Locked ? WorkbenchUI.Muted : WorkbenchUI.Ink);
                WorkbenchUI.Label("Name", parent, _font, step.Name, 28, WorkbenchUI.Ink, new Vector2(.5f, 1),
                    new Vector2(.5f, 1), new Vector2(x, y - size - 14), new Vector2(size + gap, 44));
                x += size + gap;
            }
        }

        private void ActionButton(RectTransform parent, string id, string caption, float y, Action click)
        {
            Image background = WorkbenchUI.Box(id, parent, WorkbenchUI.Card, new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(0, y), new Vector2(560, 110));
            Register(id, WorkbenchUI.Button(background, click));
            WorkbenchUI.Fill("Caption", background.transform, _font, caption, 32, WorkbenchUI.Ink);
        }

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
