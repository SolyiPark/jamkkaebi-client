using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)을 띄워 홈의 상자 아이콘과 상자 팝업이 셸과 함께 도는 모습을 확인한다.
    /// 누르기는 셸의 입력 변환(MirrorInput)을 거쳐 넣는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 모의 상자는 처음에 세 경로가 모두 열려 있고(무료 상자는 연 뒤 하루 동안 없다)
    /// 작업대는 세 칸이다.</item>
    /// <item>확인한 화면은 <c>Logs/Gacha/shots/</c>에 그림으로 남긴다. 사람이 눈으로 볼 자료이며 통과 조건이 아니다.</item>
    /// <item>에디터에서 도는 테스트다. 실제 서버의 상자 규칙, 실제 기기의 화면 비율·터치를 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    // 실행 전체의 게임 화면을 시안 크기(1080×2400 세로)로 맞추고, 끝나면 되돌리며 테스트가 더한 크기 항목을 지운다.
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class GachaShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private GachaScreen _screen;
        private GachaView _view;
        private BoxDesk _desk;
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
            _desk = SharedRecords.Current.Boxes;
            Assert.That(_desk, Is.Not.Null, "셸이 상자 창구를 든다");

            _home = _host.ActiveRoot;
            _housing = _home.GetComponent<ExhibitionHousing>();
            Assert.That(_housing, Is.Not.Null, "시작 탭은 홈이어야 한다");
            _camera = _home.sceneCamera;
            yield return WaitFor(() => _housing.Gacha, "홈의 가챠 화면");
            _screen = _housing.Gacha;
            _view = _screen.View;
        }

        private IEnumerator FinishIntro()
        {
            _home.GetComponent<ExhibitionIntro>().Complete();
            yield return WaitFor(() => _view.IconVisible, "보물상자 아이콘");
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

        private static Rect WorldRect(Component element)
        {
            var corners = new Vector3[4];
            ((RectTransform)element.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private Rect ViewportRect(Component element)
        {
            Rect world = WorldRect(element);
            Vector2 min = _camera.WorldToViewportPoint(world.min), max = _camera.WorldToViewportPoint(world.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private IEnumerator Press(Button button) => Click(() => _camera.WorldToScreenPoint(WorldRect(button).center));

        private IEnumerator Capture(string name)
        {
            yield return null;
            var source = _camera.targetTexture;
            var target = RenderTexture.GetTemporary(source.width, source.height, 24, RenderTextureFormat.ARGB32);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(_camera, new RenderPipeline.StandardRequest { destination = target });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "Gacha", "shots");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        /// <summary>
        /// 셸의 바까지 담은 게임 화면 전체를 남긴다(<see cref="Capture"/>는 홈 카메라 그림이라 셸의 바가 없다).
        /// 에디터가 게임 화면을 그리지 않아 파일이 생기지 않으면 로그만 남기고 넘어간다.
        /// </summary>
        private IEnumerator CaptureScreen(string name)
        {
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "Gacha", "shots");
            Directory.CreateDirectory(folder);
            string path = Path.GetFullPath(Path.Combine(folder, name + ".png"));
            File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 3;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            if (!File.Exists(path)) Debug.Log("[가챠] 게임 화면을 남기지 못했습니다: " + name);
        }

        private IEnumerator OpenPopup()
        {
            yield return Press(_view.IconButton);
            yield return WaitFor(() => _screen.IsOpen && _view.WindowVisible, "상자 팝업 열림");
            yield return WaitFor(() => !_desk.LoadingStatus, "상자 상태 조회");
            yield return null;
        }

        /// <summary>모의 무료 상자는 연 뒤 24시간 동안 없다. 창구로 직접 열어 써 버린다.</summary>
        private IEnumerator UseTheFreeBox()
        {
            Assert.That(_desk.Open(BoxSource.Free), Is.True);
            yield return WaitFor(() => !_desk.Opening, "무료 상자 열기");
            _desk.TakeUnseen();
            Assert.That(_desk.Status, Is.Not.Null);
            Assert.That(_desk.Status.FreeAvailable, Is.False, "모의 무료 상자는 하루 뒤에 다시 생긴다");
            yield return null;
        }

        private GachaReveal Reveal => _view.Reveal;

        /// <summary>모의 상자가 뽑을 유물을 정한다. 모의 백엔드는 무작위로 뽑으므로 새 도깨비·중복을 골라 보려면 고정한다.</summary>
        private void DrawRelic(int relicId)
        {
            var mock = (MockWorkbenchBackend)_desk.Backend;
            typeof(MockWorkbenchBackend).GetField("_random", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(mock, new FixedDraw(relicId));
        }

        private sealed class FixedDraw : System.Random
        {
            private readonly int _value;
            public FixedDraw(int value) => _value = value;
            public override int Next(int minValue, int maxValue) => _value;
        }

        /// <summary>떠 있는 연출을 눌러 열고, 한 번 더 눌러 「도깨비 발견!」까지 건너뛴다.</summary>
        private IEnumerator TapThroughToResult(string what)
        {
            yield return WaitFor(() => Reveal.Visible, what + ": 연출");
            yield return Press(Reveal.TapButton);   // 결과가 아직이면 오는 대로 연다
            yield return WaitFor(() => !_desk.Opening && Reveal.Current != GachaReveal.Stage.Waiting, what + ": 열림");
            yield return Press(Reveal.TapButton);   // 여는 중이면 결과로 건너뛴다
            yield return WaitFor(() => Reveal.Current == GachaReveal.Stage.Result && Reveal.Data != null, what);
        }

        /// <summary>등장이 다 끝나 닫기를 누를 수 있을 때까지 기다린다.</summary>
        private IEnumerator WaitForCloseButton() =>
            WaitFor(() => Reveal.Current == GachaReveal.Stage.Result && Reveal.StageTime >= GachaReveal.ResultEntrance
                          && Reveal.CloseButton.IsInteractable(), "닫기 버튼");

        private Graphic BarGraphic => _host.toolbar.parent.GetComponentInChildren<Graphic>(true);

        private bool BarBlocksTouches =>
            !_host.toolbar.parent.TryGetComponent(out CanvasGroup group) || group.blocksRaycasts;

        /// <summary>
        /// 색 값 하나 위에 알파 dim의 검은 막을 덮었을 때의 값. Linear 색 공간이라 막은 선형 값으로 섞인다.
        /// 셸의 바가 탭 화면을 덮은 막과 같은 밝기인지 볼 때 쓴다.
        /// </summary>
        private static float UnderDim(float channel, float dim) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear
                ? Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(channel) * (1 - dim))
                : channel * (1 - dim);

        private string PopupTitle => _view.TitleLabel ? _view.TitleLabel.text : null;

        // ---------- 테스트 ----------

        /// <summary>
        /// 등장 연출 중에는 아이콘이 없고, 끝나면 오른쪽 위에 뜨며, 무료 상자가 있으면 누르자마자 상자 연출이 뜨는지 확인한다.
        /// 연출은 화면과 셸의 바를 같은 세기로 어둡게 하고(탭 줄은 숨기지 않고 누르기를 넘긴다), 결과가 와도 누르기 전에는 흔들리며 기다리고,
        /// 누르면 열려 「도깨비 발견!」이 뜨며, 닫기를 누르면 바의 색과 탭 줄이 돌아오고 아이콘 아래에 다음 무료 상자까지 남은 시간이 뜨는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator IconOpensTheFreeBoxRightAwayAndThenCountsDown()
        {
            // 등장 연출은 실행 세션에 한 번만 나온다. 앞선 테스트가 이미 봤어도 여기서는 처음부터 보게 한다.
            typeof(ExhibitionIntro).GetField("_sessionShown", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                .SetValue(null, false);
            yield return LoadShell();
            Assert.That(_home.GetComponent<ExhibitionIntro>().IsComplete, Is.False, "등장 연출이 진행 중이어야 한다");
            Assert.That(_view.IconVisible, Is.False, "등장 연출 중에는 아이콘을 보이지 않는다");
            yield return FinishIntro();

            Rect icon = ViewportRect(_view.IconButton);
            Debug.Log($"[가챠] 아이콘 x={icon.xMin:F3}~{icon.xMax:F3} y={icon.yMin:F3}~{icon.yMax:F3}");
            Assert.That(icon.xMin, Is.GreaterThan(.7f), "오른쪽 위 모서리");
            Assert.That(icon.yMin, Is.GreaterThan(.75f));
            Assert.That(icon.xMax, Is.LessThanOrEqualTo(1f));
            Assert.That(icon.yMax, Is.LessThanOrEqualTo(1f));
            yield return WaitFor(() => _desk.Status != null && !_desk.LoadingStatus, "홈이 뜨며 상자 상태를 묻는다");
            yield return null;
            Assert.That(_desk.Status.FreeAvailable, Is.True);
            Assert.That(_view.Dot.activeSelf, Is.True, "열 수 있는 무료 상자가 있으면 점이 켜진다");
            Assert.That(_view.IconImage.color, Is.EqualTo(Color.white), "열 수 있는 상자가 있으면 원래 색");
            Assert.That(_view.TimerVisible, Is.False, "무료 상자가 있으면 남은 시간이 없다");
            Graphic bar = BarGraphic;
            Assert.That(bar, Is.Not.Null, "하단 바에 그래픽이 있다");
            Color barColor = bar.color;
            // 연속 일수 글자의 흰 외곽선은 재질 색이라 글자 색을 곱해도 어두워지지 않는다. 재질 복사본으로 같이 어둡게 한다.
            TMP_Text streak = Object.FindFirstObjectByType<ProfileBar>().streak;
            Assert.That(streak, Is.Not.Null, "상단 바의 연속 일수 글자");
            Material streakMaterial = streak.fontSharedMaterial;
            Color streakOutline = streakMaterial.GetColor(ShaderUtilities.ID_OutlineColor);
            yield return Capture("0-home-icon");

            yield return Press(_view.IconButton);
            yield return WaitFor(() => _screen.IsOpen && Reveal.Visible, "상자 연출");
            Assert.That(_view.WindowVisible, Is.False, "무료 상자는 팝업 없이 바로 연다");
            Assert.That(_home.NavigationLocked, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting));
            Assert.That(_view.IconVisible, Is.False, "연출이 떠 있는 동안 아이콘은 숨긴다");
            Rect frame = ViewportRect(Reveal.Root);
            Assert.That(frame.width, Is.EqualTo(1).Within(.01f), "연출은 화면 전체를 덮는다");
            Assert.That(frame.height, Is.EqualTo(1).Within(.01f));

            yield return WaitFor(() => _host.BarDim >= GachaReveal.MaxDim - .001f, "바가 막과 함께 어두워짐");
            Assert.That(ToolbarVisible, Is.True, "탭 이동을 잠가도 탭 줄은 어둡게 보인다");
            Assert.That(_home.ShellDim, Is.EqualTo(GachaReveal.MaxDim).Within(.001f));
            Assert.That(bar.color.r, Is.EqualTo(UnderDim(barColor.r, GachaReveal.MaxDim)).Within(.01f), "바는 막을 덮은 화면과 같은 밝기");
            Assert.That(bar.color.a, Is.EqualTo(barColor.a).Within(.001f), "알파는 그대로");
            Assert.That(BarBlocksTouches, Is.False, "어두운 바는 누르기를 연출로 넘긴다");
            Assert.That(streak.fontSharedMaterial, Is.Not.SameAs(streakMaterial), "외곽선은 복사한 재질로 어둡게 한다");
            Assert.That(streak.fontSharedMaterial.GetColor(ShaderUtilities.ID_OutlineColor).r,
                Is.EqualTo(UnderDim(streakOutline.r, GachaReveal.MaxDim)).Within(.01f), "외곽선도 같은 세기로 어둡다");
            Assert.That(streakMaterial.GetColor(ShaderUtilities.ID_OutlineColor), Is.EqualTo(streakOutline), "원래 재질은 고치지 않는다");

            yield return WaitFor(() => !_desk.Opening && Reveal.Data != null, "무료 상자 결과 도착");
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting), "결과가 와도 누르기 전에는 흔들리며 기다린다");
            Assert.That(_desk.Unseen, Is.Null, "연출이 결과를 가져갔다");
            Assert.That(_desk.HasPending, Is.False);
            yield return Capture("1-reveal-waiting");

            yield return Press(Reveal.TapButton);
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening));
            yield return WaitFor(() => Reveal.StageTime > .45f || Reveal.Current != GachaReveal.Stage.Opening, "상자가 벌어짐");
            yield return Capture("2-reveal-opening");

            yield return WaitFor(() => Reveal.Current == GachaReveal.Stage.Result, "여는 단계가 끝나면 결과로 넘어간다");
            yield return WaitForCloseButton();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Reveal.Title.text, Is.EqualTo(GachaDataBuilder.RevealTitle));
            Assert.That(Reveal.NameLabel.text, Is.Not.Empty);
            Assert.That(Reveal.Portrait.sprite, Is.Not.Null, "새 도깨비는 실루엣, 이미 가진 도깨비는 초상");
            Assert.That(ViewportRect(Reveal.Portrait).center.x, Is.EqualTo(.5f).Within(.02f));
            Assert.That(Reveal.NewBadge.gameObject.activeInHierarchy, Is.EqualTo(!Reveal.Data.Duplicate), "새 도깨비만 N 딱지");
            Assert.That(Reveal.PurifyButton.gameObject.activeInHierarchy, Is.EqualTo(!Reveal.Data.Duplicate));
            Assert.That(Reveal.JeongseongChip.gameObject.activeInHierarchy, Is.EqualTo(Reveal.Data.Duplicate), "중복만 정성 칩");
            yield return Capture("3-reveal-result");

            yield return Press(Reveal.CloseButton);
            Assert.That(_screen.IsOpen, Is.False, "닫기는 연출을 닫는다");
            Assert.That(Reveal.Visible, Is.False);
            Assert.That(_home.NavigationLocked, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            yield return WaitFor(() => ToolbarVisible && _view.IconVisible && _view.TimerVisible, "탭 줄·아이콘·남은 시간");
            yield return WaitFor(() => _host.BarDim <= 0, "바의 어둡기를 거둠");
            Assert.That(_home.ShellDim, Is.EqualTo(0));
            Assert.That(bar.color, Is.EqualTo(barColor), "바는 원래 색으로 돌아온다");
            Assert.That(streak.fontSharedMaterial, Is.SameAs(streakMaterial), "외곽선 재질도 원래대로");
            Assert.That(BarBlocksTouches, Is.True, "바가 다시 누르기를 받는다");
            Debug.Log("[가챠] 남은 시간 " + _view.Timer.text);
            Assert.That(_view.Timer.text, Does.Match(@"^(24:00|23:5\d)$"), "다음 무료 상자까지 하루");
            Rect timer = ViewportRect(_view.Timer);
            Assert.That(timer.center.x, Is.EqualTo(icon.center.x).Within(.02f), "아이콘 가운데 아래에 쓴다");
            Assert.That(timer.center.y, Is.LessThan(icon.center.y));
            yield return Capture("4-home-timer");
        }

        /// <summary>
        /// 무료 상자가 없으면 아이콘을 눌렀을 때 「유물 뽑기」 팝업에 선물 열기와 상자 구매 두 그림 버튼과 값 알약, 제목 띠의 선물·정성 알약,
        /// 다음 무료 상자까지 남은 시간이 뜨고, 팝업이 화면 너비에 맞으며, 팝업의 어두운 막은 셸의 바 아래까지 화면 전체를 덮고,
        /// 셸의 바(탭 줄과 상단 바의 정성 칸 포함)도 막과 같은 세기로 어두워지는지 확인한다. 선물 상자를 고르면 팝업이 걷히고 상자 연출이 떠 누르면 결과가 뜨는지 확인한다. 모의 선물 상자는 하나뿐이라 연 뒤에는 구매만 남아
        /// 아이콘이 꺼진 버튼처럼 흐려지고 점이 없으며, 그래도 눌러 팝업에서 구매할 수 있는지도 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator WithoutAFreeBoxTheIconOffersGiftOrPurchase()
        {
            yield return LoadShell();
            yield return FinishIntro();
            // 무료·선물 상자가 새 도깨비를 뽑으면 작업대(3칸)가 차서 구매가 잠긴다. 이미 가진 도깨비만 나오게 고정한다.
            DrawRelic(9);
            yield return UseTheFreeBox();
            Assert.That(_view.TimerVisible, Is.True);

            ProfileBar profile = Object.FindFirstObjectByType<ProfileBar>();
            Assert.That(profile.jeongseong.gameObject.activeInHierarchy, Is.True, "모의 모드는 가진 정성을 안다");
            Color amountColor = profile.jeongseong.color, streakColor = profile.streak.color;
            Color barColor = BarGraphic.color;

            yield return OpenPopup();
            yield return WaitFor(() => _host.BarDim >= CommonPopup.DimAlpha - .001f, "팝업과 함께 셸의 바가 어두워짐");
            Assert.That(ToolbarVisible, Is.True, "탭 줄도 숨기지 않고 어둡게 덮는다");
            Assert.That(BarGraphic.color.r, Is.EqualTo(UnderDim(barColor.r, CommonPopup.DimAlpha)).Within(.01f), "하단 바가 막과 같은 세기로 어둡다");
            Assert.That(profile.streak.color.b, Is.EqualTo(UnderDim(streakColor.b, CommonPopup.DimAlpha)).Within(.01f), "상단 바도 어둡다");
            Assert.That(profile.jeongseong.color.r, Is.EqualTo(UnderDim(amountColor.r, CommonPopup.DimAlpha)).Within(.01f),
                "정성 칸도 다른 바와 함께 어둡다");
            Assert.That(BarBlocksTouches, Is.False, "어두운 바는 누르기를 팝업의 막으로 넘긴다");
            Rect dim = ViewportRect(_view.DimButton);
            Assert.That(dim.width, Is.EqualTo(1).Within(.01f), "팝업의 막은 화면 전체를 덮는다");
            Assert.That(dim.height, Is.EqualTo(1).Within(.01f), "셸의 바 아래까지");
            Assert.That(PopupTitle, Is.EqualTo(GachaDataBuilder.Title));
            Assert.That(_view.RowTitle(0), Is.EqualTo(GachaDataBuilder.GiftChoice));
            Assert.That(_view.RowTitle(1), Is.EqualTo(GachaDataBuilder.PurchaseChoice));
            Assert.That(_view.CostLabels[0].text, Is.EqualTo("1"), "선물 열기는 선물 상자 하나를 쓴다");
            Assert.That(_view.CostLabels[1].text, Is.EqualTo($"{MockWorkbenchBackend.PurchasePrice}"), "모의 백엔드의 구매 가격");
            Assert.That(_view.GiftCountLabel.text, Is.EqualTo("1"), "모의 선물 상자는 하나");
            Assert.That(_view.JeongseongLabel.text, Is.EqualTo(profile.jeongseong.text), "가진 정성은 상단 바와 같다");
            Assert.That(_view.OptionEnabled(0), Is.True);
            Assert.That(_view.OptionEnabled(1), Is.True);
            Assert.That(_view.FooterButton, Is.Null, "선택지는 두 가지뿐이다");
            Assert.That(_view.NoticeLabel.text, Is.EqualTo(GachaDataBuilder.NextFreeLabel));
            Assert.That(_view.CountdownLabel.text, Does.Match(@"^(24:00|23:5\d)$"), "다음 무료 상자까지 하루");
            Assert.That(_desk.Opening, Is.False, "고르기 전에는 열지 않는다");
            Rect panel = ViewportRect(_view.Panel);
            Debug.Log($"[가챠] 팝업 x={panel.xMin:F3}~{panel.xMax:F3} y={panel.yMin:F3}~{panel.yMax:F3}");
            Assert.That(panel.width, Is.EqualTo(984f / 1080).Within(.01f), "틀은 시안처럼 화면 양옆에 48씩 남긴다");
            Assert.That(panel.center.x, Is.EqualTo(.5f).Within(.01f));
            yield return Capture("5-popup-choices");
            yield return CaptureScreen("5s-popup-choices-screen");

            yield return Press(_view.OptionButtons[0]);
            Assert.That(_view.WindowVisible, Is.False, "고르면 팝업을 걷고 연출을 띄운다");
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Waiting));
            yield return WaitFor(() => ToolbarVisible && _host.BarDim > 0, "연출로 바뀌어도 바는 어둡다");
            yield return TapThroughToResult("선물 상자 결과");

            yield return WaitForCloseButton();
            yield return Press(Reveal.CloseButton);
            Assert.That(_screen.IsOpen, Is.False);
            yield return WaitFor(() => ToolbarVisible && _view.IconVisible && _host.BarDim <= 0, "탭 줄과 아이콘이 돌아옴");
            Assert.That(profile.jeongseong.color, Is.EqualTo(amountColor), "닫으면 정성 칸도 원래 색");
            Assert.That(_desk.Status.GiftAvailable, Is.False, "모의 선물 상자는 하나뿐이라 열면 없어진다");
            Assert.That(_view.Dot.activeSelf, Is.False, "구매만 남으면 점이 없다");
            Assert.That(_view.IconImage.color, Is.EqualTo(DesignUI.DisabledTint), "구매만 남으면 꺼진 버튼처럼 흐리다");
            yield return Capture("5b-home-icon-purchase-only");

            yield return OpenPopup();
            Assert.That(_view.OptionEnabled(0), Is.False, "쓴 선물 상자는 잠긴다");
            Assert.That(_view.RowCaption(0), Is.EqualTo(GachaDataBuilder.GiftNone));
            Assert.That(_view.GiftCountLabel.text, Is.EqualTo("0"), "쓴 선물 상자는 0으로 센다");
            yield return Press(_view.OptionButtons[0]);
            Assert.That(_view.WindowVisible, Is.True, "잠긴 선택지는 열지 않는다");
            Assert.That(_desk.Opening, Is.False);
            Assert.That(_view.FloatingReason, Is.EqualTo(GachaDataBuilder.GiftNone), "누르면 이유를 띄운다");
            yield return Capture("5c-popup-locked-reason");
            yield return WaitFor(() => _view.FloatingReason == null, "이유가 떠올라 사라짐");
            Assert.That(_view.OptionEnabled(1), Is.True, "흐린 아이콘도 눌러 구매할 수 있다");
            yield return Press(_view.CloseButton);
            Assert.That(_screen.IsOpen, Is.False);
        }

        /// <summary>구매는 누르면 바로 열지 않고 가격과 함께 한 번 더 묻고, 그만두면 보내지 않으며, 사면 정성을 써서 연 상자의 연출이 뜨는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator PurchaseAsksBeforeSpending()
        {
            yield return LoadShell();
            yield return FinishIntro();
            yield return UseTheFreeBox();
            yield return OpenPopup();

            yield return Press(_view.OptionButtons[1]);
            Assert.That(PopupTitle, Is.EqualTo(GachaDataBuilder.PurchaseTitle));
            Assert.That(_view.NoticeLabel.text, Is.EqualTo($"정성 {MockWorkbenchBackend.PurchasePrice}을 써서 상자를 열까요?"));
            Assert.That(_desk.Opening, Is.False, "묻는 동안에는 보내지 않는다");
            Assert.That(_view.OptionButtons[1], Is.Null, "구매 한 가지만 남는다");
            Rect back = ViewportRect(_view.FooterButton), buy = ViewportRect(_view.OptionButtons[0]);
            Assert.That(back.center.y, Is.EqualTo(buy.center.y).Within(.001f), "그만두기와 구매는 한 줄에 나란히");
            Assert.That(back.center.x, Is.LessThan(buy.center.x), "그만두기가 왼쪽");
            yield return Capture("6-popup-confirm");

            yield return Press(_view.FooterButton);
            Assert.That(_view.RowTitle(1), Is.EqualTo(GachaDataBuilder.PurchaseChoice), "그만두면 선택지로 돌아온다");
            Assert.That(_desk.Opening, Is.False);

            BoxOpenOutcome opened = null;
            Action<BoxOpenOutcome> record = outcome => opened = outcome;
            _desk.Opened += record;
            try
            {
                yield return Press(_view.OptionButtons[1]);
                yield return Press(_view.OptionButtons[0]);
                Assert.That(Reveal.Visible, Is.True, "사면 연출이 뜬다");
                yield return TapThroughToResult("구매 결과");
            }
            finally { _desk.Opened -= record; }
            Assert.That(opened, Is.Not.Null);
            Assert.That(opened.JeongseongSpent, Is.EqualTo(MockWorkbenchBackend.PurchasePrice), "구매로 열었다");
            var mock = (MockWorkbenchBackend)_desk.Backend;
            if (Reveal.Data.Duplicate)
                Assert.That(Reveal.Data.Balance?.To, Is.EqualTo(mock.Jeongseong), "산 값을 뺀 지금 가진 정성까지 센다");
        }

        /// <summary>
        /// 새 도깨비는 실루엣에 N 딱지와 별칭, 「유물 정화하러 가기」를 보이고 정성 칩이 없으며,
        /// 정화하러 가기를 누르면 창이 닫히고 탭 줄이 돌아온 뒤 작업대 탭의 그 유물 상세로 넘어가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator NewSpiritLeadsToItsWorkbenchDetail()
        {
            yield return LoadShell();
            yield return FinishIntro();
            const int relicId = 1;   // 모의 계정(WorkbenchDemo)이 갖지 않은 유물
            DrawRelic(relicId);

            yield return Press(_view.IconButton);
            yield return TapThroughToResult("새 도깨비");
            Assert.That(Reveal.Data.Duplicate, Is.False, "갖지 않은 유물은 새 도깨비");
            Assert.That(Reveal.Data.RelicId, Is.EqualTo(relicId));
            Assert.That(WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info), Is.True);
            Assert.That(Reveal.NameLabel.text, Is.EqualTo(info.PoeticAlias), "정화하기 전이라 별칭");
            yield return WaitFor(() => Reveal.StageTime >= Reveal.ResultEnd && Reveal.PurifyButton.IsInteractable(), "정화하러 가기 버튼");
            Assert.That(Reveal.NewBadge.gameObject.activeInHierarchy, Is.True);
            Assert.That(Reveal.JeongseongChip.gameObject.activeInHierarchy, Is.False);
            Assert.That(Reveal.NoteLabel.gameObject.activeInHierarchy, Is.False);
            yield return new WaitForSecondsRealtime(.3f);
            yield return Capture("3b-reveal-new");

            yield return Press(Reveal.PurifyButton);
            Assert.That(_screen.IsOpen, Is.False, "정화하러 가면 창을 닫는다");
            Assert.That(_home.NavigationLocked, Is.False);
            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭으로 전환");
            var controller = _host.ActiveRoot.GetComponentInChildren<WorkbenchScreenController>();
            Assert.That(controller, Is.Not.Null);
            yield return WaitFor(() => !controller.Busy && controller.CurrentPage == WorkbenchScreenController.Page.RelicDetail,
                "유물 상세");
            Assert.That(controller.RelicId, Is.EqualTo(relicId), "뽑은 그 유물의 상세");
        }

        /// <summary>
        /// 이미 가진 도깨비는 계정의 가진 정성을 연 직전 값에서 지금 값까지 세어 올리고, 바꿔 받은 정성이 "+N"으로 떠오르는지 확인한다.
        /// 최초 정화를 마친 도깨비는 선명도(여기서는 재봉인)와 상관없이 원래 색의 기본 초상으로, 작업대처럼 지어 준 이름으로 보이는지도 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator DuplicateCountsUpTheAccountJeongseong()
        {
            yield return LoadShell();
            yield return FinishIntro();
            var mock = (MockWorkbenchBackend)_desk.Backend;
            const string customName = "작은 묘작이";
            string renameError = null;
            yield return mock.RenameSpirit(9, customName, _ => { }, error => renameError = error);
            Assert.That(renameError, Is.Null, "이름 짓기");
            DrawRelic(9);   // 모의 계정이 이미 가진 유물. 최초 정화를 마쳤고 지금은 재봉인됐다.
            int before = mock.Jeongseong;

            yield return Press(_view.IconButton);
            yield return WaitFor(() => _screen.IsOpen && Reveal.Visible && !_desk.Opening && Reveal.Data != null, "중복 결과");
            Assert.That(Reveal.Data.Duplicate, Is.True);
            Assert.That(Reveal.Data.Look, Is.EqualTo(DokkaebiLook.Color), "최초 정화를 마쳤으면 선명도와 상관없이 기본 초상");
            Assert.That(Reveal.Data.Name, Is.EqualTo(customName), "작업대 정령 카드처럼 지어 준 이름");
            int after = before + MockWorkbenchBackend.DuplicateJeongseong;
            Assert.That(mock.Jeongseong, Is.EqualTo(after));
            Assert.That(Reveal.Data.Balance, Is.EqualTo((before, after)), "연 직전 값에서 지금 가진 정성까지");

            yield return Press(Reveal.TapButton);
            yield return Press(Reveal.TapButton);
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Result));
            Assert.That(Reveal.Portrait.color, Is.EqualTo(Color.white), "재봉인의 반투명 흑백이 아니다");
            Assert.That(Reveal.NameLabel.text, Is.EqualTo(customName));
            Assert.That(Reveal.Portrait.material, Is.SameAs(Reveal.Portrait.defaultMaterial), "흑백 재질을 쓰지 않는다");
            Assert.That(Reveal.PortraitGlow.gameObject.activeSelf, Is.False);
            yield return WaitFor(() => Reveal.StageTime >= GachaReveal.CountStart + .3f, "세는 중");
            Assert.That(Reveal.GainLabel.gameObject.activeInHierarchy, Is.True, "받은 정성이 떠오른다");
            Assert.That(Reveal.GainLabel.text, Is.EqualTo("+" + MockWorkbenchBackend.DuplicateJeongseong));
            yield return Capture("3c-reveal-duplicate-counting");

            yield return WaitFor(() => Reveal.StageTime >= Reveal.ResultEnd + .1f, "다 셈");
            Assert.That(Reveal.AmountLabel.text, Is.EqualTo(ProfileBar.FormatJeongseong(after)), "계정의 지금 가진 정성");
            Assert.That(Reveal.GainLabel.gameObject.activeInHierarchy, Is.False);
            yield return Capture("3d-reveal-duplicate");
            yield return Press(Reveal.CloseButton);
            Assert.That(_screen.IsOpen, Is.False);
        }

        /// <summary>
        /// 작업대에서 최초 정화 중인 유물이 다시 나오면 완성된 초상·정령 이름이 아니라 작업대의 지금 모습(봉인 해제 전이면 검은 실루엣과 흰 빛)과
        /// 이름(기억을 되찾기 전이면 별칭)으로 보여 정화로 드러날 정체를 미리 보이지 않는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator DuplicateInFirstPurificationKeepsItsWorkbenchLook()
        {
            yield return LoadShell();
            yield return FinishIntro();
            DrawRelic(4);   // 모의 계정의 작업대에서 최초 정화 중인 유물(봉인 해제 전)

            yield return Press(_view.IconButton);
            yield return TapThroughToResult("최초 정화 중인 유물의 중복");
            Assert.That(Reveal.Data.Duplicate, Is.True, "작업대에 있는 유물도 이미 가진 것");
            Assert.That(Reveal.Data.Look, Is.EqualTo(DokkaebiLook.Silhouette), "작업대의 공개 단계를 따른다");
            Assert.That(Reveal.Portrait.color, Is.EqualTo(Color.black), "완성된 초상을 미리 보이지 않는다");
            Assert.That(Reveal.PortraitGlow.gameObject.activeSelf, Is.True, "작업대처럼 뒤에 흰 빛");
            Assert.That(WorkbenchRelicSeed.Instance.TryFind(4, out WorkbenchRelicInfo info), Is.True);
            Assert.That(Reveal.NameLabel.text, Is.EqualTo(info.PoeticAlias), "작업대 슬롯처럼 기억을 되찾기 전이라 별칭");
            Assert.That(Reveal.NewBadge.gameObject.activeInHierarchy, Is.False, "N 딱지는 새 도깨비만");
            Assert.That(Reveal.JeongseongChip.gameObject.activeInHierarchy, Is.True, "정성으로 바뀐 것은 그대로 보인다");
            yield return WaitForCloseButton();
            yield return Capture("3e-reveal-duplicate-in-purification");
            yield return Press(Reveal.CloseButton);
            Assert.That(_screen.IsOpen, Is.False);
        }

        /// <summary>
        /// 작업대가 가득 차면 무료 상자가 있어도 바로 열지 않고 팝업이 뜨며, 두 선택지가 잠기고 작업대로 가는 버튼이 아래 줄에 뜨고,
        /// 누르면 팝업이 닫히고 탭 줄이 돌아온 뒤 작업대 탭으로 넘어가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FullWorkbenchLocksTheRoutesAndLeadsToTheWorkbench()
        {
            yield return LoadShell();
            yield return FinishIntro();
            // 새 유물이 세 칸을 채울 때까지 창구로 직접 연다(중복이 나오면 칸이 차지 않는다). 모의 선물 상자는 하나뿐이라 구매로 연다.
            for (int i = 0; i < 60 && (_desk.Status == null || !_desk.Status.WorkbenchFull); i++)
            {
                _desk.Open(BoxSource.Purchase);
                yield return WaitFor(() => !_desk.Opening, "상자 열기");
                _desk.TakeUnseen();
            }
            Assert.That(_desk.Status.WorkbenchFull, Is.True, "모의 작업대 세 칸이 찼다");
            Assert.That(_desk.Status.FreeAvailable, Is.True, "무료 상자는 남아 있다");
            yield return null;
            Assert.That(_view.Dot.activeSelf, Is.False, "열 수 없으면 점을 끈다");
            Assert.That(_view.IconImage.color, Is.EqualTo(DesignUI.DisabledTint), "열 수 없으면 꺼진 버튼처럼 흐리다");
            yield return Capture("6b-home-icon-dimmed");

            yield return OpenPopup();
            Assert.That(_desk.Opening, Is.False, "가득 찼으면 무료 상자를 바로 열지 않는다");
            for (int i = 0; i < GachaView.OptionCount; i++) Assert.That(_view.OptionEnabled(i), Is.False, "선택지 " + i);
            Assert.That(_view.NoticeLabel.text, Is.EqualTo(GachaDataBuilder.WorkbenchFull));
            Assert.That(ViewportRect(_view.FooterButton).center.y, Is.LessThan(ViewportRect(_view.OptionButtons[0]).center.y),
                "작업대로 가는 버튼은 아래 줄");
            yield return Capture("7-popup-full");

            yield return Press(_view.FooterButton);
            Assert.That(_screen.IsOpen, Is.False);
            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭으로 전환");
            Assert.That(ToolbarVisible, Is.True);
        }

        /// <summary>
        /// 작업대 홈의 빈 슬롯을 누르면 작업대에서는 상자를 열지 않고 홈으로 넘어가, 아이콘을 누른 것처럼 무료 상자를 여는지 확인한다.
        /// 상자를 여는 입구는 홈의 상자 아이콘 하나다.
        /// </summary>
        [UnityTest]
        public IEnumerator WorkbenchGuideLeadsToTheHomeGacha()
        {
            yield return LoadShell();
            yield return FinishIntro();
            int home = _host.ActiveIndex;
            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            _host.SelectTab(workbench);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭");
            // 작업대 홈의 빈 슬롯이 뽑기 안내다. 누르면 전시관의 상자 아이콘으로 넘어간다(WorkbenchHomeView.RegisterClicked).
            Button emptySlot = null;
            yield return WaitFor(() =>
            {
                foreach (var button in _host.ActiveRoot.GetComponentsInChildren<Button>())
                    if (button.name.StartsWith("EmptySlot_")) { emptySlot = button; break; }
                return emptySlot;
            }, "작업대의 빈 슬롯");

            emptySlot.onClick.Invoke();
            Assert.That(_desk.Opening, Is.False, "작업대에서는 열지 않는다");

            yield return WaitFor(() => _host.ActiveIndex == home && !_host.IsBusy, "홈 탭으로 전환");
            yield return WaitFor(() => _screen.IsOpen && Reveal.Visible, "상자 연출");
            Assert.That(_view.WindowVisible, Is.False, "아이콘을 누른 것처럼 무료 상자를 바로 연다");
            yield return TapThroughToResult("무료 상자 결과");
            Assert.That(_desk.HasPending, Is.False);
        }

        /// <summary>
        /// 작업대가 떠 있는 동안 상자 요청이 끝나면(전시관에서 누르고 바로 넘어온 경우) 작업대 홈이 다시 조회해 새 유물을 보이는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator WorkbenchReloadsWhenABoxFinishesWhileItIsShown()
        {
            yield return LoadShell();
            yield return FinishIntro();
            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            _host.SelectTab(workbench);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭");
            var controller = _host.ActiveRoot.GetComponentInChildren<WorkbenchScreenController>();
            Assert.That(controller, Is.Not.Null);
            yield return WaitFor(() => !controller.Busy && controller.Home != null, "작업대 홈");
            yield return new WaitForSecondsRealtime(.5f);
            int rebuilt = 0;
            controller.Home.Rebuilt += () => rebuilt++;

            Assert.That(_host.AccountBlocked, Is.False);
            Assert.That(_desk.Open(BoxSource.Free), Is.True);
            Assert.That(_host.AccountBlocked, Is.True, "열기 응답을 기다리는 동안에는 계정 창(로그아웃)을 열 수 없다");
            yield return WaitFor(() => !_desk.Opening, "상자 열기 응답");
            yield return WaitFor(() => !_host.AccountBlocked, "응답 뒤에는 계정 창이 풀린다");
            Assert.That(_desk.Unseen, Is.Not.Null);

            yield return WaitFor(() => rebuilt > 0, "작업대 홈 재조회");
        }

        /// <summary>
        /// 여는 도중에 창이 닫혀도 요청은 셸의 창구에서 끝까지 가고, 그 결과가 아이콘의 점으로 알려진 뒤
        /// 다음에 아이콘을 누를 때 팝업 없이 결과를 든 연출로 먼저 보이는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ResultThatArrivesWhileClosedIsShownOnTheNextOpen()
        {
            yield return LoadShell();
            yield return FinishIntro();
            yield return UseTheFreeBox();
            yield return OpenPopup();

            yield return Press(_view.OptionButtons[0]);
            Assert.That(_desk.Opening, Is.True);
            Assert.That(Reveal.Visible, Is.True);
            _screen.Close();
            Assert.That(Reveal.Visible, Is.False, "닫으면 연출도 걷힌다");
            yield return WaitFor(() => !_desk.Opening, "닫힌 뒤에도 요청이 끝남");

            Assert.That(_desk.Unseen, Is.Not.Null, "보이지 않은 결과가 창구에 남는다");
            Assert.That(_view.WindowVisible, Is.False);
            yield return null;
            Assert.That(_view.Dot.activeSelf, Is.True);
            yield return WaitFor(() => _host.BarDim <= 0, "바의 어둡기를 거둠");

            yield return Press(_view.IconButton);
            yield return WaitFor(() => _screen.IsOpen && Reveal.Visible, "결과를 든 연출");
            Assert.That(_view.WindowVisible, Is.False, "팝업 없이 결과부터 보인다");
            // 이미 가진 도깨비면 작업대의 모습을 조회한 뒤에 결과가 든다.
            yield return WaitFor(() => Reveal.Data != null, "이미 받은 결과라 누르면 바로 열린다");
            Assert.That(_desk.Unseen, Is.Null);
            yield return Press(Reveal.TapButton);
            Assert.That(Reveal.Current, Is.EqualTo(GachaReveal.Stage.Opening));
        }
    }
}
