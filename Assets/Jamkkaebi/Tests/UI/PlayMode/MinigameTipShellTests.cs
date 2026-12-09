using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.Gameplay.Purification;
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
        /// 빈 새 계정 모의 모드로 셸을 열고 튜토리얼을 시작한 계정으로 무료 상자의 유물을 처음 정화해, 페이즈 연출이 끝난 미니게임 판까지 간다.
        /// </summary>
        /// <param name="entered">들어간 판의 어댑터와 계정의 튜토리얼 기록을 받는다.</param>
        /// <param name="prepare">셸을 열기 전에 기록을 더 손볼 일. 없으면 null.</param>
        private IEnumerator EnterFirstMinigame(Action<MinigameSessionAdapter, TutorialRecord> entered,
            Action<TutorialRecord> prepare = null)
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
            prepare?.Invoke(record);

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

            entered(adapter, record);
        }

        /// <summary>
        /// 튜토리얼을 시작한 계정이 첫 판에서 정찰하면 정찰 팁이 뜨고 보드 입력을 막으며, 화면을 누르면 닫히고 막음을 푸는지,
        /// 본 팁은 다시 뜨지 않는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FirstScoutShowsItsTipOnce()
        {
            MinigameSessionAdapter adapter = null;
            TutorialRecord record = null;
            yield return EnterFirstMinigame((a, r) => { adapter = a; record = r; });
            if (adapter == null) yield break;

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

        /// <summary>
        /// 튜토리얼 중 같은 페이즈의 두 번째 실패를 끝까지 돌려, 결과 창 대신 봐주기 글이 뜨고, 닫으면 판을 연 뒤
        /// <see cref="MinigameLauncher.ForgivenMinSeconds"/>가 지나서야 원래 도구 수·손상도를 가진 성공 보고가 한 번 가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator SecondFailureIsForgivenAndReportedAfterTheMinimumTime()
        {
            MinigameSessionAdapter adapter = null;
            TutorialRecord record = null;
            yield return EnterFirstMinigame((a, r) => { adapter = a; record = r; }, r =>
            {
                // 첫 실패는 이미 한 것으로 두고, 판 중의 팁은 모두 본 것으로 두어 보드를 막지 않게 한다.
                foreach (Phase phase in Enum.GetValues(typeof(Phase))) r.AddFailure(phase);
                foreach (TutorialTip tip in Enum.GetValues(typeof(TutorialTip))) r.Mark(tip);
            });
            if (adapter == null) yield break;

            var host = Object.FindFirstObjectByType<TabHost>();
            var workbench = host.GetRoot(host.IndexOf(ShellNavigator.WorkbenchTabId)).GetComponent<WorkbenchScreenController>();
            PlayReport original = null;
            int finishedCount = 0;
            adapter.PlayFinished += report => { original = report; finishedCount++; };

            yield return FailOnPurpose(adapter);
            yield return WaitFor(() => original != null, "판이 끝나 보고를 냄");
            Assert.That(original.Result, Is.EqualTo(PlayResult.Failure), "실제로는 실패한 판");
            Assert.That(original.FailReason, Is.Not.EqualTo(FailReason.GaveUp));

            MinigameTipPopup popup = null;
            yield return WaitFor(() => (popup = Object.FindFirstObjectByType<MinigameTipPopup>()) != null && popup.IsOpen,
                "봐주기 글");
            Assert.That(popup.Message, Is.EqualTo(TutorialText.Mercy).Or.EqualTo(TutorialText.MercyLast));
            var result = Object.FindFirstObjectByType<ResultPopup>();
            Assert.That(result == null || !result.IsOpen, Is.True, "결과 창은 뜨지 않는다");

            yield return WaitFor(() => popup.AcceptsClose, "닫기를 받을 수 있음");
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            GameObject hit = TopHit(center);
            Assert.That(hit != null && hit.transform.IsChildOf(popup.transform), Is.True, "봐주기 글이 맨 위에서 누르기를 받는다");
            var click = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
            // 연출이 길어 닫을 때 이미 최소 시간이 지났으면 기다림을 볼 수 없다. 닫기 직전에 판을 연 시각을 지금으로 당겨
            // 닫은 뒤 최소 시간을 꼭 기다려야 하게 만든다.
            var launcher = Object.FindFirstObjectByType<MinigameLauncher>();
            Assert.That(launcher, Is.Not.Null, "미니게임 런처");
            var startedField = typeof(MinigameLauncher).GetField("_startedAt", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(startedField, Is.Not.Null, "판을 연 시각의 자리");
            // 보고는 백엔드를 세는 래퍼로 받는다. 같은 보고를 두 번 보내도 잡힌다.
            var backendField = typeof(WorkbenchScreenController).GetField("_backend", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(backendField, Is.Not.Null, "작업대 백엔드의 자리");
            var counting = new CountingBackend((IWorkbenchBackend)backendField.GetValue(workbench));
            backendField.SetValue(workbench, counting);

            float closedAt = Time.realtimeSinceStartup;
            startedField.SetValue(launcher, closedAt);
            ExecuteEvents.ExecuteHierarchy(hit, click, ExecuteEvents.pointerClickHandler);

            float sendBy = closedAt + MinigameLauncher.ForgivenMinSeconds;
            while (Time.realtimeSinceStartup < sendBy - .2f)
            {
                Assert.That(counting.Reports, Is.Empty, "최소 시간 전에는 보고하지 않는다");
                yield return null;
            }
            yield return WaitFor(() => counting.Reports.Count > 0, "최소 시간이 지나 보고함");
            float sentAt = counting.SentAt[0];
            PlayReport sent = counting.Reports[0];
            Assert.That(sentAt - closedAt, Is.GreaterThanOrEqualTo(MinigameLauncher.ForgivenMinSeconds), "남은 시간을 다 기다린 뒤 보낸다");
            Assert.That(sent.Result, Is.EqualTo(PlayResult.Success), "성공 보고로 바꿔 보낸다");
            Assert.That(sent.FailReason, Is.Null);
            Assert.That(sent.TapsUsed, Is.EqualTo(original.TapsUsed), "도구 수는 그대로");
            Assert.That(sent.ScoutsUsed, Is.EqualTo(original.ScoutsUsed));
            Assert.That(sent.Damage, Is.EqualTo(original.Damage), "손상도는 그대로");

            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.Result, "성공 화면");
            Assert.That(finishedCount, Is.EqualTo(1), "판은 한 번만 끝난다");
            Assert.That(counting.Reports.Count, Is.EqualTo(1), "백엔드에 보고는 한 번만 보낸다");
        }

        /// <summary>정화 보고를 받은 순서와 시각을 남기고 나머지는 그대로 넘기는 백엔드.</summary>
        private sealed class CountingBackend : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;
            private readonly List<PlayReport> _reports = new();
            private readonly List<float> _sentAt = new();

            public CountingBackend(IWorkbenchBackend inner) => _inner = inner;

            public IReadOnlyList<PlayReport> Reports => _reports;
            public IReadOnlyList<float> SentAt => _sentAt;

            public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
                Action<string> failed)
            {
                _reports.Add(report);
                _sentAt.Add(Time.realtimeSinceStartup);
                return _inner.ReportPurification(sessionToken, report, completed, failed);
            }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed) =>
                _inner.GetWorkbench(completed, failed);
            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed) =>
                _inner.GetRelicDetail(relicId, completed, failed);
            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed) =>
                _inner.GetBoxStatus(completed, failed);
            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed, Action<string> failed) =>
                _inner.OpenBox(source, requestId, completed, failed);
            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
                Action<PurificationSession> completed, Action<string> failed) =>
                _inner.StartPurification(relicId, difficulty, completed, failed);
            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                _inner.RenameSpirit(relicId, name, completed, failed);
            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
                _inner.GetBuilding(buildingId, completed, failed);
            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) =>
                _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }

        /// <summary>
        /// 형상은 건드리지 않고 위협 칸을 안전 도구로 깨서 판을 실패로 끝낸다. 위협이 모자라면 빈 칸을 깨 도구를 다 쓴다.
        /// </summary>
        private static IEnumerator FailOnPurpose(MinigameSessionAdapter adapter)
        {
            var click = typeof(MinigameSessionAdapter).GetMethod("HandleTileClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(click, Is.Not.Null, "칸 누르기의 자리");
            adapter.SelectTool(ToolMode.SafeDestroy);
            MinigameSession session = adapter.Session;
            float deadline = Time.realtimeSinceStartup + Timeout * 2f;
            while (session.State == SessionState.InProgress)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 판을 실패로 끝내지 못했습니다");
                if (!adapter.CanAcceptInput)
                {
                    yield return null;
                    continue;
                }
                Vector2Int? target = null;
                foreach (TileContent wanted in new[] { TileContent.Threat, TileContent.Empty })
                {
                    foreach (Vector2Int c in session.Grid.AllCoordinates())
                    {
                        Tile tile = session.Grid.GetTile(c.x, c.y);
                        if (tile.IsRevealed || tile.Content != wanted) continue;
                        target = c;
                        break;
                    }
                    if (target != null) break;
                }
                Assert.That(target, Is.Not.Null, "깰 위협·빈 칸이 남아 있어야 한다");
                click.Invoke(adapter, new object[] { target.Value });
                yield return null;
            }
            Assert.That(session.State, Is.EqualTo(SessionState.Failed), "형상을 건드리지 않았으니 실패로 끝난다");
        }
    }
}
