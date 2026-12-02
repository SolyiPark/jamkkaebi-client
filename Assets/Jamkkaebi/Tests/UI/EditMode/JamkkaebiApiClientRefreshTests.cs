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

        [SetUp]
        public void SetUp()
        {
            _reissues = 0; _held.Clear(); _sent.Clear(); _reissueFailure = null;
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
    }
}
