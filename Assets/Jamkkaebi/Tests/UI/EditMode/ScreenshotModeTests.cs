using System;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 촬영 모드: 켜면 홈 UI와 셸의 바를 걷고 띠·셔터를 띄우며, 찍으면 결과 팝업에 사진을 보이고, 저장 결과를 알리고, 나가면 모두 되돌리는지 확인한다.
    /// 카메라 그림과 갤러리는 대역으로 바꿔 쓴다(<see cref="ScreenshotMode.Capture"/>, <see cref="ScreenshotMode.SaveToGallery"/>,
    /// <see cref="ScreenshotMode.ShareToApps"/>).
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
        private byte[] _sharedPng;
        private string _sharedName;
        private int _shares;

        private void UseFakes(int width = 54, int height = 120)
        {
            // NUnit은 테스트마다 같은 인스턴스를 쓴다. 지난 테스트의 값을 지운다.
            _saves = 0;
            _saved = null;
            _savedPng = null;
            _savedName = null;
            _shares = 0;
            _sharedPng = null;
            _sharedName = null;
            Mode.ShareToApps = (png, name) =>
            {
                _shares++;
                _sharedPng = png;
                _sharedName = name;
            };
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
            Assert.That(View.ShareButton, Is.Not.Null);
            Assert.That(View.ToastVisible, Is.False, "묻는 글자 없이 버튼만 보인다");
            Assert.That(View.Panel.GetComponentsInChildren<TMPro.TMP_Text>(true),
                Has.None.Matches<TMPro.TMP_Text>(t => t.text.Contains("저장할까요")), "「저장할까요?」 줄이 없다");
            Assert.That(View.PhotoFrame.color, Is.EqualTo(Color.white), "사진에 흰 테두리를 두른다");
            Assert.That(View.PopupX, Is.Not.Null);

            View.ShutterButton.onClick.Invoke();
            Assert.That(Mode.Photo, Is.SameAs(photo), "팝업이 떠 있는 동안은 다시 찍지 않는다");

            View.PopupX.onClick.Invoke();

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
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.Saving));
            Assert.That(View.SaveButton.interactable, Is.False);

            _saved(GallerySaveResult.Saved, "/photos/a.png");

            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.Saved));
            Assert.That(View.SaveButton.interactable, Is.False, "저장한 사진은 다시 저장하지 않는다");
        }

        [Test]
        public void SavingResultsShowAsAToastThatFadesAway()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            Assert.That(View.ToastVisible, Is.True);
            View.Tick(ScreenshotMode.ToastSeconds + 1);
            Assert.That(View.ToastVisible, Is.True, "저장 중 토스트는 결과가 올 때까지 남는다");

            _saved(GallerySaveResult.Saved, "/photos/a.png");
            View.Tick(ScreenshotMode.ToastSeconds - .5f);
            Assert.That(View.ToastVisible, Is.True);
            View.Tick(1);
            Assert.That(View.ToastVisible, Is.False, "결과 토스트는 잠깐 뒤 걷힌다");
            Assert.That(View.PopupVisible, Is.True, "팝업은 그대로");
        }

        [Test]
        public void ShootingHidesTheToastBeforeCapturing()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            _saved(GallerySaveResult.Saved, null);
            View.PopupX.onClick.Invoke();
            Assert.That(View.ToastVisible, Is.True, "결과 토스트는 팝업을 닫아도 잠깐 남는다");
            bool toastWhileCapturing = true;
            Mode.Capture = () =>
            {
                toastWhileCapturing = View.ToastVisible;
                return new Texture2D(4, 4, TextureFormat.RGB24, false);
            };

            View.ShutterButton.onClick.Invoke();

            Assert.That(toastWhileCapturing, Is.False, "찍는 순간 토스트가 없다");
        }

        [Test]
        public void ClosingWhileSavingHidesTheSavingToast()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.Saving));

            View.PopupX.onClick.Invoke();

            Assert.That(View.ToastVisible, Is.False, "버린 저장의 「저장하는 중…」이 남지 않는다");
        }

        [Test]
        public void ShareFilesAreUniqueAndOldOnesAreCleanedUp()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "JamkkaebiShareTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                string a = ScreenshotShare.UniquePath(folder, "Jamkkaebi_20261207_120000.png");
                string b = ScreenshotShare.UniquePath(folder, "Jamkkaebi_20261207_120000.png");
                Assert.That(a, Is.Not.EqualTo(b), "같은 초에 공유해도 다른 파일");
                Assert.That(System.IO.Path.GetFileName(a), Does.StartWith("Jamkkaebi_20261207_120000_").And.EndWith(".png"));

                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(a, new byte[] { 1 });
                System.IO.File.WriteAllBytes(b, new byte[] { 1 });
                System.IO.File.SetLastWriteTimeUtc(a, DateTime.UtcNow.AddHours(-(ScreenshotShare.KeepHours + 1)));

                Assert.That(ScreenshotShare.DeleteOld(folder, DateTime.UtcNow, ScreenshotShare.KeepHours), Is.EqualTo(1));
                Assert.That(System.IO.File.Exists(a), Is.False, "오래된 파일은 지운다");
                Assert.That(System.IO.File.Exists(b), Is.True, "받는 앱이 아직 읽을 수 있는 파일은 남긴다");
            }
            finally
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ShareHandsThePhotoToTheShareSheetAndKeepsThePopup()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();

            Assert.That(View.ShareButton.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo(ScreenshotModeView.ShareLabel));
            View.ShareButton.onClick.Invoke();

            Assert.That(_shares, Is.EqualTo(1));
            Assert.That(_sharedPng, Is.Not.Null.And.Not.Empty);
            Assert.That(_sharedPng[1], Is.EqualTo((byte)'P'), "PNG로 넘긴다");
            Assert.That(_sharedName, Does.Match(@"^Jamkkaebi_\d{8}_\d{6}\.png$"));
            Assert.That(View.PopupVisible, Is.True, "공유한 뒤에도 저장할 수 있게 팝업을 둔다");
            Assert.That(View.SaveButton.interactable, Is.True);
        }

        [Test]
        public void AShareThatThrowsReportsAFailure()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            Mode.ShareToApps = (png, name) => throw new System.IO.IOException("임시 폴더 없음");

            View.ShareButton.onClick.Invoke();

            Assert.That(View.ToastVisible, Is.True);
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.ShareFailed));
        }

        [Test]
        public void TheXButtonsHaveADarkBackground()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            Assert.That(View.PopupX.GetComponent<UnityEngine.UI.Image>().color.a, Is.GreaterThanOrEqualTo(.75f), "밝은 사진 위에서도 보인다");
            Assert.That(View.CloseButton.GetComponent<UnityEngine.UI.Image>().color.a, Is.GreaterThanOrEqualTo(.75f), "나가기 X도 짙다");
        }

        [Test]
        public void ASaveWithoutAResultFailsAfterTheTimeoutAndIgnoresTheLateResult()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            var late = _saved;

            Assert.That(Mode.ExpireSave(Time.realtimeSinceStartupAsDouble), Is.False, "제한 시간 전에는 기다린다");
            Assert.That(Mode.ExpireSave(Time.realtimeSinceStartupAsDouble + ScreenshotMode.SaveTimeoutSeconds + 1), Is.True);
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.SaveFailed));
            Assert.That(View.SaveButton.interactable, Is.True, "다시 누를 수 있다");

            late(GallerySaveResult.Saved, "/photos/late.png");
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.SaveFailed), "실패로 본 뒤의 늦은 결과는 그리지 않는다");

            View.SaveButton.onClick.Invoke();
            Assert.That(_saves, Is.EqualTo(2));
            _saved(GallerySaveResult.Saved, "/photos/b.png");
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.Saved));
        }

        [Test]
        public void ASaveThatThrowsReportsAFailure()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            Mode.SaveToGallery = (png, name, done) => throw new System.IO.IOException("저장 공간 부족");

            View.SaveButton.onClick.Invoke();

            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.SaveFailed));
            Assert.That(View.SaveButton.interactable, Is.True);
        }

        [Test]
        public void ADeniedOrFailedSaveCanBeTriedAgain()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();

            View.SaveButton.onClick.Invoke();
            _saved(GallerySaveResult.PermissionDenied, null);
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.PermissionDenied));
            Assert.That(View.SaveButton.interactable, Is.True);

            View.SaveButton.onClick.Invoke();
            _saved(GallerySaveResult.Failed, null);
            Assert.That(View.Toast.text, Is.EqualTo(ScreenshotMode.SaveFailed));
            Assert.That(_saves, Is.EqualTo(2));
        }

        [Test]
        public void ALateSaveResultDoesNotTouchTheNextPhoto()
        {
            Enter();
            View.ShutterButton.onClick.Invoke();
            View.SaveButton.onClick.Invoke();
            Action<GallerySaveResult, string> late = _saved;
            View.PopupX.onClick.Invoke();
            View.ShutterButton.onClick.Invoke();
            Assert.That(View.ToastVisible, Is.False, "찍을 때 저장 중 토스트를 걷는다");

            late(GallerySaveResult.Saved, null);

            Assert.That(View.ToastVisible, Is.False, "새 사진에는 지난 결과를 알리지 않는다");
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

        // 하우징 카메라를 홈처럼(덮기 시점, 108×240 렌더 텍스처) 만든다.
        private ExhibitionCameraController HomeView(out RenderTexture texture)
        {
            Camera camera = _housing.SceneCamera;
            texture = new RenderTexture(108, 240, 0);
            camera.targetTexture = texture;
            camera.aspect = 108f / 240;
            var controller = _housing.CameraController;
            JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);
            controller.SetCoverArtwork(true);
            controller.SetView(Vector2.zero, 1);
            controller.Apply();
            return controller;
        }

        [Test]
        public void TheCameraMovesOnTheHomeAndInScreenshotModeButNotUnderOtherWindows()
        {
            Assert.That(_housing.CanMoveCamera, Is.True, "홈에서는 기본으로 움직인다");

            Enter();
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(_housing.CanMoveCamera, Is.True, "촬영 모드에서도 움직인다");

            View.CloseButton.onClick.Invoke();
            Assert.That(_housing.CanMoveCamera, Is.True);

            // 상세 화면·상자 팝업처럼 입력만 잠그는 창에서는 움직이지 않는다(촬영 모드가 연 것을 나가며 닫았다).
            _housing.SetInteractionLocked(true);
            Assert.That(_housing.CanMoveCamera, Is.False);
            _housing.SetInteractionLocked(false);
        }

        [Test]
        public void DraggingPansPinchingAndTheWheelZoom()
        {
            RenderTexture texture = null;
            try
            {
                var controller = HomeView(out texture);
                var input = _housing.GetComponent<HousingSurfaceInput>();

                // 두 손가락을 두 배로 벌리면 두 배로 확대한다.
                input.OnPointerDown(new PointerEventData(null) { position = new Vector2(54, 120) });
                input.OnMirrorPinch(new Vector2(54, 120), new Vector2(54, 120), 2);
                Assert.AreEqual(2, controller.Zoom, .0001f);
                input.OnPointerUp(new PointerEventData(null) { position = new Vector2(54, 120) });

                // 조금 움직인 것은 누르기로 남고, 넘으면 끈 만큼 옮긴다.
                var press = new PointerEventData(null) { position = new Vector2(54, 120) };
                input.OnPointerDown(press);
                Vector2 start = controller.Center;
                input.OnDrag(new PointerEventData(null) { position = new Vector2(54, 125), delta = new Vector2(0, 5) });
                Assert.AreEqual(start, controller.Center, "끌기 문턱 안");
                input.OnDrag(new PointerEventData(null) { position = new Vector2(54, 145), delta = new Vector2(0, 20) });
                Assert.Less(controller.Center.y, start.y, "위로 끌면 그림이 따라 올라가 시점은 내려간다");
                Assert.That(press.eligibleForClick, Is.False, "옮겼으면 누르기(선택)는 없다");
                input.OnPointerUp(new PointerEventData(null) { position = new Vector2(54, 145) });

                // 휠: 한 칸에 WheelStep배.
                input.OnScroll(new PointerEventData(null) { position = new Vector2(54, 120), scrollDelta = new Vector2(0, -1) });
                Assert.AreEqual(2 / HousingSurfaceInput.WheelStep, controller.Zoom, .0001f);

                // 입력이 잠기면(상세 화면 등) 움직이지 않는다.
                _housing.SetInteractionLocked(true);
                float zoom = controller.Zoom;
                input.OnScroll(new PointerEventData(null) { position = new Vector2(54, 120), scrollDelta = new Vector2(0, 1) });
                input.OnPointerDown(new PointerEventData(null) { position = new Vector2(54, 120) });
                input.OnMirrorPinch(new Vector2(54, 120), new Vector2(54, 120), 1.5f);
                Assert.AreEqual(zoom, controller.Zoom, .0001f);
                input.OnPointerUp(new PointerEventData(null) { position = new Vector2(54, 120) });
                _housing.SetInteractionLocked(false);
            }
            finally
            {
                _housing.SceneCamera.targetTexture = null;
                if (texture) Object.DestroyImmediate(texture);
            }
        }
    }
}
