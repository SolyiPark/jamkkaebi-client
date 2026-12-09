using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 셸에 있는 동안 서버가 토큰을 거절해 로그인이 풀리면 로딩 씬을 한 번 다시 부르고 로그인 화면에 보일 안내를 남기는지,
    /// 사용자가 고른 로그아웃·재발급·서버에 닿지 못한 경우에는 부르지 않는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬이 아니라 감시 컴포넌트만 띄운다. 셸이 그것을 붙이는지는 셸 씬 테스트가 본다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다. 실제 서버의 거절을 대신하지 않는다.</item>
    /// <item>로딩 씬을 실제로 다시 부르지 않고, 불렀는지만 본다.</item>
    /// </list>
    /// </remarks>
    public sealed class SessionExpiryWatcherTests
    {
        private const string Account = "AAAA1111";
        private const string ProfilePath = "/api/users/me";
        private const string ReissuePath = "/api/auth/reissue";

        private readonly List<string> _sent = new List<string>();
        private string _profileCode;
        private bool _reissueRejected;
        private int _reloads;
        private GameObject _object;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
            LoginScreen.EntryNotice = null;
            _sent.Clear();
            _profileCode = "OK";
            _reissueRejected = false;
            _reloads = 0;
            SessionExpiryWatcher.ReloadOverride = () => _reloads++;
        }

        [TearDown]
        public void TearDown()
        {
            if (_object) Object.Destroy(_object);
            SessionExpiryWatcher.ReloadOverride = null;
            LoginScreen.EntryNotice = null;
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
        }

        [UnityTest]
        public IEnumerator RejectedToken_ReturnsToTheLoadingSceneOnce_AndLeavesANotice()
        {
            JamkkaebiApiClient client = SignedInClient();
            SessionExpiryWatcher watcher = Watcher(null);
            yield return null;
            Assert.That(watcher.Returning, Is.False);
            Assert.That(_reloads, Is.EqualTo(0));

            // 서버가 토큰을 더 받아 주지 않는다.
            _profileCode = "A003";
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("로그인이 풀려"));
            ServerApiResult result = null;
            yield return client.Send("GET", ProfilePath, null, value => result = value);
            Assert.That(result.Code, Is.EqualTo("A003"));
            Assert.That(client.Authenticated, Is.False);
            Assert.That(watcher.Returning, Is.True);
            Assert.That(_reloads, Is.EqualTo(0), "응답을 처리하는 도중에는 씬을 바꾸지 않는다");

            yield return WaitFor(() => _reloads == 1, "로딩 씬 다시 부르기");
            Assert.That(LoginScreen.EntryNotice, Is.EqualTo(LoginMessages.SignedOutByServer));

            // 그 뒤의 토큰 알림으로 다시 부르지 않는다.
            client.SetTokens(Token(Account), "refresh-9");
            client.SetTokens(null, null);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_reloads, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RejectedToken_WaitsForTheDialogueModelToUnloadBeforeReloading()
        {
            JamkkaebiApiClient client = SignedInClient();
            Watcher(null);
            yield return null;
            // 기기 안 대사 모델이 아직 붙어 있는 것처럼 둔다. 모델은 하던 생성이 끝난 뒤에 지워진다.
            GameObject host = NpcModelHost.Ensure();
            var model = new GameObject("NpcLLM");
            model.transform.SetParent(host.transform, false);
            try
            {
                _profileCode = "A003";
                LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("로그인이 풀려"));
                yield return client.Send("GET", ProfilePath, null, _ => { });
                for (int i = 0; i < 10; i++) yield return null;
                Assert.That(_reloads, Is.EqualTo(0), "모델이 내려가기 전에는 씬을 다시 부르지 않는다");

                Object.Destroy(model);
                yield return WaitFor(() => _reloads == 1, "모델이 내려간 뒤 로딩 씬 다시 부르기");
            }
            finally
            {
                Object.Destroy(host);
            }
        }

        [UnityTest]
        public IEnumerator ExpiredTokenWhoseReissueIsRejected_ReturnsToTheLoadingScene()
        {
            JamkkaebiApiClient client = SignedInClient();
            Watcher(null);
            yield return null;
            Assert.That(ServerSession.Secrets.Load(ServerSession.RefreshTokenKey), Does.EndWith((char)10 + "refresh-0"),
                "로그인해 있는 동안에는 refresh 토큰이 기기에 남아 있다(지워지는 것을 보려면 먼저 있어야 한다)");

            _profileCode = "A004";
            _reissueRejected = true;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("로그인이 풀려"));
            ServerApiResult result = null;
            yield return client.Send("GET", ProfilePath, null, value => result = value);

            Assert.That(_sent, Does.Contain(ReissuePath));
            Assert.That(client.Authenticated, Is.False);
            yield return WaitFor(() => _reloads == 1, "로딩 씬 다시 부르기");
            Assert.That(ServerSession.Secrets.Load(ServerSession.RefreshTokenKey), Is.Null.Or.Empty, "기기에 남긴 로그인도 지워져 로딩 씬이 로그인 화면으로 보낸다");
        }

        [UnityTest]
        public IEnumerator ExpiredTokenThatIsReissued_Stays()
        {
            JamkkaebiApiClient client = SignedInClient();
            SessionExpiryWatcher watcher = Watcher(null);
            yield return null;

            _profileCode = "A004";
            ServerApiResult result = null;
            yield return client.Send("GET", ProfilePath, null, value => result = value);

            Assert.That(_sent, Does.Contain(ReissuePath));
            Assert.That(result.Success, Is.True, "재발급한 뒤 다시 보낸 요청이 성공한다");
            Assert.That(client.Authenticated, Is.True);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(watcher.Returning, Is.False);
            Assert.That(_reloads, Is.EqualTo(0));
            Assert.That(LoginScreen.EntryNotice, Is.Null);
        }

        [UnityTest]
        public IEnumerator UnreachableServer_Stays()
        {
            JamkkaebiApiClient client = SignedInClient();
            SessionExpiryWatcher watcher = Watcher(null);
            yield return null;

            _profileCode = "NETWORK_ERROR";
            ServerApiResult result = null;
            yield return client.Send("GET", ProfilePath, null, value => result = value);

            Assert.That(result.Success, Is.False);
            Assert.That(client.Authenticated, Is.True, "닿지 못한 것으로 토큰을 지우지 않는다");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(watcher.Returning, Is.False);
            Assert.That(_reloads, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator SignOutTheUserChose_IsLeftToTheSettingsPanel()
        {
            JamkkaebiApiClient client = SignedInClient();
            bool signingOut = false;
            SessionExpiryWatcher watcher = Watcher(() => signingOut);
            yield return null;

            signingOut = true;
            client.SetTokens(null, null);
            signingOut = false;
            for (int i = 0; i < 5; i++) yield return null;

            Assert.That(watcher.Returning, Is.False);
            Assert.That(_reloads, Is.EqualTo(0), "로그아웃의 씬 전환은 설정창이 한다");
            Assert.That(LoginScreen.EntryNotice, Is.Null, "스스로 로그아웃한 사람에게 풀렸다고 알리지 않는다");
        }

        [UnityTest]
        public IEnumerator ShellThatStartedWithoutTokens_Stays_UntilALoginIsLost()
        {
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            SessionExpiryWatcher watcher = Watcher(null);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(watcher.Returning, Is.False, "처음부터 토큰이 없던 셸은 건드리지 않는다");

            client.SetTokens(Token(Account), "refresh-0");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_reloads, Is.EqualTo(0));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("로그인이 풀려"));
            client.SetTokens(null, null);
            yield return WaitFor(() => _reloads == 1, "로딩 씬 다시 부르기");
        }

        [UnityTest]
        public IEnumerator MockMode_DoesNothing()
        {
            SessionExpiryWatcher watcher = Watcher(null);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(watcher.Returning, Is.False);
            Assert.That(_reloads, Is.EqualTo(0));
        }

        // ---------- 도구 ----------

        private SessionExpiryWatcher Watcher(Func<bool> signingOut)
        {
            _object = new GameObject("Session Expiry Watcher (test)");
            var watcher = _object.AddComponent<SessionExpiryWatcher>();
            watcher.Initialize(signingOut);
            return watcher;
        }

        private JamkkaebiApiClient SignedInClient()
        {
            // 세션을 먼저 연다. 세션이 토큰 알림을 듣고 있어야 refresh 토큰이 보관소에 남는다.
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            client.SetTokens(Token(Account), "refresh-0");
            return client;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            for (int i = 0; i < 300 && !condition(); i++) yield return null;
            Assert.That(condition(), Is.True, "일어나지 않았습니다: " + what);
        }

        /// <summary>프로필 조회에는 정해 둔 코드로, 재발급에는 새 토큰이나 A005로 답한다. 재발급한 뒤의 프로필 조회는 성공한다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            yield return null;
            if (path == ReissuePath)
            {
                if (_reissueRejected)
                {
                    completed(new ServerApiResult(false, "A005", "유효하지 않은 리프레시 토큰입니다.", null, 401));
                    yield break;
                }
                _profileCode = "OK";
                completed(new ServerApiResult(true, "OK", "성공",
                    new JObject { ["accessToken"] = Token(Account, 4102444801), ["refreshToken"] = "refresh-1" }, 200));
                yield break;
            }

            switch (_profileCode)
            {
                case "OK":
                    completed(new ServerApiResult(true, "OK", "성공", new JObject { ["friendCode"] = Account, ["nickname"] = "달토끼" }, 200));
                    break;
                case "NETWORK_ERROR":
                    completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
                    break;
                default:
                    completed(new ServerApiResult(false, _profileCode, "토큰을 받아 주지 않습니다.", null, 401));
                    break;
            }
        }

        // 재발급으로 받는 토큰은 앞의 것과 달라야 한다(같으면 클라이언트가 새 토큰으로 보지 않는다). 만료 시각으로 가른다.
        private static string Token(string subject, long expires = 4102444800) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":" + expires + "}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
