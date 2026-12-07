using System;
using System.Collections;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)을 여러 화면 비율로 띄워, 셸의 바·홈 아이콘·작업대 슬롯·도감과 친구 캔버스가 시안 맞춤 배율을 따르는지 확인한다.
    /// 화면마다 홈·작업대·도감·친구를 찍어 <c>Logs/ResponsiveLayout/</c>에 남긴다(눈으로 볼 때 쓴다).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>맞춤 배율은 min(화면 너비/1080, 화면 높이/2400)이다(<see cref="DesignUI.FitScale"/>). 바는 화면에서 250·264에 이 배율을 곱한 높이다.</item>
    /// <item>노치 화면은 <see cref="TabHost.SafeAreaOverride"/>로 흉내 낸다. 에디터에는 실제 노치가 없어 기기 확인을 대신하지 않는다.</item>
    /// <item>실행 전체의 기본 크기는 1080×2400이다(<see cref="TestScreenSize"/>). 이 테스트가 바꾼 크기는 끝에서 1080×2400으로 되돌린다.</item>
    /// </list>
    /// </remarks>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    // 화면 크기를 에디터 API(PlayModeWindow)로 바꾸므로 에디터에서만 돈다.
    [UnityPlatform(RuntimePlatform.OSXEditor, RuntimePlatform.WindowsEditor, RuntimePlatform.LinuxEditor)]
    public sealed class ResponsiveLayoutTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Tolerance = 2; // 화면 px

        private static string Folder => Path.Combine(Application.dataPath, "..", "Logs", "ResponsiveLayout");

        // (너비, 높이, 위 노치 px, 아래 홈 표시줄 px, 이름). UnityTest의 TestCaseSource는 결과(null)를 적어야 돈다.
        private static readonly TestCaseData[] Screens =
        {
            new TestCaseData(1080, 2400, 0, 0, "1080x2400").Returns(null),
            new TestCaseData(1080, 1920, 0, 0, "1080x1920").Returns(null),
            new TestCaseData(1536, 2048, 0, 0, "1536x2048").Returns(null),
            new TestCaseData(1812, 2176, 0, 0, "1812x2176").Returns(null),
            new TestCaseData(1170, 2532, 141, 102, "1170x2532-notch").Returns(null),
        };

        private TabHost _host;

        [UnityTest, Timeout(240000)]
        [TestCaseSource(nameof(Screens))]
        public IEnumerator BarsIconsAndContentFollowTheFitScale(int width, int height, int notch, int homeBar, string name)
        {
            TabHost.SafeAreaOverride = notch > 0 || homeBar > 0 ? new Rect(0, homeBar, width, height - notch - homeBar) : (Rect?)null;
            yield return Resize(width, height);
            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            _host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => _host.IsReady && !_host.IsBusy, 20, "셸 준비");
            _host.ActiveRoot.GetComponent<ExhibitionIntro>()?.Complete();
            yield return Frames(10);

            float scale = DesignUI.FitScale(width, height);
            Assert.AreEqual(scale, _host.mirror.canvas.rootCanvas.scaleFactor, .001f, "셸 캔버스는 맞춤 배율이다");
            // 숨긴 탭(도감·친구)은 처음 미리보기를 그린 뒤로 멈춰 있다. 그 캔버스도 렌더 텍스처 너비로 보정된 배율이어야 한다.
            foreach (ShellScaledCanvas fit in Object.FindObjectsByType<ShellScaledCanvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Canvas content = fit.GetComponent<Canvas>();
                RenderTexture texture = content.worldCamera ? content.worldCamera.targetTexture : null;
                if (!texture) continue;
                Assert.AreEqual(ShellScaledCanvas.ScaleFor(width, height, texture.width), fit.GetComponent<UnityEngine.UI.CanvasScaler>().scaleFactor,
                    .001f, fit.name + "의 처음 배율은 렌더 텍스처 너비로 보정된다");
            }
            foreach (SafeArea area in _host.profileBar.GetComponentsInParent<SafeArea>(true))
                Assert.IsFalse(area.enabled, "씬의 안전 영역 부모는 꺼서 TabHost만 여백을 준다(두 번 들어가지 않게)");

            // 상단 바는 노치 아래에서 250배, 하단 탭 줄은 홈 표시줄 위에서 264배 높이다.
            float barBottom = height - notch - 250 * scale;
            float toolbarTop = homeBar + 264 * scale;
            Rect profile = ScreenRect((RectTransform)_host.profileBar.transform);
            Assert.AreEqual(height - notch, profile.yMax, Tolerance, "상단 바 위 끝은 노치 바로 아래");
            Assert.AreEqual(barBottom, profile.yMin, Tolerance, "상단 바 높이는 250 × 배율");
            Rect tabs = ScreenRect(_host.toolbar);
            Assert.AreEqual(homeBar, tabs.yMin, Tolerance, "탭 줄 아래 끝은 홈 표시줄 바로 위");
            Assert.AreEqual(toolbarTop, tabs.yMax, Tolerance, "탭 줄 높이는 264 × 배율");
            Assert.AreEqual(1080 * scale, tabs.width, Tolerance, "탭 칸은 가운데 시안 너비 띠에 있다");
            Assert.AreEqual(width / 2f, tabs.center.x, Tolerance);

            // 렌더 텍스처는 화면 너비(상한 1440)로 그린다.
            MirrorSceneRoot home = _host.ActiveRoot;
            Assert.AreEqual(Mathf.Min(width, _host.catalog.maximumTextureWidth), home.sceneCamera.targetTexture.width, 1, "홈 렌더 텍스처 너비");

            // 홈 아이콘: 상자 자리는 시안처럼 노치 아래에서 224 × 배율(상단 바 아래 끝에 살짝 걸친다), 왼쪽 아래 아이콘은 탭 줄 위다.
            HomeHudView hud = home.GetComponent<ExhibitionHousing>().Hud.View;
            Rect gacha = ContentRect(home, hud.GachaSlot);
            Assert.AreEqual(height - notch - HomeHudView.GachaRect.y * scale, gacha.yMax, Tolerance, "상자 자리는 노치 아래 시안 자리");
            Assert.AreEqual(HomeHudView.GachaRect.height * scale, gacha.height, Tolerance, "상자 자리 높이는 시안 × 배율");
            Rect placement = ContentRect(home, (RectTransform)hud.ScreenshotButton.transform);
            Assert.GreaterOrEqual(placement.yMin, toolbarTop - Tolerance, "아래 아이콘은 탭 줄 위");
            Assert.AreEqual((2400 - HomeHudView.ScreenshotRect.yMax - 264) * scale, placement.yMin - toolbarTop, Tolerance,
                "아래 아이콘과 탭 줄 사이는 시안 × 배율");
            yield return Shot($"{name}-1-home");

            // 작업대: 슬롯이 상단 바와 탭 줄 사이에 다 보인다.
            yield return Select("Workbench");
            MirrorSceneRoot workbench = _host.ActiveRoot;
            WorkbenchScreenController controller = workbench.GetComponentInChildren<WorkbenchScreenController>(true);
            // 슬롯 검사는 모의 기록을 전제로 한다. 서버 주소·로컬 세션으로 서버 백엔드면 배치와 상관없이 실패하므로 건너뛴다.
            if (!(controller.Backend is MockWorkbenchBackend))
                Assert.Ignore("작업대가 서버 백엔드를 써서 모의 슬롯이 없다. 서버 설정 없이 돌린다.");
            // 작업대 홈은 모의 기록을 읽은 뒤에 그린다.
            RectTransform[] slots = Array.Empty<RectTransform>();
            yield return WaitFor(() => (slots = Slots()).Length > 0, 10, "작업대 슬롯");
            yield return Frames(5);
            slots = Slots();
            foreach (RectTransform slot in slots)
            {
                Rect at = ContentRect(workbench, slot);
                Assert.LessOrEqual(at.yMax, barBottom + Tolerance, slot.name + "은 상단 바 아래");
                Assert.GreaterOrEqual(at.yMin, toolbarTop - Tolerance, slot.name + "은 탭 줄 위");
                Assert.GreaterOrEqual(at.xMin, -Tolerance, slot.name + "은 화면 안");
                Assert.LessOrEqual(at.xMax, width + Tolerance, slot.name + "은 화면 안");
            }
            yield return Shot($"{name}-2-workbench");

            // 목록 패널을 펼치면 커진 슬롯 칸과 말풍선까지 덮고, 패널은 화면 양옆 여백(15·14 × 배율)만 둔다.
            WorkbenchHomeView view = controller.Home;
            view.Sheet.SetExpanded(true, true);
            yield return Frames(5);
            Rect panel = ContentRect(workbench, (RectTransform)Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                .First(rect => rect.name == "Panel" && rect.GetComponentInParent<WorkbenchScreenController>(true)));
            Assert.AreEqual(width - 29 * scale, panel.width, Tolerance, "패널은 화면 너비에서 양옆 여백만 뺀 너비");
            foreach (RectTransform slot in Slots())
                Assert.LessOrEqual(ContentRect(workbench, slot).yMax, panel.yMax + Tolerance, "펼친 패널은 " + slot.name + "을 덮는다");
            RectTransform bubble = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).FirstOrDefault(rect => rect.name == "Bubble");
            if (bubble) Assert.LessOrEqual(ContentRect(workbench, bubble).yMax, panel.yMax + Tolerance, "펼친 패널은 슬롯 말풍선을 덮는다");
            yield return Shot($"{name}-2-workbench-expanded");
            view.Sheet.SetExpanded(false, true);
            yield return Frames(2);

            // 최초 정화 중인 유물 상세와 정령 상세도 찍는다(눈으로 보는 용도).
            // 상세를 열면 홈 목록이 꺼지므로 정령 카드는 먼저 찾아 둔다.
            RectTransform spiritCard = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
                .FirstOrDefault(rect => rect.name.StartsWith("Spirit_", System.StringComparison.Ordinal) && rect.GetComponentInParent<WorkbenchScreenController>(true));
            RectTransform relicSlot = Slots().FirstOrDefault(slot => slot.name.StartsWith("Slot_", System.StringComparison.Ordinal));
            if (relicSlot && int.TryParse(relicSlot.name.Substring("Slot_".Length), out int relicId))
            {
                controller.OpenDetail(relicId);
                yield return Frames(20);
                yield return Shot($"{name}-2-workbench-relic");
            }
            if (spiritCard && int.TryParse(spiritCard.name.Substring("Spirit_".Length), out int spiritId))
            {
                controller.OpenDetail(spiritId);
                yield return Frames(20);
                yield return Shot($"{name}-2-workbench-spirit");
            }
            controller.ShowHome();
            yield return Frames(5);

            // 도감·친구: 캔버스 배율이 셸과 같고, 본문은 가운데 시안 너비 띠에 있다.
            foreach (string tab in new[] { "Collection", "Friends" })
            {
                yield return Select(tab);
                MirrorSceneRoot root = _host.ActiveRoot;
                Canvas canvas = root.GetComponentsInChildren<Canvas>().First(c => c.GetComponent<ShellScaledCanvas>());
                RectTransform column = canvas.GetComponentsInChildren<RectTransform>().First(rect => rect.name == "Column");
                Rect band = ContentRect(root, column);
                Assert.AreEqual(1080 * scale, band.width, Tolerance, tab + " 본문 띠 너비는 1080 × 배율");
                Assert.AreEqual(width / 2f, band.center.x, Tolerance, tab + " 본문 띠는 가운데");
                if (tab == "Friends")
                    Assert.AreEqual("Toast Layer", canvas.transform.GetChild(canvas.transform.childCount - 1).name,
                        "알림 층(공용 토스트)은 캔버스의 마지막 자식(목록·방문 HUD보다 위)");
                yield return Shot($"{name}-3-{tab}");
            }
        }

        // ---------- 도우미 ----------

        private static RectTransform[] Slots() =>
            Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(rect => rect.name.StartsWith("Slot_", StringComparison.Ordinal) || rect.name.StartsWith("EmptySlot_", StringComparison.Ordinal))
                .ToArray();

        private IEnumerator Select(string id)
        {
            int index = _host.catalog.tabs.FindIndex(tab => tab.id == id);
            Assert.GreaterOrEqual(index, 0, id + " 탭");
            _host.SelectTab(index);
            yield return WaitFor(() => _host.ActiveIndex == index && !_host.IsBusy, 10, id + " 탭 전환");
            yield return Frames(10);
        }

        /// <summary>셸(Overlay) 캔버스의 사각형을 화면 px로.</summary>
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>탭 카메라가 렌더 텍스처에 그린 사각형을 화면 px로. 탭 화면이 화면 전체 너비이고 표시 영역 아래 끝에서 시작한다고 본다.</summary>
        private Rect ContentRect(MirrorSceneRoot root, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Camera camera = root.sceneCamera;
            RenderTexture texture = camera.targetTexture;
            Rect display = ScreenRect(_host.DisplayRect);
            Vector3 min = camera.WorldToScreenPoint(corners[0]);
            Vector3 max = camera.WorldToScreenPoint(corners[2]);
            float sx = display.width / texture.width;
            float sy = display.height / texture.height;
            return Rect.MinMaxRect(display.xMin + min.x * sx, display.yMin + min.y * sy, display.xMin + max.x * sx, display.yMin + max.y * sy);
        }

        private static IEnumerator Resize(int width, int height)
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, TestScreenSize.EntryName);
#endif
            yield return WaitFor(() => Screen.width == width && Screen.height == height, 5, $"화면 {width}×{height}");
        }

        private static IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            if (!picture) yield break;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TabHost.SafeAreaOverride = null;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                camera.targetTexture = null;
            Scene empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            // 다음 테스트는 실행 기본 크기(1080×2400)에서 돈다.
            yield return Resize(TestScreenSize.Width, TestScreenSize.Height);
        }
    }
}
