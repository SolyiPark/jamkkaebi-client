using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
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
    /// 실제 셸 씬(UIPrototype)을 띄워, 작업대에서 정령의 선명도가 바뀐 뒤 홈이 다시 보이면 놓인 도깨비 모습이 따라오는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 모의 백엔드의 정령 8은 흐려짐이다.</item>
    /// <item>정화 판을 실제로 돌리는 대신, 작업대 조회가 정령 8을 선명으로 돌려주도록 셸의 작업대 백엔드를 감싼다.</item>
    /// <item>홈은 다른 탭에 가 있어도 꺼지지 않으므로, 배치 모드를 열지 않고 홈 표시 통지만으로 다시 읽어야 한다.</item>
    /// </list>
    /// </remarks>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class HomeSpiritClarityShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;
        private const int FadedSpirit = 8;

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

        [UnityTest]
        public IEnumerator HomeBecomingVisibleAgainRestoresAPurifiedSpirit()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            // 대화 기억은 실제 파일에 남는다. 개발자의 플레이 기록을 건드리지 않게 테스트용 파일로 돌린다.
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            // 놓인 도깨비를 테스트가 정한다.
            ExhibitionHousing.DemoSpiritRelicId = 0;

            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            var records = SharedRecords.Current;
            Assert.That(records, Is.Not.Null);
            Assert.That(records.UsesServer, Is.False, "모의 모드여야 한다");

            var home = host.ActiveRoot;
            var housing = home.GetComponent<ExhibitionHousing>();
            var view = home.GetComponent<ExhibitionView>();
            Assert.That(housing, Is.Not.Null, "시작 탭은 홈이어야 한다");
            Assert.That(view, Is.Not.Null);
            home.GetComponent<ExhibitionIntro>().Complete();
            string key = ExhibitionPlaceable.SpiritType + ":" + FadedSpirit;
            yield return WaitFor(() => housing.Layout != null && housing.Inventory && !housing.Inventory.Loading
                && housing.Inventory.Find(key) != null, "홈 시작과 보유 도깨비 목록");

            Assert.That(housing.TryAddSpirit(housing.Inventory.Find(key), new Vector2Int(3, 3)), Is.True, "흐려진 정령 놓기");
            var look = housing.FindWanderer(FadedSpirit).GetComponentInChildren<DokkaebiClarityLook>(true);
            Assert.That(look, Is.Not.Null);
            Assert.That(look.Clarity, Is.EqualTo(Clarity.Faded));
            Assert.That(look.Dimmed, Is.True, "흐려진 정령은 선명도 셰이더로 흐리게 그린다(홈 그림에 셰이더가 있어야 한다)");
            var parts = look.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(parts, Is.Not.Empty);
            Shader clarityShader = look.Material.shader;

            // 작업대에서 정화를 마친 것처럼, 이후 작업대 조회만 정령 8을 선명으로 돌려준다.
            var workbench = typeof(SharedRecords).GetProperty(nameof(SharedRecords.Workbench));
            var original = records.Workbench;
            var purified = new PurifiedSpiritBackend(original, FadedSpirit);
            workbench.SetValue(records, purified);
            try
            {
                // 홈이 다시 보이기 전에는 다시 읽지 않는다.
                yield return null;
                yield return null;
                Assert.That(purified.WorkbenchRequests, Is.EqualTo(0));
                Assert.That(look.Dimmed, Is.True);

                view.NotifyVisible();

                Assert.That(purified.WorkbenchRequests, Is.GreaterThan(0), "홈이 다시 보이면 작업대 상태를 다시 읽는다");
                yield return WaitFor(() => !look.Dimmed, "선명으로 돌아오기");
                Assert.That(housing.Arrange.IsActive, Is.False, "배치 모드를 열지 않았다");
                Assert.That(look.Clarity, Is.EqualTo(Clarity.Clear));
                Assert.That(look.Material, Is.Null);
                Assert.That(parts.Any(part => part.sharedMaterial && part.sharedMaterial.shader == clarityShader), Is.False,
                    "모든 파츠가 원래 재질로 돌아온다");
            }
            finally { workbench.SetValue(records, original); }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            ExhibitionHousing.DemoSpiritRelicId = ExhibitionHousing.DefaultDemoSpiritRelicId;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            _memoryPath = null;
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

        /// <summary>작업대 조회에서 한 정령만 선명으로 바꿔 돌려주는 대역. 다른 요청은 감싼 백엔드로 그대로 넘긴다.</summary>
        private sealed class PurifiedSpiritBackend : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;
            private readonly int _relicId;

            /// <summary>받은 작업대 조회 수.</summary>
            public int WorkbenchRequests { get; private set; }

            public PurifiedSpiritBackend(IWorkbenchBackend inner, int relicId)
            {
                _inner = inner;
                _relicId = relicId;
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed)
            {
                WorkbenchRequests++;
                return _inner.GetWorkbench(snapshot => completed(new WorkbenchSnapshot(snapshot.Capacity, snapshot.Slots,
                    snapshot.Spirits.Select(spirit => spirit.RelicId == _relicId
                        ? new WorkbenchSpirit(spirit.RelicId, spirit.SpiritName, Clarity.Clear, spirit.CareCount, spirit.CodexUnread)
                        : spirit),
                    snapshot.LockedCount, snapshot.Buildings)), failed);
            }

            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed) =>
                _inner.GetRelicDetail(relicId, completed, failed);

            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed) =>
                _inner.GetBoxStatus(completed, failed);

            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed, Action<string> failed) =>
                _inner.OpenBox(source, requestId, completed, failed);

            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
                Action<PurificationSession> completed, Action<string> failed) =>
                _inner.StartPurification(relicId, difficulty, completed, failed);

            public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
                Action<string> failed) => _inner.ReportPurification(sessionToken, report, completed, failed);

            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                _inner.RenameSpirit(relicId, name, completed, failed);

            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
                _inner.GetBuilding(buildingId, completed, failed);

            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) =>
                _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }
    }
}
