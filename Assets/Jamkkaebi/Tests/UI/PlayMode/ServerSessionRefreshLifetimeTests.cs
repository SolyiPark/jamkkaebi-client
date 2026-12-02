using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 서버 세션에 든 클라이언트의 재발급·로그인 교환이, 요청을 부른 객체가 응답 전에 꺼져도 끝까지 가는지 실제 코루틴으로 확인한다.
    /// </summary>
    /// <remarks>
    /// 서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다.
    /// 실제 서버가 토큰을 돌리는 것과 앱이 뒤로 내려가는 경우를 대신하지 않는다.
    /// </remarks>
    public sealed class ServerSessionRefreshLifetimeTests
    {
        private sealed class Caller : MonoBehaviour
        {
        }

        private readonly List<string> _sent = new List<string>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private int _reissues;
        private JamkkaebiApiClient _client;
        private GameObject _caller;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _held.Clear();
            _reissues = 0;
            _client = new JamkkaebiApiClient("http://127.0.0.1:1", "expired-access", Transport);
            _client.SetTokens("expired-access", "refresh-0");
            ServerSession.Open(_client);
            _caller = new GameObject("RefreshCaller");
        }

        [TearDown]
        public void TearDown()
        {
            if (_caller != null) Object.Destroy(_caller);
            ServerSession.Close();
        }

        /// <summary>재발급 전에 보낸 요청은 만료(A004), 뒤에 보낸 요청은 성공으로 답한다. 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            bool sentBeforeReissue = _reissues == 0;
            while (_held.Contains(path)) yield return null;

            if (path == "/api/auth/reissue" || path == "/api/auth/exchange")
            {
                _reissues++;
                completed(new ServerApiResult(true, "OK", "성공",
                    new JObject { ["accessToken"] = "access-" + _reissues, ["refreshToken"] = "refresh-" + _reissues }, 200));
                yield break;
            }

            completed(sentBeforeReissue
                ? new ServerApiResult(false, "A004", "만료된 토큰입니다.", status: 401)
                : new ServerApiResult(true, "OK", "성공", status: 200));
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            for (int i = 0; i < 300 && !condition(); i++) yield return null;
            Assert.That(condition(), Is.True, "일어나지 않았습니다: " + what);
        }

        [UnityTest]
        public IEnumerator RefreshFinishesAfterTheCallerIsDestroyed()
        {
            ServerApiResult abandoned = null;
            _held.Add("/api/auth/reissue");
            _caller.AddComponent<Caller>().StartCoroutine(_client.Send("GET", "/api/a", null, value => abandoned = value));
            yield return WaitFor(() => _sent.Contains("/api/auth/reissue"), "재발급 송신");

            // 요청을 부른 화면이 재발급 응답 전에 내려갔다.
            Object.Destroy(_caller);
            yield return null;
            _held.Remove("/api/auth/reissue");
            yield return WaitFor(() => _reissues == 1, "재발급 응답");
            yield return null;

            Assert.That(abandoned, Is.Null, "꺼진 객체의 요청은 이어지지 않는다");
            Assert.That(_client.Authenticated, Is.True);

            // 새 토큰이 들어가 있고 관문이 열려 있어, 다음 요청은 기다리지도 다시 재발급하지도 않는다.
            ServerApiResult next = null;
            var second = new GameObject("SecondCaller");
            try
            {
                second.AddComponent<Caller>().StartCoroutine(_client.Send("GET", "/api/b", null, value => next = value));
                yield return WaitFor(() => next != null, "다음 요청의 응답");
            }
            finally { Object.Destroy(second); }

            Assert.That(next.Success, Is.True, next.Code);
            Assert.That(_reissues, Is.EqualTo(1));
            Assert.That(_sent.FindAll(path => path == "/api/auth/reissue").Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ExchangeAppliesTheTokensAfterTheCallerIsDestroyed()
        {
            _client.SetTokens(null, null);
            _held.Add("/api/auth/exchange");
            _caller.AddComponent<Caller>().StartCoroutine(_client.Exchange("handoff", "verifier", _ => { }));
            yield return WaitFor(() => _sent.Contains("/api/auth/exchange"), "교환 송신");

            Object.Destroy(_caller);
            yield return null;
            _held.Remove("/api/auth/exchange");

            yield return WaitFor(() => _client.Authenticated, "교환 응답의 토큰이 들어감");
        }

        [UnityTest]
        public IEnumerator RefreshStillResendsTheRequestWhenTheCallerStays()
        {
            ServerApiResult result = null;
            _caller.AddComponent<Caller>().StartCoroutine(_client.Send("GET", "/api/a", null, value => result = value));

            yield return WaitFor(() => result != null, "요청의 응답");

            Assert.That(result.Success, Is.True, result.Code);
            CollectionAssert.AreEqual(new[] { "/api/a", "/api/auth/reissue", "/api/a" }, _sent);
        }
    }
}
