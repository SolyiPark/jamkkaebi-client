using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// access 토큰이 만료됐을 때의 갱신(A004 → 재발급 → 다시 보내기)을 전송 경계를 바꿔 끼워 검사합니다.
    /// 여러 요청이 같은 옛 토큰으로 동시에 나갔을 때 재발급이 한 번만 일어나는지가 핵심입니다.
    /// 실제 HTTP가 아니므로 서버 검증이 아닙니다.
    /// </summary>
    public sealed class JamkkaebiApiClientRefreshTests
    {
        /// <summary>코루틴을 한 걸음씩 돌린다. 두 요청의 순서를 테스트가 정하기 위해서다.</summary>
        private sealed class Stepper
        {
            private readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
            public Stepper(IEnumerator routine) { _stack.Push(routine); }
            public bool Done => _stack.Count == 0;

            public void Step()
            {
                if (Done) return;
                IEnumerator top = _stack.Peek();
                if (!top.MoveNext()) { _stack.Pop(); return; }
                if (top.Current is IEnumerator inner) _stack.Push(inner);
            }

            public void RunUntil(Func<bool> condition, string what)
            {
                for (int i = 0; i < 1000 && !condition(); i++) Step();
                Assert.IsTrue(condition(), "일어나지 않았습니다: " + what);
            }

            public void Finish() => RunUntil(() => Done, "요청 완료");
        }

        private int _reissues;
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly List<string> _sent = new List<string>();
        private string _reissueFailure;
        private bool _offline;

        [SetUp]
        public void SetUp()
        {
            _reissues = 0; _held.Clear(); _sent.Clear(); _reissueFailure = null; _offline = false;
        }

        private static ServerApiResult Ok(JToken data = null) => new ServerApiResult(true, "OK", "성공", data, 200);
        private static ServerApiResult Expired() => new ServerApiResult(false, "A004", "만료된 토큰입니다.", status: 401);

        /// <summary>
        /// 서버 흉내. 재발급이 끝나기 전에 보낸 요청은 옛 토큰으로 나간 것이라 A004를,
        /// 재발급 뒤에 보낸 요청은 OK를 받는다. 붙잡아 둔 경로는 풀어 줄 때까지 응답하지 않는다.
        /// </summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            bool sentBeforeReissue = _reissues == 0;
            while (_held.Contains(path)) yield return null;

            if (_offline) { completed(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요.")); yield break; }
            if (path == "/api/auth/exchange")
            {
                completed(Ok(new JObject { ["accessToken"] = "login-access", ["refreshToken"] = "login-refresh" }));
                yield break;
            }
            if (path == "/api/auth/reissue")
            {
                if (_reissueFailure != null) { completed(new ServerApiResult(false, _reissueFailure, "실패", status: 401)); yield break; }
                _reissues++;
                completed(Ok(new JObject { ["accessToken"] = "access-" + _reissues, ["refreshToken"] = "refresh-" + _reissues }));
                yield break;
            }
            completed(sentBeforeReissue ? Expired() : Ok());
        }

        private JamkkaebiApiClient ExpiredClient()
        {
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", "expired-access", Transport);
            client.SetTokens("expired-access", "refresh-0");
            return client;
        }

        /// <summary>요청 하나가 만료를 만나면 재발급을 한 번 하고 같은 요청을 다시 보내 성공하는지 검사합니다.</summary>
        [Test]
        public void ExpiredToken_RefreshesOnceAndResends()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult result = null;
            new Stepper(client.Send("GET", "/api/a", null, value => result = value)).Finish();

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, _reissues);
            CollectionAssert.AreEqual(new[] { "/api/a", "/api/auth/reissue", "/api/a" }, _sent);
        }

        /// <summary>
        /// 옛 토큰으로 함께 나간 요청의 A004가 다른 요청의 재발급이 끝난 뒤에 도착하면,
        /// 다시 재발급하지 않고 새 토큰으로 한 번 더 보내는지 검사합니다(셸 시작 때 작업대·친구·홈 조회가 겹치는 경우).
        /// </summary>
        [Test]
        public void LateExpiryAfterRefreshCompleted_ResendsWithoutSecondRefresh()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult first = null, late = null;

            // 늦게 응답할 요청을 먼저 내보내고 붙잡아 둔다.
            _held.Add("/api/b");
            var lateRequest = new Stepper(client.Send("GET", "/api/b", null, value => late = value));
            lateRequest.RunUntil(() => _sent.Contains("/api/b"), "늦은 요청 송신");

            // 다른 요청이 만료를 만나 재발급까지 끝낸다.
            new Stepper(client.Send("GET", "/api/a", null, value => first = value)).Finish();
            Assert.IsTrue(first.Success);
            Assert.AreEqual(1, _reissues);

            // 이제 늦은 요청의 A004가 도착한다.
            _held.Remove("/api/b");
            lateRequest.Finish();

            Assert.IsTrue(late.Success, late.Code);
            Assert.AreEqual(1, _reissues, "이미 갱신된 토큰을 다시 갱신하면 안 된다");
            Assert.AreEqual(2, _sent.FindAll(path => path == "/api/b").Count, "새 토큰으로 한 번 더 보낸다");
            Assert.IsTrue(client.Authenticated);
        }

        /// <summary>재발급이 진행 중일 때 A004를 받은 요청은 그 재발급을 함께 기다렸다가 다시 보내는지 검사합니다(기존 동작).</summary>
        [Test]
        public void ExpiryWhileRefreshing_SharesTheRefresh()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult first = null, second = null;

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => first = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");

            var waiter = new Stepper(client.Send("GET", "/api/b", null, value => second = value));
            for (int i = 0; i < 20; i++) waiter.Step();
            Assert.IsNull(second, "재발급이 끝날 때까지 기다린다");

            _held.Remove("/api/auth/reissue");
            owner.Finish();
            waiter.Finish();

            Assert.IsTrue(first.Success);
            Assert.IsTrue(second.Success, second.Code);
            Assert.AreEqual(1, _reissues);
        }

        /// <summary>
        /// 결과에 붙는 시각 표시가 요청 전체의 시작이 아니라 그 응답을 낳은 전송의 것인지 검사합니다.
        /// 재발급을 기다리는 동안 앱이 뒤로 내려갔다 와도, 돌아온 뒤에 다시 보낸 요청의 응답은 게임 시계가 받아야 합니다.
        /// </summary>
        [Test]
        public void SentMark_BelongsToTheResendAfterRefresh()
        {
            DateTime device = new DateTime(2026, 11, 30, 13, 0, 0, DateTimeKind.Utc);
            TimeSpan uptime = TimeSpan.FromSeconds(100);
            var clock = new Jamkkaebi.Scripts.Gameplay.Data.GameClock(() => device, () => uptime);
            JamkkaebiApiClient client = ExpiredClient();
            client.MarkSend = clock.MarkRequest;
            ServerApiResult result = null;

            _held.Add("/api/auth/reissue");
            var request = new Stepper(client.Send("GET", "/api/a", null, value => result = value));
            request.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");

            // 재발급을 기다리는 사이 앱이 여덟 시간 뒤에 있었다.
            clock.Suspend();
            device = device.AddHours(8);
            clock.Resume();
            uptime += TimeSpan.FromSeconds(1);
            device = device.AddSeconds(1);

            _held.Remove("/api/auth/reissue");
            request.Finish();

            Assert.IsTrue(result.Success, result.Code);
            Assert.IsTrue(result.Sent.HasValue);
            Assert.IsTrue(clock.Sync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 1, 6, 0, 1), null, result.Sent),
                "돌아온 뒤에 다시 보낸 요청의 응답은 새 응답이다");
        }

        /// <summary>표시를 찍는 함수를 넣지 않았으면 결과에 표시가 없는지 검사합니다(게임 시계는 그런 응답을 그대로 믿습니다).</summary>
        [Test]
        public void SentMark_IsAbsentWithoutAMarker()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult result = null;
            new Stepper(client.Send("GET", "/api/a", null, value => result = value)).Finish();

            Assert.IsTrue(result.Success);
            Assert.IsFalse(result.Sent.HasValue);
        }

        /// <summary>재발급이 A005로 거절되면 토큰을 지우고 그 실패를 돌려주는지 검사합니다.</summary>
        [Test]
        public void RefreshRejected_ClearsTokens()
        {
            JamkkaebiApiClient client = ExpiredClient();
            _reissueFailure = "A005";
            ServerApiResult result = null;
            new Stepper(client.Send("GET", "/api/a", null, value => result = value)).Finish();

            Assert.IsFalse(result.Success);
            Assert.AreEqual("A005", result.Code);
            Assert.IsFalse(client.Authenticated);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/a").Count, "거절된 뒤에는 다시 보내지 않는다");
        }

        // ---------- 토큰 관문: 재발급과 로그인 교환은 한 번에 하나만 ----------

        /// <summary>재발급이 연결 실패로 끝나면, 그것을 기다리던 요청이 같은 refresh 토큰으로 재발급을 또 보내지 않는지 검사합니다.</summary>
        [Test]
        public void WaiterAfterAFailedRefresh_DoesNotReissueAgain()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult first = null, second = null;

            _held.Add("/api/auth/reissue");
            _reissueFailure = "NETWORK_ERROR";
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => first = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            var waiter = new Stepper(client.Send("GET", "/api/b", null, value => second = value));
            for (int i = 0; i < 20; i++) waiter.Step();

            _held.Remove("/api/auth/reissue");
            owner.Finish();
            waiter.Finish();

            Assert.AreEqual("NETWORK_ERROR", first.Code);
            Assert.AreEqual("NETWORK_ERROR", second.Code);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/auth/reissue").Count, "같은 refresh 토큰을 두 번 보내면 서버가 탈취로 본다");
            Assert.IsTrue(client.Authenticated, "연결 실패로는 토큰을 지우지 않는다");
        }

        /// <summary>명시적 재발급(앱을 켤 때 잇기)이 새 토큰을 넣고, 결과에 토큰을 싣지 않는지 검사합니다.</summary>
        [Test]
        public void Reissue_RenewsTheTokensOnce()
        {
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", null, Transport);
            client.SetTokens(null, "refresh-0");
            ServerApiResult result = null;

            new Stepper(client.Reissue(value => result = value)).Finish();

            Assert.IsTrue(result.Success, result.Code);
            Assert.IsNull(result.Data, "결과에 토큰을 싣지 않는다");
            Assert.IsTrue(client.Authenticated);
            CollectionAssert.AreEqual(new[] { "/api/auth/reissue" }, _sent);
        }

        /// <summary>refresh 토큰이 없으면 재발급을 보내지 않고 로그인이 필요하다고 답하는지 검사합니다.</summary>
        [Test]
        public void Reissue_WithoutARefreshTokenSendsNothing()
        {
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", null, Transport);
            ServerApiResult result = null;

            new Stepper(client.Reissue(value => result = value)).Finish();

            Assert.AreEqual("AUTH_REQUIRED", result.Code);
            Assert.IsEmpty(_sent);
        }

        /// <summary>명시적 재발급과 만료로 인한 자동 재발급이 겹쳐도 재발급 요청이 한 번만 나가는지 검사합니다.</summary>
        [Test]
        public void Reissue_WhileAnAutomaticRefreshIsInFlightSharesIt()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult request = null, explicitResult = null;

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => request = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            var reissue = new Stepper(client.Reissue(value => explicitResult = value));
            for (int i = 0; i < 20; i++) reissue.Step();
            Assert.IsNull(explicitResult, "진행 중인 재발급을 기다린다");

            _held.Remove("/api/auth/reissue");
            owner.Finish();
            reissue.Finish();

            Assert.IsTrue(request.Success);
            Assert.IsTrue(explicitResult.Success, explicitResult.Code);
            Assert.AreEqual(1, _reissues);
        }

        /// <summary>재발급 응답을 기다리는 사이 로그아웃으로 토큰이 지워졌으면, 늦게 온 응답의 토큰을 넣지 않는지 검사합니다.</summary>
        [Test]
        public void RefreshResponseAfterTokensWereCleared_IsNotApplied()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult result = null;

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => result = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");

            client.SetTokens(null, null);
            _held.Remove("/api/auth/reissue");
            owner.Finish();

            Assert.IsFalse(client.Authenticated, "로그아웃한 뒤에 온 재발급 응답으로 다시 로그인되면 안 된다");
            Assert.IsFalse(result.Success);
            Assert.AreEqual("AUTH_SESSION_CHANGED", result.Code);
        }

        /// <summary>
        /// 재발급이 성공한 직후, 기다리던 요청이 이어지기 전에 토큰이 지워지면 그 요청이 토큰이 든 재발급 응답을 결과로 받지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void TokensClearedRightAfterARefresh_DoNotLeakTheRefreshResponse()
        {
            JamkkaebiApiClient client = ExpiredClient();
            Stepper detached = null;
            client.RunDetached = routine => { detached = new Stepper(routine); detached.Step(); return true; };
            ServerApiResult result = null, explicitResult = null;

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => result = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            var reissue = new Stepper(client.Reissue(value => explicitResult = value));
            for (int i = 0; i < 5; i++) reissue.Step();
            _held.Remove("/api/auth/reissue");
            detached.Finish();
            Assert.IsTrue(client.Authenticated);

            // 기다리던 쪽이 이어지기 전에 로그아웃됐다.
            client.SetTokens(null, null);
            owner.Finish();
            reissue.Finish();

            Assert.IsFalse(result.Success);
            Assert.AreEqual("AUTH_SESSION_CHANGED", result.Code);
            Assert.IsNull(result.Data);
            Assert.IsFalse(explicitResult.Success);
            Assert.IsNull(explicitResult.Data);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/a").Count, "토큰 없이 다시 보내지 않는다");
        }

        /// <summary>
        /// 두 요청이 재발급이 필요하다고 각자 판단한 뒤 관문에 차례로 들어가도, 뒤의 것이 관문 안에서 다시 확인해
        /// 앞의 재발급이 실패했으면 같은 refresh 토큰을 또 보내지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void SecondCallerDecidedBeforeTheGate_DoesNotReissueAfterTheFirstFailed()
        {
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", null, Transport);
            client.SetTokens(null, "refresh-0");
            _reissueFailure = "NETWORK_ERROR";
            _held.Add("/api/auth/reissue");
            ServerApiResult first = null, second = null;

            // 둘 다 관문이 비어 있을 때 재발급을 결정하고, 아직 관문에 들어가지 않았다.
            var a = new Stepper(client.Reissue(value => first = value));
            var b = new Stepper(client.Reissue(value => second = value));
            a.Step(); a.Step();
            b.Step(); b.Step();
            a.RunUntil(() => _sent.Contains("/api/auth/reissue"), "첫 재발급 송신");
            for (int i = 0; i < 10; i++) b.Step();

            _held.Remove("/api/auth/reissue");
            a.Finish();
            b.Finish();

            Assert.AreEqual("NETWORK_ERROR", first.Code);
            Assert.AreEqual("NETWORK_ERROR", second.Code);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/auth/reissue").Count);
        }

        /// <summary>교환 응답의 친구 코드가 그 응답에 든 토큰의 계정과 다르면 토큰을 넣지 않는지 검사합니다.</summary>
        [Test]
        public void Exchange_ResponseForAnotherAccountIsNotApplied()
        {
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", null, (method, path, body, authenticated, completed) =>
            {
                completed(Ok(new JObject
                {
                    ["accessToken"] = Jwt("AAAA1111"), ["refreshToken"] = Jwt("AAAA1111"), ["friendCode"] = "BBBB2222",
                }));
                return System.Linq.Enumerable.Empty<object>().GetEnumerator();
            });
            ServerApiResult result = null;

            new Stepper(client.Exchange("handoff", "verifier", value => result = value)).Finish();

            Assert.AreEqual("AUTH_ACCOUNT_MISMATCH", result.Code);
            Assert.IsNull(result.Data);
            Assert.IsFalse(client.Authenticated);
        }

        private static string Jwt(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\"}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>
        /// 재발급이 연결 실패로 이미 끝난 뒤에, 그 전에 같은 옛 토큰으로 나갔던 요청의 만료 응답이 늦게 도착해도
        /// 같은 refresh 토큰으로 재발급을 또 보내지 않는지 검사합니다. 실패 뒤에 새로 보낸 요청은 다시 해 볼 수 있습니다.
        /// </summary>
        [Test]
        public void LateExpiryAfterAFailedRefresh_DoesNotReissueAgain()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult first = null, late = null, fresh = null;
            _reissueFailure = "NETWORK_ERROR";

            _held.Add("/api/b");
            var lateRequest = new Stepper(client.Send("GET", "/api/b", null, value => late = value));
            lateRequest.RunUntil(() => _sent.Contains("/api/b"), "늦은 요청 송신");
            new Stepper(client.Send("GET", "/api/a", null, value => first = value)).Finish();
            Assert.AreEqual("NETWORK_ERROR", first.Code);

            _held.Remove("/api/b");
            lateRequest.Finish();

            Assert.AreEqual("NETWORK_ERROR", late.Code);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/auth/reissue").Count, "응답만 잃은 재발급일 수 있어 같은 토큰을 다시 보내지 않는다");
            Assert.IsTrue(client.Authenticated);

            _reissueFailure = null;
            new Stepper(client.Send("GET", "/api/c", null, value => fresh = value)).Finish();

            Assert.IsTrue(fresh.Success, fresh.Code);
            Assert.AreEqual(2, _sent.FindAll(path => path == "/api/auth/reissue").Count, "실패 뒤에 새로 보낸 요청은 재발급을 다시 해 본다");
        }

        /// <summary>
        /// 앞 계정의 요청이 응답을 기다리는 사이 다른 계정으로 로그인했으면, 그 요청의 만료 응답으로
        /// 요청을 새 계정의 토큰으로 다시 보내지도, 새 계정의 토큰을 지우지도 않는지 검사합니다.
        /// </summary>
        [Test]
        public void RequestFromAnEarlierLogin_IsNotResentWithTheNewAccountsToken()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult late = null, exchanged = null;

            _held.Add("/api/b");
            var lateRequest = new Stepper(client.Send("PUT", "/api/b", null, value => late = value));
            lateRequest.RunUntil(() => _sent.Contains("/api/b"), "앞 계정의 요청 송신");
            new Stepper(client.Exchange("handoff", "verifier", value => exchanged = value)).Finish();
            Assert.IsTrue(exchanged.Success);

            _held.Remove("/api/b");
            lateRequest.Finish();

            Assert.IsFalse(late.Success);
            Assert.AreEqual("AUTH_SESSION_CHANGED", late.Code);
            Assert.AreEqual(1, _sent.FindAll(path => path == "/api/b").Count, "다른 계정의 토큰으로 다시 보내지 않는다");
            Assert.AreEqual(0, _reissues, "새 세션의 refresh 토큰으로 재발급하지 않는다");
            Assert.IsTrue(client.Authenticated, "앞 세션의 거절로 새 세션의 토큰을 지우지 않는다");
        }

        /// <summary>
        /// 재발급이 끝나기를 기다리던 로그인 교환이, 부른 코루틴이 그사이 멈춰도 재발급 뒤에 나가 토큰을 넣는지 검사합니다.
        /// (LoginFlow는 교환을 부르기 전에 verifier를 지우므로, 여기서 잃으면 다시 보낼 수 없습니다.)
        /// </summary>
        [Test]
        public void QueuedExchange_StillRunsAfterItsCallerStops()
        {
            JamkkaebiApiClient client = ExpiredClient();
            var detached = new List<Stepper>();
            client.RunDetached = routine => { var stepper = new Stepper(routine); detached.Add(stepper); stepper.Step(); return true; };

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, _ => { }));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            var exchange = new Stepper(client.Exchange("handoff", "verifier", _ => { }));
            for (int i = 0; i < 5; i++) exchange.Step();
            Assert.IsFalse(_sent.Contains("/api/auth/exchange"));

            // 교환을 부른 화면이 꺼졌다. exchange는 더 돌지 않는다.
            _held.Remove("/api/auth/reissue");
            foreach (Stepper stepper in detached) stepper.Finish();

            Assert.IsTrue(_sent.Contains("/api/auth/exchange"), "기다리던 교환이 나간다");
            ServerApiResult next = null;
            new Stepper(client.Send("GET", "/api/b", null, value => next = value)).Finish();
            Assert.IsTrue(next.Success, next.Code);
        }

        /// <summary>
        /// 요청의 응답을 기다리는 사이 로그인 세션이 바뀌었으면, 성공 응답이라도 앞 세션의 것이므로 내주지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void ResponseFromAnEarlierLogin_IsNotDelivered()
        {
            JamkkaebiApiClient client = ExpiredClient();
            new Stepper(client.Send("GET", "/api/a", null, _ => { })).Finish();
            ServerApiResult late = null;

            _held.Add("/api/b");
            var request = new Stepper(client.Send("GET", "/api/b", null, value => late = value));
            request.RunUntil(() => _sent.Contains("/api/b"), "앞 계정의 요청 송신");
            client.SetTokens("other-access", "other-refresh");
            _held.Remove("/api/b");
            request.Finish();

            Assert.IsFalse(late.Success);
            Assert.AreEqual("AUTH_SESSION_CHANGED", late.Code);
            Assert.IsNull(late.Data);
            Assert.IsTrue(client.Authenticated);
        }

        /// <summary>로그인 교환이 진행 중인 재발급이 끝난 뒤에 나가는지 검사합니다(둘이 같은 관문을 지난다).</summary>
        [Test]
        public void Exchange_WaitsForARefreshInFlight()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult request = null, exchanged = null;

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, value => request = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            var exchange = new Stepper(client.Exchange("handoff", "verifier", value => exchanged = value));
            for (int i = 0; i < 20; i++) exchange.Step();
            Assert.IsFalse(_sent.Contains("/api/auth/exchange"), "재발급이 끝나기 전에는 교환을 보내지 않는다");

            _held.Remove("/api/auth/reissue");
            owner.Finish();
            exchange.Finish();

            Assert.IsTrue(exchanged.Success, exchanged.Code);
            Assert.AreEqual(1, _reissues);
            Assert.Less(_sent.IndexOf("/api/auth/reissue"), _sent.IndexOf("/api/auth/exchange"));
        }

        /// <summary>
        /// 맡길 곳이 있으면 재발급을 거기서 돌리는지, 그래서 요청을 부른 코루틴이 응답 전에 멈춰도
        /// 재발급이 끝나 새 토큰이 들어가고 다음 요청이 기다리지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void DetachedRefresh_FinishesEvenIfTheCallerStops()
        {
            JamkkaebiApiClient client = ExpiredClient();
            Stepper detached = null;
            client.RunDetached = routine => { detached = new Stepper(routine); detached.Step(); return true; };

            _held.Add("/api/auth/reissue");
            var owner = new Stepper(client.Send("GET", "/api/a", null, _ => { }));
            owner.RunUntil(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");
            Assert.IsNotNull(detached, "재발급을 맡겼다");

            // 요청을 부른 화면이 꺼졌다. owner는 더 돌지 않는다. 맡은 쪽만 계속 돈다.
            _held.Remove("/api/auth/reissue");
            detached.Finish();

            Assert.AreEqual(1, _reissues);
            ServerApiResult next = null;
            new Stepper(client.Send("GET", "/api/b", null, value => next = value)).Finish();
            Assert.IsTrue(next.Success, next.Code);
            Assert.AreEqual(1, _reissues, "새 토큰이 들어가 있어 다시 재발급하지 않는다");
        }

        /// <summary>맡길 곳이 받지 않으면(앱이 끝나는 중) 부른 코루틴 안에서 재발급을 돌리는지 검사합니다.</summary>
        [Test]
        public void DetachedRunnerThatDeclines_FallsBackToTheCaller()
        {
            JamkkaebiApiClient client = ExpiredClient();
            client.RunDetached = _ => false;
            ServerApiResult result = null;

            new Stepper(client.Send("GET", "/api/a", null, value => result = value)).Finish();

            Assert.IsTrue(result.Success, result.Code);
            Assert.AreEqual(1, _reissues);
        }

        // ---------- 로그아웃 ----------

        /// <summary>로그아웃이 서버에 알린 뒤 토큰을 지우는지, access 토큰이 만료됐으면 재발급을 거쳐 알리는지 검사합니다.</summary>
        [Test]
        public void SignOut_TellsTheServerAndClearsTheTokens()
        {
            JamkkaebiApiClient client = ExpiredClient();
            int changes = 0;
            ServerApiResult result = null;
            bool clearedBeforeCompleted = false;

            new Stepper(client.SignOut(value => { result = value; clearedBeforeCompleted = !client.Authenticated; })).Finish();
            client.TokensChanged += () => changes++;

            Assert.IsTrue(result.Success, result.Code);
            Assert.IsTrue(clearedBeforeCompleted, "답을 알릴 때는 토큰이 지워진 뒤다");
            Assert.IsFalse(client.Authenticated);
            Assert.IsNull(client.AccountSubject);
            CollectionAssert.AreEqual(new[] { "/api/auth/logout", "/api/auth/reissue", "/api/auth/logout" }, _sent);

            // 지워진 뒤에는 재발급도 나가지 않는다(refresh 토큰도 지워졌다).
            ServerApiResult reissue = null;
            new Stepper(client.Reissue(value => reissue = value)).Finish();
            Assert.AreEqual("AUTH_REQUIRED", reissue.Code);
            Assert.AreEqual(0, changes);
        }

        /// <summary>서버에 닿지 못해도 기기의 토큰은 지우는지 검사합니다.</summary>
        [Test]
        public void SignOut_ClearsTheTokensEvenWhenTheServerCannotBeReached()
        {
            JamkkaebiApiClient client = ExpiredClient();
            int changes = 0;
            client.TokensChanged += () => changes++;
            _offline = true;
            ServerApiResult result = null;

            new Stepper(client.SignOut(value => result = value)).Finish();

            Assert.IsFalse(result.Success);
            Assert.AreEqual("NETWORK_ERROR", result.Code);
            Assert.IsFalse(client.Authenticated);
            Assert.AreEqual(1, changes, "토큰이 바뀌었다고 한 번 알린다");
            CollectionAssert.AreEqual(new[] { "/api/auth/logout" }, _sent);
        }

        /// <summary>토큰이 없으면 서버에 보내지 않고 끝나는지 검사합니다.</summary>
        [Test]
        public void SignOut_WithoutTokensSendsNothing()
        {
            JamkkaebiApiClient client = ExpiredClient();
            client.SetTokens(null, null);
            ServerApiResult result = null;

            new Stepper(client.SignOut(value => result = value)).Finish();

            Assert.AreEqual("AUTH_REQUIRED", result.Code);
            Assert.IsEmpty(_sent);
        }

        /// <summary>로그아웃 응답을 기다리는 사이 다른 로그인으로 바뀌었으면 새 로그인의 토큰을 지우지 않는지 검사합니다.</summary>
        [Test]
        public void SignOut_LeavesALoginThatStartedMeanwhile()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult result = null;

            _held.Add("/api/auth/logout");
            var owner = new Stepper(client.SignOut(value => result = value));
            owner.RunUntil(() => _sent.Contains("/api/auth/logout"), "로그아웃 송신");

            client.SetTokens("next-access", "next-refresh");
            _held.Remove("/api/auth/logout");
            owner.Finish();

            Assert.IsTrue(client.Authenticated, "새 로그인의 토큰은 앞 로그인의 로그아웃이 지우지 않는다");
            Assert.AreEqual("AUTH_SESSION_CHANGED", result.Code);
            CollectionAssert.DoesNotContain(_sent, "/api/auth/reissue");
        }

        /// <summary>
        /// 로그인 교환이 진행 중일 때 부른 로그아웃은 교환이 끝나기를 기다리고, 그사이 새 로그인이 됐으면 서버에 보내지 않는지 검사합니다.
        /// 서버의 로그아웃은 그 계정의 refresh 토큰을 모두 폐기하므로, 보내면 방금 받은 토큰도 못 쓰게 된다.
        /// </summary>
        [Test]
        public void SignOut_WaitsForAnExchangeAndIsNotSentAfterANewLogin()
        {
            JamkkaebiApiClient client = ExpiredClient();
            ServerApiResult result = null;

            _held.Add("/api/auth/exchange");
            var exchange = new Stepper(client.Exchange("handoff", "verifier", _ => { }));
            exchange.RunUntil(() => _sent.Contains("/api/auth/exchange"), "교환 송신");

            var signOut = new Stepper(client.SignOut(value => result = value));
            for (int i = 0; i < 20; i++) signOut.Step();
            CollectionAssert.DoesNotContain(_sent, "/api/auth/logout", "교환이 끝나기 전에는 나가지 않는다");

            _held.Remove("/api/auth/exchange");
            exchange.Finish();
            signOut.Finish();

            Assert.AreEqual("AUTH_SESSION_CHANGED", result.Code);
            Assert.IsTrue(client.Authenticated, "새 로그인의 토큰은 그대로다");
            CollectionAssert.DoesNotContain(_sent, "/api/auth/logout");
        }

        /// <summary>로그아웃이 관문 안에서 재발급에 실패하면 그 실패를 답으로 주고 토큰을 지우는지 검사합니다.</summary>
        [Test]
        public void SignOut_WhenTheReissueFailsStillClearsTheTokens()
        {
            JamkkaebiApiClient client = ExpiredClient();
            _reissueFailure = "A005";
            ServerApiResult result = null;

            new Stepper(client.SignOut(value => result = value)).Finish();

            Assert.AreEqual("A005", result.Code);
            Assert.IsFalse(client.Authenticated);
            CollectionAssert.AreEqual(new[] { "/api/auth/logout", "/api/auth/reissue" }, _sent);
        }

        /// <summary>로그아웃을 부른 화면이 응답 전에 꺼져도, 맡은 쪽에서 끝까지 가 토큰이 지워지는지 검사합니다.</summary>
        [Test]
        public void DetachedSignOut_ClearsTheTokensEvenIfTheCallerStops()
        {
            JamkkaebiApiClient client = ExpiredClient();
            var detached = new List<Stepper>();
            client.RunDetached = routine => { var stepper = new Stepper(routine); detached.Add(stepper); stepper.Step(); return true; };

            _held.Add("/api/auth/logout");
            var owner = new Stepper(client.SignOut(_ => Assert.Fail("꺼진 화면에는 알리지 않는다")));
            owner.RunUntil(() => detached.Count == 1, "로그아웃을 맡김");

            // 부른 화면이 꺼졌다. owner는 더 돌지 않는다. 맡은 쪽만 계속 돈다.
            void StepDetached(Func<bool> until)
            {
                for (int i = 0; i < 1000 && !until(); i++)
                    foreach (Stepper stepper in detached.ToArray()) stepper.Step();
            }
            StepDetached(() => _sent.Contains("/api/auth/logout"));
            Assert.IsTrue(client.Authenticated, "응답 전에는 지우지 않는다");
            _held.Remove("/api/auth/logout");
            StepDetached(() => !client.Authenticated);

            Assert.IsFalse(client.Authenticated);
        }
    }
}
