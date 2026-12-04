using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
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
        private const string LoadingScene = AccountPanel.LoadingScenePath;
        private const string HeldPath = "/api/relics/1";
        private const float Timeout = 60f;

        private readonly List<string> _loadedScenes = new List<string>();
        private readonly List<string> _exceptions = new List<string>();
        private readonly List<string> _sent = new List<string>();
        private bool _rejectTokens;
        private bool _hold;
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
            _sent.Clear();
            _rejectTokens = false;
            _hold = false;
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

        // ---------- 도구 ----------

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _loadedScenes.Add(scene.path);

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception) _exceptions.Add(condition);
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
            yield return null;
            if (path == HeldPath)
                while (_hold) yield return null;
            if (_rejectTokens && authenticated)
            {
                completed(new ServerApiResult(false, "A003", "유효하지 않은 토큰입니다.", null, 401));
                yield break;
            }

            if (method == "GET" && path == "/api/users/me")
                completed(Ok(new JObject { ["friendCode"] = Account, ["nickname"] = "달토끼", ["spiritId"] = null }));
            else if (method == "GET" && path == "/api/workbench")
                completed(Ok(new JObject
                {
                    ["capacity"] = 3, ["slots"] = new JArray(), ["spirits"] = new JArray(), ["lockedCount"] = 9, ["buildings"] = new JArray()
                }));
            else if (method == "GET" && path == "/api/exhibition")
                completed(Ok(new JObject
                {
                    ["grid"] = new JObject { ["width"] = 7, ["height"] = 7 }, ["spirits"] = new JArray(), ["buildings"] = new JArray()
                }));
            else
                completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private static ServerApiResult Ok(JObject data) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
