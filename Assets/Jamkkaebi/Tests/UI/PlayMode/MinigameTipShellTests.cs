using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Minigame;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸에서 작업대의 정화로 미니게임 씬에 들어가, 처음 마주친 일에 튜토리얼 팁 창이 뜨고 닫히는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>빈 새 계정 모의 모드에서 튜토리얼을 시작한 계정으로 돈다. 기록은 메모리에 둔다. 도움말 창은 본 것으로 두어 자동으로 뜨지 않게 한다.</item>
    /// <item>보드를 실제로 눌러 정찰하는 대신 어댑터의 정찰 알림을 직접 낸다. 정찰 규칙은 미니게임 테스트가 따로 본다.</item>
    /// <item>창은 EventSystem 레이캐스트로 누른다. 셸의 튜토리얼 오버레이는 미니게임이 셸을 덮는 동안 걷혀 있어야 한다.</item>
    /// </list>
    /// </remarks>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class MinigameTipShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private MemoryPreferenceStore _store;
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

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            SharedRecords.MockStartsEmptyOverride = null;
            TutorialAccount.StoreOverride = null;
            MinigameHelpIntro.StoreOverride = null;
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

        private static void RaiseScout(MinigameSessionAdapter adapter)
        {
            var field = typeof(MinigameSessionAdapter).GetField(nameof(MinigameSessionAdapter.ScoutRevealed),
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "정찰 알림의 자리");
            var handlers = (Action<Vector2Int, int>)field.GetValue(adapter);
            Assert.That(handlers, Is.Not.Null, "HUD가 정찰 알림을 듣고 있어야 한다");
            handlers.Invoke(Vector2Int.zero, 1);
        }

        private static GameObject TopHit(Vector2 screenPoint)
        {
            var data = new PointerEventData(EventSystem.current) { position = screenPoint };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        /// <summary>
        /// 튜토리얼을 시작한 계정이 첫 판에서 정찰하면 정찰 팁이 뜨고 보드 입력을 막으며, 화면을 누르면 닫히고 막음을 푸는지,
        /// 본 팁은 다시 뜨지 않는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FirstScoutShowsItsTipOnce()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            SharedRecords.MockStartsEmptyOverride = true;
            _store = new MemoryPreferenceStore();
            TutorialAccount.StoreOverride = _store;
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            var help = new MemoryPreferenceStore();
            MinigameHelpIntro.MarkSeen(help);
            MinigameHelpIntro.StoreOverride = help;

            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            host.ActiveRoot.GetComponent<ExhibitionIntro>().Complete();

            BoxDesk desk = SharedRecords.Current.Boxes;
            Assert.That(desk.Open(BoxSource.Free), Is.True, "빈 계정의 무료 상자");
            yield return WaitFor(() => !desk.Opening, "무료 상자 열기");
            BoxOpenOutcome outcome = desk.TakeUnseen();
            Assert.That(outcome, Is.Not.Null);

            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);
            host.SelectTab(index);
            yield return WaitFor(() => host.ActiveIndex == index && !host.IsBusy, "작업대 탭");
            var workbench = host.GetRoot(index).GetComponent<WorkbenchScreenController>();
            workbench.OpenDetail(outcome.RelicId);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "유물 상세");
            workbench.Detail.Buttons["Purify"].onClick.Invoke();
            MinigameSessionAdapter adapter = null;
            yield return WaitFor(() => (adapter = Object.FindFirstObjectByType<MinigameSessionAdapter>()) != null
                && adapter.Session != null, "미니게임 판");
            // HUD는 새 판을 처음 본 프레임의 LateUpdate에서 페이즈 연출을 띄우고 앞 판의 팁 대기열을 비운다.
            // 그 전에 정찰을 알리면 대기열과 함께 지워지므로, 연출이 시작해 보드를 막았다가 끝나 풀릴 때까지 기다린다.
            yield return WaitFor(() => adapter.IsInputBlocked, "페이즈 연출 시작");
            yield return WaitFor(() => !adapter.IsInputBlocked, "페이즈 연출이 끝나 보드를 누를 수 있음");

            RaiseScout(adapter);
            MinigameTipPopup popup = null;
            yield return WaitFor(() => (popup = Object.FindFirstObjectByType<MinigameTipPopup>()) != null && popup.IsOpen,
                "정찰 팁");
            Assert.That(popup.Message, Is.EqualTo(TutorialText.MinigameScout));
            Assert.That(adapter.IsInputBlocked, Is.True, "팁을 읽는 동안 보드를 누를 수 없다");
            Assert.That(record.Has(TutorialTip.MinigameScout), Is.True, "띄운 팁은 본 것으로 남긴다");

            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GameObject hit = TopHit(center);
            Assert.That(hit != null && hit.transform.IsChildOf(popup.transform), Is.True,
                "팁 창이 맨 위에서 누르기를 받는다(셸의 튜토리얼 오버레이는 걷혀 있다)");
            yield return WaitFor(() => popup.AcceptsClose, "닫기를 받을 수 있음");
            var click = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
            ExecuteEvents.ExecuteHierarchy(hit, click, ExecuteEvents.pointerClickHandler);
            yield return null;
            Assert.That(popup.IsOpen, Is.False, "화면을 누르면 닫힌다");
            Assert.That(adapter.IsInputBlocked, Is.False, "닫으면 보드를 다시 누를 수 있다");

            RaiseScout(adapter);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(popup.IsOpen, Is.False, "본 팁은 다시 뜨지 않는다");
        }
    }
}
