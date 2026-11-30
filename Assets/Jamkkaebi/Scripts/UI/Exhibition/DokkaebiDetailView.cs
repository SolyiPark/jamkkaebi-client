using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 도깨비 상세 화면의 표시. 머리띠(닫기·이름·선명도), 말풍선, 수치 요약 한 줄, 선택지 버튼을 전시관 위에 띄운다.
    /// </summary>
    /// <remarks>
    /// 모두 떠 있는 요소다. 패널 배경이 없어 버튼·말풍선·배지가 놓인 자리 말고는 전시관이 그대로 보인다.
    /// 빈 곳을 누르면 뒤의 전시관으로 넘어가고, 그 탭을 무시하는 것은 하우징의 잠금이 맡는다.
    /// 세로 위치는 화면 위에서부터의 비율로 잡는다: 머리띠 0~8%, 말풍선 8~18%, 도깨비 18~47%, 수치 요약 51~57%, 버튼 61~96%.
    /// </remarks>
    public sealed class DokkaebiDetailView
    {
        /// <summary>대사를 기다리는 동안 말풍선에 띄우는 글자.</summary>
        public const string WaitingText = "…";

        /// <summary>교감 요소(수치 요약과 버튼)가 시작하는 높이. 화면 위에서부터의 비율이다. 도깨비는 이 위에 선다.</summary>
        public const float ChoicesTop = .51f;

        /// <summary>말풍선 글자 크기. 대사가 말풍선에 들어가는 동안은 이 크기다.</summary>
        public const int BubbleFontSize = 24;

        /// <summary>말풍선을 한도까지 늘려도 넘치는 대사에서 줄일 수 있는 가장 작은 글자 크기.</summary>
        public const int MinBubbleFontSize = 18;

        /// <summary>말풍선의 기본 높이. 화면 높이에 대한 비율이다(화면 위에서부터 8~18%).</summary>
        public const float BubbleHeight = .10f;

        /// <summary>긴 대사에서 말풍선이 늘어날 수 있는 높이의 한도(8~22%). 도깨비 머리(18%~) 위쪽을 조금 덮는 데서 멈춘다.</summary>
        public const float MaxBubbleHeight = .14f;

        private static readonly Vector2 BubblePadding = new Vector2(14, 6);

        private static readonly Color ButtonColor = new Color(.25f, .35f, .26f, .96f);
        private static readonly Color EmphasisColor = new Color(.75f, .49f, .19f, .98f);
        private static readonly Color CloseColor = new Color(.2f, .22f, .2f, .9f);
        private static readonly Color BubbleColor = new Color(1, 1, .96f, .96f);
        private static readonly Color BubbleInk = new Color(.16f, .18f, .16f);
        private static readonly Color FloatingInk = new Color(.13f, .15f, .14f);
        private static readonly Color HaloColor = new Color(1, 1, 1, .85f);
        private static readonly Color ClearColor = new Color(.24f, .5f, .38f, .95f);
        private static readonly Color FadedColor = new Color(.72f, .55f, .2f, .95f);
        private static readonly Color ResealedColor = new Color(.45f, .3f, .5f, .95f);
        private static readonly Color UnknownColor = new Color(.35f, .35f, .35f, .9f);

        private readonly RectTransform _canvas;
        private readonly Font _font;
        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly RectTransform _header;
        private readonly RectTransform _panel;
        private readonly Image _badge;
        private readonly GameObject _bubble;
        private readonly RectTransform _bubbleRect;

        public bool IsVisible => _root && _root.gameObject.activeSelf;
        public Text NameLabel { get; }
        public Text ClarityLabel { get; }
        public Text SummaryLabel { get; }
        public Text BubbleLabel { get; }
        public Button CloseButton { get; }
        public Button AskStatusButton { get; }
        public Button ListenStoryButton { get; }
        public Button WorkbenchButton { get; }

        /// <summary>말풍선이 보이는지. 대사가 없는 반응이면 숨긴다.</summary>
        public bool BubbleVisible => _bubble && _bubble.activeSelf;

        /// <summary>작업대 상세로 버튼이 강조색인지.</summary>
        public bool WorkbenchEmphasized { get; private set; }

        public event Action CloseClicked;
        public event Action AskStatusClicked;
        public event Action ListenStoryClicked;
        public event Action WorkbenchClicked;

        /// <exception cref="ArgumentNullException">canvas가 null인 경우.</exception>
        public DokkaebiDetailView(RectTransform canvas, Font font)
        {
            _canvas = canvas ? canvas : throw new ArgumentNullException(nameof(canvas));
            _font = font;
            _root = UIFactory.Rect("Dokkaebi Detail", canvas, Vector2.zero, Vector2.one);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            // 머리띠: 띠 배경 없이 닫기 버튼·이름·배지만 띄운다.
            _header = UIFactory.Rect("Header", _root, new Vector2(0, .92f), Vector2.one);
            CloseButton = AddButton(_header, "Close", "×", 34, new Vector2(.03f, .12f), new Vector2(.17f, .88f), CloseColor,
                () => CloseClicked?.Invoke());
            NameLabel = UIFactory.Label("Name", _header, font, "", 30, FloatingInk, new Vector2(.19f, 0), new Vector2(.73f, 1));
            NameLabel.fontStyle = FontStyle.Bold;
            NameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            AddOutline(NameLabel);
            _badge = UIFactory.Image("Clarity", _header, UnknownColor, new Vector2(.75f, .2f), new Vector2(.97f, .8f));
            ClarityLabel = UIFactory.Label("Label", _badge.rectTransform, font, "", 22, Color.white, Vector2.zero, Vector2.one);

            // 말풍선: 도깨비 머리 위.
            var bubble = UIFactory.Image("Bubble", _root, BubbleColor, new Vector2(.15f, .92f - BubbleHeight), new Vector2(.85f, .92f));
            _bubble = bubble.gameObject;
            _bubbleRect = bubble.rectTransform;
            BubbleLabel = UIFactory.Label("Line", bubble.rectTransform, font, "", BubbleFontSize, BubbleInk, Vector2.zero, Vector2.one,
                new Vector2(BubblePadding.x, BubblePadding.y), new Vector2(-BubblePadding.x, -BubblePadding.y));
            // 대사는 일반 텍스트다. 닉네임에 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            BubbleLabel.supportRichText = false;
            // 말풍선을 한도까지 늘려도 넘치는 대사는 글자를 줄여 넣는다. 들어가는 대사는 원래 크기 그대로다.
            BubbleLabel.resizeTextForBestFit = true;
            BubbleLabel.resizeTextMinSize = MinBubbleFontSize;
            BubbleLabel.resizeTextMaxSize = BubbleFontSize;

            // 교감 요소: 판 배경 없이 수치 요약 글과 버튼만 띄운다.
            _panel = UIFactory.Rect("Choices", _root, Vector2.zero, new Vector2(1, 1 - ChoicesTop));
            SummaryLabel = UIFactory.Label("Summary", _panel, font, "", 24, FloatingInk,
                new Vector2(.06f, Y(.57f)), new Vector2(.94f, Y(.51f)));
            AddOutline(SummaryLabel);
            AskStatusButton = AddButton(_panel, "Ask Status", "안부 묻기", 26, new Vector2(.06f, Y(.70f)),
                new Vector2(.94f, Y(.61f)), ButtonColor, () => AskStatusClicked?.Invoke());
            ListenStoryButton = AddButton(_panel, "Listen Story", "이야기 듣기", 26, new Vector2(.06f, Y(.83f)),
                new Vector2(.94f, Y(.74f)), ButtonColor, () => ListenStoryClicked?.Invoke());
            WorkbenchButton = AddButton(_panel, "Workbench", "작업대 상세로 ▶", 26, new Vector2(.06f, Y(.96f)),
                new Vector2(.94f, Y(.87f)), ButtonColor, () => WorkbenchClicked?.Invoke());

            _root.gameObject.SetActive(false);
        }

        /// <summary>화면 위에서부터의 비율을 교감 요소 묶음(화면 아래쪽) 안의 세로 앵커로 바꾼다.</summary>
        private static float Y(float fromTop) => (1 - fromTop) / (1 - ChoicesTop);

        /// <summary>값을 그리고 화면을 띄운다. 이미 떠 있으면 내용만 바꾼다. 말풍선은 건드리지 않는다.</summary>
        /// <exception cref="ArgumentNullException">data가 null인 경우.</exception>
        public void Render(DokkaebiDetailData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            NameLabel.text = data.Name;
            ClarityLabel.text = data.ClarityLabel;
            _badge.color = BadgeColor(data.Clarity);
            SummaryLabel.text = data.Summary;
            AskStatusButton.gameObject.SetActive(data.ShowAskStatus);
            ListenStoryButton.gameObject.SetActive(data.ShowListenStory);
            WorkbenchEmphasized = data.EmphasizeWorkbench;
            WorkbenchButton.targetGraphic.color = data.EmphasizeWorkbench ? EmphasisColor : ButtonColor;
            if (IsVisible) return;
            _root.SetAsLastSibling();
            // 캔버스의 지금 레이어를 따른다. 셸이 탭 레이어를 이 화면을 만든 뒤에 정할 수 있다.
            MirrorSceneRoot.SetLayer(_root, _canvas.gameObject.layer);
            _root.gameObject.SetActive(true);
        }

        /// <summary>대사를 기다리는 동안 말줄임을 띄운다.</summary>
        public void ShowWaiting() => SetBubble(WaitingText);

        /// <summary>대사를 띄운다. 비었으면 말풍선을 숨긴다.</summary>
        public void ShowLine(string text) => SetBubble(text);

        private void SetBubble(string text)
        {
            bool visible = !string.IsNullOrEmpty(text);
            BubbleLabel.text = visible ? text : "";
            _bubble.SetActive(visible);
            FitBubble();
        }

        /// <summary>
        /// 말풍선 높이를 대사의 줄 수에 맞춘다. 위쪽(머리띠 아래)은 그대로 두고 아래로 늘리며, 도깨비 머리를 가리지 않게 한도를 둔다.
        /// 한도까지 늘려도 넘치는 대사는 글자 크기 자동 맞춤이 줄여 넣는다.
        /// </summary>
        private void FitBubble()
        {
            float screenHeight = _root.rect.height;
            float extra = 0;
            if (BubbleLabel.text.Length > 0 && screenHeight > 0 && BubbleLabel.rectTransform.rect.width > 0)
            {
                // 원래 글자 크기로 몇 줄이 되는지 잰다. 자동 맞춤이 켜져 있으면 줄인 크기로 재므로 잠깐 끈다.
                BubbleLabel.resizeTextForBestFit = false;
                float needed = BubbleLabel.preferredHeight + BubblePadding.y * 2;
                BubbleLabel.resizeTextForBestFit = true;
                extra = Mathf.Clamp(needed - screenHeight * BubbleHeight, 0, screenHeight * (MaxBubbleHeight - BubbleHeight));
            }
            _bubbleRect.offsetMin = new Vector2(0, -extra);
        }

        /// <summary>대사를 요청하는 두 선택지를 누를 수 있게 하거나 잠근다. 닫기와 작업대 상세로는 늘 누를 수 있다.</summary>
        public void SetChoicesInteractable(bool interactable)
        {
            AskStatusButton.interactable = interactable;
            ListenStoryButton.interactable = interactable;
        }

        /// <summary>등장 정도를 적용한다. 0이면 머리띠는 위로, 교감 요소는 아래로 밀려 투명하고 1이면 제자리에 다 보인다.</summary>
        public void SetReveal(float progress)
        {
            float t = Mathf.Clamp01(progress);
            _group.alpha = t;
            _header.anchoredPosition = new Vector2(0, (1 - t) * 40);
            _panel.anchoredPosition = new Vector2(0, -(1 - t) * 60);
        }

        public void Hide()
        {
            if (!_root) return;
            SetBubble(null);
            _root.gameObject.SetActive(false);
        }

        /// <summary>화면 오브젝트를 없앤다.</summary>
        public void Destroy()
        {
            if (!_root) return;
            // 에디터 테스트에서는 Destroy를 쓸 수 없다.
            if (Application.isPlaying) UnityEngine.Object.Destroy(_root.gameObject);
            else UnityEngine.Object.DestroyImmediate(_root.gameObject);
        }

        private static Color BadgeColor(Clarity? clarity) => clarity switch
        {
            Clarity.Clear => ClearColor,
            Clarity.Faded => FadedColor,
            Clarity.Resealed => ResealedColor,
            _ => UnknownColor
        };

        private static void AddOutline(Text label)
        {
            // 배경 판이 없어 전시관 위에 글이 바로 놓인다. 짙은 글자에 밝은 테두리를 둘러 밝은 배경과 어두운 배경 모두에서 읽히게 한다.
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = HaloColor;
            outline.effectDistance = new Vector2(1, -1);
        }

        private Button AddButton(RectTransform parent, string name, string label, int size, Vector2 min, Vector2 max,
            Color color, Action clicked)
        {
            var image = UIFactory.Image(name, parent, color, min, max);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => clicked());
            UIFactory.Label("Label", image.rectTransform, _font, label, size, Color.white, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
