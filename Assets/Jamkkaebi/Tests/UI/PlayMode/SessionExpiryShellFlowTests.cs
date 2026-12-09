using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Minigame;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬을 서버 모드로 띄운 뒤 서버가 토큰을 거절하면, 실제로 로딩 씬을 거쳐 로그인 씬으로 넘어가는지 확인한다:
    /// 셸과 탭 씬·추가로 읽은 씬이 모두 내려가는지, 셸이 보내 둔 요청의 늦은 응답이 아무것도 건드리지 않는지,
    /// 로그인 화면의 안내가 한 번만 보이는지.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>씬 전환을 대체하지 않는다. 셸·탭 넷·미니게임·로딩·로그인 씬을 실제로 읽는다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다. 실제 서버의 거절을 대신하지 않는다.</item>
    /// <item>미니게임 씬은 작업대의 정화 흐름으로 띄운 것이 아니라 테스트가 추가로 읽은 것이다. 판이 도는 중의 상태는 보지 않는다.</item>
    /// <item>에디터에서 도는 테스트다. 기기의 동작을 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class SessionExpiryShellFlowTests
    {
        private const string Account = "AAAA1111";
        private const string LoadingScene = SettingsPanel.LoadingScenePath;
        private const string HeldPath = "/api/relics/1";
        private const int RelicId = 8;
        private const float Timeout = 60f;

        private readonly List<string> _loadedScenes = new List<string>();
        private readonly List<string> _exceptions = new List<string>();
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _sent = new List<string>();
        private bool _rejectTokens;
        private bool _hold;
        private int _purifications;
        private readonly List<(string Path, JObject Body)> _reports = new List<(string Path, JObject Body)>();
        private string _memoryPath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
            LoginScreen.EntryNotice = null;
            DeepLinkListener.ResetStatics();
            _loadedScenes.Clear();
            _exceptions.Clear();
            _errors.Clear();
            _sent.Clear();
            _purifications = 0;
            _reports.Clear();
            UnsentReports.Clear();
            LoginScreen.BrowserOverride = _ => { };
            _rejectTokens = false;
            _hold = false;
            _ownedBuildings = new JArray();
            _awardedBuilding = null;
            _profileStreak = null;
            _succeed = false;
            BuildingAwardNotices.Shared.Reset();
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            // 로딩 화면이 대사 모델을 받을지 묻지 않게 한다.
            LoadingScreen.SituationOverride = () => new ModelDownloadSituation
            {
                Verdict = Jamkkaebi.Scripts.Gameplay.Npc.Dialogue.NpcDeviceSlmVerdict.SwitchedOff
            };
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.logMessageReceived += OnLog;
            // 서버 없는 서버 모드라 탭 화면들이 연결 실패를 기록한다. 기록 자체로는 실패시키지 않고, 예외만 따로 모아 본다.
            LogAssert.ignoreFailingMessages = true;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _hold = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.logMessageReceived -= OnLog;
            LogAssert.ignoreFailingMessages = false;
            LoadingScreen.SituationOverride = null;
            LoginScreen.BrowserOverride = null;
            SharedRecords.DialogueMemoryPathOverride = null;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            LoginScreen.EntryNotice = null;
            DeepLinkListener.ResetStatics();

            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                camera.targetTexture = null;
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var loaded = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != empty) loaded.Add(SceneManager.GetSceneAt(i));
            foreach (Scene scene in loaded)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            UnsentReports.Clear();
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RejectedTokenInTheShell_GoesThroughLoadingToLogin_AndLeavesNothingBehind()
        {
            // 로그인된 서버 모드의 셸.
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            client.SetTokens(Token(Account), "refresh-0");
            yield return SceneManager.LoadSceneAsync(LoadingScreen.ShellScenePath, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            Assert.That(SharedRecords.Current.UsesServer, Is.True, "셸이 서버 모드로 떠야 한다");
            Assert.That(SharedRecords.Current.Api, Is.SameAs(client));
            Assert.That(host.GetComponent<SessionExpiryWatcher>(), Is.Not.Null);
            int tabScenes = SceneManager.sceneCount - 1;
            Assert.That(tabScenes, Is.GreaterThanOrEqualTo(4), "탭 씬이 셸 위에 추가로 떠 있다");

            // 정화 판처럼 추가로 읽은 씬 하나와, 셸이 보내 놓고 아직 답을 받지 못한 요청 하나를 둔다.
            yield return SceneManager.LoadSceneAsync(MinigameLauncher.ScenePath, LoadSceneMode.Additive);
            Assert.That(SceneManager.GetSceneByPath(MinigameLauncher.ScenePath).isLoaded, Is.True);
            _hold = true;
            bool lateAnswerArrived = false;
            SharedRecords.Current.StartCoroutine(client.Send("GET", HeldPath, null, _ => lateAnswerArrived = true));
            yield return WaitFor(() => _sent.Contains(HeldPath), "셸의 요청 송신");
            _loadedScenes.Clear();
            _exceptions.Clear();

            // 서버가 토큰을 더 받아 주지 않는다.
            _rejectTokens = true;
            ServerApiResult rejected = null;
            yield return client.Send("GET", "/api/users/me", null, value => rejected = value);
            Assert.That(rejected.Code, Is.EqualTo("A003"));
            Assert.That(client.Authenticated, Is.False);

            yield return WaitFor(() => Object.FindFirstObjectByType<LoginScreen>() != null
                && SceneManager.GetActiveScene().path == LoadingScreen.LoginScenePath, "로그인 씬");
            yield return null;

            // 로딩 씬을 거쳐 로그인 씬으로 왔다. 셸로 다시 들어가지 않았다.
            Assert.That(_loadedScenes, Is.EqualTo(new[] { LoadingScene, LoadingScreen.LoginScenePath }));

            // 셸, 탭 씬, 추가로 읽은 씬이 모두 내려갔다.
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1), "로그인 씬만 남는다");
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null);
            Assert.That(SharedRecords.Current, Is.Null);
            Assert.That(Object.FindObjectsByType<MirrorSceneRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<SessionExpiryWatcher>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<LoadingScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.LessThanOrEqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.LessThanOrEqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // 로그인 화면은 돌아온 까닭을 보이고 바로 다시 로그인할 수 있다.
            var screen = Object.FindFirstObjectByType<LoginScreen>();
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.SignedOutByServer));
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(LoginScreen.EntryNotice, Is.Null);
            Assert.That(ServerSession.Api, Is.SameAs(client), "세션의 클라이언트는 그대로다");
            Assert.That(ServerSession.Account, Is.Null);

            // 셸이 보내 둔 요청의 답이 이제 온다. 받을 화면이 없으므로 아무 일도 없어야 한다.
            _hold = false;
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(lateAnswerArrived, Is.False, "내려간 셸의 요청은 응답을 넘기지 않는다");
            Assert.That(_loadedScenes.Count, Is.EqualTo(2), "그 뒤로 씬을 다시 부르지 않는다");
            Assert.That(_exceptions, Is.Empty, "전환과 그 뒤에 예외가 없어야 한다");

            // 안내는 한 번뿐이다. 로딩 씬을 다시 거쳐 온 로그인 화면은 평소의 안내를 보인다.
            _loadedScenes.Clear();
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            yield return WaitFor(() => _loadedScenes.Contains(LoadingScreen.LoginScenePath)
                && Object.FindFirstObjectByType<LoginScreen>() != null, "두 번째 로그인 씬");
            yield return null;
            Assert.That(Object.FindFirstObjectByType<LoginScreen>().Message, Is.EqualTo(LoginMessages.Prompt));
            Assert.That(_exceptions, Is.Empty);
        }

        [UnityTest]
        public IEnumerator RejectedTokenDuringAPurification_ClosesThePlay_AndLoggingInAgainWorks()
        {
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            client.SetTokens(Token(Account), "refresh-0");
            yield return SceneManager.LoadSceneAsync(LoadingScreen.ShellScenePath, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");

            // 작업대에서 실제로 정화를 시작한다: 유물 상세 → 정화 버튼 → 미니게임 씬.
            yield return StartPurification(host);
            var launcher = Object.FindFirstObjectByType<MinigameLauncher>();
            var adapter = Object.FindFirstObjectByType<MinigameSessionAdapter>();
            Assert.That(adapter, Is.Not.Null, "판을 여는 어댑터가 미니게임 씬에 있다");
            _loadedScenes.Clear();
            _exceptions.Clear();
            _errors.Clear();

            // 판이 도는 중에 서버가 토큰을 더 받아 주지 않는다.
            _rejectTokens = true;
            ServerApiResult rejected = null;
            yield return client.Send("GET", "/api/users/me", null, value => rejected = value);
            Assert.That(rejected.Code, Is.EqualTo("A003"));

            yield return WaitFor(() => Object.FindFirstObjectByType<LoginScreen>() != null
                && SceneManager.GetActiveScene().path == LoadingScreen.LoginScenePath, "로그인 씬");
            for (int i = 0; i < 10; i++) yield return null;

            // 미니게임 씬과 판, 그것을 띄운 쪽이 모두 내려갔고 그 과정에 오류가 없다.
            Assert.That(_loadedScenes, Is.EqualTo(new[] { LoadingScene, LoadingScreen.LoginScenePath }));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1), "로그인 씬만 남는다");
            Assert.That(launcher == null, Is.True, "정화를 띄운 쪽이 내려갔다");
            Assert.That(adapter == null, Is.True, "판이 내려갔다");
            Assert.That(Object.FindObjectsByType<MinigameSessionAdapter>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null);
            Assert.That(SharedRecords.Current, Is.Null);
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.LessThanOrEqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.LessThanOrEqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_exceptions, Is.Empty, "전환 중 예외");
            Assert.That(_errors, Is.Empty, "전환 중 오류 기록");

            // 내려간 화면이 세션과 클라이언트의 알림에 남아 있지 않다.
            AssertNoDestroyedSubscribers(typeof(ServerSession), null, "AccountChanged");
            AssertNoDestroyedSubscribers(typeof(JamkkaebiApiClient), client, "TokensChanged");

            // 다시 로그인한다: 버튼 → 브라우저(대체) → 돌아온 주소 → 교환 → 실제 셸.
            _rejectTokens = false;
            var screen = Object.FindFirstObjectByType<LoginScreen>();
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.SignedOutByServer));
            screen.PressGoogle();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");
            screen.Links.OnActivated("jamkkaebi://auth?code=handoff-1");
            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "다시 뜬 셸");
            host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "다시 뜬 셸의 준비");

            Assert.That(client.Authenticated, Is.True);
            Assert.That(ServerSession.Account?.FriendCode, Is.EqualTo(Account));
            Assert.That(SharedRecords.Current.Api, Is.SameAs(client), "다시 뜬 셸이 같은 클라이언트를 쓴다");
            var watcher = host.GetComponent<SessionExpiryWatcher>();
            Assert.That(watcher, Is.Not.Null);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(watcher.Returning, Is.False, "다시 로그인한 셸은 머문다");
            Assert.That(Object.FindObjectsByType<LoginScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(LoginScreen.EntryNotice, Is.Null);

            // 다시 로그인한 셸에서 정화가 다시 열린다.
            yield return StartPurification(host);
            Assert.That(_exceptions, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ReportCutOffByARejectedToken_CanBeResentAfterLoggingInAgain()
        {
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);

            // 그 결과를 두고 새 판을 시작하지 못한다(시작하면 서버가 앞의 판을 대체한다).
            workbench.OpenDetail(RelicId);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "유물 상세");
            int started = _purifications;
            workbench.Detail.Buttons["Purify"].onClick.Invoke();
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(_purifications, Is.EqualTo(started), "새 판을 시작하지 않는다");
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.RelicDetail));

            // 홈에서 다시 보내면 같은 판·같은 결과가 나간다. 실패한 판이라 결과 화면 없이 그 유물의 상세로 돌아간다.
            workbench.ShowHome();
            yield return WaitFor(() => workbench.Home.ResendButton != null, "홈의 다시 보내기");
            workbench.Home.ResendButton.onClick.Invoke();
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail, "정산 뒤의 유물 상세");
            Assert.That(_reports, Has.Count.EqualTo(2));
            Assert.That(_reports[1].Path, Is.EqualTo(_reports[0].Path), "같은 판으로 보낸다");
            Assert.That(JToken.DeepEquals(_reports[1].Body, _reports[0].Body), Is.True, "같은 결과로 보낸다");
            Assert.That((string)_reports[0].Body["result"], Is.EqualTo("FAILURE"));
            Assert.That(UnsentReports.Find(Account), Is.Null, "정산을 받으면 치운다");

            // 홈으로 나오면 안내는 더 없다.
            workbench.ShowHome();
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(workbench.Home.ResendButton == null, Is.True);
            Assert.That(_exceptions, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ReportCutOffByARejectedToken_CanBeDiscarded_AndThenANewPlayStarts()
        {
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);

            workbench.Home.DiscardButton.onClick.Invoke();
            yield return WaitFor(() => workbench.Home.ResendButton == null && workbench.Home.Scroll != null, "안내가 사라진 홈");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(workbench.Home.ResendButton == null, Is.True);
            Assert.That(UnsentReports.Find(Account), Is.Null);
            Assert.That(_reports, Has.Count.EqualTo(1), "버릴 때는 보내지 않는다");

            // 버린 뒤에는 새 판을 시작할 수 있다.
            yield return StartPurification(Object.FindFirstObjectByType<TabHost>());
            Assert.That(_exceptions, Is.Empty);
        }

        /// <summary>정화를 시작해 포기하고, 그 결과를 보내는 요청에서 로그인이 풀린 뒤 다시 로그인해 작업대 홈의 안내가 뜰 때까지 간다.</summary>
        private IEnumerator CutOffTheReportAndLogInAgain(Action<WorkbenchScreenController> ready)
        {
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            client.SetTokens(Token(Account), "refresh-0");
            yield return SceneManager.LoadSceneAsync(LoadingScreen.ShellScenePath, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            yield return StartPurification(host);

            yield return CutOffTheReport();

            // 다시 로그인하면 작업대 홈이 못 보낸 결과를 알린다.
            var screen = Object.FindFirstObjectByType<LoginScreen>();
            screen.PressGoogle();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");
            screen.Links.OnActivated("jamkkaebi://auth?code=handoff-1");
            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "다시 뜬 셸");
            host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "다시 뜬 셸의 준비");
            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);
            host.SelectTab(index);
            yield return WaitFor(() => host.ActiveIndex == index && !host.IsBusy, "작업대 탭");
            WorkbenchScreenController workbench = host.GetRoot(index).GetComponent<WorkbenchScreenController>();
            yield return WaitFor(() => workbench.Home.ResendButton != null, "못 보낸 결과의 안내");
            Assert.That(_reports, Has.Count.EqualTo(1), "누르기 전에는 보내지 않는다");
            ready(workbench);
        }

        /// <summary>작업대 탭으로 가서 유물 상세의 정화 버튼을 눌러 미니게임 씬이 뜰 때까지 기다린다.</summary>
        // ---------- 건물 획득 알림 ----------

        // 작업대 조회가 주는 보유 건물과, 정산이 지급했다고 알리는 건물. 테스트가 바꾼다.
        private JArray _ownedBuildings = new JArray();
        private JObject _awardedBuilding;

        private static JObject Building(int buildingId, string name) => new JObject
        {
            ["buildingId"] = buildingId, ["era"] = "JOSEON", ["name"] = name, ["level"] = 1, ["maxLevel"] = 3
        };

        private static string NoticeName(WorkbenchScreenController workbench) =>
            workbench.GetComponentsInChildren<TMP_Text>(true).First(text => text.name == "Building Name").text;

        /// <summary>새 건물 획득 연출을 닫는다. 연출 중에 누르면 끝 모습으로 건너뛰고, 끝 모습에서 누르면 닫힌다.</summary>
        private static void ConfirmNotice(WorkbenchScreenController workbench)
        {
            if (!workbench.Detail.BuildingNoticeDone) workbench.Detail.Buttons["NoticeTap"].onClick.Invoke();
            workbench.Detail.Buttons["NoticeTap"].onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator SettlementThatAwardsABuilding_ShowsTheNoticeAfterTheResultIsConfirmed_AndOnlyOnce()
        {
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);
            var host = Object.FindFirstObjectByType<TabHost>();
            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);

            // 다시 보낸 판의 정산이 건물을 지급했다고 알린다(같은 판을 다시 보고해도 서버는 그대로 싣는다).
            _awardedBuilding = Building(3, "경복궁");
            workbench.Home.ResendButton.onClick.Invoke();
            // 실패한 판이라 결과 화면 없이, 상세로 돌아가기 전에 알린다.
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "건물 획득 알림");
            Assert.That(NoticeName(workbench), Is.EqualTo("경복궁"));
            // 확인할 때까지 탭을 넘기지 못한다.
            host.SelectTab(host.IndexOf(ShellNavigator.HomeTabId));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(host.ActiveIndex, Is.EqualTo(index));

            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "알림 뒤의 유물 상세");

            // 그 뒤의 작업대 조회에 그 건물이 보여도 다시 알리지 않는다.
            _ownedBuildings = new JArray { Building(3, "경복궁") };
            int asked = _sent.Count(path => path == "/api/workbench");
            workbench.ShowHome();
            yield return WaitFor(() => _sent.Count(path => path == "/api/workbench") > asked, "작업대 조회");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home));
            Assert.That(_exceptions, Is.Empty);
        }

        // ---------- 연속 기록 연출 ----------

        // 프로필이 알려 주는 연속 기록과, 다시 보낸 판을 서버가 성공으로 정산할지. 테스트가 바꾼다.
        private JObject _profileStreak;
        private bool _succeed;

        /// <summary>
        /// 그날 처음 성공한 판의 정산이 연속 일수를 늘리면, 정화 성공 화면을 닫은 뒤 연속 기록 연출이 늘기 전 일수에서 늘어난 일수로 올라가고,
        /// 그것을 닫아야 건물 획득 알림으로 넘어가는지 본다. 연출을 닫을 때까지 탭을 넘기지 못한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FirstSuccessOfTheDay_ShowsTheStreakAfterTheSuccessScreen_BeforeTheBuildingNotice()
        {
            _profileStreak = new JObject { ["days"] = 2, ["bestDays"] = 5, ["succeededToday"] = false };
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);
            var host = Object.FindFirstObjectByType<TabHost>();
            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);
            Assert.That(ServerSession.Account?.SuccessStreak?.Days, Is.EqualTo(2), "다시 로그인한 프로필의 기록");

            // 다시 보낸 판을 서버가 성공으로 정산하고, 오늘 첫 성공이라 연속 일수가 하루 는다. 건물도 지급한다.
            _succeed = true;
            _awardedBuilding = Building(3, "경복궁");
            workbench.Home.ResendButton.onClick.Invoke();
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.Result, "정화 성공 화면");
            Assert.That(ServerSession.Account.SuccessStreak.Days, Is.EqualTo(3), "정산이 준 기록이 세션에 들어간다");

            // 성공 화면을 넘겨 닫으면 건물 알림보다 연속 기록 연출이 먼저 뜬다.
            for (int i = 0; i < 5 && workbench.CurrentPage == WorkbenchScreenController.Page.Result; i++)
            {
                workbench.Detail.Buttons["SuccessTap"].onClick.Invoke();
                yield return null;
            }
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.StreakUp));
            Assert.That(StreakNumber(workbench, "Streak From"), Is.EqualTo("2"));
            Assert.That(StreakNumber(workbench, "Streak To"), Is.EqualTo("3"));
            host.SelectTab(host.IndexOf(ShellNavigator.HomeTabId));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(host.ActiveIndex, Is.EqualTo(index), "연출을 닫을 때까지 탭을 넘기지 못한다");

            if (!workbench.Detail.StreakDone) workbench.Detail.Buttons["StreakTap"].onClick.Invoke();
            workbench.Detail.Buttons["StreakTap"].onClick.Invoke();
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "연속 기록 뒤의 건물 획득 알림");
            Assert.That(NoticeName(workbench), Is.EqualTo("경복궁"));
            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "알림 뒤의 유물 상세");

            Assert.That(_exceptions, Is.Empty);
        }

        private static string StreakNumber(WorkbenchScreenController workbench, string name) =>
            workbench.GetComponentsInChildren<TMP_Text>(true).First(text => text.name == name).text;

        [UnityTest]
        public IEnumerator AwardNotSeenBeforeTheShellReloads_IsStillAnnouncedInTheNewShell()
        {
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);
            _awardedBuilding = Building(3, "경복궁");
            workbench.Home.ResendButton.onClick.Invoke();
            // 실패한 판이라 결과 화면 없이 바로 알림이 뜬다.
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "건물 획득 알림");
            Assert.That(UnsentReports.Find(Account), Is.Null, "정산을 받아 다시 보낼 것이 없다");

            // 알림을 확인하기 전에 셸이 내려갔다가 다시 뜬다(로그인이 풀려 다시 로그인한 경우와 같다). 서버에는 건물이 이미 있다.
            _ownedBuildings = new JArray { Building(3, "경복궁") };
            yield return SceneManager.LoadSceneAsync(LoadingScreen.ShellScenePath, LoadSceneMode.Single);
            var host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "다시 뜬 셸");
            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);
            host.SelectTab(index);
            yield return WaitFor(() => host.ActiveIndex == index && !host.IsBusy, "작업대 탭");
            workbench = host.GetRoot(index).GetComponent<WorkbenchScreenController>();

            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "넘어온 건물 획득 알림");
            Assert.That(NoticeName(workbench), Is.EqualTo("경복궁"));
            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.Home, "알림 뒤의 홈");
            int asked = _sent.Count(path => path == "/api/workbench");
            workbench.ShowHome();
            yield return WaitFor(() => _sent.Count(path => path == "/api/workbench") > asked, "작업대 조회");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home), "한 번만 알린다");
            Assert.That(_exceptions, Is.Empty);
        }

        [UnityTest]
        public IEnumerator NoticeHeldUntilTheAccountIsConfirmed_ShowsRightAwayOnHomeAndOnDetail()
        {
            WorkbenchScreenController workbench = null;
            yield return CutOffTheReportAndLogInAgain(value => workbench = value);
            string owner = ServerSession.Account.FriendCode;
            BuildingAwardNotices notices = BuildingAwardNotices.Shared;

            // 계정을 아직 모르는 동안 온 조회는 새 건물이 있어도 알리지 못하고 홈을 그린다.
            notices.AwaitOwner();
            _ownedBuildings = new JArray { Building(3, "경복궁") };
            int asked = _sent.Count(path => path == "/api/workbench");
            workbench.ShowHome();
            yield return WaitFor(() => _sent.Count(path => path == "/api/workbench") > asked, "작업대 조회");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.Home), "계정을 확인하기 전에는 알리지 않는다");

            // 계정이 확인되면 다음 조회를 기다리지 않고 바로 알린다. 조회의 성공에 기대지 않는다.
            notices.ClaimFor(owner);
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.BuildingNotice), "조회를 기다리지 않는다");
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "계정 확인 뒤의 알림");
            Assert.That(NoticeName(workbench), Is.EqualTo("경복궁"));
            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.Home, "알림 뒤의 홈");

            // 상세를 보는 중에 계정이 확인되면 그 자리에서 알리고 보던 상세로 돌아온다.
            workbench.OpenDetail(RelicId);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "유물 상세");
            notices.AwaitOwner();
            notices.Award(new AwardedBuilding(2, "수덕사"));
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.RelicDetail));
            notices.ClaimFor(owner);
            Assert.That(workbench.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.BuildingNotice));
            Assert.That(NoticeName(workbench), Is.EqualTo("수덕사"));
            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "알림 뒤의 유물 상세");

            // 작업대가 숨겨진 사이(다른 탭)에 계정이 확인되면, 돌아왔을 때 알린 뒤 보던 상세로 간다.
            TabHost host = Object.FindFirstObjectByType<TabHost>();
            int workbenchTab = host.IndexOf(ShellNavigator.WorkbenchTabId);
            int otherTab = workbenchTab == 0 ? 1 : 0;
            notices.AwaitOwner();
            host.SelectTab(otherTab);
            yield return WaitFor(() => host.ActiveIndex == otherTab && !host.IsBusy, "다른 탭");
            notices.Award(new AwardedBuilding(1, "황룡사"));
            notices.ClaimFor(owner);
            host.SelectTab(workbenchTab);
            yield return WaitFor(() => host.ActiveIndex == workbenchTab && !host.IsBusy
                && workbench.CurrentPage == WorkbenchScreenController.Page.BuildingNotice, "돌아온 뒤의 알림");
            Assert.That(NoticeName(workbench), Is.EqualTo("황룡사"));
            ConfirmNotice(workbench);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "돌아온 뒤 알림을 본 다음의 유물 상세");
            Assert.That(_exceptions, Is.Empty);
        }

        private IEnumerator StartPurification(TabHost host)
        {
            int index = host.IndexOf(ShellNavigator.WorkbenchTabId);
            host.SelectTab(index);
            yield return WaitFor(() => host.ActiveIndex == index && !host.IsBusy, "작업대 탭");
            MirrorSceneRoot root = host.GetRoot(index);
            var workbench = root.GetComponent<WorkbenchScreenController>();
            Assert.That(workbench, Is.Not.Null, "작업대 화면");
            workbench.OpenDetail(RelicId);
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail
                && workbench.Detail.Buttons.ContainsKey("Purify"), "유물 상세");
            workbench.Detail.Buttons["Purify"].onClick.Invoke();
            yield return WaitFor(() => workbench.CurrentPage == WorkbenchScreenController.Page.Playing, "정화 중 화면");
            var launcher = workbench.GetComponent<MinigameLauncher>();
            yield return WaitFor(() => launcher.IsRunning && SceneManager.GetSceneByPath(MinigameLauncher.ScenePath).isLoaded
                && Object.FindFirstObjectByType<MinigameSessionAdapter>() != null, "미니게임 씬");
            yield return null;
            Assert.That(root.NavigationLocked, Is.True, "정화 중에는 탭 이동을 잠근다");
        }

        /// <summary>그 알림을 듣는 것 가운데 이미 내려간 Unity 오브젝트가 없는지 본다. 람다로 감싼 구독은 보지 못한다.</summary>
        private static void AssertNoDestroyedSubscribers(Type type, object owner, string eventName)
        {
            FieldInfo field = type.GetField(eventName, BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(field, Is.Not.Null, eventName + " 알림의 자리");
            if (!(field.GetValue(owner) is Delegate handlers)) return;
            foreach (Delegate handler in handlers.GetInvocationList())
                if (handler.Target is Object target)
                    Assert.That(target != null, Is.True, $"{eventName}에 내려간 {handler.Target.GetType().Name}의 구독이 남았다");
        }

        // ---------- 도구 ----------

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _loadedScenes.Add(scene.path);

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception) _exceptions.Add(condition);
            else if (type == LogType.Error || type == LogType.Assert) _errors.Add(condition);
        }

        /// <summary>판을 포기하고 나간다. 그 결과를 보내는 요청부터 서버가 토큰을 받아 주지 않아 로그인 씬으로 간다. 그 뒤로는 토큰을 다시 받아 준다.</summary>
        private IEnumerator CutOffTheReport()
        {
            _rejectTokens = true;
            var hud = Object.FindFirstObjectByType<MinigameHudPresenter>();
            var quit = (Button)typeof(MinigameHudPresenter)
                .GetField("_quitButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud);
            quit.onClick.Invoke();
            yield return WaitFor(() => Object.FindFirstObjectByType<LoginScreen>() != null
                && SceneManager.GetActiveScene().path == LoadingScreen.LoginScenePath, "로그인 씬");
            Assert.That(_reports, Has.Count.EqualTo(1), "결과는 한 번만 나갔다(스스로 다시 보내지 않는다)");
            Assert.That(UnsentReports.Find(Account), Is.Not.Null, "정산을 받지 못한 결과가 씬 밖에 남아 있다");
            _rejectTokens = false;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        /// <summary>
        /// 프로필·작업대·전시관 조회에는 빈 계정의 값으로 답하고 나머지는 연결 실패로 답한다. 토큰을 거절하기로 하면 무엇이든 A003이다.
        /// 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다.
        /// </summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            bool report = method == "POST" && path.StartsWith("/api/purifications/", StringComparison.Ordinal);
            if (report) _reports.Add((path, (JObject)body?.DeepClone()));
            yield return null;
            if (path == HeldPath)
                while (_hold) yield return null;
            if (_rejectTokens && authenticated)
            {
                completed(new ServerApiResult(false, "A003", "유효하지 않은 토큰입니다.", null, 401));
                yield break;
            }

            if (method == "GET" && path == "/api/users/me")
            {
                var profile = new JObject { ["friendCode"] = Account, ["nickname"] = "달토끼", ["spiritId"] = null };
                if (_profileStreak != null) profile["successStreak"] = _profileStreak.DeepClone();
                completed(Ok(profile));
            }
            else if (method == "GET" && path == "/api/workbench")
                completed(Ok(new JObject
                {
                    ["capacity"] = 3,
                    ["slots"] = new JArray
                    {
                        new JObject { ["relicId"] = RelicId, ["era"] = "JOSEON", ["revealLevel"] = "SILHOUETTE", ["currentPhase"] = "UNSEAL" }
                    },
                    ["spirits"] = new JArray(), ["lockedCount"] = 8, ["buildings"] = _ownedBuildings.DeepClone()
                }));
            else if (method == "GET" && path == "/api/exhibition")
                completed(Ok(new JObject
                {
                    ["grid"] = new JObject { ["width"] = 7, ["height"] = 7 }, ["spirits"] = new JArray(), ["buildings"] = new JArray()
                }));
            else if (method == "GET" && path == "/api/relics/" + RelicId)
                completed(Ok(JObject.Parse(RelicDetailJson)));
            else if (method == "POST" && path == "/api/purifications")
            {
                JObject session = JObject.Parse(PurificationJson);
                session["sessionToken"] = "play-" + ++_purifications;
                completed(Ok(session));
            }
            else if (report)
            {
                JObject settlement = JObject.Parse(_succeed ? SuccessSettlementJson : SettlementJson);
                if (_awardedBuilding != null) settlement["buildingAwarded"] = _awardedBuilding.DeepClone();
                // 성공 정산은 정산 뒤의 연속 기록을 싣는다. 그 뒤의 프로필 조회도 같은 기록을 준다.
                if (_succeed) _profileStreak = (JObject)settlement["successStreak"].DeepClone();
                completed(Ok(settlement));
            }
            else if (path == "/api/auth/login/start")
                completed(Ok(new JObject { ["authorizeUrl"] = "https://accounts.example.invalid/authorize" }));
            else if (path == "/api/auth/exchange")
                completed(Ok(new JObject
                {
                    ["accessToken"] = Token(Account), ["refreshToken"] = "refresh-1", ["friendCode"] = Account,
                    ["nickname"] = "달토끼", ["newUser"] = false
                }));
            else
                completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        // 로컬 서버(2026-12-04, aabfc1a)가 준 응답의 모양이다. 판의 토큰만 지어낸 값으로 바꾼다.
        private const string RelicDetailJson = "{\"relic\":{\"relicId\":8,\"era\":\"JOSEON\",\"revealLevel\":\"SILHOUETTE\",\"poeticAlias\":\"조선, 밤길을 여는 말굽\"},\"status\":\"IN_PROGRESS\",\"currentPhase\":\"UNSEAL\",\"displayed\":false,\"hidden\":false,\"nextPlay\":{\"entryRoute\":\"FIRST\",\"phase\":\"UNSEAL\",\"remainingPhases\":[\"UNSEAL\",\"RECALL\",\"GUARD\"],\"difficulties\":[\"NORMAL\"]}}";
        // 실패한 판의 정산. 로컬 서버(2026-11-29)가 관리 플레이의 실패에 준 모양에서 유물과 상태만 최초 정화 중인 것으로 바꿨다.
        // 오늘 첫 성공이라 연속 일수가 2에서 3으로 는 정산. 다음 페이즈로 넘어간다.
        private const string SuccessSettlementJson = "{\"result\":\"SUCCESS\",\"perfect\":false,\"rewards\":{\"jeongseong\":10},\"relic\":{\"relicId\":8,\"era\":\"JOSEON\",\"revealLevel\":\"SILHOUETTE\",\"poeticAlias\":\"조선, 밤길을 여는 말굽\"},\"status\":\"IN_PROGRESS\",\"revealed\":\"FORM\",\"clarity\":\"CLEAR\",\"next\":{\"action\":\"NEXT_PHASE\",\"phase\":\"RECALL\",\"remainingPhases\":[\"RECALL\",\"GUARD\"]},\"successStreak\":{\"days\":3,\"bestDays\":5,\"succeededToday\":true}}";
        private const string SettlementJson = "{\"result\":\"FAILURE\",\"perfect\":false,\"perfectStreak\":0,\"rewards\":{\"jeongseong\":0},\"relic\":{\"relicId\":8,\"era\":\"JOSEON\",\"revealLevel\":\"SILHOUETTE\",\"poeticAlias\":\"조선, 밤길을 여는 말굽\"},\"status\":\"IN_PROGRESS\",\"next\":{\"action\":\"RETRY\"}}";
        private const string PurificationJson = "{\"sessionToken\":\"play\",\"expiresAt\":\"2026-12-04T15:35:27\",\"entryRoute\":\"FIRST\",\"phase\":\"UNSEAL\",\"difficulty\":\"NORMAL\",\"sealMedium\":\"RUST\",\"board\":{\"seed\":6875528464509096446,\"width\":7,\"height\":8,\"threatCount\":6,\"reinforcedOnShape\":2,\"reinforcedOnField\":1,\"helperCount\":1,\"bonusJeongseongCount\":2,\"shapeCount\":3,\"shapeCellTotal\":12,\"tapBudget\":19,\"scoutLimit\":3},\"rewardMultiplier\":1.2,\"perfectBonusEligible\":false}";

        private static ServerApiResult Ok(JObject data) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
