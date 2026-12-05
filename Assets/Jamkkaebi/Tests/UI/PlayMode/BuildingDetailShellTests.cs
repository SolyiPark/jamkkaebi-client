using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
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
    /// 실제 셸 씬(UIPrototype)을 띄워 홈의 건물을 눌렀을 때 건물 상세 화면이 셸과 함께 도는 모습을 확인한다.
    /// 누르기는 셸의 입력 변환(MirrorInput)을 거쳐 넣는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 건물 상세 조회는 나가지 않고 도감 카탈로그의 값만 보인다.
    /// 모의 모드에서는 시대를 완성해야 건물을 받으므로, 건물은 테스트가 홈에 직접 세운다.</item>
    /// <item>확인한 화면은 <c>Logs/BuildingDetail/shots/</c>에 그림으로 남긴다. 사람이 눈으로 볼 자료이며 통과 조건이 아니다.</item>
    /// <item>에디터에서 도는 테스트다. 실제 서버의 건물 상세 응답, 실제 기기의 화면 비율·터치를 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class BuildingDetailShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private BuildingDetailScreen _screen;
        private BuildingDetailView _view;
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
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Building detail portrait");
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

            _home = _host.ActiveRoot;
            _housing = _home.GetComponent<ExhibitionHousing>();
            Assert.That(_housing, Is.Not.Null, "시작 탭은 홈이어야 한다");
            _camera = _home.sceneCamera;
            yield return WaitFor(() => _housing.BuildingScreen, "홈의 건물 상세 화면");
            _screen = _housing.BuildingScreen;
            _view = _screen.View;
            _home.GetComponent<ExhibitionIntro>().Complete();
            yield return WaitFor(() => _housing.CanEdit && _home.GetComponent<ExhibitionIntro>().IsComplete, "등장 연출 끝");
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
                try { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(_previousWidth, _previousHeight, "Building detail previous"); }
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
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "BuildingDetail", "shots");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        // ---------- 테스트 ----------

        /// <summary>
        /// 홈에 놓인 건물을 누르면 상세 화면이 열려 홈 입력과 탭 줄이 잠기고, 회전 버튼이 건물을 좌우로 뒤집으며,
        /// 닫으면 잠금과 탭 줄이 돌아오는지 확인한다. 건물은 판 위쪽의 빈 곳에 보여야 한다.
        /// </summary>
        [UnityTest]
        public IEnumerator TappingABuildingOpensItsDetailAndTheFlipButtonTurnsIt()
        {
            yield return LoadShell();
            Assert.That(_housing.TryAddBuilding(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 1, "석굴암"), new Vector2Int(2, 2)), Is.True);
            ExhibitionBuilding building = _housing.FindBuilding(1);
            Assert.That(ToolbarVisible, Is.True);
            yield return Capture("01-home-with-building");

            yield return Click(() => _camera.WorldToScreenPoint(building.transform.position));
            yield return WaitFor(() => _screen.IsOpen && _view.IsVisible, "건물 상세 열림");

            Assert.That(_screen.BuildingId, Is.EqualTo(1));
            Assert.That(_screen.Loading, Is.False, "모의 모드에서는 서버에 묻지 않는다");
            Assert.That(_housing.InteractionLocked, Is.True);
            yield return WaitFor(() => !ToolbarVisible, "탭 줄 숨김");
            Assert.That(_view.NameLabel.text, Is.EqualTo("석굴암"));
            Assert.That(_view.EraLabel.text, Is.Not.EqualTo(BuildingDetailData.Unknown), "도감 카탈로그의 첫 시대");
            Assert.That(_view.ResidentCount, Is.EqualTo(3), "그 시대의 유물 셋");
            Assert.That(_view.MoveButton.gameObject.activeInHierarchy && _view.FlipButton.gameObject.activeInHierarchy, Is.True);

            // 카메라가 건물로 옮겨 간 뒤: 건물의 원점이 판(안전 영역 위에서 44%부터)보다 위에 보인다.
            // 홈은 셸의 바 아래까지 그리므로 비율을 바가 덮지 않는 안전 영역 기준으로 잰다.
            yield return new WaitForSecondsRealtime(1f);
            float originY = _camera.WorldToViewportPoint(building.transform.position).y;
            float originFromTop = 1 - (originY - _housing.SafeAreaToViewport(Vector2.zero).y) / _housing.SafeAreaHeight;
            Assert.That(originFromTop, Is.EqualTo(BuildingDetailScreen.OriginFromTop).Within(.03f));
            Assert.That(originFromTop, Is.LessThan(BuildingDetailView.PanelTop));
            yield return Capture("02-detail-open");

            yield return Press(_view.FlipButton);
            yield return WaitFor(() => building.Flipped, "건물 뒤집힘");
            Assert.That(_screen.IsOpen, Is.True);
            Assert.That(building.transform.Find("Visual").localScale.x, Is.LessThan(0));
            yield return Capture("03-detail-flipped");

            yield return Press(_view.CloseButton);
            yield return WaitFor(() => !_screen.IsOpen && !_view.IsVisible, "건물 상세 닫힘");
            Assert.That(_housing.InteractionLocked, Is.False);
            yield return WaitFor(() => ToolbarVisible, "탭 줄 복귀");
            Assert.That(building.Flipped, Is.True, "닫아도 방향은 남는다");
        }

        /// <summary>배치 버튼을 누르면 화면이 닫히고, 이어서 누른 빈칸으로 건물이 옮겨지는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator MoveButtonClosesTheDetailAndTheNextTapMovesTheBuilding()
        {
            yield return LoadShell();
            Assert.That(_housing.TryAddBuilding(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 1, "석굴암"), new Vector2Int(2, 2)), Is.True);
            ExhibitionBuilding building = _housing.FindBuilding(1);

            yield return Click(() => _camera.WorldToScreenPoint(building.transform.position));
            yield return WaitFor(() => _screen.IsOpen && _view.IsVisible, "건물 상세 열림");
            yield return new WaitForSecondsRealtime(.3f);

            yield return Press(_view.MoveButton);
            yield return WaitFor(() => !_screen.IsOpen, "건물 상세 닫힘");
            Assert.That(_housing.IsEditingCell, Is.True, "건물을 집은 채 옮길 자리를 기다린다");
            Assert.That(_housing.InteractionLocked, Is.False);

            // 카메라가 기본 시점으로 돌아온 뒤에 빈칸을 누른다.
            yield return new WaitForSecondsRealtime(1f);
            var target = new Vector2Int(5, 5);
            yield return Click(() => _camera.WorldToScreenPoint(_housing.Surface.CellWorldPosition(target)));
            yield return WaitFor(() => !_housing.IsEditingCell, "건물 이동");
            Assert.That(building.Cell, Is.EqualTo(new Vector2Int(4, 4)), "누른 칸이 가장 앞 칸이 된다");
            yield return Capture("04-moved");
        }
    }
}
