using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 서버 세션이 refresh 토큰을 보관소에 남기고, 앱을 켤 때 그것으로 재발급해 로그인을 잇는지 검사합니다.
    /// </summary>
    /// <remarks>
    /// 보관소는 메모리 구현이고 전송은 바꿔 끼운 것입니다. 토큰은 테스트가 지어낸 것입니다.
    /// Android Keystore 구현(<see cref="AndroidKeystoreSecretStore"/>), iOS Keychain 구현(<see cref="IosKeychainSecretStore"/>)과 앱을 실제로 껐다 켜는 것은 기기에서만 확인할 수 있어 여기서 보지 않습니다.
    /// </remarks>
    public sealed class ServerSessionResumeTests
    {
        private const string Account = "AAAA1111";
        private const string BaseUrl = "https://example.invalid";

        private readonly List<string> _sent = new List<string>();
        private readonly List<JObject> _bodies = new List<JObject>();
        private readonly Queue<ServerApiResult> _responses = new Queue<ServerApiResult>();
        private MemorySecretStore _store;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _store = new MemorySecretStore();
            ServerSession.Secrets = _store;
            _sent.Clear(); _bodies.Clear(); _responses.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
        }

        // ---------- 남기기 ----------

        [Test]
        public void SigningIn_KeepsOnlyTheRefreshTokenWithItsServer()
        {
            JamkkaebiApiClient client = Open();

            client.SetTokens(Token("access-1"), Token("refresh-1"));

            string kept = _store.Load(ServerSession.RefreshTokenKey);
            Assert.That(kept, Is.EqualTo(BaseUrl + "\n" + Token("refresh-1")));
            Assert.That(kept, Does.Not.Contain(Token("access-1")), "access 토큰은 남기지 않는다");
        }

        [Test]
        public void Reissue_ReplacesWhatWasKept()
        {
            JamkkaebiApiClient client = Open();
            client.SetTokens(Token("access-1"), Token("refresh-1"));
            _responses.Enqueue(Tokens("access-2", "refresh-2"));

            Drain(client.Reissue(_ => { }));

            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.EqualTo(BaseUrl + "\n" + Token("refresh-2")));
        }

        [Test]
        public void SigningOut_DeletesWhatWasKept()
        {
            JamkkaebiApiClient client = Open();
            client.SetTokens(Token("access-1"), Token("refresh-1"));
            _responses.Enqueue(Ok());

            Drain(client.SignOut(_ => { }));

            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
        }

        [Test]
        public void SigningOut_WhenTheServerIsDownStillDeletesWhatWasKept()
        {
            JamkkaebiApiClient client = Open();
            client.SetTokens(Token("access-1"), Token("refresh-1"));

            Drain(client.SignOut(_ => { }));

            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
        }

        [TestCase("A003")]
        [TestCase("A005")]
        public void RevokedToken_DeletesWhatWasKept(string code)
        {
            JamkkaebiApiClient client = Open();
            client.SetTokens(Token("access-1"), Token("refresh-1"));
            _responses.Enqueue(new ServerApiResult(false, code, "실패", status: 401));

            Drain(client.Send("GET", "/api/users/me", null, _ => { }));

            Assert.That(client.Authenticated, Is.False);
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
        }

        [Test]
        public void StoreFailure_DoesNotBreakSigningIn()
        {
            ServerSession.Secrets = new BrokenStore();
            JamkkaebiApiClient client = Open();

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("남기지 못했습니다"));
            client.SetTokens(Token("access-1"), Token("refresh-1"));

            Assert.That(client.Authenticated, Is.True);
        }

        // ---------- 켤 때 잇기 ----------

        [Test]
        public void Resume_WithAKeptTokenReissuesOnceAndSignsIn()
        {
            _store.Save(ServerSession.RefreshTokenKey, BaseUrl + "\n" + Token("refresh-1"));
            JamkkaebiApiClient client = Open();
            _responses.Enqueue(Tokens("access-2", "refresh-2"));

            SessionResume outcome = Resume();

            Assert.That(outcome, Is.EqualTo(SessionResume.SignedIn));
            Assert.That(client.Authenticated, Is.True);
            CollectionAssert.AreEqual(new[] { "/api/auth/reissue" }, _sent);
            Assert.That((string)_bodies[0]["refreshToken"], Is.EqualTo(Token("refresh-1")));
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.EqualTo(BaseUrl + "\n" + Token("refresh-2")), "회전한 새 토큰으로 바꿔 남긴다");
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(Account));
            Assert.That(LoadingScreen.DecideNextScene(), Is.EqualTo(LoadingScreen.ShellScenePath), "로그인 화면 없이 셸로 간다");
        }

        [Test]
        public void Resume_WithNothingKeptNeedsLoginWithoutARequest()
        {
            Open();

            Assert.That(Resume(), Is.EqualTo(SessionResume.NeedsLogin));
            Assert.That(_sent, Is.Empty);
            Assert.That(LoadingScreen.DecideNextScene(), Is.EqualTo(LoadingScreen.LoginScenePath));
        }

        [TestCase("A005", 401)]
        [TestCase("A003", 401)]
        [TestCase("C001", 400)]
        public void Resume_RejectedByTheServerDropsWhatWasKept(string code, int status)
        {
            _store.Save(ServerSession.RefreshTokenKey, BaseUrl + "\n" + Token("refresh-1"));
            JamkkaebiApiClient client = Open();
            _responses.Enqueue(new ServerApiResult(false, code, "실패", status: status));

            Assert.That(Resume(), Is.EqualTo(SessionResume.NeedsLogin));
            Assert.That(client.Authenticated, Is.False);
            Assert.That(client.RefreshToken, Is.Null);
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");
        }

        [Test]
        public void Resume_WhenTheServerIsDownKeepsTheTokenAndASecondTrySignsIn()
        {
            _store.Save(ServerSession.RefreshTokenKey, BaseUrl + "\n" + Token("refresh-1"));
            JamkkaebiApiClient client = Open();

            Assert.That(Resume(), Is.EqualTo(SessionResume.Unreachable));
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.EqualTo(BaseUrl + "\n" + Token("refresh-1")));
            Assert.That(LoadingScreen.DecideNextScene(), Is.EqualTo(LoadingScreen.LoginScenePath), "아직 로그인되지 않았다");

            _responses.Enqueue(Tokens("access-2", "refresh-2"));
            Assert.That(Resume(), Is.EqualTo(SessionResume.SignedIn));
            Assert.That(client.Authenticated, Is.True);
            Assert.That(_sent.Count, Is.EqualTo(2));
        }

        [Test]
        public void Resume_BadGatewayWithoutAnEnvelopeIsUnreachable()
        {
            _store.Save(ServerSession.RefreshTokenKey, BaseUrl + "\n" + Token("refresh-1"));
            Open();
            _responses.Enqueue(new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 502));

            Assert.That(Resume(), Is.EqualTo(SessionResume.Unreachable));
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Not.Null);
        }

        [Test]
        public void Resume_TokenKeptForAnotherServerIsDeletedAndNotSent()
        {
            _store.Save(ServerSession.RefreshTokenKey, "https://other.invalid\n" + Token("refresh-1"));
            Open();

            Assert.That(Resume(), Is.EqualTo(SessionResume.NeedsLogin));
            Assert.That(_sent, Is.Empty, "다른 서버가 준 토큰을 이 서버에 보내지 않는다");
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
        }

        [TestCase("주소가 없는 값")]
        [TestCase("\n토큰만")]
        [TestCase("https://example.invalid\n")]
        public void Resume_MalformedKeptValueIsDeleted(string kept)
        {
            _store.Save(ServerSession.RefreshTokenKey, kept);
            Open();

            Assert.That(Resume(), Is.EqualTo(SessionResume.NeedsLogin));
            Assert.That(_sent, Is.Empty);
            Assert.That(_store.Load(ServerSession.RefreshTokenKey), Is.Null);
        }

        [Test]
        public void Resume_WhenAlreadySignedInOrWithoutAServerDoesNothing()
        {
            Assert.That(Resume(), Is.EqualTo(SessionResume.NotNeeded), "모의 모드");

            JamkkaebiApiClient client = Open();
            client.SetTokens(Token("access-1"), Token("refresh-1"));

            Assert.That(Resume(), Is.EqualTo(SessionResume.NotNeeded));
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Resume_WhenTheStoreCannotBeReadNeedsLogin()
        {
            ServerSession.Secrets = new BrokenStore();
            Open();

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("읽지 못했습니다"));
            Assert.That(Resume(), Is.EqualTo(SessionResume.NeedsLogin));
            Assert.That(_sent, Is.Empty);
        }

        // ---------- 도구 ----------

        private sealed class BrokenStore : ISecretStore
        {
            public void Save(string key, string value) => throw new InvalidOperationException("저장 실패");
            public string Load(string key) => throw new InvalidOperationException("읽기 실패");
            public void Delete(string key) => throw new InvalidOperationException("지우기 실패");
        }

        private JamkkaebiApiClient Open()
        {
            var client = new JamkkaebiApiClient(BaseUrl, null, Transport);
            ServerSession.Open(client);
            return client;
        }

        private SessionResume Resume()
        {
            SessionResume? outcome = null;
            Drain(ServerSession.Resume(value => outcome = value));
            Assert.That(outcome, Is.Not.Null, "결과를 알리지 않았습니다");
            return outcome.Value;
        }

        private static ServerApiResult Ok(JToken data = null) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static ServerApiResult Tokens(string access, string refresh) =>
            Ok(new JObject { ["accessToken"] = Token(access), ["refreshToken"] = Token(refresh) });

        /// <summary>줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            _bodies.Add(body);
            completed(_responses.Count > 0
                ? _responses.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
            yield break;
        }

        private static void Drain(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            for (int i = 0; i < 1000 && stack.Count > 0; i++)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
            }
            Assert.That(stack, Is.Empty, "요청이 끝나지 않았습니다");
        }

        /// <summary>테스트용 토큰. 서명은 가짜이고 payload의 subject만 뜻이 있다.</summary>
        private static string Token(string salt) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." +
            Base64Url("{\"sub\":\"" + Account + "\",\"exp\":4102444800,\"jti\":\"" + salt + "\"}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
