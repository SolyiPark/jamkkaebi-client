using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// 실제 셸 씬(UIPrototype)을 띄워 도깨비 상세 화면이 셸과 함께 도는 모습을 확인한다.
    /// 탭은 셸의 입력 변환(MirrorInput)을 거쳐 넣고, 화면 배치는 홈 카메라가 그린 그림 위의 좌표로 잰다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 모의 백엔드의 정령은 2(선명)·8(흐려짐)·9(재봉인)다.</item>
    /// <item>대사는 셸이 붙인 NPC 대사 생성기의 규칙 기반 기본 대사다. 모델을 쓰지 않아 누른 그 자리에서 답이 온다.</item>
    /// <item>확인한 화면은 <c>Logs/DokkaebiDetail/shots/</c>에 그림으로 남긴다. 사람이 눈으로 볼 자료이며 통과 조건이 아니다.</item>
    /// <item>에디터에서 도는 테스트다. 실제 기기의 화면 비율·터치·성능을 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class DokkaebiDetailShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private DokkaebiDetailScreen _screen;
        private DokkaebiDetailView _view;
        private Camera _camera;
        private readonly List<string> _log = new List<string>();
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

        private static IEnumerator Seconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private bool Logged(string part) => _log.Exists(line => line.Contains(part));

        private bool ToolbarVisible => _host.toolbar.gameObject.activeInHierarchy;

        /// <summary>셸을 띄우고 홈에 모의 백엔드의 도깨비 세 마리를 놓는다.</summary>
        private IEnumerator LoadShell()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            // 모델이 붙으면 대사가 바로 오지 않고 내용도 정해져 있지 않다. 이 테스트는 규칙 기반 기본 대사를 전제로 한다.
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
#if UNITY_EDITOR
            // 배치 실행의 게임 화면은 가로로 넓다. 세로 화면으로 맞춰 실제 배치에 가깝게 본다.
            // 끝나면 원래 크기로 되돌린다(TearDown).
            try
            {
                UnityEditor.PlayModeWindow.GetRenderingResolution(out _previousWidth, out _previousHeight);
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "DokkaebiDetail portrait");
                _resolutionChanged = true;
            }
            catch (Exception error) { Debug.Log("세로 화면으로 바꾸지 못했습니다: " + error.Message); }
#endif
            _log.Clear();
            DokkaebiDetailLog.Sink = line => { _log.Add(line); Debug.Log(line); };

            // 대화 기억은 실제 파일에 남는다. 개발자의 플레이 기록을 건드리지 않게 테스트용 파일로 돌린다.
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
            _home.GetComponent<ExhibitionIntro>().Complete();
            yield return WaitFor(() => _housing.Layout != null && _housing.Inventory && _housing.Inventory.Items.Count >= 3,
                "홈 시작과 보유 도깨비 목록");

            Place(8, new Vector2Int(3, 3));
            Place(2, new Vector2Int(1, 5));
            Place(9, new Vector2Int(5, 1));
            _screen = _housing.DetailScreen;
            Assert.That(_screen, Is.Not.Null);
            _view = _screen.View;
            yield return null;
            yield return null;
            Debug.Log($"{DokkaebiDetailLog.Tag} 테스트 화면 {Screen.width}x{Screen.height}, 홈 그림 {_camera.targetTexture.width}x{_camera.targetTexture.height}");
        }

        private void Place(int relicId, Vector2Int cell)
        {
            var spirit = _housing.Inventory.Find(ExhibitionPlaceable.SpiritType + ":" + relicId);
            Assert.That(spirit, Is.Not.Null, $"모의 백엔드에 정령 {relicId}이(가) 있어야 한다");
            Assert.That(_housing.TryAddSpirit(spirit, cell), Is.True, $"정령 {relicId} 놓기");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DokkaebiDetailLog.Sink = null;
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
                try { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(_previousWidth, _previousHeight, "DokkaebiDetail previous"); }
                catch (Exception error) { Debug.Log("게임 화면 크기를 되돌리지 못했습니다: " + error.Message); }
            }
            _resolutionChanged = false;
