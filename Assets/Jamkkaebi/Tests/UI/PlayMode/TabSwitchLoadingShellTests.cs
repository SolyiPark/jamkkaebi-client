using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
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
    /// 서버 주소가 없는 모의 모드에서만 돈다. 모의 작업대 조회는 조금 늦게 답해 로딩 화면이 뜬다.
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
    }
}
