using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)에서 홈 촬영 모드를 켜 셸의 바와 홈 아이콘이 걷히고, 찍은 사진에 띠·셔터가 담기지 않으며,
    /// 저장(에디터는 파일)과 나가기가 되는지 확인한다. 화면은 <c>Logs/Screenshot/shots/</c>에 남긴다(눈으로 볼 자료).
    /// </summary>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class ScreenshotModeShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;
        private static readonly string Shots = Path.Combine(Application.dataPath, "..", "Logs", "Screenshot", "shots");

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private ScreenshotMode _mode;
        private Camera _camera;
        private string _memoryPath;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private bool ToolbarVisible => _host.toolbar.gameObject.activeInHierarchy;

        private IEnumerator LoadShell()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;

            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            _host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(_host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => _host.IsReady && !_host.IsBusy, "셸 준비");
            Assert.That(SharedRecords.Current, Is.Not.Null);
            Assert.That(SharedRecords.Current.UsesServer, Is.False, "모의 모드여야 한다");

            _home = _host.ActiveRoot;
            _housing = _home.GetComponent<ExhibitionHousing>();
            Assert.That(_housing, Is.Not.Null, "시작 탭은 홈이어야 한다");
            _camera = _home.sceneCamera;
            yield return WaitFor(() => _housing.Screenshot, "홈의 촬영 모드");
            _mode = _housing.Screenshot;
        }

        private IEnumerator FinishIntro()
        {
            _home.GetComponent<ExhibitionIntro>().Complete();
            yield return WaitFor(() => _housing.Hud.View.Visible, "홈 아이콘");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            _memoryPath = null;
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                camera.targetTexture = null;
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var loaded = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != empty) loaded.Add(SceneManager.GetSceneAt(i));
            foreach (var scene in loaded)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        // ---------- 입력: 셸의 입력 변환을 거쳐 누른다 ----------

        private Vector2 ScreenPointOf(Vector2 texturePoint)
        {
            var corners = new Vector3[4];
            _host.DisplayRect.GetWorldCorners(corners);
            var texture = _camera.targetTexture;
            return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, texturePoint.x / texture.width),
                Mathf.Lerp(corners[0].y, corners[2].y, texturePoint.y / texture.height));
        }

        private IEnumerator Click(Func<Vector2> texturePoint)
        {
            yield return WaitFor(() => !_host.IsBusy, "셸이 입력을 받을 수 있는 상태");
            var data = new PointerEventData(EventSystem.current)
            {
                pointerId = -1, button = PointerEventData.InputButton.Left, position = ScreenPointOf(texturePoint())
            };
            _host.input.OnPointerDown(data);
            yield return null;
            data.position = ScreenPointOf(texturePoint());
            _host.input.OnPointerUp(data);
            yield return null;
        }

        /// <summary>셸의 입력 변환을 거쳐 한 손가락으로 a에서 b로 끈다(렌더 텍스처 px).</summary>
        private IEnumerator Drag(Vector2 a, Vector2 b)
        {
            yield return WaitFor(() => !_host.IsBusy, "셸이 입력을 받을 수 있는 상태");
            var data = new PointerEventData(EventSystem.current)
            {
                pointerId = -1, button = PointerEventData.InputButton.Left, position = ScreenPointOf(a)
            };
            _host.input.OnPointerDown(data);
            yield return null;
            for (int i = 1; i <= 5; i++)
            {
                data.position = ScreenPointOf(Vector2.Lerp(a, b, i / 5f));
                _host.input.OnDrag(data);
                yield return null;
            }
            _host.input.OnPointerUp(data);
            yield return null;
        }

        /// <summary>셸의 입력 변환을 거쳐 그 자리에서 마우스 휠을 굴린다.</summary>
        private IEnumerator Wheel(Vector2 texturePoint, float steps)
        {
            var data = new PointerEventData(EventSystem.current) { position = ScreenPointOf(texturePoint), scrollDelta = new Vector2(0, steps) };
            _host.input.OnScroll(data);
            yield return null;
        }

        private static Rect WorldRect(Component element)
        {
            var corners = new Vector3[4];
            ((RectTransform)element.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private IEnumerator Press(Button button) => Click(() => _camera.WorldToScreenPoint(WorldRect(button).center));

        private bool ToolbarVisibleNow => _host.toolbar.gameObject.activeInHierarchy;

        private IEnumerator CaptureScreen(string name)
        {
            Directory.CreateDirectory(Shots);
            string path = Path.GetFullPath(Path.Combine(Shots, name + ".png"));
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 3;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            if (!File.Exists(path)) Debug.Log("[촬영] 게임 화면을 남기지 못했습니다: " + name);
        }

        /// <summary>사진의 그 자리(뷰포트 비율) 색이 띠 색(주황빨강)에 가까운지.</summary>
        private static bool LooksLikeBanner(Texture2D photo, Vector2 viewport)
        {
            Color c = photo.GetPixel(Mathf.RoundToInt(viewport.x * (photo.width - 1)), Mathf.RoundToInt(viewport.y * (photo.height - 1)));
            return c.r > .8f && c.g < .5f && c.b < .4f;
        }

        [UnityTest]
        public IEnumerator ScreenshotModeHidesTheUiAndThePhotoHasOnlyTheExhibition()
        {
            yield return LoadShell();
            yield return FinishIntro();
            Assert.That(_host.profileBar.activeInHierarchy, Is.True);
            Assert.That(ToolbarVisibleNow, Is.True);

            yield return Press(_housing.Hud.View.ScreenshotButton);
            yield return WaitFor(() => _mode.IsActive, "촬영 모드");
            yield return WaitFor(() => !_host.profileBar.activeInHierarchy && !ToolbarVisibleNow, "셸의 바가 걷힘");
            Assert.That(_host.mirror.gameObject.activeInHierarchy, Is.True, "전시관 화면은 그대로");
            Assert.That(_housing.Hud.View.Visible, Is.False, "홈 아이콘이 걷힌다");
            Assert.That(_housing.Gacha.View.IconVisible, Is.False, "보물상자 아이콘이 걷힌다");
            Assert.That(_mode.View.Banner.gameObject.activeInHierarchy, Is.True);
            yield return null;

            // 촬영 모드에서도 휠로 확대하고 끌어서 옮긴다. 셸의 입력 변환을 거친다.
            var view = _housing.CameraController;
            var size = new Vector2(_camera.targetTexture.width, _camera.targetTexture.height);
            yield return Wheel(size / 2, 1);
            yield return Wheel(size / 2, 1);
            Assert.That(view.Zoom, Is.GreaterThan(1.2f), "휠로 확대");
            Vector2 viewBefore = view.Center;
            yield return Drag(new Vector2(size.x * .3f, size.y * .4f), new Vector2(size.x * .6f, size.y * .55f));
            Assert.That(view.Center.x, Is.LessThan(viewBefore.x), "오른쪽으로 끌면 시점은 왼쪽으로");
            Assert.That(view.Center.y, Is.LessThan(viewBefore.y), "위로 끌면 시점은 아래로");
            Assert.That(_mode.IsActive, Is.True, "끌기는 촬영 모드를 건드리지 않는다");
            yield return null;
            yield return CaptureScreen("1-mode");

            // 띠 가운데 위쪽(글자 위)의 뷰포트 자리. 띠가 보이는 홈 카메라 그림에서는 띠 색이다.
            var corners = new Vector3[4];
            ((RectTransform)_mode.View.Banner.transform.parent).GetWorldCorners(corners);
            Vector2 low = _camera.WorldToViewportPoint(corners[0]), high = _camera.WorldToViewportPoint(corners[2]);
            var banner = new Vector2((low.x + high.x) / 2, Mathf.Lerp(high.y, low.y, .15f));
            Texture2D withChrome = ScreenshotMode.CaptureCamera(_camera, null);
            Assert.That(LooksLikeBanner(withChrome, banner), Is.True, "띠를 끄지 않으면 띠가 찍힌다(대조)");
            Object.Destroy(withChrome);

            yield return Press(_mode.View.ShutterButton);
            Assert.That(_mode.Photo, Is.Not.Null);
            Assert.That(LooksLikeBanner(_mode.Photo, banner), Is.False, "사진에는 띠가 담기지 않는다");
            Assert.That(_mode.Photo.width, Is.EqualTo(_camera.targetTexture.width));
            Directory.CreateDirectory(Shots);
            File.WriteAllBytes(Path.Combine(Shots, "2-photo.png"), _mode.Photo.EncodeToPNG());
            yield return WaitFor(() => !_mode.View.Flashing, "번쩍임이 걷힘");
            yield return CaptureScreen("3-popup");

            // 에디터는 갤러리 대신 폴더에 쓴다. 테스트가 쓴 파일은 지운다.
            var before = new HashSet<string>(Directory.Exists(ScreenshotGallery.EditorFolder)
                ? Directory.GetFiles(ScreenshotGallery.EditorFolder) : Array.Empty<string>());
            yield return Press(_mode.View.SaveButton);
            yield return WaitFor(() => _mode.View.Status.text == ScreenshotMode.Saved, "저장");
            string[] written = Array.FindAll(Directory.GetFiles(ScreenshotGallery.EditorFolder), f => !before.Contains(f));
            Assert.That(written.Length, Is.EqualTo(1), "사진 파일 하나");
            Assert.That(new FileInfo(written[0]).Length, Is.GreaterThan(0));
            File.Delete(written[0]);
            Assert.That(_mode.View.SaveButton.interactable, Is.False);
            yield return CaptureScreen("4-saved");

            yield return Press(_mode.View.PopupCloseButton);
            Assert.That(_mode.View.PopupVisible, Is.False);
            Assert.That(_mode.IsActive, Is.True);

            yield return Press(_mode.View.CloseButton);
            Assert.That(_mode.IsActive, Is.False);
            // 홈에서도 그대로 옮긴 시점이고, 계속 확대·이동할 수 있다.
            Assert.That(view.Zoom, Is.GreaterThan(1.2f));
            for (int i = 0; i < 4; i++) yield return Wheel(size / 2, -1);
            Assert.That(view.Zoom, Is.EqualTo(ExhibitionCameraController.MinimumGestureZoom).Within(.0001f), "홈에서 휠로 축소");
            yield return WaitFor(() => _host.profileBar.activeInHierarchy && ToolbarVisibleNow, "셸의 바가 돌아옴");
            yield return WaitFor(() => _housing.Hud.View.Visible, "홈 아이콘이 돌아옴");
        }
    }
}
