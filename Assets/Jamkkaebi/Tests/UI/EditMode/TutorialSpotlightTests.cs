using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>튜토리얼 강조 구멍이 타이틀 덮개의 도깨비 구멍으로 강조할 곳을 감싸고, 구멍 밖만 막는지 확인한다.</summary>
    public sealed class TutorialSpotlightTests
    {
        private const string HintFontPath = "Assets/Jamkkaebi/Fonts/TMP/Pretendard-Medium SDF.asset";
        private const string FontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Regular SDF.asset";
        private static readonly Rect Screen = new Rect(0, 0, 1080, 2400);

        private GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            // Overlay 캔버스는 실행 환경의 화면 크기를 따라 커지므로(배치 모드는 작은 화면), 원점에 놓은 단위 배율
            // World Space 캔버스로 화면 좌표 = 캔버스 좌표가 되게 해 시안 크기에서 계산을 본다.
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)_canvas.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = Screen.size;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        [Test]
        public void JeongseongIconSitsInTheLineCenteredOnTheLetters()
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Jamkkaebi/Art/Home/Gacha/GachaPopupHeart.png");
            Assume.That(font && icon, "글꼴과 하트 그림이 있어야 한다");
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform, font, null, icon);
            try
            {
                Assert.That(spotlight.HasIcons, Is.True);
                spotlight.Say(TutorialText.Jeongseong, () => { });
                spotlight.Message.ForceMeshUpdate();
                TMP_TextInfo info = spotlight.Message.textInfo;
                TMP_CharacterInfo[] chars = info.characterInfo.Take(info.characterCount).ToArray();
                TMP_CharacterInfo heart = chars.Single(c => c.elementType == TMP_TextElementType.Sprite);
                TMP_CharacterInfo letter = chars.First(c => c.character == '정');
                Assert.That(heart.lineNumber, Is.Zero, "첫 줄 맨 앞");
                Assert.That(info.lineCount, Is.GreaterThanOrEqualTo(2));

                float heartMiddle = (heart.topLeft.y + heart.bottomLeft.y) / 2;
                float letterMiddle = (letter.topLeft.y + letter.bottomLeft.y) / 2;
                // 글자 사각형(topLeft~bottomLeft)은 SDF 여백까지 포함해 실제 글자보다 위아래로 크다. 높이는 글리프 크기로 잰다.
                // 여백은 위아래가 같아 가운데는 사각형으로 재도 된다. 그림 아이콘은 여백이 없다.
                float letterHeight = letter.textElement.glyph.metrics.height * letter.scale;
                Assert.That(heartMiddle, Is.EqualTo(letterMiddle).Within(letterHeight * .05f), "글자와 세로 가운데가 맞는다");
                Assert.That(heart.topLeft.y - heart.bottomLeft.y,
                    Is.EqualTo(letterHeight * TutorialSpotlight.IconHeightRatio).Within(letterHeight * .05f));
                Assert.That(info.lineInfo[0].lineHeight, Is.EqualTo(info.lineInfo[1].lineHeight).Within(.5f),
                    "아이콘이 든 줄도 다른 줄과 높이가 같다");
            }
            finally
            {
                spotlight.Destroy();
            }
        }

        [Test]
        public void WithoutTheIconTheMessageDropsItsPlace()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath), null);
            try
            {
                Assert.That(spotlight.HasIcons, Is.False);
                spotlight.Say(TutorialText.Jeongseong, () => { });
                Assert.That(spotlight.Message.text, Does.Not.Contain("<sprite"));
                Assert.That(spotlight.Message.text, Does.StartWith("'정성'이에요"));
            }
            finally
            {
                spotlight.Destroy();
            }
        }

        [Test]
        public void HoleIsACircleAroundTheWholeTarget()
        {
            var target = new Rect(800, 200, 170, 194);
            Rect hole = TutorialSpotlightLayout.HoleFor(target);

            Assert.That(hole.center.x, Is.EqualTo(target.center.x).Within(.01f));
            Assert.That(hole.center.y, Is.EqualTo(target.center.y).Within(.01f));
            Assert.That(hole.width, Is.EqualTo(hole.height), "동그라미라 바깥 사각형은 정사각형이다");
            // 강조할 곳의 네 모서리까지 원 안에 들어간다.
            Assert.That(Vector2.Distance(hole.center, target.max), Is.LessThan(hole.width / 2));

            Rect small = TutorialSpotlightLayout.HoleFor(new Rect(49, 600, 40, 40));
            Assert.That(small.width, Is.EqualTo(TutorialSpotlightLayout.MinHoleDiameter), "작은 아이콘도 동그라미가 눈에 띄게 키운다");
        }

        [Test]
        public void CutoutIsClearInsideTheCircleAndOpaqueOutside()
        {
            Sprite cutout = TutorialSpotlight.CreateCutout();
            Texture2D texture = cutout.texture;
            int size = TutorialSpotlight.CutoutResolution;
            Assert.That(texture.width, Is.EqualTo(size));
            Assert.That(texture.GetPixel(size / 2, size / 2).a, Is.EqualTo(0).Within(.01f), "가운데는 뚫려 있다");
            Assert.That(texture.GetPixel(0, 0).a, Is.EqualTo(1).Within(.01f), "모서리는 덮는다");
            Assert.That(texture.GetPixel(0, size / 2).a, Is.EqualTo(1).Within(.01f), "원이 그림 끝에 닿지 않아 둘레 판과 이어진다");
            Object.DestroyImmediate(cutout);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void SurroundCoversEverythingOutsideWithoutOverlap()
        {
            var inner = new Rect(-100, 300, 500, 400); // 왼쪽 화면 밖으로 넘친다
            Rect[] pieces = TutorialSpotlightLayout.Surround(Screen, inner);

            Assert.That(pieces, Has.Length.EqualTo(4));
            Assert.That(pieces[0].width, Is.EqualTo(0), "왼쪽은 덮을 곳이 없다");
            float clippedInner = 400 * 400; // 화면 안에 남은 inner 넓이
            float area = pieces.Sum(p => p.width * p.height);
            Assert.That(area, Is.EqualTo(Screen.width * Screen.height - clippedInner).Within(1f), "겹치지 않고 바깥을 모두 덮는다");
            for (int i = 0; i < pieces.Length; i++)
            for (int j = i + 1; j < pieces.Length; j++)
                Assert.That(pieces[i].Overlaps(pieces[j]), Is.False, $"{i}와 {j}가 겹친다");
        }

        [Test]
        public void BubbleSitsOppositeTheScreenHalfAndStaysOnScreen()
        {
            var size = new Vector2(840, 300);
            Rect low = TutorialSpotlightLayout.BubbleFor(Screen, new Rect(900, 100, 300, 300), size);
            Assert.That(low.yMin, Is.GreaterThan(400), "아래쪽 구멍이면 위에 띄운다");
            Assert.That(low.xMax, Is.LessThanOrEqualTo(Screen.xMax - TutorialSpotlightLayout.EdgeMargin), "화면 밖으로 나가지 않는다");

            Rect high = TutorialSpotlightLayout.BubbleFor(Screen, new Rect(100, 1900, 300, 300), size);
            Assert.That(high.yMax, Is.LessThan(1900), "위쪽 구멍이면 아래에 띄운다");
            Assert.That(high.xMin, Is.GreaterThanOrEqualTo(Screen.xMin + TutorialSpotlightLayout.EdgeMargin));

            Rect center = TutorialSpotlightLayout.BubbleFor(Screen, null, size);
            Assert.That(center.center.x, Is.EqualTo(Screen.center.x).Within(.01f));
            Assert.That(center.center.y, Is.EqualTo(Screen.center.y).Within(.01f));
        }

        [Test]
        public void TargetUnderADisabledCanvasCannotBeMeasured()
        {
            // 셸은 콘텐츠가 화면을 덮는 동안 오브젝트는 켜 둔 채 캔버스만 끈다.
            RectTransform panel = UIFactory.Rect("Panel", (RectTransform)_canvas.transform, Vector2.zero, Vector2.zero);
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(100, 200);
            panel.sizeDelta = new Vector2(300, 150);
            var nested = panel.gameObject.AddComponent<Canvas>();
            RectTransform button = UIFactory.Rect("Button", panel, Vector2.zero, Vector2.one);

            Rect? shown = TutorialTarget.ScreenRectOf(button);
            Assert.That(shown.HasValue, Is.True);
            Assert.That(shown.Value.center.x, Is.EqualTo(250).Within(.01f));
            Assert.That(shown.Value.center.y, Is.EqualTo(275).Within(.01f));

            nested.enabled = false;
            Assert.That(TutorialTarget.ScreenRectOf(button).HasValue, Is.False, "가까운 캔버스가 꺼졌으면 보이지 않는다");
            nested.enabled = true;
            _canvas.GetComponent<Canvas>().enabled = false;
            Assert.That(TutorialTarget.ScreenRectOf(button).HasValue, Is.False, "맨 위 캔버스가 꺼졌으면 보이지 않는다");
        }

        [Test]
        public void PointCutsACircleAndBlocksOnlyOutsideTheHole()
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Assert.That(font, Is.Not.Null, "말풍선은 세종학당체 Regular로 쓴다");
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform, font, null);

            var target = new Rect(800, 200, 160, 160);
            spotlight.Point(target, "상자를 눌러 첫 유물을 얻어 보세요");

            Assert.That(spotlight.IsShowing, Is.True);
            Assert.That(spotlight.Hole.HasValue, Is.True);
            Rect hole = spotlight.Hole.Value;
            Assert.That(hole.Contains(spotlight.ToLocal(target).center), Is.True, "강조할 곳의 가운데가 구멍 안에 있다");

            Image cutout = spotlight.Root.GetComponentsInChildren<Image>(true).First(i => i.name == "Cutout");
            Assert.That(cutout.gameObject.activeInHierarchy, Is.True);
            Assert.That(new Rect(cutout.rectTransform.anchoredPosition, cutout.rectTransform.sizeDelta), Is.EqualTo(hole),
                "동그라미 그림이 구멍 자리에 놓인다");
            Assert.That(cutout.raycastTarget, Is.False, "동그라미 그림은 터치를 받지 않는다(구멍까지 막지 않게)");
            Assert.That(spotlight.Root.GetComponentsInChildren<CanvasGroup>(true).Single().alpha, Is.EqualTo(TutorialSpotlight.DimOpacity));

            Image[] blocks = spotlight.Root.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Block ")).ToArray();
            Assert.That(blocks, Has.Length.EqualTo(4));
            Assert.That(blocks.All(b => b.raycastTarget && b.gameObject.activeInHierarchy), Is.True, "구멍 밖은 막는다");
            foreach (Image block in blocks)
            {
                Rect area = new Rect(block.rectTransform.anchoredPosition, block.rectTransform.sizeDelta);
                Assert.That(area.Overlaps(hole), Is.False, $"{block.name}이 구멍을 막는다");
            }

            Assert.That(spotlight.Message.text, Is.EqualTo("상자를 눌러 첫 유물을 얻어 보세요"));
            Assert.That(spotlight.Message.font, Is.SameAs(font));
            Assert.That(spotlight.Message.alignment, Is.EqualTo(TextAlignmentOptions.Center), "말풍선 글은 가운데 정렬이다");
            Image bubbleImage = spotlight.Bubble.GetComponent<Image>();
            Assert.That(bubbleImage.sprite, Is.SameAs(WorkbenchUI.PillSprite), "말풍선은 공용 팝업 틀이 아닌 흰 둥근 네모다");
            Assert.That(bubbleImage.color, Is.EqualTo(Color.white));
            Assert.That(bubbleImage.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(Hint(spotlight).gameObject.activeSelf, Is.False, "구멍을 가리킬 때는 넘어가기 안내가 없다");
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.Overlaps(hole), Is.False, "말풍선이 구멍을 가리지 않는다");

            spotlight.Hide();
            Assert.That(spotlight.IsShowing, Is.False);
            Assert.That(spotlight.Hole.HasValue, Is.False);
            spotlight.Destroy();
        }

        [Test]
        public void SayDimsEverythingAndContinuesOnTap()
        {
            var hintFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath);
            Assert.That(hintFont, Is.Not.Null);
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath), hintFont);
            int tapped = 0;

            spotlight.Say("잠든 도깨비를 깨워 주세요", () => tapped++);

            Assert.That(spotlight.Hole.HasValue, Is.False);
            Assert.That(spotlight.Root.GetComponentsInChildren<Image>(true).First(i => i.name == "Cutout").gameObject.activeSelf,
                Is.False, "구멍 없이 화면 전체를 덮는다");

            TMP_Text hint = Hint(spotlight);
            Assert.That(hint.gameObject.activeInHierarchy, Is.True);
            Assert.That(hint.text, Is.EqualTo(TutorialSpotlight.ContinueHint));
            Assert.That(hint.font, Is.SameAs(hintFont), "안내는 Pretendard다");
            Assert.That(hint.color, Is.EqualTo(Color.white), "어두운 층 위라 흰 글씨다");
            Assert.That(hint.transform.parent, Is.Not.SameAs(spotlight.Bubble), "말풍선 밖에 있다");
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Rect hintRect = new Rect(hint.rectTransform.anchoredPosition, hint.rectTransform.sizeDelta);
            Assert.That(hintRect.yMax, Is.LessThanOrEqualTo(bubble.yMin), "말풍선 아래에 놓인다");
            Assert.That(hintRect.center.x, Is.EqualTo(bubble.center.x).Within(.01f));
            Button catcher = spotlight.Root.GetComponentsInChildren<Button>(true).Single();
            Assert.That(catcher.gameObject.activeInHierarchy, Is.True, "화면 어디를 눌러도 넘어간다");
            catcher.onClick.Invoke();
            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(1), "한 번만 알린다");
            spotlight.Destroy();
        }

        [Test]
        public void SayAtASpotShowsTheCircleButContinuesOnAnyTap()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath));
            int tapped = 0;
            var target = new Rect(60, 2200, 200, 80);

            spotlight.Say("미니게임을 성공한 날이 이어지면\n연속 일수가 늘어나요", target, () => tapped++);

            Assert.That(spotlight.Hole.HasValue, Is.True, "가리킬 곳을 동그라미로 보인다");
            Rect hole = spotlight.Hole.Value;
            Assert.That(hole.Contains(spotlight.ToLocal(target).center), Is.True);
            Assert.That(spotlight.Root.GetComponentsInChildren<Image>(true).First(i => i.name == "Cutout").gameObject.activeSelf,
                Is.True);
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.Overlaps(hole), Is.False, "말풍선이 동그라미를 가리지 않는다");
            Assert.That(Hint(spotlight).gameObject.activeInHierarchy, Is.True, "말하는 것이라 넘어가기 안내가 붙는다");

            // 구멍 안도 누를 수 없고, 화면 어디를 눌러도 넘어간다.
            Assert.That(spotlight.Root.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Block "))
                .All(b => !b.gameObject.activeInHierarchy), Is.True, "구멍 밖만 막는 막은 쓰지 않는다");
            Button catcher = spotlight.Root.GetComponentsInChildren<Button>(true).Single();
            Assert.That(catcher.gameObject.activeInHierarchy, Is.True);
            Assert.That(catcher.GetComponent<RectTransform>().anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(catcher.GetComponent<RectTransform>().anchorMax, Is.EqualTo(Vector2.one), "화면 전체를 받는다");
            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(1));

            // 이어서 구멍 없이 말하면 동그라미를 걷는다.
            spotlight.Say("다음", null, () => { });
            Assert.That(spotlight.Hole.HasValue, Is.False);
            spotlight.Destroy();
        }

        [Test]
        public void ResizedScreenRelaysOutTheShownBubbleWithoutStartingOver()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath));
            int tapped = 0;
            var target = new Rect(60, 2200, 200, 80);
            spotlight.Say(TutorialText.Bubbles("하나", "둘"), target, () => tapped++);
            Button catcher = spotlight.Root.GetComponentsInChildren<Button>(true).Single();
            catcher.onClick.Invoke();
            Assert.That(spotlight.Message.text, Is.EqualTo("둘"));
            Assert.That(spotlight.RelayoutIfResized(), Is.False, "크기가 그대로면 다시 놓지 않는다");

            // 화면이 넓어지면 가림막이 새 화면 끝까지 덮고, 보이던 둘째 말풍선이 그대로 새 화면 안에 놓인다.
            var wide = new Vector2(1600, 2400);
            ((RectTransform)_canvas.transform).sizeDelta = wide;
            Assert.That(spotlight.RelayoutIfResized(), Is.True);
            Assert.That(spotlight.Message.text, Is.EqualTo("둘"), "말풍선 순서를 처음으로 되돌리지 않는다");
            Assert.That(tapped, Is.EqualTo(0));
            float right = spotlight.Root.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Fill "))
                .Max(f => f.rectTransform.anchoredPosition.x + f.rectTransform.sizeDelta.x);
            Assert.That(right, Is.EqualTo(wide.x).Within(.01f), "가림막이 넓어진 화면 끝까지 덮는다");
            Rect hole = spotlight.Hole.Value;
            Assert.That(hole.Contains(spotlight.ToLocal(target).center), Is.True);
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(new Rect(Vector2.zero, wide).Contains(bubble.min) && new Rect(Vector2.zero, wide).Contains(bubble.max),
                Is.True, "말풍선이 새 화면 안에 있다");
            Assert.That(bubble.Overlaps(hole), Is.False);

            // 짚을 곳만 옮겨도 말풍선 순서는 그대로다.
            var moved = new Rect(1200, 400, 200, 80);
            spotlight.Retarget(moved);
            Assert.That(spotlight.Hole.Value.Contains(spotlight.ToLocal(moved).center), Is.True);
            Assert.That(spotlight.Message.text, Is.EqualTo("둘"));
            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(1), "마지막 말풍선이라 누르면 넘어간다");
            spotlight.Destroy();
        }

        [Test]
        public void SayShowsOneBubbleAtATimeAndContinuesAfterTheLast()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath));
            int tapped = 0;

            spotlight.Say(TutorialText.Bubbles("첫째", "둘째\n둘째의 아랫줄", "셋째"), () => tapped++);
            Button catcher = spotlight.Root.GetComponentsInChildren<Button>(true).Single();
            Assert.That(spotlight.Message.text, Is.EqualTo("첫째"), "첫 말풍선부터 띄운다");
            float oneLine = spotlight.Bubble.sizeDelta.y;

            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(0), "마지막 말풍선 전에는 넘어가지 않는다");
            Assert.That(spotlight.IsShowing, Is.True, "말풍선 사이에 오버레이를 걷지 않는다");
            Assert.That(spotlight.Message.text, Is.EqualTo("둘째\n둘째의 아랫줄"));
            Assert.That(spotlight.Bubble.sizeDelta.y, Is.GreaterThan(oneLine), "말풍선 크기를 글에 맞춘다");
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Rect hint = new Rect(Hint(spotlight).rectTransform.anchoredPosition, Hint(spotlight).rectTransform.sizeDelta);
            Assert.That(hint.yMax, Is.LessThanOrEqualTo(bubble.yMin), "넘어가기 안내는 바뀐 말풍선 아래에 있다");

            catcher.onClick.Invoke();
            Assert.That(spotlight.Message.text, Is.EqualTo("셋째"));
            catcher.onClick.Invoke();
            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(1), "마지막 말풍선에서 한 번만 알린다");

            // 가리키며 나눠 말해도 동그라미는 그대로다.
            var target = new Rect(60, 2200, 200, 80);
            spotlight.Say(TutorialText.Bubbles("하나", "둘"), target, () => tapped++);
            Rect hole = spotlight.Hole.Value;
            catcher.onClick.Invoke();
            Assert.That(spotlight.Message.text, Is.EqualTo("둘"));
            Assert.That(spotlight.Hole, Is.EqualTo(hole));
            bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.Overlaps(hole), Is.False, "바뀐 말풍선도 동그라미를 가리지 않는다");

            // 다시 말하면 첫 말풍선부터다.
            spotlight.Say(TutorialText.Bubbles("하나", "둘"), () => tapped++);
            Assert.That(spotlight.Message.text, Is.EqualTo("하나"));

            // 강조한 곳을 눌러야 넘어가는 안내는 나누지 않고 한 말풍선에 보인다.
            spotlight.Point(target, TutorialText.Bubbles("가", "나"));
            Assert.That(spotlight.Message.text, Is.EqualTo("가\n나"));
            catcher.onClick.Invoke();
            Assert.That(tapped, Is.EqualTo(1), "나눠 말하다 그만두거나 가리키는 동안은 넘어간 것으로 알리지 않는다");
            spotlight.Destroy();
        }

        [Test]
        public void BubbleWidensWhenOnlyAFewCharactersWouldWrap()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath));

            // 짧은 글은 기본 너비다.
            spotlight.Say("잠든 도깨비를 깨워 주세요", () => { });
            Assert.That(spotlight.Bubble.sizeDelta.x, Is.EqualTo(TutorialSpotlight.BubbleWidth));

            // 기본 너비에서 끝 두 글자(「져요」)만 다음 줄로 넘어가던 줄은 말풍선을 넓혀 한 줄에 담는다.
            const string nearlyFits = "도깨비는 시간이 지나면 빛을 잃고 깜깜해져요";
            spotlight.Say(nearlyFits, () => { });
            Assert.That(spotlight.Bubble.sizeDelta.x, Is.GreaterThan(TutorialSpotlight.BubbleWidth));
            Assert.That(spotlight.Bubble.sizeDelta.x, Is.LessThanOrEqualTo(Screen.width - 2 * TutorialSpotlightLayout.EdgeMargin),
                "화면 여백 안에 든다");
            spotlight.Message.ForceMeshUpdate();
            Assert.That(spotlight.Message.textInfo.lineCount, Is.EqualTo(1));
            TMP_Text hint = Hint(spotlight);
            Assert.That(hint.rectTransform.sizeDelta.x, Is.EqualTo(spotlight.Bubble.sizeDelta.x), "안내도 말풍선 너비를 따른다");

            // 한참 넘치는 줄은 넓히지 않고 줄을 바꾼다.
            spotlight.Say(nearlyFits + " " + nearlyFits, () => { });
            Assert.That(spotlight.Bubble.sizeDelta.x, Is.EqualTo(TutorialSpotlight.BubbleWidth));
            spotlight.Destroy();
        }

        [Test]
        public void WideButtonIsCutInItsOwnShapeWithTheBubbleRightAbove()
        {
            var spotlight = new TutorialSpotlight((RectTransform)_canvas.transform,
                UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath), null);
            Image cutout = spotlight.Root.GetComponentsInChildren<Image>(true).First(i => i.name == "Cutout");

            // 화면 아래쪽의 긴 버튼(시안의 「유물 정화하기」 크기 정도).
            var button = new Rect(167, 500, 746, 140);
            Assert.That(TutorialSpotlightLayout.IsWide(button), Is.True);
            spotlight.Point(button, "어떤 도깨비의 유물을 정화할까요?");

            Rect hole = spotlight.Hole.Value;
            float pad = TutorialSpotlightLayout.WideHolePadding;
            Assert.That(hole, Is.EqualTo(new Rect(button.x - pad, button.y - pad, button.width + 2 * pad, button.height + 2 * pad)),
                "버튼 바깥은 밝히지 않는다");
            Assert.That(cutout.type, Is.EqualTo(Image.Type.Sliced), "모서리가 둥근 네모로 뚫는다");
            Assert.That(cutout.sprite.border.x, Is.GreaterThan(0));
            Assert.That(new Rect(cutout.rectTransform.anchoredPosition, cutout.rectTransform.sizeDelta), Is.EqualTo(hole));
            foreach (Image block in spotlight.Root.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Block ")))
                Assert.That(new Rect(block.rectTransform.anchoredPosition, block.rectTransform.sizeDelta).Overlaps(hole), Is.False);
            Rect bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.yMin, Is.EqualTo(hole.yMax + TutorialSpotlightLayout.BubbleGap).Within(.01f), "말풍선은 바로 위다");
            Assert.That(bubble.center.x, Is.EqualTo(hole.center.x).Within(.01f));

            // 화면 위쪽의 긴 버튼도 바로 위에 둔다(동그라미는 화면 위쪽 반이면 아래에 둔다).
            var high = new Rect(167, 1700, 746, 140);
            spotlight.Point(high, "어떤 도깨비의 유물을 정화할까요?");
            bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.yMin, Is.GreaterThan(spotlight.Hole.Value.yMax));

            // 위에 자리가 없으면 아래에 둔다.
            var top = new Rect(167, 2200, 746, 140);
            spotlight.Point(top, "어떤 도깨비의 유물을 정화할까요?");
            bubble = new Rect(spotlight.Bubble.anchoredPosition, spotlight.Bubble.sizeDelta);
            Assert.That(bubble.yMax, Is.LessThan(spotlight.Hole.Value.yMin));

            // 가로로 길지 않으면 예전처럼 동그라미다.
            spotlight.Point(new Rect(800, 200, 160, 160), "상자를 눌러 첫 유물을 얻어 보세요");
            Assert.That(cutout.type, Is.EqualTo(Image.Type.Simple));
            Assert.That(spotlight.Hole.Value.width, Is.EqualTo(spotlight.Hole.Value.height));
            Assert.That(spotlight.DimAlpha, Is.EqualTo(TutorialSpotlight.DimOpacity));

            // 알약 모양 표시(성공 화면의 정성 알약)는 길지 않아도 그 모양대로 밝히고, 짙게 덮을 수 있다.
            var pill = new Rect(340, 900, 170, 66);
            Assert.That(TutorialSpotlightLayout.IsWide(pill), Is.False);
            spotlight.Say("정성", pill, () => { }, shaped: true, deep: true);
            Assert.That(cutout.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(spotlight.Hole.Value, Is.EqualTo(new Rect(pill.x - pad, pill.y - pad, pill.width + 2 * pad, pill.height + 2 * pad)));
            Assert.That(spotlight.DimAlpha, Is.EqualTo(TutorialSpotlight.DeepDimOpacity));
            spotlight.Point(pill, "정성");
            Assert.That(cutout.type, Is.EqualTo(Image.Type.Simple), "모양대로는 그때만");

            // 하단 탭 버튼처럼 가리키기(누르면 넘어감)도 그곳 모양대로 밝힐 수 있다.
            var tab = new Rect(60, 0, 240, 200);
            spotlight.Point(tab, "전시관으로 돌아가요", shaped: true);
            Assert.That(cutout.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(spotlight.Hole.Value, Is.EqualTo(new Rect(tab.x - pad, tab.y - pad, tab.width + 2 * pad, tab.height + 2 * pad)));
            Assert.That(spotlight.DimAlpha, Is.EqualTo(TutorialSpotlight.DimOpacity));
            spotlight.Destroy();
        }

        private static TMP_Text Hint(TutorialSpotlight spotlight) =>
            spotlight.Root.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Hint");

        [Test]
        public void ToScreenXMapsTexturePixelsIntoTheShownRect()
        {
            var shown = new Rect(100, 50, 540, 1200);
            Assert.That(TextureDisplay.ToScreenX(540, 1080, shown), Is.EqualTo(370).Within(.01f));
            Assert.That(TextureDisplay.ToScreenY(1200, 2400, shown), Is.EqualTo(650).Within(.01f));
        }
    }
}
