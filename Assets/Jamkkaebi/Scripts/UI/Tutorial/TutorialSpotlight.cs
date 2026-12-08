using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼 안내 오버레이. 화면을 어둡게 덮고 강조할 곳에 동그라미 구멍을 뚫은 뒤 말풍선을 띄운다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 캔버스(Overlay) 맨 위에 붙인다. 씬에 두지 않고 처음 쓸 때 짓는다.</item>
    /// <item>구멍은 가운데가 뚫린 동그라미 그림(<see cref="CutoutResolution"/> 크기, 처음 지을 때 만든다)을 구멍 자리에 놓고 그 밖을 판으로 메운다.</item>
    /// <item>
    /// 어두운 층은 터치를 받지 않는다. 구멍을 감싼 사각형 바깥에만 투명한 막을 두어, 구멍 안의 터치는 아래(탭 화면의 <see cref="MirrorInput"/>,
    /// 셸의 바)로 그대로 간다. 동그라미 밖이어도 그 사각형 안(네 모서리)이면 통과한다.
    /// </item>
    /// <item>동그라미와 판을 이어 붙여도 한 번만 어두워지도록 투명도는 묶음(CanvasGroup) 하나로 건다(타이틀 덮개와 같은 방식).</item>
    /// </list>
    /// </remarks>
    public sealed class TutorialSpotlight
    {
        /// <summary>어두운 층의 불투명도. 타이틀 덮개와 같다.</summary>
        public const float DimOpacity = TitleView.CoverOpacity;

        public const float BubbleWidth = 840;
        public const float BubblePadding = 48;
        public const float MessageSize = 44;
        public const float SpeakerSize = 160;

        /// <summary>말풍선(흰 둥근 네모)의 모서리 반지름.</summary>
        public const float BubbleRadius = 40;

        /// <summary>동그라미 구멍 그림의 한 변(픽셀). 구멍 지름보다 조금 작아도 가장자리만 살짝 부드러워진다.</summary>
        public const int CutoutResolution = 256;

        /// <summary>구멍 없이 말만 할 때 말풍선 밖 아래(어두운 층 위)에 흰 글씨로 띄우는 안내.</summary>
        public const string ContinueHint = "화면을 터치하세요";
        public const float HintSize = 32;

        /// <summary>말풍선과 그 아래 안내 사이 간격.</summary>
        public const float HintGap = 24;

        private readonly Image _cutout;
        private readonly Image[] _fills = new Image[4];
        private readonly RectTransform _blockers;
        private readonly Image[] _blocks = new Image[4];
        private readonly Image _tapCatcher;
        private readonly Image _speaker;
        private readonly TMP_Text _hint;
        private Action _tapped;

        /// <summary>오버레이 전체. 부모를 가득 채운다.</summary>
        public RectTransform Root { get; }

        /// <summary>말풍선.</summary>
        public RectTransform Bubble { get; }

        /// <summary>말풍선 글.</summary>
        public TMP_Text Message { get; }

        /// <summary>지금 뚫린 구멍(오버레이 왼쪽 아래 기준, 캔버스 단위). 구멍 없이 말하거나 숨겼으면 null.</summary>
        public Rect? Hole { get; private set; }

        /// <summary>떠 있는지.</summary>
        public bool IsShowing => Root && Root.gameObject.activeSelf;

        /// <param name="parent">셸 캔버스. 오버레이가 이것을 가득 채운다.</param>
        /// <param name="messageFont">말풍선 글꼴. 세종학당체 Regular를 쓴다. 없으면 TMP 기본 글꼴이다(테스트).</param>
        /// <param name="hintFont">넘어가기 안내 글꼴. Pretendard(팝업 본문 글꼴)를 쓴다. 없으면 TMP 기본 글꼴이다(테스트).</param>
        /// <exception cref="ArgumentNullException">parent가 null인 경우.</exception>
        public TutorialSpotlight(RectTransform parent, TMP_FontAsset messageFont, TMP_FontAsset hintFont)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));

            Root = UIFactory.Rect("Tutorial Spotlight", parent, Vector2.zero, Vector2.one);

            RectTransform dim = UIFactory.Rect("Dim", Root, Vector2.zero, Vector2.one);
            CanvasGroup dimGroup = dim.gameObject.AddComponent<CanvasGroup>();
            dimGroup.alpha = DimOpacity;
            dimGroup.blocksRaycasts = false;
            dimGroup.interactable = false;
            _cutout = UIFactory.Image("Cutout", dim, Color.black, Vector2.zero, Vector2.zero);
            _cutout.sprite = CreateCutout();
            for (int i = 0; i < _fills.Length; i++)
                _fills[i] = UIFactory.Image("Fill " + i, dim, Color.black, Vector2.zero, Vector2.zero);

            // 구멍 밖의 터치를 막는 투명한 막. 그림이 없어도 터치를 받는다.
            _blockers = UIFactory.Rect("Blockers", Root, Vector2.zero, Vector2.one);
            for (int i = 0; i < _blocks.Length; i++)
            {
                _blocks[i] = UIFactory.Image("Block " + i, _blockers, Color.clear, Vector2.zero, Vector2.zero);
                _blocks[i].raycastTarget = true;
            }

            // 구멍 없이 말할 때 화면 어디를 눌러도 넘어가게 한다.
            _tapCatcher = UIFactory.Image("Tap Catcher", Root, Color.clear, Vector2.zero, Vector2.one);
            DesignUI.Button(_tapCatcher, OnTapped);
            _tapCatcher.gameObject.SetActive(false);

            // 말풍선은 테두리 없는 흰 둥근 네모다. 작업대의 둥근 9-slice 그림을 반지름만 바꿔 쓴다.
            Image bubble = UIFactory.Image("Bubble", Root, Color.white, Vector2.zero, Vector2.zero);
            bubble.sprite = WorkbenchUI.PillSprite;
            bubble.type = Image.Type.Sliced;
            bubble.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / BubbleRadius;
            Bubble = bubble.rectTransform;
            Bubble.anchorMin = Bubble.anchorMax = Vector2.zero;
            Bubble.pivot = Vector2.zero;

            _speaker = UIFactory.Image("Speaker", Bubble, Color.white, Vector2.zero, Vector2.zero);
            _speaker.preserveAspect = true;
            _speaker.gameObject.SetActive(false);

            Message = NewText("Message", Bubble, messageFont, MessageSize, CommonPopup.TextInk);
            Message.alignment = TextAlignmentOptions.Center;
            // 안내는 말풍선 밖 어두운 층 위에 놓으므로 흰 글씨다.
            _hint = NewText("Hint", Root, hintFont, HintSize, Color.white);
            _hint.alignment = TextAlignmentOptions.Center;
            _hint.text = ContinueHint;

            Root.gameObject.SetActive(false);
        }

        /// <summary>말하는 이의 그림. 없으면 글만 보인다.</summary>
        public void SetSpeaker(Sprite speaker)
        {
            _speaker.sprite = speaker;
            _speaker.gameObject.SetActive(speaker);
        }

        /// <summary>
        /// screenRect(화면 픽셀)를 감싸는 동그라미 구멍을 뚫고 말풍선을 띄운다. 구멍 안만 누를 수 있다.
        /// 강조할 곳이 움직이면 매 프레임 다시 불러도 된다.
        /// </summary>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Point(Rect screenRect, string message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));

            Show();
            _tapped = null;
            _tapCatcher.gameObject.SetActive(false);
            _blockers.gameObject.SetActive(true);
            LayoutBubble(message, CutHole(screenRect), false);
        }

        /// <summary>구멍 없이 화면을 어둡게 덮고 말한다. 화면 어디든 누르면 tapped를 한 번 부른다.</summary>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Say(string message, Action tapped) => Say(message, null, tapped);

        /// <summary>
        /// screenRect(화면 픽셀)를 동그라미로 보이며 말한다. 구멍 안도 누를 수 없고, 화면 어디든 누르면 tapped를 한 번 부른다.
        /// 무엇을 가리키는지 보여 주기만 하는 설명에 쓴다. screenRect가 null이면 구멍 없이 화면 전체를 어둡게 덮는다.
        /// </summary>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Say(string message, Rect? screenRect, Action tapped)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));

            Show();
            _tapped = tapped;
            _blockers.gameObject.SetActive(false);
            _tapCatcher.gameObject.SetActive(true);
            if (screenRect.HasValue)
            {
                LayoutBubble(message, CutHole(screenRect.Value), true);
                return;
            }

            Hole = null;
            _cutout.gameObject.SetActive(false);
            Rect bounds = Bounds;
            Place(_fills[0].rectTransform, bounds);
            for (int i = 1; i < _fills.Length; i++) Place(_fills[i].rectTransform, new Rect(bounds.position, Vector2.zero));
            LayoutBubble(message, null, true);
        }

        /// <summary>screenRect를 감싸는 동그라미 구멍을 뚫고, 그 밖을 어둡게 덮는다. 구멍 밖의 막도 같은 자리에 놓는다.</summary>
        /// <returns>오버레이 좌표의 구멍(바깥 정사각형).</returns>
        private Rect CutHole(Rect screenRect)
        {
            Rect bounds = Bounds;
            Rect hole = TutorialSpotlightLayout.HoleFor(ToLocal(screenRect));
            Hole = hole;
            _cutout.gameObject.SetActive(true);
            Place(_cutout.rectTransform, hole);
            // 판과 막은 같은 사각형(구멍의 바깥 정사각형) 밖을 덮는다.
            Rect[] around = TutorialSpotlightLayout.Surround(bounds, hole);
            for (int i = 0; i < _fills.Length; i++) Place(_fills[i].rectTransform, around[i]);
            for (int i = 0; i < _blocks.Length; i++) Place(_blocks[i].rectTransform, around[i]);
            return hole;
        }

        /// <summary>오버레이를 숨긴다. 다시 띄울 때까지 터치를 막지 않는다.</summary>
        public void Hide()
        {
            _tapped = null;
            Hole = null;
            if (!Root) return;
            Root.gameObject.SetActive(false);
        }

        /// <summary>오버레이를 지운다.</summary>
        public void Destroy()
        {
            _tapped = null;
            if (_cutout && _cutout.sprite)
            {
                Texture2D texture = _cutout.sprite.texture;
                DestroyObject(_cutout.sprite);
                DestroyObject(texture);
            }
            if (Root) DestroyObject(Root.gameObject);
        }

        /// <summary>화면 픽셀 사각형을 오버레이 좌표(왼쪽 아래 기준, 캔버스 단위)로 바꾼다.</summary>
        public Rect ToLocal(Rect screenRect)
        {
            Canvas canvas = Root.GetComponentInParent<Canvas>();
            canvas = canvas ? canvas.rootCanvas : null;
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screenRect.min, camera, out Vector2 min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screenRect.max, camera, out Vector2 max);
            Vector2 origin = Root.rect.min;
            return Rect.MinMaxRect(min.x - origin.x, min.y - origin.y, max.x - origin.x, max.y - origin.y);
        }

        private Rect Bounds => new Rect(Vector2.zero, Root.rect.size);

        private void Show()
        {
            Root.gameObject.SetActive(true);
            // 프로필 바·하단 탭보다 위에 둔다.
            Root.SetAsLastSibling();
        }

        private void LayoutBubble(string message, Rect? hole, bool withHint)
        {
            bool speaker = _speaker.gameObject.activeSelf;
            float textLeft = BubblePadding + (speaker ? SpeakerSize + BubblePadding / 2 : 0);
            float textWidth = BubbleWidth - textLeft - BubblePadding;
            Message.text = message;
            float textHeight = Mathf.Ceil(Message.GetPreferredValues(message, textWidth, 0).y);
            float height = Mathf.Max(textHeight, speaker ? SpeakerSize : 0) + 2 * BubblePadding;
            float hintHeight = withHint ? HintSize * 1.6f : 0;

            // 안내가 붙으면 그 자리까지 한 덩어리로 화면 안에 들게 잡고, 말풍선은 그 위쪽에 놓는다.
            float below = withHint ? HintGap + hintHeight : 0;
            Rect block = TutorialSpotlightLayout.BubbleFor(Bounds, hole, new Vector2(BubbleWidth, height + below));
            var bubble = new Rect(block.x, block.y + below, BubbleWidth, height);
            Place(Bubble, bubble);
            Bubble.SetAsLastSibling();
            float top = height - BubblePadding;
            Place(Message.rectTransform, new Rect(textLeft, top - Mathf.Max(textHeight, speaker ? SpeakerSize : 0),
                textWidth, Mathf.Max(textHeight, speaker ? SpeakerSize : 0)));
            if (speaker) Place(_speaker.rectTransform, new Rect(BubblePadding, top - SpeakerSize, SpeakerSize, SpeakerSize));
            _hint.gameObject.SetActive(withHint);
            if (withHint)
            {
                Place(_hint.rectTransform, new Rect(block.x, block.y, BubbleWidth, hintHeight));
                _hint.rectTransform.SetAsLastSibling();
            }
        }

        private void OnTapped()
        {
            Action tapped = _tapped;
            _tapped = null;
            tapped?.Invoke();
        }

        private static TMP_Text NewText(string name, RectTransform parent, TMP_FontAsset font, float size, Color color)
        {
            RectTransform rect = UIFactory.Rect(name, parent, Vector2.zero, Vector2.zero);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        /// <summary>
        /// 가운데가 투명한 동그라미로 뚫리고 그 밖은 불투명한 흰 정사각형 그림. 원 가장자리는 1픽셀 너비로 부드럽게 넘어간다.
        /// </summary>
        public static Sprite CreateCutout()
        {
            const int size = CutoutResolution;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tutorial Cutout",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            float center = (size - 1) / 2f;
            // 원이 그림 끝에 닿지 않게 반지름을 한 픽셀 줄여, 그림 가장자리는 둘레의 판과 똑같이 어둡게 이어지게 한다.
            float radius = size / 2f - 1;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(distance - radius + .5f) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static void DestroyObject(Object target)
        {
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        // 부모의 왼쪽 아래를 원점으로 rect 자리에 놓는다.
        private static void Place(RectTransform target, Rect rect)
        {
            target.anchorMin = target.anchorMax = Vector2.zero;
            target.pivot = Vector2.zero;
            target.anchoredPosition = rect.position;
            target.sizeDelta = rect.size;
        }
    }
}
