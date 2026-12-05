using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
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
    /// 실제 셸 씬(UIPrototype)을 띄워 홈의 보물상자 아이콘과 가챠 창이 셸과 함께 도는 모습을 확인한다.
    /// 누르기는 셸의 입력 변환(MirrorInput)을 거쳐 넣는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 모의 상자는 세 경로가 모두 열려 있고 작업대는 세 칸이다.</item>
    /// <item>확인한 화면은 <c>Logs/Gacha/shots/</c>에 그림으로 남긴다. 사람이 눈으로 볼 자료이며 통과 조건이 아니다.</item>
    /// <item>에디터에서 도는 테스트다. 실제 서버의 상자 규칙, 실제 기기의 화면 비율·터치를 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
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
        private bool _resolutionChanged;
        private string _memoryPath;
        private uint _previousWidth;
        private uint _previousHeight;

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
#if UNITY_EDITOR
            try
            {
                UnityEditor.PlayModeWindow.GetRenderingResolution(out _previousWidth, out _previousHeight);
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Gacha portrait");
                _resolutionChanged = true;
            }
            catch (Exception error) { Debug.Log("세로 화면으로 바꾸지 못했습니다: " + error.Message); }
#endif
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
#if UNITY_EDITOR
            if (_resolutionChanged && _previousWidth > 0 && _previousHeight > 0)
            {
                try { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(_previousWidth, _previousHeight, "Gacha previous"); }
                catch (Exception error) { Debug.Log("게임 화면 크기를 되돌리지 못했습니다: " + error.Message); }
            }
            _resolutionChanged = false;
