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