#endif
            // 셸과 탭 씬을 모두 내려 다음 테스트에 공유 기록이 남지 않게 한다.
            // 셸이 탭 씬보다 먼저 내려가면 셸이 카메라에 걸려 있는 렌더 텍스처를 해제하며 오류를 남긴다. 먼저 떼어 둔다.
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

        /// <summary>홈 카메라 그림 위의 좌표를 실제 화면 좌표로 바꾼다. MirrorInput이 하는 변환의 반대다.</summary>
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

        private IEnumerator TapSpirit(int relicId)
        {
            var wanderer = _housing.FindWanderer(relicId);
            // 누르는 동안에는 도깨비들을 세워 둔다. 걷던 다른 도깨비가 누르는 자리를 지나가면 그쪽이 눌린다.
            foreach (var other in _housing.Wanderers) other.SetPaused(true);
            yield return Click(() => _camera.WorldToScreenPoint(wanderer.transform.position + Vector3.up * .15f));
            foreach (var other in _housing.Wanderers) other.SetPaused(false);
        }

        private IEnumerator Press(Button button) => Click(() => _camera.WorldToScreenPoint(WorldRect(button).center));

        // ---------- 좌표: 홈 카메라 화면에서의 비율(왼쪽 아래 0,0) ----------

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

        /// <summary>도깨비 그림이 화면에서 차지하는 영역.</summary>
        private Rect BodyViewportRect(DokkaebiWanderer wanderer)
        {
            bool any = false;
            var bounds = new Bounds();
            foreach (var renderer in wanderer.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.enabled || !renderer.sprite) continue;
                if (any) bounds.Encapsulate(renderer.bounds); else { bounds = renderer.bounds; any = true; }
            }
            Assert.That(any, Is.True, "도깨비에 그려진 그림이 있어야 한다");
            Vector2 min = _camera.WorldToViewportPoint(bounds.min), max = _camera.WorldToViewportPoint(bounds.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private List<Image> DetailImages()
        {
            var images = new List<Image>();
            var root = _view.NameLabel.GetComponentInParent<CanvasGroup>().transform;
            foreach (var image in root.GetComponentsInChildren<Image>(false))
                if (image.color.a > 0) images.Add(image);
            return images;
        }

        /// <summary>홈 카메라를 그 자리에서 한 번 그려 그림 파일로 남긴다.</summary>
        private IEnumerator Capture(MirrorSceneRoot root, string name)
        {
            yield return null;
            var source = root.sceneCamera.targetTexture;
            var target = RenderTexture.GetTemporary(source.width, source.height, 24, RenderTextureFormat.ARGB32);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(root.sceneCamera, new RenderPipeline.StandardRequest { destination = target });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "DokkaebiDetail", "shots");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        private IEnumerator OpenAndSettle(int relicId)
        {
            yield return TapSpirit(relicId);
            yield return WaitFor(() => _screen.IsOpen && _screen.RelicId == relicId, $"정령 {relicId} 상세 화면 열림");
            yield return WaitFor(() => !ToolbarVisible, "하단 탭 줄 숨김");
            yield return WaitFor(() => !_screen.WaitingForLine, "첫 대사");
            // 카메라 전환(0.15초), 등장(0.15초), 탭 줄 숨김에 따른 화면 크기 변경이 모두 끝날 때까지.
            yield return Seconds(.6f);
        }

        // ---------- 테스트 ----------

        [UnityTest]
        public IEnumerator TappingASpiritOpensAFloatingDetailWithTheSpiritOnTheStage()
        {
            yield return LoadShell();
            Assert.That(ToolbarVisible, Is.True);
            float baseSize = _camera.orthographicSize;
            Vector3 basePosition = _camera.transform.localPosition;
            yield return Capture(_home, "0-home-before");

            yield return OpenAndSettle(8);
            var spirit = _housing.FindWanderer(8);
            yield return Capture(_home, "1-faded-open");

            // 잠금
            Assert.That(_home.NavigationLocked, Is.True);
            Assert.That(_housing.InteractionLocked, Is.True);
            Assert.That(spirit.Held, Is.True);
            Assert.That(_housing.SelectionController.Current, Is.Null, "반투명 강조를 남기지 않는다");

            // 도깨비는 무대에, 버튼보다 위에 선다.
            Vector3 feet = _camera.WorldToViewportPoint(spirit.transform.position);
            Rect body = BodyViewportRect(spirit);
            Rect ask = ViewportRect(_view.AskStatusButton), listen = ViewportRect(_view.ListenStoryButton),
                workbench = ViewportRect(_view.WorkbenchButton), summary = ViewportRect(_view.SummaryLabel),
                bubble = ViewportRect(_view.BubbleLabel.transform.parent), close = ViewportRect(_view.CloseButton);
            Debug.Log($"{DokkaebiDetailLog.Tag} 배치 feet={feet.y:F3} body={body.yMin:F3}~{body.yMax:F3} x={body.xMin:F3}~{body.xMax:F3} " +
                $"bubble={bubble.yMin:F3}~{bubble.yMax:F3} summary={summary.yMin:F3}~{summary.yMax:F3} " +
                $"ask={ask.yMin:F3}~{ask.yMax:F3} listen={listen.yMin:F3}~{listen.yMax:F3} workbench={workbench.yMin:F3}~{workbench.yMax:F3} " +
                $"zoom={baseSize / _camera.orthographicSize:F2}");
            Assert.That(feet.x, Is.EqualTo(.5f).Within(.01f), "도깨비는 가로 가운데에 선다");
            // 홈은 셸의 바 아래까지 그린다. 자리는 바가 덮지 않는 안전 영역 기준이다.
            float feetY = _housing.SafeAreaToViewport(new Vector2(.5f, 1 - DokkaebiDetailScreen.FeetFromTop)).y;
            Assert.That(feet.y, Is.EqualTo(feetY).Within(.01f), "바닥 접점은 무대 아래쪽에 온다");
            Assert.That(body.yMin, Is.GreaterThan(ask.yMax), "도깨비 그림이 선택지 버튼에 가려지면 안 된다");
            Assert.That(body.yMin, Is.GreaterThanOrEqualTo(summary.yMax - .01f), "도깨비 그림이 수치 요약 글과 겹치면 안 된다");
            Assert.That(body.yMax, Is.LessThan(close.yMin + .02f), "도깨비 그림이 머리띠까지 올라가면 안 된다");
            Assert.That(body.xMin, Is.GreaterThan(0).And.LessThan(.5f));
            Assert.That(body.xMax, Is.LessThan(1).And.GreaterThan(.5f));
            Assert.That(_camera.orthographicSize, Is.LessThan(baseSize / ExhibitionCameraController.MaximumViewZoom),
                "기본 시점의 2배 상한보다 더 확대한다");

            // 떠 있는 요소뿐이다: 그림은 버튼·배지·말풍선에만 있고, 버튼 사이로 전시관이 보인다.
            var allowed = new HashSet<Transform>
            {
                _view.CloseButton.transform, _view.AskStatusButton.transform, _view.ListenStoryButton.transform,
                _view.WorkbenchButton.transform, _view.ClarityLabel.transform.parent, _view.BubbleLabel.transform.parent
            };
            var images = DetailImages();
            foreach (var image in images)
                Assert.That(allowed.Contains(image.transform), Is.True, $"배경을 가리는 판이 있으면 안 된다: {image.name}");
            float[] gaps =
            {
                (summary.yMin + ask.yMax) * .5f, (ask.yMin + listen.yMax) * .5f, (listen.yMin + workbench.yMax) * .5f,
                workbench.yMin * .5f, (bubble.yMin + summary.yMax) * .5f
            };
            foreach (float y in gaps)
                foreach (var image in images)
                    Assert.That(ViewportRect(image).Contains(new Vector2(.5f, y)), Is.False,
                        $"화면 높이 {y:F2} 자리는 비어 있어 전시관이 보여야 한다: {image.name}");
            Assert.That(ask.yMin, Is.GreaterThan(listen.yMax), "버튼 사이에 틈이 있다");

            // 내용
            Assert.That(_view.ClarityLabel.text, Is.EqualTo("흐릿"));
            Assert.That(_view.WorkbenchEmphasized, Is.True);
            Assert.That(_view.SummaryLabel.text, Does.StartWith("Lv.1 · 관리 0회"));
            Assert.That(_view.BubbleVisible, Is.True);
            Assert.That(Logged("열림 relicId=8"), Is.True);
            Assert.That(Logged("대사 요청 relicId=8 입력=Tap"), Is.True, "흐려진 도깨비의 첫 대사는 탭 인사다");
            Assert.That(Logged("대사 표시 relicId=8 입력=Tap"), Is.True);
            Assert.That(_view.BubbleLabel.text, Is.Not.Empty.And.Not.EqualTo(DokkaebiDetailView.WaitingText), "생성기의 기본 대사가 뜬다");
            Assert.That(Logged("행동"), Is.False, "흐려진 도깨비여도 인사에서는 시무룩하지 않다(관리 부탁 대사에서만)");
            var held = _housing.FindWanderer(8);
            Assert.That(held.View, Is.Not.Null, "C2는 리깅 그림으로 그린다");
            Assert.That(held.View.ShowingBack, Is.False, "상세 화면에서는 얼굴이 보이게 돌려 세운다");

            // 배경과 다른 도깨비를 눌러도 아무 일도 없다.
            // 보고 있는 도깨비 자신과 그 옆의 빈 배경을 누른다(둘 다 화면 안이라 셸 입력이 하우징까지 전달한다).
            var cameraController = _home.GetComponent<ExhibitionCameraController>();
            yield return TapSpirit(8);
            yield return Click(() => new Vector2(_camera.targetTexture.width * .12f, _camera.targetTexture.height * .6f));
            Assert.That(_screen.IsOpen && _screen.RelicId == 8, Is.True);
            Assert.That(_housing.SelectionController.Current, Is.Null, "잠긴 동안의 탭은 아무것도 선택하지 않는다");
            Assert.That(cameraController.HasFocus, Is.True, "탭이 포커스를 지우면 안 된다");
            Assert.That(spirit.Held, Is.True);
            Assert.That(_housing.Menu.IsVisible || _housing.IsPicking, Is.False);

            // 닫기 버튼으로 나가면 모두 되돌아온다.
            yield return Press(_view.CloseButton);
            yield return WaitFor(() => !_screen.IsOpen, "닫힘");
            yield return WaitFor(() => ToolbarVisible, "하단 탭 줄 복귀");
            yield return Seconds(.5f);
            Assert.That(_home.NavigationLocked, Is.False);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(spirit.Held, Is.False);
            Assert.That(_view.IsVisible, Is.False);
            Assert.That(_camera.orthographicSize, Is.EqualTo(baseSize).Within(.001f), "시점이 원래 배율로 돌아온다");
            Assert.That(Vector3.Distance(_camera.transform.localPosition, basePosition), Is.LessThan(.001f));
            yield return Capture(_home, "2-home-after-close");
        }

        [UnityTest]
        public IEnumerator ClarityChangesTheChoices()
        {
            yield return LoadShell();

            yield return OpenAndSettle(2);
            Assert.That(_view.ClarityLabel.text, Is.EqualTo("반짝"));
            Assert.That(_view.AskStatusButton.gameObject.activeInHierarchy && _view.ListenStoryButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(_view.WorkbenchEmphasized, Is.False);
            yield return Capture(_home, "3-clear-open");

            // 안부 묻기: 버튼 누름이 셸 입력 변환을 거쳐 닿고, 기본 대사가 바로 뜬다.
            string greeting = _view.BubbleLabel.text;
            yield return Press(_view.AskStatusButton);
            yield return WaitFor(() => Logged("대사 표시 relicId=2 입력=AskStatus"), "안부 대사");
            Assert.That(_screen.WaitingForLine, Is.False);
            Assert.That(_view.BubbleLabel.text, Is.Not.Empty.And.Not.EqualTo(DokkaebiDetailView.WaitingText));
            Assert.That(_view.BubbleLabel.text, Is.Not.EqualTo(greeting), "인사가 안부 대답으로 바뀐다");
            Assert.That(_view.AskStatusButton.interactable, Is.True);
            yield return Capture(_home, "4-clear-asked");

            // 이야기 듣기: 정령 2는 자료가 있어 고정 이야기 대사가 나온다.
            yield return Press(_view.ListenStoryButton);
            yield return WaitFor(() => Logged("대사 표시 relicId=2 입력=ListenStory"), "이야기 대사");
            yield return Capture(_home, "4-clear-story");
            Assert.That(File.Exists(_memoryPath), Is.True, "띄운 이야기는 대화 기억 파일에 바로 남는다");
            Assert.That(File.ReadAllText(_memoryPath), Does.Contain("\"toldStories\":[").And.Contain("\"relicId\":2"));
            Assert.That(Logged("대사 표시 relicId=2 입력=AskStatus"), Is.True);
            yield return Press(_view.CloseButton);
            yield return WaitFor(() => !_screen.IsOpen && ToolbarVisible, "닫힘");
            yield return Seconds(.4f);

            yield return OpenAndSettle(9);
            Assert.That(_view.ClarityLabel.text, Is.EqualTo("깜깜"));
            Assert.That(_view.AskStatusButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(_view.ListenStoryButton.gameObject.activeInHierarchy, Is.False);
            Assert.That(_view.WorkbenchButton.gameObject.activeInHierarchy, Is.True);
            Assert.That(_view.WorkbenchEmphasized, Is.True);
            Assert.That(Logged("대사 요청 relicId=9 입력=AskStatus"), Is.True, "재봉인이면 인사 대신 닦아 달라는 부탁을 한다");
            Assert.That(Logged("대사 요청 relicId=9 입력=Tap"), Is.False);
            Assert.That(_view.BubbleVisible, Is.True);
            Assert.That(Logged("행동 재생 relicId=9 행동=Negative"), Is.True,
                "닦아 달라는 부탁 대사와 함께 실제 리그 애니메이터에서 시무룩해진다");
            yield return Capture(_home, "5-resealed-open");
        }

        [UnityTest]
        public IEnumerator WorkbenchButtonSwitchesTabsOnlyAfterTheToolbarIsBack()
        {
            yield return LoadShell();
            int workbenchIndex = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            Assert.That(workbenchIndex, Is.GreaterThan(0));
            var workbenchRoot = _host.GetRoot(workbenchIndex);
            var workbench = workbenchRoot.GetComponent<WorkbenchScreenController>();
            string spiritName = _housing.SpiritNameOf(8);
            Assert.That(spiritName, Is.Not.Null.And.Not.Empty);

            yield return OpenAndSettle(8);
            yield return Press(_view.WorkbenchButton);
            Assert.That(_screen.IsOpen, Is.False, "작업대로 가기 전에 상세 화면을 닫는다");

            // 탭은 밀어 넘기지 않는다. 멈춰 있던 작업대가 로딩을 마칠 때까지 홈에서 기다린 뒤 넘어간다.
            // 잠금이 풀린 뒤 넘어가므로 기다리는 동안에도, 바뀐 탭에서도 하단 탭 줄이 보여야 한다.
            bool sawWaiting = false;
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (_host.ActiveIndex != workbenchIndex)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("작업대 탭으로 넘어가지 않았습니다.");
                if (_host.IsBusy)
                {
                    sawWaiting = true;
                    Assert.That(ToolbarVisible, Is.True, "작업대 로딩을 기다리는 동안 하단 탭 줄이 숨겨져 있으면 안 된다");
                }
                yield return null;
            }
            Assert.That(sawWaiting, Is.True, "작업대가 로딩을 마칠 때까지 기다리는 구간이 있어야 한다");
            Assert.That(ToolbarVisible, Is.True, "탭을 바꾼 뒤 하단 탭 줄이 숨겨져 있으면 안 된다");
            Assert.That(_home.NavigationLocked, Is.False);

            // 작업대 탭은 그 정령의 상세를 조회해 그린다.
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.SpiritDetail, "작업대의 정령 상세");
            yield return WaitFor(() =>
            {
                // 정령 상세는 TMP 글자로 그린다.
                foreach (var text in workbenchRoot.GetComponentsInChildren<TMP_Text>(false))
                    if (text.text.Contains(spiritName)) return true;
                return false;
            }, $"작업대 상세에 '{spiritName}' 표시");
            Assert.That(Logged("작업대 상세로 이동 relicId=8"), Is.True);
            yield return Capture(workbenchRoot, "6-workbench-detail");

            // 홈으로 돌아와도 정상이다: 도깨비는 걷고, 다시 탭하면 열린다.
            _host.SelectTab(0);
            yield return WaitFor(() => _host.ActiveIndex == 0 && !_host.IsBusy, "홈으로 복귀");
            yield return Seconds(.3f);
            Assert.That(_housing.InteractionLocked, Is.False);
            Assert.That(_housing.FindWanderer(8).Held, Is.False);
            yield return OpenAndSettle(8);
            Assert.That(_screen.IsOpen, Is.True);
        }
    }
}
