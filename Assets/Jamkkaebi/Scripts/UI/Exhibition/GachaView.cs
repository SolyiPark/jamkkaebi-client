using System;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 전시관의 보물상자 아이콘과 가챠 창을 그린다. 무엇을 그릴지는 <see cref="GachaData"/>가 정하고 여기서는 판단하지 않는다.
    /// </summary>
    /// <remarks>
    /// 배치·도깨비 상세와 같은 홈의 카메라 캔버스에 실행 중에 만든다. 씬 파일은 바꾸지 않는다.
    /// 아이콘은 화면 오른쪽 위에 떠 있고, 창은 화면 전체를 덮는 어두운 막 위에 뜬다. 막이 입력을 받아 뒤의 전시관으로 넘기지 않는다.
    /// 상자 그림은 아직 없어 색 판과 글자로 그린 임시 표시다.
    /// </remarks>
    public sealed class GachaView
    {
        /// <summary>창이 한 번에 그리는 줄 수(무료·선물·구매).</summary>
        public const int RowCount = 3;

        private static readonly Color IconColor = new Color(.75f, .49f, .19f, .96f);
        private static readonly Color DotColor = new Color(.86f, .22f, .2f);
        private static readonly Color DimColor = new Color(0, 0, 0, .55f);
        private static readonly Color PanelColor = new Color(1, 1, .96f, .98f);
        private static readonly Color RowColor = new Color(.93f, .92f, .86f);
        private static readonly Color Ink = new Color(.13f, .15f, .14f);
        private static readonly Color SubInk = new Color(.4f, .42f, .4f);
        private static readonly Color ButtonColor = new Color(.25f, .35f, .26f);
        private static readonly Color DisabledColor = new Color(.62f, .64f, .62f);
        private static readonly Color FooterColor = new Color(.2f, .22f, .2f, .9f);

        private readonly RectTransform _window;
        private readonly GameObject[] _rows = new GameObject[RowCount];
        private readonly Text[] _titles = new Text[RowCount];
        private readonly Text[] _captions = new Text[RowCount];
        private readonly Image[] _buttonImages = new Image[RowCount];
        private readonly Text[] _buttonLabels = new Text[RowCount];
        private readonly Text _footerLabel;

        public Button IconButton { get; }
        /// <summary>아이콘의 "볼 것이 있다" 점.</summary>
        public GameObject Dot { get; }
        public Button CloseButton { get; }
        public Text NoticeLabel { get; }
        public Button[] OptionButtons { get; } = new Button[RowCount];
        public Button FooterButton { get; }

        public bool IconVisible => IconButton && IconButton.gameObject.activeSelf;
        public bool WindowVisible => _window && _window.gameObject.activeSelf;

        public event Action IconClicked;
        public event Action CloseClicked;
        /// <summary>줄의 버튼을 눌렀다. 값은 줄 번호(0부터).</summary>
        public event Action<int> OptionClicked;
        public event Action FooterClicked;

        /// <param name="canvas">창을 그릴 곳. 홈에서는 셸의 바가 덮지 않는 안전 영역이다.</param>
        /// <param name="iconSlot">아이콘을 채워 그릴 자리(홈 화면 버튼의 <see cref="HomeHudView.GachaSlot"/>).
        /// 없으면 canvas의 오른쪽 위 모서리에 그린다.</param>
        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public GachaView(RectTransform canvas, Font font, RectTransform iconSlot = null)
        {
            if (!canvas) throw new ArgumentNullException(nameof(canvas));

            // 아이콘: 오른쪽 위 모서리. 상판(화면 가운데)과 겹치지 않는 자리다.
            IconButton = iconSlot
                ? AddButton(iconSlot, "Gacha Icon", "상자", 20, Vector2.zero, Vector2.one,
                    IconColor, font, out _, out _, () => IconClicked?.Invoke())
                : AddButton(canvas, "Gacha Icon", "상자", 20, new Vector2(.81f, .83f), new Vector2(.96f, .915f),
                    IconColor, font, out _, out _, () => IconClicked?.Invoke());
            var dot = UIFactory.Image("Dot", IconButton.transform, DotColor, new Vector2(.72f, .72f), new Vector2(1.02f, 1.02f));
            Dot = dot.gameObject;
            Dot.SetActive(false);
            IconButton.gameObject.SetActive(false);

            _window = UIFactory.Rect("Gacha Window", canvas, Vector2.zero, Vector2.one);
            var dim = UIFactory.Image("Dim", _window, DimColor, Vector2.zero, Vector2.one);
            dim.raycastTarget = true;
            var panel = UIFactory.Image("Panel", _window, PanelColor, new Vector2(.07f, .22f), new Vector2(.93f, .8f));
            panel.raycastTarget = true;
            RectTransform body = panel.rectTransform;

            var title = UIFactory.Label("Title", body, font, GachaDataBuilder.Title, 30, Ink, new Vector2(.06f, .88f), new Vector2(.8f, .98f),
                alignment: TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            CloseButton = AddButton(body, "Close", "×", 30, new Vector2(.84f, .89f), new Vector2(.96f, .98f), FooterColor, font,
                out _, out _, () => CloseClicked?.Invoke());
            NoticeLabel = UIFactory.Label("Notice", body, font, "", 22, Ink, new Vector2(.06f, .7f), new Vector2(.94f, .87f));
            NoticeLabel.supportRichText = false;
            NoticeLabel.resizeTextForBestFit = true;
            NoticeLabel.resizeTextMinSize = 16;
            NoticeLabel.resizeTextMaxSize = 22;

            for (int i = 0; i < RowCount; i++)
            {
                int index = i;
                float top = .68f - i * .17f;
                var row = UIFactory.Image("Row " + i, body, RowColor, new Vector2(.05f, top - .15f), new Vector2(.95f, top));
                _rows[i] = row.gameObject;
                _titles[i] = UIFactory.Label("Title", row.transform, font, "", 24, Ink, new Vector2(.05f, .5f), new Vector2(.64f, .95f),
                    alignment: TextAnchor.MiddleLeft);
                _titles[i].fontStyle = FontStyle.Bold;
                _captions[i] = UIFactory.Label("Caption", row.transform, font, "", 18, SubInk, new Vector2(.05f, .06f), new Vector2(.64f, .5f),
                    alignment: TextAnchor.MiddleLeft);
                _captions[i].supportRichText = false;
                OptionButtons[i] = AddButton(row.rectTransform, "Open", "", 22, new Vector2(.67f, .16f), new Vector2(.96f, .84f),
                    ButtonColor, font, out _buttonImages[i], out _buttonLabels[i], () => OptionClicked?.Invoke(index));
            }

            FooterButton = AddButton(body, "Footer", "", 22, new Vector2(.2f, .03f), new Vector2(.8f, .13f), FooterColor, font,
                out _, out _footerLabel, () => FooterClicked?.Invoke());

            _window.gameObject.SetActive(false);
        }

        /// <summary>아이콘을 보이거나 숨기고 점을 켜거나 끈다.</summary>
        public void SetIcon(bool visible, bool dot)
        {
            if (!IconButton) return;
            if (IconButton.gameObject.activeSelf != visible) IconButton.gameObject.SetActive(visible);
            if (Dot.activeSelf != dot) Dot.SetActive(dot);
        }

        /// <summary>값을 그리고 창을 띄운다. 이미 떠 있으면 내용만 바꾼다.</summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void Render(GachaData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!_window) return;
            NoticeLabel.text = data.Notice;
            for (int i = 0; i < RowCount; i++)
            {
                bool used = i < data.Options.Count;
                _rows[i].SetActive(used);
                if (!used) continue;
                GachaOption option = data.Options[i];
                _titles[i].text = option.Title;
                _captions[i].text = option.Caption;
                _buttonLabels[i].text = option.ButtonLabel;
                OptionButtons[i].interactable = option.Enabled;
                _buttonImages[i].color = option.Enabled ? ButtonColor : DisabledColor;
            }

            bool footer = data.Footer != GachaFooter.None;
            FooterButton.gameObject.SetActive(footer);
            if (footer) _footerLabel.text = data.FooterLabel;
            _window.gameObject.SetActive(true);
        }

        public void HideWindow()
        {
            if (_window) _window.gameObject.SetActive(false);
        }

        /// <summary>줄의 제목. 검증에서 무엇이 그려졌는지 볼 때 쓴다.</summary>
        public string RowTitle(int index) => _rows[index].activeSelf ? _titles[index].text : null;

        /// <summary>줄의 덧붙임 글. 숨겨진 줄이면 null.</summary>
        public string RowCaption(int index) => _rows[index].activeSelf ? _captions[index].text : null;

        /// <summary>화면 오브젝트를 없앤다.</summary>
        public void Destroy()
        {
            if (IconButton) UnityEngine.Object.Destroy(IconButton.gameObject);
            if (_window) UnityEngine.Object.Destroy(_window.gameObject);
        }

        private static Button AddButton(RectTransform parent, string name, string label, int size, Vector2 min, Vector2 max,
            Color color, Font font, out Image image, out Text text, Action clicked)
        {
            image = UIFactory.Image(name, parent, color, min, max);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => clicked());
            text = UIFactory.Label("Label", image.rectTransform, font, label, size, Color.white, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
