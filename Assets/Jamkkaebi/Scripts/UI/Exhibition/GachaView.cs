using System;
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
    /// <item>팝업 안은 위에서부터 안내 문장, 선택지(이름·덧붙임·공용 버튼)와 따로 놓는 버튼이다.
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
        private const float NoticeSize = 34;
        private const float NoticeGap = 40;
        private const float OptionTitleSize = 44;
        private const float OptionTitleBaseline = 46;
        private const float OptionCaptionSize = 30;
        private const float OptionCaptionBaseline = 98;
        private const float OptionHeaderHeight = 132;
        private const float ColumnPitch = 420;
        private const float RowGap = 36;
        private const float BottomMargin = 68;
        private const float ScreenMargin = 60; // 틀이 캔버스 위아래에 남기는 최소 여백(시안 px)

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
        private float _popupHeight;
        private float _laidOutScale = -1;
        private Vector2 _laidOutWindow;
        private int? _timerMinutes;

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
            ClearPopup();
            _window.gameObject.SetActive(true);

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
            float noticeHeight = data.Notice.Length > 0 ? MeasureNotice(art, data.Notice) : 0;
            if (noticeHeight > 0) y += noticeHeight + NoticeGap;
            float headerTop = y;
            if (optionHeaders) y += OptionHeaderHeight;
            float rowTop = y;
            if (columns > 0) y += CommonPopup.ButtonHeight;
            float secondRowTop = y + RowGap;
            if (footer && !footerInRow) y = secondRowTop + CommonPopup.ButtonHeight;
            _popupHeight = y + BottomMargin;

            _popup = CommonPopup.Open(_window, art, "Gacha Popup", data.Title, _popupHeight, () => CloseClicked?.Invoke());
            RectTransform panel = _popup.Panel;
            const float center = CommonPopup.Width / 2;

            if (noticeHeight > 0)
                NoticeLabel = NoticeText(panel, art, data.Notice, noticeTop, noticeHeight);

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
            }
            if (footer && !footerInRow)
                FooterButton = AddFooter(panel, art, data, center - CommonPopup.ButtonWidth / 2, secondRowTop);

            _laidOutScale = -1;
            Relayout();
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
            _popup?.Destroy();
            _popup = null;
            NoticeLabel = null;
            FooterButton = null;
            for (int i = 0; i < OptionCount; i++)
            {
                OptionButtons[i] = null;
                _optionTitles[i] = null;
                _optionCaptions[i] = null;
            }
        }

        private Button AddFooter(RectTransform panel, CommonPopupArt art, GachaData data, float left, float top) =>
            CommonPopup.AddButton(panel, art, "Footer", data.FooterLabel, CommonPopup.HintInk, left, top,
                () => FooterClicked?.Invoke());

        /// <summary>버튼 줄의 column번째 버튼 왼쪽. 줄 전체가 틀 가운데에 온다.</summary>
        private static float ColumnLeft(int column, int columns) =>
            CommonPopup.Width / 2 + (column - (columns - 1) / 2f) * ColumnPitch - CommonPopup.ButtonWidth / 2;

        // 안내는 서버가 준 실패 이유를 그대로 실을 수 있어 길이를 모른다. 틀 안 너비로 줄을 바꾸고 높이는 글자가 잰다.
        private static TMP_Text NoticeText(RectTransform panel, CommonPopupArt art, string text, float top, float height)
        {
            const float width = CommonPopup.Width - 2 * CommonPopup.SideMargin;
            RectTransform rect = DesignUI.Rect("Notice", panel, CommonPopup.SideMargin, top, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            StyleNotice(label, art, text);
            return label;
        }

        private float MeasureNotice(CommonPopupArt art, string text)
        {
            const float width = CommonPopup.Width - 2 * CommonPopup.SideMargin;
            RectTransform probe = UIFactory.Rect("Notice Probe", _window, Vector2.zero, Vector2.zero);
            try
            {
                var label = probe.gameObject.AddComponent<TextMeshProUGUI>();
                StyleNotice(label, art, text);
                return Mathf.Ceil(label.GetPreferredValues(text, width, 0).y);
            }
            finally
            {
                probe.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(probe.gameObject);
                else UnityEngine.Object.DestroyImmediate(probe.gameObject);
            }
        }

        private static void StyleNotice(TextMeshProUGUI label, CommonPopupArt art, string text)
        {
            if (art && art.BodyFont) label.font = art.BodyFont;
            label.text = text;
            label.fontSize = NoticeSize;
            label.fontWeight = FontWeight.SemiBold;
            label.color = CommonPopup.HintInk;
            label.alignment = TextAlignmentOptions.Top;
            label.lineSpacing = 18;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = false;   // 서버의 실패 이유를 그대로 싣는다
            label.raycastTarget = false;
        }
    }
}