#endif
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

        private IEnumerator OpenWindow()
        {
            yield return Press(_view.IconButton);
            yield return WaitFor(() => _screen.IsOpen && _view.WindowVisible, "가챠 창 열림");
            yield return WaitFor(() => !_desk.LoadingStatus, "상자 상태 조회");
        }

        // ---------- 테스트 ----------

        /// <summary>
        /// 등장 연출 중에는 아이콘이 없고, 끝나면 오른쪽 위에 뜨며, 누르면 창이 열려 홈 입력과 탭 줄이 잠기는지,
        /// 무료 상자를 열면 결과가 창 안에 뜨고, 닫으면 잠금과 아이콘이 돌아오는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator IconOpensTheWindowAndAFreeBoxShowsItsResult()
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
            yield return WaitFor(() => _desk.Status != null, "홈이 뜨며 상자 상태를 묻는다");
            yield return null;
            Assert.That(_view.Dot.activeSelf, Is.True, "열 수 있는 무료 상자가 있으면 점이 켜진다");
            yield return Capture("0-home-icon");

            yield return OpenWindow();
            Assert.That(_home.NavigationLocked, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            yield return WaitFor(() => !ToolbarVisible, "하단 탭 줄 숨김");
            Assert.That(_view.IconVisible, Is.False, "창이 떠 있는 동안 아이콘은 숨긴다");
            Assert.That(_view.RowTitle(0), Is.EqualTo(GachaDataBuilder.FreeTitle));
            Assert.That(_view.RowTitle(1), Is.EqualTo(GachaDataBuilder.GiftTitle));
            Assert.That(_view.RowTitle(2), Is.EqualTo(GachaDataBuilder.PurchaseTitle));
            Assert.That(_view.RowCaption(2), Is.EqualTo($"정성 {MockWorkbenchBackend.PurchasePrice}"), "모의 백엔드의 구매 가격");
            Assert.That(_view.OptionButtons[0].interactable, Is.True);
            yield return Capture("1-window-list");

            yield return Press(_view.OptionButtons[0]);
            yield return WaitFor(() => _view.RowTitle(0) == null && _view.FooterButton.gameObject.activeSelf && !_desk.Opening,
                "상자 결과");
            Assert.That(_view.NoticeLabel.text, Does.Contain("유물"));
            Assert.That(_desk.Unseen, Is.Null, "창이 결과를 가져갔다");
            Assert.That(_desk.HasPending, Is.False);
            yield return Capture("2-window-result");

            yield return Press(_view.FooterButton);
            Assert.That(_view.RowTitle(0), Is.EqualTo(GachaDataBuilder.FreeTitle), "확인을 누르면 목록으로 돌아온다");

            yield return Press(_view.CloseButton);
            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_view.WindowVisible, Is.False);
            Assert.That(_home.NavigationLocked, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            yield return WaitFor(() => ToolbarVisible && _view.IconVisible, "탭 줄과 아이콘이 돌아옴");
        }

        /// <summary>구매는 누르면 바로 열지 않고 가격과 함께 한 번 더 묻고, 그만두면 보내지 않으며, 열면 쓴 정성이 결과에 적히는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator PurchaseAsksBeforeSpending()
        {
            yield return LoadShell();
            yield return FinishIntro();
            yield return OpenWindow();

            yield return Press(_view.OptionButtons[2]);
            Assert.That(_view.NoticeLabel.text, Is.EqualTo($"정성 {MockWorkbenchBackend.PurchasePrice}을 써서 상자를 열까요?"));
            Assert.That(_desk.Opening, Is.False, "묻는 동안에는 보내지 않는다");
            Assert.That(_view.RowTitle(1), Is.Null, "확인할 한 줄만 남는다");
            yield return Capture("3-window-confirm");

            yield return Press(_view.FooterButton);
            Assert.That(_view.RowTitle(2), Is.EqualTo(GachaDataBuilder.PurchaseTitle), "그만두면 목록으로 돌아온다");
            Assert.That(_desk.Opening, Is.False);

            yield return Press(_view.OptionButtons[2]);
            yield return Press(_view.OptionButtons[0]);
            yield return WaitFor(() => _view.RowTitle(0) == null && !_desk.Opening, "구매 결과");
            Assert.That(_view.NoticeLabel.text, Does.Contain($"정성 -{MockWorkbenchBackend.PurchasePrice}"));
        }

        /// <summary>
        /// 작업대가 가득 차면 세 경로가 모두 잠기고 작업대로 가는 버튼이 뜨며, 누르면 창이 닫히고 탭 줄이 돌아온 뒤 작업대 탭으로 넘어가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FullWorkbenchLocksTheRoutesAndLeadsToTheWorkbench()
        {
            yield return LoadShell();
            yield return FinishIntro();
            // 새 유물이 세 칸을 채울 때까지 창구로 직접 연다(중복이 나오면 칸이 차지 않는다).
            for (int i = 0; i < 60 && (_desk.Status == null || !_desk.Status.WorkbenchFull); i++)
            {
                _desk.Open(BoxSource.Gift);
                yield return WaitFor(() => !_desk.Opening, "상자 열기");
                _desk.TakeUnseen();
            }
            Assert.That(_desk.Status.WorkbenchFull, Is.True, "모의 작업대 세 칸이 찼다");
            yield return null;
            Assert.That(_view.Dot.activeSelf, Is.False, "열 수 없으면 점을 끈다");

            yield return OpenWindow();
            for (int i = 0; i < GachaView.RowCount; i++) Assert.That(_view.OptionButtons[i].interactable, Is.False, "줄 " + i);
            Assert.That(_view.NoticeLabel.text, Is.EqualTo(GachaDataBuilder.WorkbenchFull));
            yield return Capture("4-window-full");

            yield return Press(_view.FooterButton);
            Assert.That(_screen.IsOpen, Is.False);
            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭으로 전환");
            Assert.That(ToolbarVisible, Is.True);
        }

        /// <summary>
        /// 작업대 홈의 빈 슬롯을 누르면 상자를 열지 않고 홈으로 넘어가 가챠 창이 뜨는지 확인한다. 상자를 여는 입구는 홈 하나다.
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
            // 작업대 홈의 빈 슬롯이 뽑기 안내다. 누르면 전시관의 가챠 창으로 넘어간다(WorkbenchHomeView.RegisterClicked).
            Button emptySlot = null;
            yield return WaitFor(() =>
            {
                foreach (var button in _host.ActiveRoot.GetComponentsInChildren<Button>())
                    if (button.name.StartsWith("EmptySlot_")) { emptySlot = button; break; }
                return emptySlot;
            }, "작업대의 빈 슬롯");

            emptySlot.onClick.Invoke();

            yield return WaitFor(() => _host.ActiveIndex == home && !_host.IsBusy, "홈 탭으로 전환");
            yield return WaitFor(() => _screen.IsOpen && _view.WindowVisible, "가챠 창 열림");
            Assert.That(_desk.Opening, Is.False, "넘어오기만 하고 열지는 않는다");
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
        /// 여는 도중에 창이 닫혀도 요청은 셸의 창구에서 끝까지 가고, 그 결과가 아이콘의 점으로 알려진 뒤 다음에 창을 열 때 보이는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ResultThatArrivesWhileClosedIsShownOnTheNextOpen()
        {
            yield return LoadShell();
            yield return FinishIntro();
            yield return OpenWindow();

            yield return Press(_view.OptionButtons[1]);
            Assert.That(_desk.Opening, Is.True);
            _screen.Close();
            yield return WaitFor(() => !_desk.Opening, "닫힌 뒤에도 요청이 끝남");

            Assert.That(_desk.Unseen, Is.Not.Null, "보이지 않은 결과가 창구에 남는다");
            Assert.That(_view.WindowVisible, Is.False);
            yield return null;
            Assert.That(_view.Dot.activeSelf, Is.True);

            yield return OpenWindow();
            Assert.That(_view.RowTitle(0), Is.Null, "결과부터 보인다");
            Assert.That(_view.NoticeLabel.text, Does.Contain("유물"));
            Assert.That(_desk.Unseen, Is.Null);
        }
    }
}
