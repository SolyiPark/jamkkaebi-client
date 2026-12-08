using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 창 아래에 잠깐 떴다가 흐려지며 걷히는 검은 캡슐 안내(토스트). 계정 창과 설정창이 같은 모양으로 쓴다.
    /// </summary>
    /// <remarks>
    /// 누르기를 받지 않는다. 기준점은 위 가운데이고, 자리는 쓰는 쪽이 <see cref="Rect"/>로 정한다.
    /// 한 줄로 화면 너비를 넘는 안내는 글자 크기를 그대로 두고 두 줄로 나눠, 캡슐이 아래로 늘어난다.
    /// 시간은 쓰는 쪽이 <see cref="Tick"/>으로 흘린다(게임 시간 배율과 상관없는 값).
    /// </remarks>
    public sealed class PanelToast
    {
        /// <summary>캡슐 높이(시안 px).</summary>
        public const float Height = 96;

        private const float TextSize = 40;
        private const float MinTextSize = 26; // 두 줄로도 화면 너비를 넘는 안내만 이 크기까지 줄인다
        private const float Padding = 56;
        private const float LinePadding = 26; // 두 줄일 때 글자 위아래 여백(시안 px)
        private const float Seconds = 1.25f;
        private const float Fade = .2f;
        // 화면 양옆에 남길 여백(시안 px). 글이 길어도 캡슐이 화면 밖으로 나가지 않는다.
        private const float ScreenMargin = 48;
        private static readonly Color Back = new Color(0, 0, 0, .8f);

        private readonly CanvasGroup _group;
        private readonly TMP_Text _text;
        private string _shown;
        private float _left;

        /// <summary>parent의 가운데에 숨긴 채로 짓는다.</summary>
        public PanelToast(RectTransform parent, TMP_FontAsset font)
        {
            Image toast = UIFactory.Image("Toast", parent, Back, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            toast.raycastTarget = false;
            if (WorkbenchUI.PillSprite)
            {
                toast.sprite = WorkbenchUI.PillSprite;
                toast.type = Image.Type.Sliced;
                toast.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (Height / 2);
            }
            toast.color = Back;
            Rect = toast.rectTransform;
            Rect.pivot = new Vector2(.5f, 1);
            Rect.sizeDelta = new Vector2(Padding * 2, Height);
            _group = toast.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _text = DesignUI.Text("Text", Rect, font, string.Empty, TextSize, Color.white, 0, 0, 800);
            _text.fontWeight = FontWeight.SemiBold;
            _text.alignment = TextAlignmentOptions.Center;
            _text.richText = false;
            var text = (RectTransform)_text.transform;
            // 글자 칸은 캡슐에서 좌우 여백을 뺀 자리다. 캡슐이 가장 넓어도 모자라면 글자를 줄인다.
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(Padding, 0);
            text.offsetMax = new Vector2(-Padding, 0);
            _text.fontSizeMin = MinTextSize;
            _text.fontSizeMax = TextSize;
            Rect.gameObject.SetActive(false);
        }

        /// <summary>캡슐. 쓰는 쪽이 자리(anchoredPosition)를 정한다.</summary>
        public RectTransform Rect { get; }

        /// <summary>떠 있는 글. 없으면 null.</summary>
        public string ShownText => Rect && Rect.gameObject.activeSelf ? _shown : null;

        /// <summary>
        /// 안내를 잠깐 띄운다. 글자 너비에 맞춰 캡슐을 늘리고, 한 줄로 넘치면 두 줄로 나눠 캡슐을 높인다. 빈 글이면 아무 일도 하지 않는다.
        /// </summary>
        public void Show(string text)
        {
            if (!Rect || string.IsNullOrEmpty(text)) return;
            // 꺼진 글자는 너비를 재지 못하므로 먼저 켠다.
            Rect.gameObject.SetActive(true);
            _shown = text;
            _text.enableAutoSizing = false;
            _text.fontSize = TextSize;
            float maxWidth = DesignUI.Width - ScreenMargin * 2;
            string lines = text;
            float width = Measure(text);
            if (width + Padding * 2 > maxWidth) lines = SplitInTwo(text, out width);
            _text.text = lines;
            bool twoLines = lines.IndexOf('\n') >= 0;
            float height = twoLines && _text.font ? _text.GetPreferredValues(lines, 0, 0).y + LinePadding * 2 : Height;
            Rect.sizeDelta = new Vector2(Mathf.Min(maxWidth, width + Padding * 2), Mathf.Max(Height, height));
            // 두 줄로 나눠도 넘치면(띄어쓰기 없는 아주 긴 글) 그때만 글자를 줄인다
            _text.enableAutoSizing = width + Padding * 2 > maxWidth;
            _left = Seconds;
            _group.alpha = 1;
            Rect.SetAsLastSibling();
        }

        // 글꼴이 없으면(TMP 기본 글꼴도 없는 테스트) 잴 수 없으니 글자 수로 어림한다.
        private float Measure(string line) => _text.font ? _text.GetPreferredValues(line, 0, 0).x : line.Length * TextSize;

        /// <summary>
        /// 두 줄 중 긴 줄이 가장 짧아지는 자리에서 나눈다. 문장 끝(". " 등)을 먼저 보고, 없으면 띄어쓰기에서 나눈다.
        /// 한국어는 글자마다 줄이 바뀌어 단어 중간이 끊기므로 자동 줄바꿈 대신 직접 나눈다.
        /// </summary>
        /// <param name="width">나눈 두 줄 중 긴 줄의 너비. 나눌 자리가 없으면 한 줄 너비.</param>
        private string SplitInTwo(string text, out float width)
        {
            string best = text;
            width = Measure(text);
            foreach (bool sentenceOnly in new[] { true, false })
            {
                for (int i = 1; i < text.Length - 1; i++)
                {
                    if (text[i] != ' ') continue;
                    if (sentenceOnly && ".?!".IndexOf(text[i - 1]) < 0) continue;
                    string first = text.Substring(0, i), second = text.Substring(i + 1);
                    float longer = Mathf.Max(Measure(first), Measure(second));
                    if (longer >= width) continue;
                    width = longer;
                    best = first + "\n" + second;
                }
                // 문장 끝에서 나눠 화면에 들어가면 그대로 쓴다
                if (best != text && width + Padding * 2 <= DesignUI.Width - ScreenMargin * 2) break;
            }
            return best;
        }

        /// <summary>바로 걷는다.</summary>
        public void Hide()
        {
            _left = 0;
            if (Rect) Rect.gameObject.SetActive(false);
        }

        /// <summary>남은 시간을 줄이고, 끝나 갈 때 흐리게 해 걷는다.</summary>
        /// <param name="delta">지난 프레임부터 흐른 시간(초).</param>
        public void Tick(float delta)
        {
            if (!Rect || !Rect.gameObject.activeSelf) return;
            _left -= delta;
            _group.alpha = Mathf.Clamp01(_left / Fade);
            if (_left <= 0) Hide();
        }
    }
}
