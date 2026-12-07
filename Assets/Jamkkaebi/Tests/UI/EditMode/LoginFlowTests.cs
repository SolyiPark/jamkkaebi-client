using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 소셜 로그인 왕복의 상태 흐름(시작 요청 → 브라우저 → 돌아온 주소 → 토큰 교환)을 검사합니다.
    /// 전송 경계를 바꿔 끼운 클라이언트, 메모리 보관소, 주소만 받아 적는 브라우저를 씁니다.
    /// 실제 브라우저·딥링크·서버가 아니므로 기기에서의 로그인 검증이 아닙니다. 토큰은 테스트가 지어낸 것입니다.
    /// </summary>
    public sealed class LoginFlowTests
    {
        private const string AccountA = "AAAA1111";
        private const string AccountB = "BBBB2222";
        private const string AuthorizeUrl = "https://example.invalid/oauth2/authorization/google?state=s";
        private const string ReturnLink = "jamkkaebi://auth?code=handoff-1";

        private readonly List<string> _sent = new List<string>();
        private readonly List<JObject> _bodies = new List<JObject>();
        private readonly Queue<ServerApiResult> _responses = new Queue<ServerApiResult>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly List<string> _opened = new List<string>();
        private readonly List<LoginState> _states = new List<LoginState>();
        private MemorySecretStore _store;
        private JamkkaebiApiClient _api;
        private LoginFlow _flow;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear(); _bodies.Clear(); _responses.Clear(); _held.Clear(); _opened.Clear(); _states.Clear();
            _store = new MemorySecretStore();
            _api = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            _flow = NewFlow();
        }

        [TearDown]
        public void TearDown() => ServerSession.Close();

        private LoginFlow NewFlow()
        {
            var flow = new LoginFlow(_api, _store, _opened.Add);
            flow.StateChanged += () => _states.Add(flow.State);
            return flow;
        }

        // ---------- 시작 ----------

        [Test]
        public void Begin_RequestsTheAuthorizeUrlAndOpensTheBrowser()
        {
            _responses.Enqueue(Started());

            Drain(_flow.Begin("GOOGLE"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.AwaitingReturn));
            CollectionAssert.AreEqual(new[] { LoginState.Starting, LoginState.AwaitingReturn }, _states);
            CollectionAssert.AreEqual(new[] { "/api/auth/login/start" }, _sent);
            Assert.That((string)_bodies[0]["provider"], Is.EqualTo("GOOGLE"));
            Assert.That(((string)_bodies[0]["verifierHash"]).Length, Is.EqualTo(44), "Base64(SHA-256)");
            CollectionAssert.AreEqual(new[] { AuthorizeUrl }, _opened);
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Not.Null.And.Not.Empty, "브라우저에 가 있는 동안 verifier를 보관한다");
            Assert.That((string)_bodies[0]["verifierHash"], Is.Not.EqualTo(_store.Load(LoginFlow.VerifierKey)), "verifier 원문은 내보내지 않는다");
            Assert.That((string)_bodies[0]["verifierHash"], Is.EqualTo(JamkkaebiApiClient.VerifierHash(_store.Load(LoginFlow.VerifierKey))),
                "보관한 verifier의 해시를 보낸다");
        }

        /// <summary>
        /// 서버가 해시를 로그인 주소의 쿼리에 그대로 실어 되돌려 받으면 '+'가 공백으로 바뀌어 교환이 실패한다(A008).
        /// 그래서 해시에 '+'가 없는 verifier만 쓴다. 한 번에 '+'가 없을 확률이 절반쯤이라 여러 번 뽑아 본다.
        /// </summary>
        [Test]
        public void CreateVerifier_NeverYieldsAHashWithAPlus()
        {
            var verifiers = new HashSet<string>();
            for (int i = 0; i < 200; i++)
            {
                string verifier = JamkkaebiApiClient.CreateVerifier();
                string hash = JamkkaebiApiClient.VerifierHash(verifier);
                Assert.That(hash, Does.Not.Contain("+"), "쿼리에서 공백으로 바뀌는 글자");
                Assert.That(hash.Length, Is.EqualTo(44), "Base64(SHA-256)");
                verifiers.Add(verifier);
            }
            Assert.That(verifiers.Count, Is.EqualTo(200), "매번 새 난수");
        }

        [Test]
        public void Begin_RejectsAnUnknownProvider()
        {
            Assert.Throws<ArgumentException>(() => _flow.Begin("NAVER"));
            Assert.That(_flow.State, Is.EqualTo(LoginState.Idle));
        }

        [Test]
        public void Begin_WhenTheServerIsDownFailsAsUnreachableAndDoesNotRetry()
        {
            Drain(_flow.Begin("KAKAO"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.Unreachable));
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");
            Assert.That(_opened, Is.Empty);
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void Begin_BadGatewayWithoutAnEnvelopeIsUnreachable()
        {
            _responses.Enqueue(new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 502));

            Drain(_flow.Begin("GOOGLE"));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.Unreachable));
        }

        [Test]
        public void Begin_ServerRejectionKeepsTheServerMessage()
        {
            _responses.Enqueue(new ServerApiResult(false, "C001", "잠시 후 다시 시도해 주세요.", status: 400));

            Drain(_flow.Begin("GOOGLE"));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.Rejected));
            Assert.That(_flow.FailureMessage, Is.EqualTo("잠시 후 다시 시도해 주세요."));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not a url")]
        [TestCase("intent://example.invalid#Intent;end")]
        [TestCase("file:///sdcard/a.html")]
        [TestCase("jamkkaebi://auth?code=x")]
        public void Begin_DoesNotOpenAnAddressThatIsNotAWebAddress(string authorizeUrl)
        {
            _responses.Enqueue(Ok(new JObject { ["authorizeUrl"] = authorizeUrl }));

            Drain(_flow.Begin("GOOGLE"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.InvalidResponse));
            Assert.That(_opened, Is.Empty);
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void Begin_AgainWhileWaitingForTheBrowserStartsOverWithANewVerifier()
        {
            _responses.Enqueue(Started());
            Drain(_flow.Begin("GOOGLE"));
            string first = _store.Load(LoginFlow.VerifierKey);
            _responses.Enqueue(Started());

            Drain(_flow.Begin("KAKAO"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.AwaitingReturn));
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Not.EqualTo(first));
            Assert.That(_opened.Count, Is.EqualTo(2));
        }

        [Test]
        public void Begin_WhileARequestIsInFlightDoesNothing()
        {
            _held.Add("/api/auth/login/start");
            IEnumerator first = _flow.Begin("GOOGLE");
            Step(first, 5);
            Assert.That(_flow.State, Is.EqualTo(LoginState.Starting));

            Drain(_flow.Begin("KAKAO"));

            Assert.That(_sent.Count, Is.EqualTo(1));
        }

        // ---------- 돌아온 주소와 교환 ----------

        [Test]
        public void ReturnLink_ExchangesTheCodeWithTheVerifierAndCompletes()
        {
            Arrive();
            string verifier = _store.Load(LoginFlow.VerifierKey);
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(_flow.NewUser, Is.False);
            Assert.That(_sent[1], Is.EqualTo("/api/auth/exchange"));
            Assert.That((string)_bodies[1]["handoff"], Is.EqualTo("handoff-1"));
            Assert.That((string)_bodies[1]["verifier"], Is.EqualTo(verifier));
            Assert.That(_api.Authenticated, Is.True);
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null, "verifier는 한 번 쓰고 지운다");
        }

        [Test]
        public void ReturnLink_NewUserStopsAtTheNicknameStep()
        {
            Arrive();
            _responses.Enqueue(Exchanged(AccountA, "user1234", newUser: true));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            Assert.That(_flow.NewUser, Is.True);
            Assert.That(_flow.Nickname, Is.EqualTo("user1234"), "입력 칸에 먼저 넣을 이름");
        }

        // ---------- 닉네임 ----------

        /// <summary>새로 가입한 계정으로 교환까지 마쳐 닉네임 단계에 세운다.</summary>
        private void ArriveAtNickname(string nickname = "잠꾸러기")
        {
            Arrive();
            _responses.Enqueue(Exchanged(AccountA, nickname, newUser: true));
            Drain(_flow.HandleDeepLink(ReturnLink));
            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            _sent.Clear(); _bodies.Clear(); _states.Clear();
        }

        private static ServerApiResult Profile(string nickname) => Ok(new JObject { ["friendCode"] = AccountA, ["nickname"] = nickname });

        [Test]
        public void Nickname_SendsTheTrimmedNameAndCompletes()
        {
            ServerSession.Open(_api);
            ArriveAtNickname();
            _responses.Enqueue(Profile("달토끼"));

            Drain(_flow.SubmitNickname("  달토끼 "));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            CollectionAssert.AreEqual(new[] { "/api/users/me/nickname" }, _sent);
            Assert.That((string)_bodies[0]["nickname"], Is.EqualTo("달토끼"));
            Assert.That(_flow.NicknameBusy, Is.False);
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"), "닉네임의 원본은 세션의 지금 계정이다");
        }

        [Test]
        public void Nickname_KeepingTheGivenNameCompletesWithoutARequest()
        {
            ArriveAtNickname("잠꾸러기");

            Drain(_flow.SubmitNickname("잠꾸러기"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(_sent, Is.Empty);
        }

        [TestCase("가", NicknameFailure.TooShort)]
        [TestCase("   ", NicknameFailure.TooShort)]
        [TestCase(null, NicknameFailure.TooShort)]
        [TestCase("가나다라마바사아자차카", NicknameFailure.TooLong)]
        [TestCase("달<b>토끼", NicknameFailure.DisallowedCharacter)]
        [TestCase("달\n토끼", NicknameFailure.DisallowedCharacter)]
        public void Nickname_AgainstTheRulesIsNotSent(string nickname, NicknameFailure expected)
        {
            ArriveAtNickname();

            Drain(_flow.SubmitNickname(nickname));

            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(expected));
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Nickname_RejectedByTheServerShowsItsReasonAndCanBeFixed()
        {
            ArriveAtNickname();
            _responses.Enqueue(ServerApiResult.Parse(
                "{\"success\":false,\"code\":\"C001\",\"message\":\"잘못된 입력입니다.\"," +
                "\"errors\":[{\"field\":\"nickname\",\"reason\":\"사용할 수 없는 단어가 들어 있습니다.\"}]}", 400));

            Drain(_flow.SubmitNickname("나쁜말"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Rejected));
            Assert.That(_flow.NicknameFailureMessage, Is.EqualTo("사용할 수 없는 단어가 들어 있습니다."));
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");

            _responses.Enqueue(Profile("달토끼"));
            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.None));
        }

        [Test]
        public void Nickname_RejectedWithoutAFieldReasonFallsBackToTheMessage()
        {
            ArriveAtNickname();
            _responses.Enqueue(new ServerApiResult(false, "C001", "잘못된 입력입니다.", status: 400));

            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Rejected));
            Assert.That(_flow.NicknameFailureMessage, Is.EqualTo("잘못된 입력입니다."));
        }

        [Test]
        public void Nickname_WhenTheServerIsDownStaysAndDoesNotRetry()
        {
            ArriveAtNickname();

            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Unreachable));
            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(_api.Authenticated, Is.True, "로그인은 그대로다");
        }

        [Test]
        public void Nickname_WhileARequestIsInFlightIgnoresAnotherPress()
        {
            ArriveAtNickname();
            _held.Add("/api/users/me/nickname");
            IEnumerator first = _flow.SubmitNickname("달토끼");
            Step(first, 5);
            Assert.That(_flow.NicknameBusy, Is.True);

            Drain(_flow.SubmitNickname("별토끼"));

            Assert.That(_sent.Count, Is.EqualTo(1));
            _held.Clear();
            _responses.Enqueue(Profile("달토끼"));
            Drain(first);
            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
        }

        [TestCase("A003")]
        [TestCase("A005")]
        public void Nickname_WhenTheTokenWasRevokedFailsAndNeedsAFreshLogin(string code)
        {
            ArriveAtNickname();
            _responses.Enqueue(new ServerApiResult(false, code, "유효하지 않은 토큰입니다.", status: 401));

            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.SessionLost));
            Assert.That(_api.Authenticated, Is.False);
            Assert.That(_flow.NicknameBusy, Is.False);
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");
        }

        [Test]
        public void Nickname_ServerErrorStaysSignedInAndASecondPressCompletes()
        {
            ArriveAtNickname();
            _responses.Enqueue(new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 503));

            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.NicknameRequired));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Unreachable));
            Assert.That(_api.Authenticated, Is.True);
            Assert.That(_sent.Count, Is.EqualTo(1), "스스로 다시 보내지 않는다");

            _responses.Enqueue(Profile("달토끼"));
            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(_sent.Count, Is.EqualTo(2));
        }

        [Test]
        public void Nickname_OutsideTheNicknameStepDoesNothing()
        {
            Drain(_flow.SubmitNickname("달토끼"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Idle));
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void FieldReason_ReadsOnlyTheNamedField()
        {
            ServerApiResult result = ServerApiResult.Parse(
                "{\"success\":false,\"code\":\"C001\",\"message\":\"잘못된 입력입니다.\"," +
                "\"errors\":[{\"field\":\"other\",\"reason\":\"다른 칸\"},{\"field\":\"nickname\",\"reason\":\"2자 이상이어야 합니다.\"}]}", 400);

            Assert.That(result.FieldReason("nickname"), Is.EqualTo("2자 이상이어야 합니다."));
            Assert.That(result.FieldReason("missing"), Is.Null);
            Assert.That(new ServerApiResult(false, "C001", "잘못된 입력입니다.").FieldReason("nickname"), Is.Null);
        }

        [TestCase("달토끼", NicknameFailure.None, "달토끼")]
        [TestCase("  가나  ", NicknameFailure.None, "가나")]
        [TestCase("가나다라마바사아자차", NicknameFailure.None, "가나다라마바사아자차")]
        [TestCase("😀😀😀😀😀😀😀😀😀😀", NicknameFailure.None, "😀😀😀😀😀😀😀😀😀😀")]
        [TestCase("😀", NicknameFailure.TooShort, "😀")]
        [TestCase("😀😀😀😀😀😀😀😀😀😀😀", NicknameFailure.TooLong, "😀😀😀😀😀😀😀😀😀😀😀")]
        public void NicknameRule_CountsCodePointsAfterTrimming(string value, NicknameFailure expected, string normalized)
        {
            Assert.That(NicknameRule.Check(value, out string nickname), Is.EqualTo(expected));
            Assert.That(nickname, Is.EqualTo(normalized));
        }

        [Test]
        public void ReturnLink_FillsTheSessionAccountFromTheExchangeResponse()
        {
            ServerSession.Open(_api);
            Arrive();
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("도깨비지기"));
        }

        [Test]
        public void ReturnLink_AfterTheAppRestartedUsesTheStoredVerifier()
        {
            Arrive();
            string verifier = _store.Load(LoginFlow.VerifierKey);
            // 브라우저에 가 있는 동안 앱이 꺼졌다 켜졌다. 흐름은 새것이고 보관소만 남아 있다.
            _flow = NewFlow();
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That((string)_bodies[1]["verifier"], Is.EqualTo(verifier));
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void ReturnLink_WithoutAPendingLoginFailsWithoutARequest()
        {
            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.PendingLost));
            Assert.That(_sent, Is.Empty);
        }

        [TestCase("jamkkaebi://auth?error=login_failed", LoginFailure.ProviderFailed)]
        [TestCase("jamkkaebi://auth?error=invalid_login_session", LoginFailure.SessionExpired)]
        [TestCase("jamkkaebi://auth?error=something_new", LoginFailure.ProviderFailed)]
        [TestCase("jamkkaebi://auth", LoginFailure.ProviderFailed)]
        public void ErrorLink_FailsAndDropsTheVerifier(string url, LoginFailure failure)
        {
            Arrive();

            Drain(_flow.HandleDeepLink(url));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(failure));
            Assert.That(_sent.Count, Is.EqualTo(1), "교환을 보내지 않는다");
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void OtherLinks_AreIgnored()
        {
            Arrive();

            Drain(_flow.HandleDeepLink("otherapp://auth?code=x"));
            Drain(_flow.HandleDeepLink(null));

            Assert.That(_flow.State, Is.EqualTo(LoginState.AwaitingReturn));
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Not.Null);
        }

        [Test]
        public void Exchange_RejectedHandoffFailsAndNeedsAFreshStart()
        {
            Arrive();
            _responses.Enqueue(new ServerApiResult(false, "A008", "로그인 시간이 지났어요. 다시 로그인해 주세요.", status: 400));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.HandoffRejected));
            Assert.That(_flow.FailureMessage, Is.EqualTo("로그인 시간이 지났어요. 다시 로그인해 주세요."));
            Assert.That(_api.Authenticated, Is.False);
            Assert.That(_sent.Count, Is.EqualTo(2), "스스로 다시 보내지 않는다");
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void Exchange_NetworkFailureIsUnreachable()
        {
            Arrive();

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.Unreachable));
            Assert.That(_api.Authenticated, Is.False);
        }

        [Test]
        public void Exchange_ResponseWithoutTokensIsInvalid()
        {
            Arrive();
            _responses.Enqueue(Ok(new JObject { ["friendCode"] = AccountA }));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.InvalidResponse));
            Assert.That(_api.Authenticated, Is.False);
        }

        [Test]
        public void Exchange_TokenOfAnotherAccountIsDropped()
        {
            Arrive();
            JObject data = (JObject)Exchanged(AccountA, "도깨비지기", newUser: false).Data;
            data["friendCode"] = AccountB;
            _responses.Enqueue(Ok(data));

            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.AccountMismatch));
            Assert.That(_api.Authenticated, Is.False, "다른 계정의 토큰을 들고 가지 않는다");
        }

        [Test]
        public void TheSameLinkDeliveredTwice_IsHandledOnce()
        {
            Arrive();
            _responses.Enqueue(new ServerApiResult(false, "A008", "실패", status: 400));
            Drain(_flow.HandleDeepLink(ReturnLink));

            // 켜질 때의 주소와 돌아왔다는 알림이 같은 주소를 한 번씩 준다.
            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.HandoffRejected), "앞의 실패 사유를 덮지 않는다");
            Assert.That(_sent.Count, Is.EqualTo(2));
        }

        [Test]
        public void ALinkAfterCompletion_IsIgnored()
        {
            Arrive();
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));
            Drain(_flow.HandleDeepLink(ReturnLink));

            Drain(_flow.HandleDeepLink("jamkkaebi://auth?code=handoff-2"));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(_sent.Count, Is.EqualTo(2));
        }

        [Test]
        public void AfterAFailure_BeginStartsOver()
        {
            Arrive();
            Drain(_flow.HandleDeepLink("jamkkaebi://auth?error=login_failed"));
            _responses.Enqueue(Started());

            Drain(_flow.Begin("GOOGLE"));
            Assert.That(_flow.State, Is.EqualTo(LoginState.AwaitingReturn));
            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.None));
            Drain(_flow.HandleDeepLink("jamkkaebi://auth?error=login_failed"));

            Assert.That(_flow.Failure, Is.EqualTo(LoginFailure.ProviderFailed), "다시 시작한 뒤의 같은 오류 주소는 새 것으로 다룬다");
            Assert.That(_flow.State, Is.EqualTo(LoginState.Failed));
        }

        // ---------- 버리기 ----------

        [Test]
        public void Reset_DropsThePendingLoginAndItsLateResponse()
        {
            _held.Add("/api/auth/login/start");
            _responses.Enqueue(Started());
            IEnumerator begin = _flow.Begin("GOOGLE");
            Step(begin, 5);

            Assert.That(_flow.Reset(), Is.True);
            _held.Clear();
            Drain(begin);

            Assert.That(_flow.State, Is.EqualTo(LoginState.Idle));
            Assert.That(_opened, Is.Empty, "버린 시도의 응답으로 브라우저를 열지 않는다");
            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void Reset_ClearsAVerifierLeftByAnEarlierRun()
        {
            Arrive();
            _flow = NewFlow();

            Assert.That(_flow.Reset(), Is.True);

            Assert.That(_store.Load(LoginFlow.VerifierKey), Is.Null);
        }

        [Test]
        public void Reset_DuringTheExchangeIsRefused()
        {
            Arrive();
            _held.Add("/api/auth/exchange");
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));
            IEnumerator exchange = _flow.HandleDeepLink(ReturnLink);
            Step(exchange, 5);
            Assert.That(_flow.State, Is.EqualTo(LoginState.Exchanging));

            Assert.That(_flow.Reset(), Is.False);
            _held.Clear();
            Drain(exchange);

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed));
        }

        [Test]
        public void StoreFailure_DoesNotStopTheRoundTrip()
        {
            _flow = new LoginFlow(_api, new BrokenStore(), _opened.Add);
            _responses.Enqueue(Started());

            Drain(_flow.Begin("GOOGLE"));
            _responses.Enqueue(Exchanged(AccountA, "도깨비지기", newUser: false));
            Drain(_flow.HandleDeepLink(ReturnLink));

            Assert.That(_flow.State, Is.EqualTo(LoginState.Completed), "보관하지 못해도 메모리의 verifier로 이어 간다");
        }

        // ---------- 도구 ----------

        private sealed class BrokenStore : ISecretStore
        {
            public void Save(string key, string value) => throw new InvalidOperationException("저장 실패");
            public string Load(string key) => throw new InvalidOperationException("읽기 실패");
            public void Delete(string key) => throw new InvalidOperationException("지우기 실패");
        }

        /// <summary>시작 요청을 마치고 브라우저에서 돌아오기를 기다리는 상태로 만든다.</summary>
        private void Arrive()
        {
            _responses.Enqueue(Started());
            Drain(_flow.Begin("GOOGLE"));
            Assert.That(_flow.State, Is.EqualTo(LoginState.AwaitingReturn));
        }

        private static ServerApiResult Ok(JToken data = null) => new ServerApiResult(true, "OK", "성공", data, 200);
        private static ServerApiResult Started() => Ok(new JObject { ["authorizeUrl"] = AuthorizeUrl });

        private static ServerApiResult Exchanged(string friendCode, string nickname, bool newUser) => Ok(new JObject
        {
            ["accessToken"] = Token(friendCode, "access"),
            ["refreshToken"] = Token(friendCode, "refresh"),
            ["accessTokenExpiresIn"] = 1800,
            ["friendCode"] = friendCode,
            ["nickname"] = nickname,
            ["newUser"] = newUser,
        });

        /// <summary>줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다. 붙잡아 둔 경로는 풀어 줄 때까지 응답하지 않는다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            _bodies.Add(body);
            while (_held.Contains(path)) yield return null;
            completed(_responses.Count > 0
                ? _responses.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private readonly Dictionary<IEnumerator, Stack<IEnumerator>> _stacks = new Dictionary<IEnumerator, Stack<IEnumerator>>();

        /// <summary>코루틴을 정해진 걸음만큼만 돌린다. 안쪽 코루틴으로 들어간 자리를 기억해 <see cref="Drain"/>이 이어 돌린다.</summary>
        private void Step(IEnumerator routine, int steps)
        {
            if (!_stacks.TryGetValue(routine, out Stack<IEnumerator> stack))
            {
                stack = new Stack<IEnumerator>();
                stack.Push(routine);
                _stacks[routine] = stack;
            }

            for (int i = 0; i < steps && stack.Count > 0; i++)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
            }
        }

        private void Drain(IEnumerator routine)
        {
            Step(routine, 1000);
            Assert.That(_stacks[routine], Is.Empty, "요청이 끝나지 않았습니다");
            _stacks.Remove(routine);
        }

        /// <summary>테스트용 토큰. 서명은 가짜이고 payload의 subject만 뜻이 있다.</summary>
        private static string Token(string subject, string salt) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." +
            Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800,\"jti\":\"" + salt + "\"}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
