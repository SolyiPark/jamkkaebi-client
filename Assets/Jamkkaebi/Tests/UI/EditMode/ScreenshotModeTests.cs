using System;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 촬영 모드: 켜면 홈 UI와 셸의 바를 걷고 띠·셔터를 띄우며, 찍으면 결과 팝업에 사진을 보이고, 저장 결과를 알리고, 나가면 모두 되돌리는지 확인한다.
    /// 카메라 그림과 갤러리는 대역으로 바꿔 쓴다(<see cref="ScreenshotMode.Capture"/>, <see cref="ScreenshotMode.SaveToGallery"/>).
    /// </summary>
    public sealed class ScreenshotModeTests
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

        private ScreenshotMode Mode => _housing.Screenshot;
        private ScreenshotModeView View => Mode.View;

        private Action<GallerySaveResult, string> _saved;
        private byte[] _savedPng;
        private string _savedName;
        private int _saves;

        private void UseFakes(int width = 54, int height = 120)
        {
            // NUnit은 테스트마다 같은 인스턴스를 쓴다. 지난 테스트의 값을 지운다.
            _saves = 0;
            _saved = null;
            _savedPng = null;
            _savedName = null;
            Mode.Capture = () => new Texture2D(width, height, TextureFormat.RGB24, false);
            Mode.SaveToGallery = (png, name, done) =>
            {
                _saves++;
                _savedPng = png;
                _savedName = name;
                _saved = done;
            };
        }

        private void Enter()
        {
            UseFakes();
            _housing.Hud.View.ScreenshotButton.onClick.Invoke();
            Assert.That(Mode.IsActive, Is.True);
        }

        [Test]
        public void EnteringHidesTheHomeUiAndShowsTheBannerAndShutter()
        {
            Enter();

            Assert.That(_housing.InteractionLocked, Is.True, "홈 입력을 잠가 아이콘·선택 표시를 걷는다");
            Assert.That(_housing.Hud.CanShow(), Is.False, "홈 아이콘이 숨는다");
            Assert.That(_sceneRoot.NavigationLocked, Is.True, "하단 탭 줄을 숨긴다");
            Assert.That(_sceneRoot.HideShellBars, Is.True, "상단 프로필 바를 숨긴다");
            Assert.That(View.Visible, Is.True);
            Assert.That(View.Banner.text, Is.EqualTo(ScreenshotModeView.BannerText));
            Assert.That(View.ShutterButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(View.CloseButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(View.Banner.transform.IsChildOf(View.Chrome.transform), Is.True, "띠는 찍을 때 끄는 묶음 안");
            Assert.That(View.ShutterButton.transform.IsChildOf(View.Chrome.transform), Is.True);
            var banner = (RectTransform)View.Banner.transform.parent;
            var shutter = (RectTransform)View.ShutterButton.transform;
            Assert.That(banner.anchoredPosition.y, Is.GreaterThan(shutter.anchoredPosition.y), "띠는 위, 셔터는 아래");
            Assert.That(shutter.anchoredPosition.x, Is.EqualTo(ScreenshotModeView.DesignWidth / 2).Within(.01f), "셔터는 가운데");

            _housing.Hud.View.ScreenshotButton.onClick.Invoke();
            Assert.That(Mode.IsActive, Is.True, "두 번 켜도 그대로");
        }

        [Test]
        public void DoesNotTurnOnWhileAnotherWindowHoldsTheHome()
        {
            UseFakes();
            _housing.SetInteractionLocked(true);

            Mode.Enter();

            Assert.That(Mode.IsActive, Is.False);
            Assert.That(View.Visible, Is.False);
        }

        [Test]
        public void ShootingShowsThePhotoAndClosingGoesBackToShooting()
        {
            Enter();

            View.ShutterButton.onClick.Invoke();

            Texture2D photo = Mode.Photo;
            Assert.That(photo, Is.Not.Null);
            Assert.That(View.PopupVisible, Is.True);
            Assert.That(View.Preview.texture, Is.SameAs(photo));
            Vector2 preview = ((RectTransform)View.Preview.transform).sizeDelta;
            Assert.That(preview.x / preview.y, Is.EqualTo(54f / 120).Within(.01f), "사진 비율을 지킨다");
            Assert.That(View.ShutterButton.gameObject.activeInHierarchy, Is.False, "팝업이 떠 있으면 셔터를 숨긴다");
            Assert.That(View.Flashing, Is.True, "찍으면 번쩍인다");
            Assert.That(View.SaveButton.interactable, Is.True);
            Assert.That(View.PopupCloseButton, Is.Not.Null);
            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.Ask), "저장할지 묻는다");
            Assert.That(View.PhotoFrame.color, Is.EqualTo(Color.white), "사진에 흰 테두리를 두른다");
            Assert.That(View.PopupX, Is.Not.Null);

            View.ShutterButton.onClick.Invoke();
            Assert.That(Mode.Photo, Is.SameAs(photo), "팝업이 떠 있는 동안은 다시 찍지 않는다");

            View.PopupCloseButton.onClick.Invoke();

            Assert.That(View.PopupVisible, Is.False);
            Assert.That(photo == null, Is.True, "닫으면 사진을 버린다");
            Assert.That(Mode.IsActive, Is.True, "촬영으로 돌아간다");
            Assert.That(View.ShutterButton.gameObject.activeInHierarchy, Is.True);
        }

        [Test]
        public void ThePhotoXAlsoGoesBackToShooting()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            Texture2D photo = Mode.Photo;
            RectTransform x = (RectTransform)View.PopupX.transform;
            RectTransform frame = View.PhotoFrame.rectTransform;
            Assert.That(x.parent, Is.SameAs(frame), "X는 사진 위에 있다");
            Assert.That(x.anchoredPosition.x + x.sizeDelta.x, Is.LessThan(frame.sizeDelta.x), "오른쪽");
            Assert.That(-x.anchoredPosition.y, Is.LessThan(frame.sizeDelta.y / 4), "위쪽");

            View.PopupX.onClick.Invoke();

            Assert.That(View.PopupVisible, Is.False);
            Assert.That(photo == null, Is.True, "사진을 버린다");
            Assert.That(Mode.IsActive, Is.True);
        }

        [Test]
        public void TheFlashFadesAway()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();

            View.Tick(.2f);
            Assert.That(View.Flashing, Is.True);
            View.Tick(.2f);
            Assert.That(View.Flashing, Is.False);
        }

        [Test]
        public void SavingReportsTheResultAndDoesNotSendTwice()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();

            View.SaveButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();

            Assert.That(_saves, Is.EqualTo(1), "저장 중에는 다시 보내지 않는다");
            Assert.That(_savedPng, Is.Not.Null.And.Not.Empty);
            Assert.That(_savedName, Does.Match(@"^Jamkkaebi_\d{8}_\d{6}\.png$"));
            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.Saving));
            Assert.That(View.SaveButton.interactable, Is.False);

            _saved(GallerySaveResult.Saved, "/photos/a.png");

            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.Saved));
            Assert.That(View.SaveButton.interactable, Is.False, "저장한 사진은 다시 저장하지 않는다");
        }

        [Test]
        public void ADeniedOrFailedSaveCanBeTriedAgain()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();

            View.SaveButton.onClick.Invoke();
            _saved(GallerySaveResult.PermissionDenied, null);
            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.PermissionDenied));
            Assert.That(View.SaveButton.interactable, Is.True);

            View.SaveButton.onClick.Invoke();
            _saved(GallerySaveResult.Failed, null);
            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.SaveFailed));
            Assert.That(_saves, Is.EqualTo(2));
        }

        [Test]
        public void ALateSaveResultDoesNotTouchTheNextPhoto()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            Action<GallerySaveResult, string> late = _saved;
            View.PopupCloseButton.onClick.Invoke();
            View.ShutterButton.onClick.Invoke();

            late(GallerySaveResult.Saved, null);

            Assert.That(View.Status.text, Is.EqualTo(ScreenshotMode.Ask), "새 사진의 상태는 그대로");
            Assert.That(View.SaveButton.interactable, Is.True);
        }

        [Test]
        public void ExitingRestoresTheHome()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            Texture2D photo = Mode.Photo;

            View.CloseButton.onClick.Invoke();

            Assert.That(Mode.IsActive, Is.False);
            Assert.That(View.Visible, Is.False);
            Assert.That(View.PopupVisible, Is.False);
            Assert.That(photo == null, Is.True, "찍은 사진을 버린다");
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_sceneRoot.NavigationLocked, Is.False);
            Assert.That(_sceneRoot.HideShellBars, Is.False);
            Assert.That(_housing.Hud.CanShow(), Is.True, "홈 아이콘이 돌아온다");
        }

        /// <summary>찍는 동안 띠·X·셔터 묶음을 끄고, 찍은 뒤 다시 켜며, 사진은 홈 렌더 텍스처 크기인지 확인한다.</summary>
        [Test]
        public void CapturingHidesTheChromeOnlyWhileRendering()
        {
            var texture = new RenderTexture(64, 128, 24, RenderTextureFormat.ARGB32);
            Camera camera = _sceneRoot.sceneCamera;
            RenderTexture previous = camera.targetTexture;
            camera.targetTexture = texture;
            var chrome = new GameObject("Chrome");
            try
            {
                Texture2D photo = ScreenshotMode.CaptureCamera(camera, chrome);
                Assert.That(photo, Is.Not.Null);
                Assert.That(photo.width, Is.EqualTo(64));
                Assert.That(photo.height, Is.EqualTo(128));
                Assert.That(chrome.activeSelf, Is.True, "찍은 뒤 다시 켠다");
                Object.DestroyImmediate(photo);
            }
            finally
            {
                camera.targetTexture = previous;
                Object.DestroyImmediate(chrome);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }
    }
}
