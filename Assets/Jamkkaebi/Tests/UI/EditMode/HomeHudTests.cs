using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 화면 아이콘(시안 Home.psd)의 자리와 동작, 그리고 셸의 바 아래까지 그리는 홈에서 창들이 바가 덮지 않는 곳에 놓이는지 확인한다.
    /// </summary>
    public sealed class HomeHudTests
    {
        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionHousing _housing;
        private MirrorSceneRoot _sceneRoot;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _root = new GameObject("Home");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 5;
            _sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            _sceneRoot.sceneCamera = camera;
            var cameraController = _root.AddComponent<ExhibitionCameraController>();
            cameraController.Configure(camera);

            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            var surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);

            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", surface);
            SetField(_housing, "_content", content.transform);
            // 편집 모드에서는 Unity가 Start를 부르지 않는다.
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_grid);
        }

        // ---------- 자리 ----------

        /// <summary>너비·높이를 정한 캔버스 대역. 아이콘 자리는 캔버스 너비에만 비례한다.</summary>
        private static RectTransform NewCanvas(float width, float height)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform)).GetComponent<RectTransform>();
            canvas.sizeDelta = new Vector2(width, height);
            return canvas;
        }

        private static void AssertPlaced(Button button, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)button.transform;
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero), button.name);
            Assert.That(rect.anchorMax, Is.EqualTo(Vector2.zero), button.name);
            Assert.That(rect.pivot, Is.EqualTo(Vector2.zero), button.name);
            Assert.That(Vector2.Distance(rect.anchoredPosition, position), Is.LessThan(.001f), button.name);
            Assert.That(Vector2.Distance(rect.sizeDelta, size), Is.LessThan(.001f), button.name);
        }

        [Test]
        public void IconsSitAtTheDesignSpotMeasuredFromTheBottomLeft()
        {
            RectTransform canvas = NewCanvas(540, 1300);
            try
            {
                var view = new HomeHudView(canvas, null);

                Assert.That(view.Unit, Is.EqualTo(.5f).Within(.0001f), "시안 1080px이 캔버스 너비 540이다");
                // 시안(왼쪽 위 원점)의 y를 화면 아래에서 잰 거리로 바꾼다: 2400 - (y + 높이).
                AssertPlaced(view.DokkaebiButton, new Vector2(49, 2400 - 1806) * .5f, new Vector2(87, 93) * .5f);
                AssertPlaced(view.BuildingButton, new Vector2(49, 2400 - 1926) * .5f, new Vector2(87, 87) * .5f);
                AssertPlaced(view.ScreenshotButton, new Vector2(49, 2400 - 2030) * .5f, new Vector2(87, 72) * .5f);

                Assert.That(view.GachaSlot.anchorMin, Is.EqualTo(Vector2.one));
                Assert.That(view.GachaSlot.pivot, Is.EqualTo(Vector2.one));
                Assert.That(Vector2.Distance(view.GachaSlot.anchoredPosition, new Vector2(1035 - 1080, -224) * .5f), Is.LessThan(.001f),
                    "보물상자 자리는 오른쪽 위에서 잰다. 상단 프로필 바(250) 바로 아래다");
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void IconsFollowTheCanvasSize()
        {
            RectTransform canvas = NewCanvas(540, 1300);
            try
            {
                var view = new HomeHudView(canvas, null);
                canvas.sizeDelta = new Vector2(1080, 2400);
                view.Relayout();

                AssertPlaced(view.DokkaebiButton, new Vector2(49, 2400 - 1806), new Vector2(87, 93));
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void IconsFitTheDesignHeightOnWideCanvases()
        {
            // 16:9 화면: 시안 2400px이 캔버스 높이 960에 들어오도록 0.4배다(너비로는 0.5배).
            RectTransform canvas = NewCanvas(540, 960);
            try
            {
                var view = new HomeHudView(canvas, null);

                Assert.That(view.Unit, Is.EqualTo(.4f).Within(.0001f), "짧은 화면은 높이에 맞춰 셸의 바와 같은 배율이다");
                AssertPlaced(view.DokkaebiButton, new Vector2(49, 2400 - 1806) * .4f, new Vector2(87, 93) * .4f);
                Assert.That(Vector2.Distance(view.GachaSlot.anchoredPosition, new Vector2(1035 - 1080, -224) * .4f), Is.LessThan(.001f),
                    "보물상자 자리도 같은 배율로 오른쪽 위에서 잰다");
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }

        [Test]
        public void IconsUseTheArtAndFallBackToAPlainPlate()
        {
            RectTransform canvas = NewCanvas(540, 1200);
            var texture = new Texture2D(4, 4);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.one * .5f);
            var art = ScriptableObject.CreateInstance<HomeHudArt>();
            try
            {
                art.Configure(sprite, null, sprite);
                var view = new HomeHudView(canvas, art);

                Assert.That(view.DokkaebiButton.GetComponent<Image>().sprite, Is.SameAs(sprite));
                Assert.That(view.ScreenshotButton.GetComponent<Image>().sprite, Is.SameAs(sprite));
                Image fallback = view.BuildingButton.GetComponent<Image>();
                Assert.That(fallback.sprite, Is.Null, "그림이 빈 칸은 판으로 그린다");
                Assert.That(fallback.color.a, Is.GreaterThan(0));
            }
            finally
            {
                Object.DestroyImmediate(canvas.gameObject);
                Object.DestroyImmediate(art);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        // ---------- 동작 ----------

        [Test]
        public void HousingBuildsTheHudAndPutsTheChestIconInItsSlot()
        {
            Assert.That(_housing.Hud, Is.Not.Null);
            Assert.That(_housing.Hud.View, Is.Not.Null);
            Assert.That(_housing.Gacha.View.IconButton.transform.parent, Is.SameAs(_housing.Hud.View.GachaSlot));
            Assert.That(_housing.Hud.CanShow(), Is.True, "편집할 수 있는 내 홈에서는 보인다");
        }

        [Test]
        public void DokkaebiIconTurnsOnTheSpiritArrangeMode()
        {
            _housing.Hud.View.DokkaebiButton.onClick.Invoke();

            Assert.That(_housing.Arrange.IsActive, Is.True);
            Assert.That(_housing.Arrange.SpiritMode, Is.True);
            Assert.That(_housing.IsPicking, Is.False, "예전 목록은 열지 않는다");
            Assert.That(_housing.Hud.CanShow(), Is.False, "배치 모드 동안에는 숨긴다");
        }

        [Test]
        public void PlacementIconTurnsOnArrangeMode()
        {
            int requested = 0;
            _housing.Hud.ArrangeRequested += () => requested++;

            _housing.Hud.View.BuildingButton.onClick.Invoke();

            Assert.That(requested, Is.EqualTo(1));
            Assert.That(_housing.Arrange.IsActive, Is.True);
            Assert.That(_housing.IsPicking, Is.False, "예전 목록은 열지 않는다");
        }

        [Test]
        public void ScreenshotIconTurnsOnScreenshotMode()
        {
            int requested = 0;
            _housing.Hud.ScreenshotRequested += () => requested++;

            _housing.Hud.View.ScreenshotButton.onClick.Invoke();

            Assert.That(requested, Is.EqualTo(1));
            Assert.That(_housing.IsPicking, Is.False);
            Assert.That(_housing.Screenshot.IsActive, Is.True, "촬영 모드가 켜진다");
        }

        [Test]
        public void IconsDoNotOpenThePickerWhileTheHomeIsLocked()
        {
            _housing.SetInteractionLocked(true);

            Assert.That(_housing.Hud.CanShow(), Is.False);
            Assert.That(_housing.OpenPlacementPicker(ExhibitionHousing.SpiritTab), Is.False);
            Assert.That(_housing.IsPicking, Is.False);
        }

        // ---------- 바가 덮지 않는 곳 ----------

        [Test]
        public void SafeAreaFollowsTheShellBars()
        {
            Assert.That(_housing.SafeArea.anchorMin, Is.EqualTo(Vector2.zero), "셸이 바 높이를 알리기 전에는 화면 전체다");
            Assert.That(_housing.SafeArea.anchorMax, Is.EqualTo(Vector2.one));

            _sceneRoot.SetShellInsets(250f / 2400, 264f / 2400);

            Assert.That(_housing.SafeArea.anchorMin.y, Is.EqualTo(264f / 2400).Within(.0001f));
            Assert.That(_housing.SafeArea.anchorMax.y, Is.EqualTo(1 - 250f / 2400).Within(.0001f));
            Assert.That(_housing.SafeAreaHeight, Is.EqualTo(1 - (250f + 264f) / 2400).Within(.0001f));
            Vector2 middle = _housing.SafeAreaToViewport(new Vector2(.5f, .5f));
            Assert.That(middle.x, Is.EqualTo(.5f));
            Assert.That(middle.y, Is.EqualTo(264f / 2400 + .5f * (1 - (250f + 264f) / 2400)).Within(.0001f));

            // 상세 화면이 탭 줄을 숨기면 아래 여백이 없어진다.
            _sceneRoot.SetShellInsets(250f / 2400, 0);
            Assert.That(_housing.SafeArea.anchorMin.y, Is.EqualTo(0).Within(.0001f));
        }

        [Test]
        public void WindowsAreBuiltInsideTheSafeArea()
        {
            _housing.OpenPlacementPicker(ExhibitionHousing.SpiritTab);

            Assert.That(_housing.SafeArea.Find("Placement Picker"), Is.Not.Null, "배치 목록은 하단 탭에 가리지 않는다");
            Assert.That(_housing.SafeArea.Find("Gacha Window"), Is.Not.Null, "가챠 창은 상단 바에 가리지 않는다");
            Assert.That(_housing.Hud.View.DokkaebiButton.transform.IsChildOf(_housing.SafeArea), Is.False,
                "아이콘은 화면 전체 기준이다");
        }
    }
}
