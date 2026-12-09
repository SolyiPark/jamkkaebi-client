using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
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

        /// <summary>
        /// 더 짙게 덮을 때의 불투명도. 밝은 글자가 많은 화면(정화 성공 연출) 위에서 말할 때 뒤 글자가 말풍선·안내와 겹쳐 보이지 않게 한다.
        /// </summary>
        public const float DeepDimOpacity = .85f;

        /// <summary>말풍선 기본 너비. 줄 끝 몇 글자만 넘치면 <see cref="WidenChars"/>만큼까지 넓힌다.</summary>
        public const float BubbleWidth = 840;

        /// <summary>
        /// 한 줄이 이 글자 수(본문 크기 기준)만큼만 넘쳐 다음 줄로 밀려나면, 줄을 바꾸지 않고 말풍선을 넓혀 한 줄에 담는다.
        /// 화면 가장자리 여백을 넘지는 않는다.
        /// </summary>
        public const int WidenChars = 3;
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

        /// <summary>
        /// 한 안내 글을 말풍선 여러 개로 나누는 표시. 글은 <see cref="TutorialText.Bubbles"/>로 잇는다.
        /// <see cref="Say(string, Rect?, Action)"/>는 말풍선을 하나씩 띄워 화면을 누를 때마다 다음으로 넘기고,
        /// 마지막 말풍선에서 눌러야 tapped를 부른다. <see cref="Point"/>는 나누지 않고 한 말풍선에 줄을 바꿔 보인다.
        /// </summary>
        public const char BubbleBreak = '\f';

        /// <summary>글 안의 정성 아이콘 이름. <see cref="TutorialText.JeongseongIcon"/>의 sprite 태그가 쓴다.</summary>
        public const string JeongseongIconName = "jeongseong";

        /// <summary>글 안 아이콘의 높이. 말풍선 글꼴의 한글 한 글자(정) 높이에 대한 배율이다.</summary>
        public const float IconHeightRatio = 1.1f;

        /// <summary>글 안 아이콘 뒤의 빈 폭. 아이콘 높이에 대한 비율이다.</summary>
        public const float IconGapRatio = .08f;

        /// <summary>글자 높이를 잴 한글 글자. 정적 아틀라스에 든다.</summary>
        private const char MeasureChar = '정';

        private readonly Image _cutout;
        private readonly Sprite _circleCutout;   // 동그라미 구멍
        private readonly Sprite _roundedCutout;  // 가로로 긴 곳의 모서리가 둥근 네모 구멍(9-slice)
        private bool _wideHole;                  // 지금 구멍이 가로로 긴 곳의 네모 구멍인지. 말풍선을 바로 위에 둔다.
        private readonly CanvasGroup _dim;
        private readonly Image[] _fills = new Image[4];
        private readonly RectTransform _blockers;
        private readonly Image[] _blocks = new Image[4];
        private readonly Image _tapCatcher;
        private readonly Image _speaker;
        private readonly TMP_Text _hint;
        private readonly TMP_SpriteAsset _icons; // 말풍선 글 안의 아이콘. 그림이 없으면 null이고 아이콘 자리를 빼고 말한다.
        private Action _tapped;

        // 말하는 중인 말풍선들과 지금 보이는 순번. 가리키기(Point)나 숨기면 비운다.
        private string[] _bubbles;
        private int _bubble;
        // 다시 배치할 때 쓰는 마지막 배치 값. 화면 크기가 바뀌면 지금 말풍선 그대로 다시 놓는다.
        private Rect? _shownTarget;              // 밝힌 곳(화면 픽셀). 없으면 구멍 없이 덮었다.
        private bool _shownShaped;
        private string _shownText;               // 지금 말풍선에 보이는 글
        private bool _shownHint;
        private Vector2 _laidOutSize;            // 배치한 때의 오버레이 크기

        /// <summary>오버레이 전체. 부모를 가득 채운다.</summary>
        public RectTransform Root { get; }

        /// <summary>말풍선.</summary>
        public RectTransform Bubble { get; }

        /// <summary>말풍선 글.</summary>
        public TMP_Text Message { get; }

        /// <summary>지금 뚫린 구멍(오버레이 왼쪽 아래 기준, 캔버스 단위). 구멍 없이 말하거나 숨겼으면 null.</summary>
        public Rect? Hole { get; private set; }

        /// <summary>어둡게 덮는 층의 지금 불투명도.</summary>
        public float DimAlpha => _dim.alpha;

        /// <summary>떠 있는지.</summary>
        public bool IsShowing => Root && Root.gameObject.activeSelf;

        /// <param name="parent">셸 캔버스. 오버레이가 이것을 가득 채운다.</param>
        /// <param name="messageFont">말풍선 글꼴. 세종학당체 Regular를 쓴다. 없으면 TMP 기본 글꼴이다(테스트).</param>
        /// <param name="hintFont">넘어가기 안내 글꼴. Pretendard(팝업 본문 글꼴)를 쓴다. 없으면 TMP 기본 글꼴이다(테스트).</param>
        /// <param name="jeongseongIcon">글 안에 넣을 정성 아이콘. 없으면 아이콘 자리를 빼고 말한다(테스트).</param>
        /// <exception cref="ArgumentNullException">parent가 null인 경우.</exception>
        public TutorialSpotlight(RectTransform parent, TMP_FontAsset messageFont, TMP_FontAsset hintFont,
            Sprite jeongseongIcon = null)
        {
            if (!parent) throw new ArgumentNullException(nameof(parent));

            Root = UIFactory.Rect("Tutorial Spotlight", parent, Vector2.zero, Vector2.one);

            RectTransform dim = UIFactory.Rect("Dim", Root, Vector2.zero, Vector2.one);
            _dim = dim.gameObject.AddComponent<CanvasGroup>();
            _dim.alpha = DimOpacity;
            _dim.blocksRaycasts = false;
            _dim.interactable = false;
            _cutout = UIFactory.Image("Cutout", dim, Color.black, Vector2.zero, Vector2.zero);
            _circleCutout = CreateCutout();
            _roundedCutout = CreateRoundedCutout();
            _cutout.sprite = _circleCutout;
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
            _icons = CreateIcons(Message.font, jeongseongIcon);
            if (_icons) Message.spriteAsset = _icons;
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
        /// <param name="shaped">가로로 길지 않아도 동그라미 대신 그곳 모양대로(모서리가 둥근 네모) 밝힌다. 하단 탭 버튼에 쓴다.</param>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Point(Rect screenRect, string message, bool shaped = false)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));

            Show();
            _dim.alpha = DimOpacity;
            _tapped = null;
            _bubbles = null;
            _tapCatcher.gameObject.SetActive(false);
            _blockers.gameObject.SetActive(true);
            // 구멍을 눌러야 넘어가므로 말풍선을 나눌 수 없다. 나눈 글이 오면 한 말풍선에 줄을 바꿔 보인다.
            LayoutBubble(message.Replace(BubbleBreak, '\n'), CutHole(screenRect, shaped), false);
        }

        /// <summary>
        /// 구멍 없이 화면을 어둡게 덮고 말한다. 화면 어디든 누르면 tapped를 한 번 부른다.
        /// 말풍선이 여럿이면(<see cref="BubbleBreak"/>) 마지막 말풍선에서 눌렀을 때 부른다.
        /// </summary>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Say(string message, Action tapped) => Say(message, null, tapped);

        /// <summary>
        /// screenRect(화면 픽셀)를 동그라미로 보이며 말한다. 구멍 안도 누를 수 없고, 화면 어디든 누르면 tapped를 한 번 부른다.
        /// 무엇을 가리키는지 보여 주기만 하는 설명에 쓴다. screenRect가 null이면 구멍 없이 화면 전체를 어둡게 덮는다.
        /// 말풍선이 여럿이면(<see cref="BubbleBreak"/>) 첫 말풍선부터 띄우고, 누를 때마다 다음으로 넘겨 마지막에서 tapped를 부른다.
        /// </summary>
        /// <param name="shaped">가로로 길지 않아도 동그라미 대신 그곳 모양대로(모서리가 둥근 네모) 밝힌다. 알약 모양 표시에 쓴다.</param>
        /// <param name="deep">더 짙게(<see cref="DeepDimOpacity"/>) 덮는다.</param>
        /// <exception cref="ArgumentNullException">message가 null인 경우.</exception>
        public void Say(string message, Rect? screenRect, Action tapped, bool shaped = false, bool deep = false)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));

            Show();
            _dim.alpha = deep ? DeepDimOpacity : DimOpacity;
            _tapped = tapped;
            _bubbles = message.Split(BubbleBreak);
            _bubble = 0;
            _blockers.gameObject.SetActive(false);
            _tapCatcher.gameObject.SetActive(true);
            if (screenRect.HasValue)
            {
                LayoutBubble(_bubbles[0], CutHole(screenRect.Value, shaped), true);
                return;
            }

            CoverAll();
            LayoutBubble(_bubbles[0], null, true);
        }

        /// <summary>
        /// 화면 크기(오버레이 크기)가 마지막 배치 뒤로 바뀌었으면 가림막·구멍·말풍선을 다시 놓는다. 보이던 말풍선 순서는 그대로다.
        /// 매 프레임 불러도 된다.
        /// </summary>
        /// <returns>다시 놓았으면 true.</returns>
        public bool RelayoutIfResized()
        {
            if (!IsShowing || _shownText == null || Root.rect.size == _laidOutSize) return false;
            Relayout();
            return true;
        }

        /// <summary>
        /// 말하는 중에 밝힐 곳만 옮긴다(<see cref="Say(string, Rect?, Action, bool, bool)"/>로 띄운 말). 보이던 말풍선 순서는 그대로다.
        /// </summary>
        /// <param name="screenRect">새로 밝힐 곳(화면 픽셀). null이면 구멍 없이 덮는다.</param>
        public void Retarget(Rect? screenRect)
        {
            if (!IsShowing || _shownText == null) return;
            _shownTarget = screenRect;
            Relayout();
        }

        private void Relayout()
        {
            Rect? hole = _shownTarget.HasValue ? CutHole(_shownTarget.Value, _shownShaped) : null;
            if (!hole.HasValue) CoverAll();
            LayoutBubble(_shownText, hole, _shownHint);
        }

        /// <summary>구멍 없이 화면 전체를 어둡게 덮는다.</summary>
        private void CoverAll()
        {
            Hole = null;
            _shownTarget = null;
            _cutout.gameObject.SetActive(false);
            Rect bounds = Bounds;
            Place(_fills[0].rectTransform, bounds);
            for (int i = 1; i < _fills.Length; i++) Place(_fills[i].rectTransform, new Rect(bounds.position, Vector2.zero));
        }

        /// <summary>
        /// screenRect를 감싸는 동그라미 구멍을 뚫고, 그 밖을 어둡게 덮는다. 구멍 밖의 막도 같은 자리에 놓는다.
        /// 가로로 긴 곳(<see cref="TutorialSpotlightLayout.IsWide"/>)이나 shaped면 그 모양대로 모서리가 둥근 네모로 뚫는다.
        /// </summary>
        /// <returns>오버레이 좌표의 구멍(동그라미면 바깥 정사각형).</returns>
        private Rect CutHole(Rect screenRect, bool shaped = false)
        {
            _shownTarget = screenRect;
            _shownShaped = shaped;
            Rect bounds = Bounds;
            Rect target = ToLocal(screenRect);
            Rect hole = TutorialSpotlightLayout.HoleFor(target, shaped);
            Hole = hole;
            _wideHole = shaped || TutorialSpotlightLayout.IsWide(target);
            if (_wideHole)
            {
                _cutout.sprite = _roundedCutout;
                _cutout.type = Image.Type.Sliced;
                _cutout.pixelsPerUnitMultiplier = RoundedCutoutRadius / TutorialSpotlightLayout.CornerRadius(hole);
            }
            else
            {
                _cutout.sprite = _circleCutout;
                _cutout.type = Image.Type.Simple;
                _cutout.pixelsPerUnitMultiplier = 1;
            }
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
            _bubbles = null;
            _shownText = null;
            Hole = null;
            if (!Root) return;
            Root.gameObject.SetActive(false);
        }

        /// <summary>오버레이를 지운다.</summary>
        public void Destroy()
        {
            _tapped = null;
            foreach (Sprite sprite in new[] { _circleCutout, _roundedCutout })
            {
                if (!sprite) continue;
                Texture2D texture = sprite.texture;
                DestroyObject(sprite);
                DestroyObject(texture);
            }
            if (_icons)
            {
                DestroyObject(_icons.material);
                DestroyObject(_icons);
            }
            if (Root) DestroyObject(Root.gameObject);
        }

        /// <summary>말풍선 글에 아이콘이 있는지(정성 아이콘 그림을 받았는지).</summary>
        public bool HasIcons => _icons;

        /// <summary>
        /// 글 안 아이콘 묶음을 만든다. 아이콘은 글꼴의 한글 한 글자 높이보다 조금 크게, 세로 가운데를 그 글자의 가운데에 맞춘다.
        /// 줄 높이는 글꼴의 것을 그대로 써서 아이콘이 든 줄도 다른 줄과 간격이 같다.
        /// </summary>
        private static TMP_SpriteAsset CreateIcons(TMP_FontAsset font, Sprite icon)
        {
            if (!icon || !font) return null;
            Shader shader = Shader.Find("TextMeshPro/Sprite");
            if (!shader) return null;

            FaceInfo face = font.faceInfo;
            // 글자의 위·아래 끝(글꼴 단위). 그 글자가 없으면 대문자 높이를 쓴다.
            float top = face.capLine, bottom = 0;
            if (font.characterLookupTable.TryGetValue(MeasureChar, out TMP_Character character) && character.glyph != null)
            {
                GlyphMetrics glyph = character.glyph.metrics;
                top = glyph.horizontalBearingY;
                bottom = glyph.horizontalBearingY - glyph.height;
            }
            float height = (top - bottom) * IconHeightRatio;
            float middle = (top + bottom) / 2;

            Rect rect = icon.rect;
            Texture texture = icon.texture;
            try
            {
                // 아틀라스에 묶였으면 아틀라스 속 자리를 쓴다. 빽빽하게 묶인 그림은 자리를 몰라 원래 자리를 쓴다.
                if (icon.packed) rect = icon.textureRect;
            }
            catch (Exception) { }
            float width = rect.width * height / rect.height;

            var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = "Tutorial Icons";
            asset.hideFlags = HideFlags.DontSave;
            SetVersion(asset);
            asset.spriteSheet = texture;
            asset.faceInfo = face; // 글꼴과 같은 단위·줄 높이
            // 크기는 글꼴 단위로 적고 배율은 1로 둔다. TMP는 줄 높이(글꼴의 ascent)에도 글리프 배율을 곱하므로,
            // 배율로 크기를 맞추면 아이콘이 든 줄만 높아진다. 그림은 글리프 자리(GlyphRect)에서 잘라 이 크기로 늘린다.
            var metrics = new GlyphMetrics(width, height, 0, middle + height / 2, width + height * IconGapRatio);
            var spriteGlyph = new TMP_SpriteGlyph(0, metrics,
                new GlyphRect((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height), 1, 0, icon);
            asset.spriteGlyphTable.Add(spriteGlyph);
            asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, asset, spriteGlyph) { name = JeongseongIconName });
            asset.UpdateLookupTables();

            var material = new Material(shader) { name = "Tutorial Icons", hideFlags = HideFlags.DontSave };
            material.SetTexture(ShaderUtilities.ID_MainTex, texture);
            asset.material = material;
            return asset;
        }

        /// <summary>
        /// 실행 중에 만든 자산을 지금 형식으로 표시한다. 표시가 없으면 TMP가 옛 형식으로 여겨 표를 비우고 다시 만들려 한다.
        /// 버전을 쓰는 공개 API가 없어 리플렉션으로 넣는다.
        /// </summary>
        private static void SetVersion(TMP_SpriteAsset asset)
        {
            var property = typeof(TMP_Asset).GetProperty("version",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            property?.SetValue(asset, "1.1.0");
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
            _shownText = message;
            _shownHint = withHint;
            _laidOutSize = Root.rect.size;
            bool speaker = _speaker.gameObject.activeSelf;
            float textLeft = BubblePadding + (speaker ? SpeakerSize + BubblePadding / 2 : 0);
            float textWidth = BubbleWidth - textLeft - BubblePadding;
            if (!_icons) message = TutorialText.WithoutIcons(message);
            Message.text = message;
            float widest = Bounds.width - 2 * TutorialSpotlightLayout.EdgeMargin - textLeft - BubblePadding;
            textWidth = FitTextWidth(message, textWidth, widest);
            float bubbleWidth = textLeft + textWidth + BubblePadding;
            float textHeight = Mathf.Ceil(Message.GetPreferredValues(message, textWidth, 0).y);
            float height = Mathf.Max(textHeight, speaker ? SpeakerSize : 0) + 2 * BubblePadding;
            float hintHeight = withHint ? HintSize * 1.6f : 0;

            // 안내가 붙으면 그 자리까지 한 덩어리로 화면 안에 들게 잡고, 말풍선은 그 위쪽에 놓는다.
            float below = withHint ? HintGap + hintHeight : 0;
            Rect block = TutorialSpotlightLayout.BubbleFor(Bounds, hole, new Vector2(bubbleWidth, height + below),
                hole.HasValue && _wideHole);
            var bubble = new Rect(block.x, block.y + below, bubbleWidth, height);
            Place(Bubble, bubble);
            Bubble.SetAsLastSibling();
            float top = height - BubblePadding;
            Place(Message.rectTransform, new Rect(textLeft, top - Mathf.Max(textHeight, speaker ? SpeakerSize : 0),
                textWidth, Mathf.Max(textHeight, speaker ? SpeakerSize : 0)));
            if (speaker) Place(_speaker.rectTransform, new Rect(BubblePadding, top - SpeakerSize, SpeakerSize, SpeakerSize));
            _hint.gameObject.SetActive(withHint);
            if (withHint)
            {
                Place(_hint.rectTransform, new Rect(block.x, block.y, bubbleWidth, hintHeight));
                _hint.rectTransform.SetAsLastSibling();
            }
        }

        /// <summary>
        /// 글 폭. 줄(직접 바꾼 줄)마다 끝의 몇 글자(<see cref="WidenChars"/>)만 다음 줄로 밀려나면 그 줄이 덜 나뉘도록 폭을 넓힌다.
        /// 넓혀야 할 폭이 <paramref name="widest"/>를 넘으면 그 줄은 그대로 둔다.
        /// </summary>
        private float FitTextWidth(string message, float width, float widest)
        {
            float slack = WidenChars * MessageSize;
            float fitted = width;
            foreach (string line in message.Split('\n'))
            {
                float full = Message.GetPreferredValues(line).x;
                if (full <= width) continue;
                int rows = Mathf.CeilToInt(full / width);
                // 마지막 줄에 남는 폭이 몇 글자뿐이면 한 줄을 덜 쓰도록 넓힌다. 글자 단위로 나뉘므로 어림값이다.
                if (full - (rows - 1) * width > slack) continue;
                float need = Mathf.Ceil(full / (rows - 1)) + 1;
                if (need <= widest) fitted = Mathf.Max(fitted, need);
            }
            return fitted;
        }

        private void OnTapped()
        {
            // 다음 말풍선이 남았으면 오버레이를 걷지 않고 글만 바꾼다. 구멍 자리는 그대로다.
            if (_tapped != null && _bubbles != null && _bubble + 1 < _bubbles.Length)
            {
                _bubble++;
                LayoutBubble(_bubbles[_bubble], Hole, true);
                return;
            }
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

        /// <summary>모서리가 둥근 네모 구멍 그림의 모서리 반지름(텍셀). 9-slice 테두리도 이 크기다.</summary>
        public const int RoundedCutoutRadius = 64;

        /// <summary>
        /// 가운데가 모서리가 둥근 네모로 투명하고 네 모서리의 곡선 바깥만 불투명한 흰 9-slice 그림. 가로로 긴 곳의 구멍에 쓴다.
        /// 변은 끝까지 투명해 늘여도 가장자리에 선이 생기지 않고, 구멍 밖은 둘레의 판이 덮는다.
        /// </summary>
        public static Sprite CreateRoundedCutout()
        {
            const int radius = RoundedCutoutRadius;
            const int size = radius * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tutorial Rounded Cutout",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // 가장 가까운 모서리 원의 중심에서 잰 거리. 변 쪽은 원 중심과 같은 줄이라 반지름 안쪽이다.
                var p = new Vector2(x + .5f, y + .5f);
                var c = new Vector2(Mathf.Clamp(p.x, radius, size - radius), Mathf.Clamp(p.y, radius, size - radius));
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(Vector2.Distance(p, c) - radius + .5f) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            const float border = radius + 1;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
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
