using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 도깨비를 친구에게 숨기는 창구가 숨김 여부를 읽고, 바꾸는 요청을 한 번만 보내고, 늦은 답과 실패를 가려 다루는지 확인한다.
    /// </summary>
    /// <remarks>서버는 없다. 전송을 바꿔 끼운 클라이언트가 보낸 요청을 적고, 줄 세워 둔 응답을 준다. 토큰은 테스트가 지어낸 것이다.</remarks>
    public sealed class SpiritVisibilityDeskTests
    {
        private const int Relic = 8;

        private readonly List<string> _sent = new List<string>();
        private readonly List<JObject> _bodies = new List<JObject>();
        private readonly Dictionary<string, Queue<ServerApiResult>> _responses = new Dictionary<string, Queue<ServerApiResult>>();
        // 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다. 요청이 나가 있는 사이를 흉내 낸다.
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly List<Runner> _running = new List<Runner>();
        private SpiritVisibilityDesk _desk;
        private int _changed;

        [SetUp]
        public void SetUp()
        {
            _sent.Clear();
            _bodies.Clear();
            _responses.Clear();
            _held.Clear();
            _running.Clear();
            _changed = 0;
            _desk = Desk(Client(Token("AAAA1111")));
        }

        [Test]
        public void Load_ReadsWhetherTheSpiritIsHidden()
        {
            Assert.That(_desk.Get(Relic).Known, Is.False);
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Detail(true));

            _desk.Load(Relic);
            Assert.That(_desk.Get(Relic).Loading, Is.True);
            Pump();

            CollectionAssert.AreEqual(new[] { "GET /api/relics/8" }, _sent);
            SpiritVisibility seen = _desk.Get(Relic);
            Assert.That(seen.Hidden, Is.True);
            Assert.That(seen.Loading, Is.False);
            Assert.That(seen.Failure, Is.Null);
            Assert.That(_changed, Is.EqualTo(2), "읽기 시작과 끝");
        }

        [Test]
        public void Load_WhileOneIsOutIsNotSentTwice()
        {
            _held.Add(SpiritVisibilityDesk.RelicPath(Relic));
            _desk.Load(Relic);
            _desk.Load(Relic);
            Pump();

            Assert.That(_sent.Count, Is.EqualTo(1));
        }

        [Test]
        public void Load_FailureSaysSo_AndKeepsAValueAlreadyKnown()
        {
            _desk.Load(Relic);
            Pump();
            Assert.That(_desk.Get(Relic).Known, Is.False);
            Assert.That(_desk.Get(Relic).Failure, Is.EqualTo(SpiritVisibilityDesk.LoadFailedNotice));

            // 다시 확인하면 읽힌다.
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Detail(false));
            _desk.Load(Relic);
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.False);
            Assert.That(_desk.Get(Relic).Failure, Is.Null);

            // 아는 값이 있으면 읽기 실패로 지우지 않는다.
            _desk.Load(Relic);
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.False);
            Assert.That(_desk.Get(Relic).Failure, Is.Null);
        }

        [Test]
        public void Load_AnswerWithoutTheFieldIsAFailure()
        {
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Ok(new JObject { ["relicId"] = Relic }));

            _desk.Load(Relic);
            Pump();

            Assert.That(_desk.Get(Relic).Known, Is.False);
            Assert.That(_desk.Get(Relic).Failure, Is.EqualTo(SpiritVisibilityDesk.LoadFailedNotice));
        }

        [Test]
        public void Load_WithoutSignInSendsNothing()
        {
            SpiritVisibilityDesk desk = Desk(Client(null));

            desk.Load(Relic);
            Pump();

            Assert.That(_sent, Is.Empty);
            Assert.That(desk.Get(Relic).Known, Is.False);
            Assert.That(desk.Get(Relic).Loading, Is.False);
        }

        [Test]
        public void Change_IsSentOnceAndTakesTheAnswer()
        {
            Know(false);
            Answer(SpiritVisibilityDesk.VisibilityPath(Relic), Ok(new JObject { ["relicId"] = Relic, ["hidden"] = true }));

            _desk.Change(Relic, true);
            Assert.That(_desk.Get(Relic).Changing, Is.True);
            _desk.Change(Relic, true);
            Pump();

            CollectionAssert.AreEqual(new[] { "PATCH /api/exhibition/spirits/8/visibility" }, _sent);
            Assert.That((bool)_bodies[0]["hidden"], Is.True);
            Assert.That(_desk.Get(Relic).Hidden, Is.True);
            Assert.That(_desk.Get(Relic).Changing, Is.False);

            // 이미 그 값이면 보내지 않는다.
            _desk.Change(Relic, true);
            Pump();
            Assert.That(_sent.Count, Is.EqualTo(1));
        }

        [Test]
        public void Change_BeforeTheValueIsKnownSendsNothing()
        {
            _desk.Change(Relic, true);
            Pump();

            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void Change_RejectedKeepsTheValueShowsTheReasonAndIsNotResent()
        {
            Know(false);
            Answer(SpiritVisibilityDesk.VisibilityPath(Relic), new ServerApiResult(false, "W002", "아직 완료하지 않은 유물입니다.", null, 400));

            _desk.Change(Relic, true);
            Pump();

            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(_desk.Get(Relic).Hidden, Is.False);
            Assert.That(_desk.Get(Relic).Failure, Is.EqualTo("아직 완료하지 않은 유물입니다."));
        }

        [TestCase("NETWORK_ERROR", 0)]
        [TestCase("INVALID_RESPONSE", 200)]
        [TestCase("HTTP_503", 503)]
        public void Change_ThatMayHaveReachedTheServerForgetsTheValue(string code, int status)
        {
            Know(false);
            Answer(SpiritVisibilityDesk.VisibilityPath(Relic), new ServerApiResult(false, code, "실패", null, status));

            _desk.Change(Relic, true);
            Pump();

            Assert.That(_sent.Count, Is.EqualTo(1), "다시 보내지 않는다");
            Assert.That(_desk.Get(Relic).Known, Is.False, "바뀌었는지 모르는 값을 보여 주지 않는다");
            Assert.That(_desk.Get(Relic).Failure, Is.EqualTo(SpiritVisibilityDesk.UncertainNotice));

            // 다시 확인하면 서버의 값을 읽는다.
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Detail(true));
            _desk.Load(Relic);
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.True);
            Assert.That(_desk.Get(Relic).Failure, Is.Null);
        }

        [Test]
        public void LoadSentBeforeAChange_CannotBringTheOldValueBack()
        {
            Know(false);
            // 읽기가 나가 있고, 그 답(숨기기 전의 값)이 바꾼 뒤에 온다.
            _held.Add(SpiritVisibilityDesk.RelicPath(Relic));
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Detail(false));
            _desk.Load(Relic);
            Pump();
            Answer(SpiritVisibilityDesk.VisibilityPath(Relic), Ok(new JObject { ["hidden"] = true }));

            _desk.Change(Relic, true);
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.True);

            _held.Clear();
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.True);
            Assert.That(_desk.Get(Relic).Loading, Is.False);
        }

        [Test]
        public void Reset_ForgetsTheValuesAndDropsLateAnswers()
        {
            Know(true);
            _held.Add(SpiritVisibilityDesk.VisibilityPath(Relic));
            Answer(SpiritVisibilityDesk.VisibilityPath(Relic), Ok(new JObject { ["hidden"] = false }));
            _desk.Change(Relic, false);
            Pump();

            _desk.Reset();
            Assert.That(_desk.Get(Relic).Known, Is.False);
            Assert.That(_desk.Get(Relic).Changing, Is.False);

            // 앞 계정에서 나간 요청의 답이 다음 계정의 값이 되지 않는다.
            int changed = _changed;
            _held.Clear();
            Pump();
            Assert.That(_desk.Get(Relic).Known, Is.False);
            Assert.That(_changed, Is.EqualTo(changed));
        }

        [Test]
        public void MockMode_ChangesInMemoryAndSendsNothing()
        {
            SpiritVisibilityDesk desk = Desk(null);

            desk.Load(Relic);
            Assert.That(desk.Get(Relic).Hidden, Is.False, "숨긴 적이 없으면 보이는 것이다");
            desk.Change(Relic, true);
            desk.Load(Relic);
            Pump();

            Assert.That(desk.Get(Relic).Hidden, Is.True);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void RelicIdBelowOne_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _desk.Load(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => _desk.Change(0, true));
            Assert.Throws<ArgumentNullException>(() => new SpiritVisibilityDesk(null, null));
        }

        [Test]
        public void TryFindRelicId_MapsTheCollectionIdToTheServerNumber()
        {
            Assert.That(WorkbenchRelicSeed.Instance.TryFind(Relic, out WorkbenchRelicInfo info), Is.True);

            Assert.That(SpiritVisibilityDesk.TryFindRelicId(WorkbenchRelicSeed.Instance, info.CollectionId, out int relicId), Is.True);
            Assert.That(relicId, Is.EqualTo(Relic));
            Assert.That(SpiritVisibilityDesk.TryFindRelicId(WorkbenchRelicSeed.Instance, "no-such-relic", out _), Is.False);
            Assert.That(SpiritVisibilityDesk.TryFindRelicId(WorkbenchRelicSeed.Instance, null, out _), Is.False);
        }

        // ---------- 서버 없는 서버 모드 ----------

        /// <summary>숨김 여부를 한 번 읽어 아는 상태로 만들고, 보낸 요청 기록을 비운다.</summary>
        private void Know(bool hidden)
        {
            Answer(SpiritVisibilityDesk.RelicPath(Relic), Detail(hidden));
            _desk.Load(Relic);
            Pump();
            Assert.That(_desk.Get(Relic).Hidden, Is.EqualTo(hidden));
            _sent.Clear();
            _bodies.Clear();
        }

        private SpiritVisibilityDesk Desk(JamkkaebiApiClient client)
        {
            var desk = new SpiritVisibilityDesk(client, routine => _running.Add(new Runner(routine)));
            desk.Changed += () => _changed++;
            return desk;
        }

        private JamkkaebiApiClient Client(string token) => new JamkkaebiApiClient("https://example.invalid", token, Transport);

        private void Answer(string path, ServerApiResult result)
        {
            if (!_responses.TryGetValue(path, out Queue<ServerApiResult> queue)) _responses[path] = queue = new Queue<ServerApiResult>();
            queue.Enqueue(result);
        }

        /// <summary>경로마다 줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다. 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(method + " " + path);
            _bodies.Add(body);
            while (_held.Contains(path)) yield return null;
            completed(_responses.TryGetValue(path, out Queue<ServerApiResult> queue) && queue.Count > 0
                ? queue.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        /// <summary>돌고 있는 요청을 붙잡힌 곳까지 민다.</summary>
        private void Pump()
        {
            for (int i = 0; i < _running.Count; i++) _running[i].Step(20);
        }

        private static ServerApiResult Ok(JToken data) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static ServerApiResult Detail(bool hidden) => Ok(new JObject { ["relicId"] = Relic, ["hidden"] = hidden });

        /// <summary>코루틴을 프레임 없이 한 걸음씩 민다.</summary>
        private sealed class Runner
        {
            private readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();

            public Runner(IEnumerator routine) => _stack.Push(routine);

            public void Step(int steps)
            {
                for (int i = 0; i < steps && _stack.Count > 0; i++)
                {
                    IEnumerator top = _stack.Peek();
                    if (!top.MoveNext()) _stack.Pop();
                    else if (top.Current is IEnumerator inner) _stack.Push(inner);
                }
            }
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
