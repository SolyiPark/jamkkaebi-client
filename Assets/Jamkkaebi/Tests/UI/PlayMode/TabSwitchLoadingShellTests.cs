using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)에서 숨김 동안 멈춰 있던 작업대 탭으로 넘어갈 때, 지금 탭 위에 공용 로딩 화면을 띄우고
    /// 작업대가 첫 화면을 다 받은 뒤에 넘어가는지 확인한다. 그리기 전의 빈 작업대가 보이면 안 된다.
    /// </summary>
    /// <remarks>
    /// 서버 주소가 없는 모의 모드에서만 돈다(셸이 개발용 세션 등으로 서버 모드로 떴으면 건너뛴다). 모의 작업대 조회는 조금 늦게 답해 로딩 화면이 뜬다.
    /// 에디터에서 도는 테스트다. 실제 기기의 터치와 서버 응답 시간을 대신하지 않는다.
    /// </remarks>
    public sealed class TabSwitchLoadingShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;
        private TabHost _host;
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

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "앞 테스트의 로딩 화면이 사라짐");
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            _host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(_host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => _host.IsReady && !_host.IsBusy, "셸 준비");
            // 환경 변수가 없어도 에디터의 개발용 세션 등으로 서버에 붙었을 수 있다. 모의 응답의 지연과 결과에 기대므로 그때는 돌지 않는다.
            if (SharedRecords.Current == null || SharedRecords.Current.UsesServer)
                Assert.Ignore("셸이 모의 모드가 아닙니다. 이 테스트는 모의 작업대 응답에 기댑니다.");
            var intro = _host.ActiveRoot.GetComponent<ExhibitionIntro>();
            if (intro) intro.Complete();
            yield return WaitFor(() => _host.toolbar.gameObject.activeInHierarchy, "하단 탭 줄");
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
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
        }

        [UnityTest]
        public IEnumerator WorkbenchTab_OpensAfterItsHomeIsLoaded_UnderTheLoadingScreenOverTheCurrentTab()
        {
            int home = _host.ActiveIndex;
            int workbenchIndex = _host.IndexOf("Workbench");
            Assert.That(workbenchIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(_host.GetRoot(workbenchIndex).IsPaused, Is.True, "작업대는 숨김 동안 멈춰 있다");
            var workbench = _host.GetRoot(workbenchIndex).GetComponent<WorkbenchScreenController>();

            _host.toolbar.GetChild(workbenchIndex).GetComponent<Button>().onClick.Invoke();

            // 넘어가기 전에는 지금 탭(홈)을 그대로 보이며 로딩 화면을 덮는다. 넘어가는 순간 작업대 홈은 이미 그려져 있다.
            bool sawLoadingOverHome = false;
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (_host.ActiveIndex != workbenchIndex)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("작업대 탭으로 넘어가지 않았습니다.");
                Assert.That(_host.ActiveIndex, Is.EqualTo(home), "로딩이 끝나기 전에는 홈에 머문다");
                if (LoadingOverlay.CurrentStage == LoadingOverlayStage.Showing) sawLoadingOverHome = true;
                yield return null;
            }
            Assert.That(sawLoadingOverHome, Is.True, "모의 작업대 조회 동안 홈 위에 로딩 화면이 보인다");
            Assert.That(workbench.Home.HasData, Is.True, "넘어간 순간 작업대 홈은 이미 그려져 있다(빈 배경이 보이지 않는다)");
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home));
            yield return WaitFor(() => !_host.IsBusy && LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "전환을 마침");
            Assert.That(_host.toolbar.gameObject.activeInHierarchy, Is.True);

            // 다시 홈으로 갔다가 돌아와도 작업대는 이미 그린 홈을 그대로 보이며 바로 넘어간다.
            _host.SelectTab(home);
            yield return WaitFor(() => _host.ActiveIndex == home && !_host.IsBusy, "홈으로 돌아옴");
            _host.SelectTab(workbenchIndex);
            yield return WaitFor(() => _host.ActiveIndex == workbenchIndex && !_host.IsBusy, "작업대로 다시 넘어감");
            Assert.That(workbench.Home.HasData, Is.True);
        }
        [UnityTest]
        public IEnumerator WorkbenchTab_ThatCannotLoadItsHome_OpensAfterTheLoadingAndShowsTheReasonThere()
        {
            const string reason = "모의 조회 실패";
            int home = _host.ActiveIndex;
            int workbenchIndex = _host.IndexOf("Workbench");
            var workbench = _host.GetRoot(workbenchIndex).GetComponent<WorkbenchScreenController>();
            Assert.That(workbench.Home.HasData, Is.False, "작업대는 아직 열린 적이 없다");
            // 작업대 홈 조회만 늦게 실패하게 바꾼다. 셸의 다른 곳(상자 창구 등)은 원래 모의 백엔드를 그대로 쓴다.
            FieldInfo field = typeof(WorkbenchScreenController).GetField("_backend", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(workbench, new FailingHomeBackend((IWorkbenchBackend)field.GetValue(workbench), reason));

            _host.toolbar.GetChild(workbenchIndex).GetComponent<Button>().onClick.Invoke();

            // 받지 못해도 그 사이에는 홈에 머물며 로딩 화면을 덮는다.
            bool sawLoadingOverHome = false;
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (_host.ActiveIndex != workbenchIndex)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("작업대 탭으로 넘어가지 않았습니다.");
                Assert.That(_host.ActiveIndex, Is.EqualTo(home), "로딩이 끝나기 전에는 홈에 머문다");
                if (LoadingOverlay.CurrentStage == LoadingOverlayStage.Showing) sawLoadingOverHome = true;
                yield return null;
            }
            Assert.That(sawLoadingOverHome, Is.True, "조회를 기다리는 동안 홈 위에 로딩 화면이 보인다");

            // 탭 자체가 갈 곳이므로 넘어가서, 작업대가 그 자리에 그린 이유를 보인다. 셸은 다시 입력을 받는다.
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home));
            Assert.That(workbench.Home.HasData, Is.False);
            Assert.That(Shows(workbench, "작업대를 불러오지 못했어요"), Is.True, "작업대 홈에 받지 못한 이유를 보인다");
            Assert.That(Shows(workbench, reason), Is.True);
            yield return WaitFor(() => !_host.IsBusy && LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "전환을 마침");
            Assert.That(_host.ActiveIndex, Is.EqualTo(workbenchIndex));
        }

        private static bool Shows(Component root, string text) =>
            root.GetComponentsInChildren<TMP_Text>().Any(label => label.text.Contains(text))
            || root.GetComponentsInChildren<Text>().Any(label => label.text.Contains(text));

        /// <summary>작업대 홈 조회만 잠시 뒤 실패로 돌려주고, 나머지는 원래 백엔드에 맡긴다.</summary>
        private sealed class FailingHomeBackend : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;
            private readonly string _reason;

            public FailingHomeBackend(IWorkbenchBackend inner, string reason)
            {
                _inner = inner;
                _reason = reason;
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed)
            {
                // 로딩 화면이 뜰 만큼(0.2초보다 길게) 기다린 뒤 실패한다.
                yield return new WaitForSecondsRealtime(.4f);
                failed(_reason);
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
                Action<string> failed) => _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }
    }
}
