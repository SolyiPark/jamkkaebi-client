using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// 실제 셸 씬(UIPrototype)에서 홈의 건물·유물 배치 모드를 켜 셸의 바와 홈 아이콘이 걷히고, 서랍에서 유물을 골라
    /// 끌어 옮긴 뒤 확정하고, 놓인 유물을 다시 눌러 뒤집고 회수한 뒤 나가는 흐름을 셸의 입력 변환을 거쳐 확인한다.
    /// 화면은 <c>Logs/Screenshot/arrange/</c>에 남긴다(눈으로 볼 자료).
    /// </summary>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class ArrangeModeShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;
        private static readonly string Shots = Path.Combine(Application.dataPath, "..", "Logs", "Screenshot", "arrange");

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private ArrangeMode _mode;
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
            yield return WaitFor(() => _housing.Arrange, "홈의 배치 모드");
            _mode = _housing.Arrange;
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

        /// <summary>
        /// 모의 작업대에 복원한 유물이 없으면 테스트용 유물 둘을 보유 목록에 더한다. 작업대 조회가 끝난 뒤에 더해야 덮이지 않는다.
        /// </summary>
        private IEnumerator EnsureRelics()
        {
            yield return WaitFor(() => !_housing.Inventory.Loading, "보유 목록 조회");
            if (_housing.ArrangeOptions(false).Count > 0) yield break;
            var items = new List<ExhibitionPlaceable>(_housing.Inventory.Items)
            {
                ExhibitionInventory.RelicOf(5, "유물 5"), ExhibitionInventory.RelicOf(2, "유물 2")
            };
            _housing.Inventory.Set(items);
            yield return null;
        }

        /// <summary>from에서 두 칸쯤 떨어진, 유물을 놓을 수 있는 칸.</summary>
        private Vector2Int FreeCellNear(Vector2Int from)
        {
            var grid = _housing.Surface.Grid.Size;
            Vector2Int best = from;
            int bestScore = int.MaxValue;
            for (int x = 0; x < grid.x; x++)
                for (int y = 0; y < grid.y; y++)
                {
                    var cell = new Vector2Int(x, y);
                    int distance = Mathf.Abs(x - from.x) + Mathf.Abs(y - from.y);
                    if (distance < 2 || !_housing.Layout.CanPlace(cell, Vector2Int.one)) continue;
                    if (distance < bestScore) { bestScore = distance; best = cell; }
                }
            Assert.That(best, Is.Not.EqualTo(from), "옮길 빈칸");
            return best;
        }

        private Vector2 CellPoint(Vector2Int cell) => _camera.WorldToScreenPoint(_housing.Surface.CellWorldPosition(cell));

        private static IEnumerator Settle(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator ArrangeModePlacesMovesFlipsAndRecallsARelic()
        {
            yield return LoadShell();
            yield return FinishIntro();

            yield return Press(_housing.Hud.View.BuildingButton);
            yield return WaitFor(() => _mode.IsActive, "배치 모드");
            yield return WaitFor(() => !_host.profileBar.activeInHierarchy && !ToolbarVisibleNow, "셸의 바가 걷힘");
            Assert.That(_housing.IsPicking, Is.False, "예전 목록은 열지 않는다");
            Assert.That(_housing.Hud.View.Visible, Is.False, "홈 아이콘이 걷힌다");
            Assert.That(_housing.Gacha.View.IconVisible, Is.False, "보물상자 아이콘이 걷힌다");
            yield return EnsureRelics();
            _mode.SelectTab(ArrangeMode.RelicTab);
            yield return WaitFor(() => _mode.View.Cards.Count > 0, "서랍의 유물 카드");
            yield return Settle(.5f);
            Assert.That(_mode.View.DrawerProgress, Is.EqualTo(1).Within(.001f), "서랍이 펼쳐진다");
            yield return CaptureScreen("1-drawer");

            // 카드를 누르면 서랍이 접히고 빈자리에 미리 놓는다.
            yield return Press(_mode.View.Cards[0]);
            yield return WaitFor(() => _mode.IsEditing, "새 유물 편집");
            Assert.That(_mode.NewItem.IsRelic, Is.True);
            yield return Settle(.5f);
            Assert.That(_mode.View.DrawerProgress, Is.EqualTo(0).Within(.001f), "서랍이 접힌다");
            Assert.That(_mode.View.RingVisible, Is.True);
            yield return CaptureScreen("2-new");

            // 미리 놓은 유물을 끌어 옆 칸으로 옮긴다. 손가락 아래 칸이 따라온다.
            Vector2Int from = _mode.EditCell;
            Vector2Int to = FreeCellNear(from);
            yield return Drag(CellPoint(from), CellPoint(to));
            Assert.That(_mode.EditCell, Is.EqualTo(to), "끈 칸으로 옮긴다");
            Assert.That(_housing.Layout.Placements.Count, Is.EqualTo(0), "확정 전에는 놓지 않는다");
            yield return null;
            yield return CaptureScreen("3-dragged");

            yield return Press(_mode.View.ConfirmButton);
            Assert.That(_mode.IsEditing, Is.False);
            var placed = new List<ExhibitionRelic>(_housing.Relics);
            Assert.That(placed.Count, Is.EqualTo(1));
            Assert.That(placed[0].Cell, Is.EqualTo(to));

            // 놓인 유물을 눌러 다시 편집하고 뒤집은 뒤 확정한다.
            yield return Click(() => _camera.WorldToScreenPoint(placed[0].transform.position + Vector3.up * .08f));
            yield return WaitFor(() => _mode.IsEditing, "놓인 유물 편집");
            Assert.That(_mode.EditingId, Is.EqualTo(placed[0].PlacementId));
            Assert.That(_mode.View.RecallButton.gameObject.activeSelf, Is.True);
            yield return Press(_mode.View.RotateButton);
            yield return null;
            yield return CaptureScreen("4-edit");
            yield return Press(_mode.View.ConfirmButton);
            Assert.That(placed[0].Flipped, Is.True);

            // 다시 눌러 회수한다.
            yield return Click(() => _camera.WorldToScreenPoint(placed[0].transform.position + Vector3.up * .08f));
            yield return WaitFor(() => _mode.IsEditing, "회수할 유물 편집");
            yield return Press(_mode.View.RecallButton);
            Assert.That(_housing.Relics.Count, Is.EqualTo(0));

            // 건물 탭: 작업대 건물 목록과 같은 카드. 모의 홈에 보유 건물이 없으면 세 시대 건물을 더한다.
            if (_housing.ArrangeOptions(true).Count == 0)
                _housing.Inventory.SetBuildings(new[]
                {
                    new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 1, "석굴암"),
                    new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 2, "경천사지 십층석탑"),
                    new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 3, "경복궁")
                });
            yield return Press(_mode.View.BuildingTabButton);
            yield return WaitFor(() => _mode.Tab == ArrangeMode.BuildingTab && _mode.View.Cards.Count > 0, "서랍의 건물 카드");
            yield return Settle(.5f);
            yield return CaptureScreen("5-buildings");

            yield return Press(_mode.View.ExitButton);
            Assert.That(_mode.IsActive, Is.False);
            yield return WaitFor(() => _host.profileBar.activeInHierarchy && ToolbarVisibleNow, "셸의 바가 돌아옴");
            yield return WaitFor(() => _housing.Hud.View.Visible, "홈 아이콘이 돌아옴");
        }
    }
}
