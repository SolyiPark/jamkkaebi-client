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
    /// 로그인한 뒤 닉네임과 프로필 도깨비를 바꾸는 흐름(<see cref="ProfileEditFlow"/>)과, 그 응답을 서버 세션에 넣는 규칙
    /// (<see cref="ServerSession.ChangeProfile"/>)을 검사합니다.
    /// 전송 경계를 바꿔 끼운 클라이언트와 테스트가 지어낸 토큰을 씁니다. 실제 HTTP가 아니므로 서버 검증이 아닙니다.
    /// </summary>
    public sealed class ProfileEditFlowTests
    {
        private const string AccountA = "AAAA1111";
        private const string AccountB = "BBBB2222";
        private const string ProfilePath = "/api/users/me";

        private readonly List<string> _sent = new List<string>();
        private readonly List<JObject> _bodies = new List<JObject>();
        private readonly Dictionary<string, Queue<ServerApiResult>> _responses = new Dictionary<string, Queue<ServerApiResult>>();
        // 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다. 요청이 나가 있는 사이를 흉내 낸다.
        private readonly HashSet<string> _held = new HashSet<string>();
        private JamkkaebiApiClient _client;
        private ProfileEditFlow _flow;
        private int _saved;
        private int _stale;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _bodies.Clear();
            _responses.Clear();
            _held.Clear();
            _saved = 0;
            _stale = 0;
            _flow = new ProfileEditFlow();
            _client = new JamkkaebiApiClient("https://example.invalid", Token(AccountA), Transport);
            _client.SetTokens(Token(AccountA), "refresh-0");
            ServerSession.Open(_client);
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 2, 30));
            ServerSession.ProfileStale += CountStale;
        }

        [TearDown]
        public void TearDown()
        {
            ServerSession.ProfileStale -= CountStale;
            ServerSession.Close();
        }

        private void CountStale() => _stale++;

        // ---------- 닉네임 ----------

        [Test]
        public void Nickname_IsSentOnceTrimmedAndTheSessionTakesTheAnswer()
        {
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));

            Drain(_flow.SubmitNickname("  별토끼 ", () => _saved++));

            Assert.That(_sent, Is.EqualTo(new[] { ProfileEditFlow.NicknamePath }));
            Assert.That((string)_bodies[0]["nickname"], Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"), "닉네임의 원본은 세션의 지금 계정이다");
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(2));
            Assert.That(_saved, Is.EqualTo(1));
            Assert.That(_flow.Busy, Is.False);
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.None));
            Assert.That(_stale, Is.EqualTo(0), "겹친 프로필 조회가 없으면 다시 조회하게 하지 않는다");
        }

        [TestCase("가", NicknameFailure.TooShort)]
        [TestCase("   ", NicknameFailure.TooShort)]
        [TestCase("가나다라마바사아자차카", NicknameFailure.TooLong)]
        [TestCase("달<토끼>", NicknameFailure.DisallowedCharacter)]
        public void Nickname_ThatBreaksARuleIsNotSent(string typed, NicknameFailure expected)
        {
            Drain(_flow.SubmitNickname(typed, () => _saved++));

            Assert.That(_sent, Is.Empty);
            Assert.That(_flow.NicknameFailure, Is.EqualTo(expected));
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
        }

        [Test]
        public void Nickname_SameAsNowIsNotSent()
        {
            Drain(_flow.SubmitNickname(" 달토끼 ", () => _saved++));

            Assert.That(_sent, Is.Empty);
            Assert.That(_saved, Is.EqualTo(1));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.None));
        }

        [Test]
        public void Nickname_RejectedShowsTheServersReasonAndIsNotResent()
        {
            Answer(ProfileEditFlow.NicknamePath, ServerApiResult.Parse(
                "{\"success\":false,\"code\":\"C001\",\"message\":\"잘못된 입력입니다.\"," +
                "\"errors\":[{\"field\":\"nickname\",\"reason\":\"사용할 수 없는 단어가 들어 있습니다.\"}]}", 400));

            Drain(_flow.SubmitNickname("나쁜말", () => _saved++));

            Assert.That(_sent.Count, Is.EqualTo(1), "실패했다고 스스로 다시 보내지 않는다");
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Rejected));
            Assert.That(_flow.NicknameFailureMessage, Is.EqualTo("사용할 수 없는 단어가 들어 있습니다."));
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"), "거절된 이름을 세션에 넣지 않는다");
        }

        [Test]
        public void Nickname_UnreachableServerLeavesTheSessionAndIsNotResent()
        {
            Drain(_flow.SubmitNickname("별토끼", () => _saved++));

            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Unreachable));
            Assert.That(_flow.Busy, Is.False);
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"), "서버가 답하지 않았는데 바꾼 것처럼 보이지 않는다");

            // 고쳐서 다시 누르면 다시 보낸다(사용자가 고른 재시도).
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));
            Drain(_flow.SubmitNickname("별토끼", () => _saved++));
            Assert.That(_sent.Count, Is.EqualTo(2));
            Assert.That(_saved, Is.EqualTo(1));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.None));
        }

        [Test]
        public void SecondRequest_WhileOneIsOutIsIgnored()
        {
            _held.Add(ProfileEditFlow.NicknamePath);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));
            var first = new Runner(_flow.SubmitNickname("별토끼", () => _saved++));
            first.Step(20);
            Assert.That(_flow.Busy, Is.True);

            Drain(_flow.SubmitNickname("해토끼", () => _saved++));
            Drain(_flow.SubmitAvatar(5, () => _saved++));
            Assert.That(_sent.Count, Is.EqualTo(1), "앞 요청의 답을 기다리는 동안에는 새 요청을 보내지 않는다");

            _held.Clear();
            first.Finish();
            Assert.That(_flow.Busy, Is.False);
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(_saved, Is.EqualTo(1));
        }

        [Test]
        public void SignedOutWhileWaiting_DoesNotClaimTheChange()
        {
            _held.Add(ProfileEditFlow.NicknamePath);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));
            var request = new Runner(_flow.SubmitNickname("별토끼", () => _saved++));
            request.Step(20);

            _client.SetTokens(null, null);
            _held.Clear();
            request.Finish();

            Assert.That(ServerSession.Account, Is.Null, "비운 계정을 늦은 응답으로 다시 채우지 않는다");
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(_flow.Busy, Is.False);
            // 클라이언트가 앞 세션의 응답을 내주지 않고 "로그인 정보가 바뀌었다"는 실패로 바꿔 준다.
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Rejected));
            Assert.That(_flow.NicknameFailureMessage, Is.Not.Empty);
        }

        [Test]
        public void MockMode_SendsNothing()
        {
            ServerSession.Close();

            Drain(_flow.SubmitNickname("별토끼", () => _saved++));
            Drain(_flow.SubmitAvatar(3, () => _saved++));

            Assert.That(_sent, Is.Empty);
            Assert.That(_saved, Is.EqualTo(0));
        }

        // ---------- 프로필 도깨비 ----------

        [Test]
        public void Avatar_IsSentOnceAndTheSessionTakesTheAnswer()
        {
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile(AccountA, "달토끼", 5, 30)));

            Drain(_flow.SubmitAvatar(5, () => _saved++));

            Assert.That(_sent, Is.EqualTo(new[] { ProfileEditFlow.AvatarPath }));
            Assert.That((int)_bodies[0]["spiritId"], Is.EqualTo(5));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
            Assert.That(_saved, Is.EqualTo(1));
            Assert.That(_flow.AvatarFailure, Is.EqualTo(ProfileEditFailure.None));
        }

        [Test]
        public void Avatar_DefaultIsSentAsNull()
        {
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile(AccountA, "달토끼", null, 30)));

            Drain(_flow.SubmitAvatar(null, () => _saved++));

            Assert.That(_bodies[0].ContainsKey("spiritId"), Is.True);
            Assert.That(_bodies[0]["spiritId"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(ServerSession.Account.SpiritId, Is.Null);
            Assert.That(_saved, Is.EqualTo(1));
        }

        [Test]
        public void Avatar_SameAsNowIsNotSent()
        {
            Drain(_flow.SubmitAvatar(2, () => _saved++));

            Assert.That(_sent, Is.Empty);
            Assert.That(_saved, Is.EqualTo(1));
        }

        [Test]
        public void Avatar_RejectedShowsTheServersReasonAndIsNotResent()
        {
            Answer(ProfileEditFlow.AvatarPath,
                new ServerApiResult(false, "U002", "아직 깨우지 않은 도깨비는 아바타로 쓸 수 없습니다.", status: 409));

            Drain(_flow.SubmitAvatar(7, () => _saved++));

            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(_flow.AvatarFailure, Is.EqualTo(ProfileEditFailure.Rejected));
            Assert.That(_flow.AvatarFailureMessage, Is.EqualTo("아직 깨우지 않은 도깨비는 아바타로 쓸 수 없습니다."));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(2));
            Assert.That(_saved, Is.EqualTo(0));
        }

        [Test]
        public void Avatar_UnreachableServerLeavesTheSession()
        {
            Answer(ProfileEditFlow.AvatarPath, new ServerApiResult(false, "HTTP_503", "서버 오류", status: 503));

            Drain(_flow.SubmitAvatar(7, () => _saved++));

            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(_flow.AvatarFailure, Is.EqualTo(ProfileEditFailure.Unreachable));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(2));
            Assert.That(_saved, Is.EqualTo(0));
        }

        [Test]
        public void UnreadableAnswer_IsNotCalledARejection()
        {
            // 200이지만 본문을 읽지 못했다. 서버에는 반영됐을 수 있다.
            Answer(ProfileEditFlow.NicknamePath, new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 200));
            Answer(ProfileEditFlow.AvatarPath, new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 200));

            Drain(_flow.SubmitNickname("별토끼", () => _saved++));
            Drain(_flow.SubmitAvatar(7, () => _saved++));

            Assert.That(_sent.Count, Is.EqualTo(2), "다시 보내지 않는다");
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Unreachable));
            Assert.That(_flow.AvatarFailure, Is.EqualTo(ProfileEditFailure.Unreachable));
            Assert.That(_saved, Is.EqualTo(0));
        }

        [Test]
        public void Avatar_BelowOneIsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Drain(_flow.SubmitAvatar(0)));
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void ClearFailures_ForgetsTheLastReasons()
        {
            Drain(_flow.SubmitNickname("가"));
            Drain(_flow.SubmitAvatar(7));
            int changes = 0;
            _flow.Changed += () => changes++;

            _flow.ClearFailures();

            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.None));
            Assert.That(_flow.AvatarFailure, Is.EqualTo(ProfileEditFailure.None));
            Assert.That(changes, Is.EqualTo(1));
        }

        // ---------- 세션에 넣는 순서 ----------

        [Test]
        public void ProfileQuerySentBeforeTheChange_CannotBringTheOldNameBack()
        {
            // 조회가 먼저 나가 있고, 그 답(옛 이름)이 바꾼 뒤에 온다.
            _held.Add(ProfilePath);
            Answer(ProfilePath, Ok(Profile(AccountA, "달토끼", 2, 30)));
            var query = new Runner(ServerSession.LoadProfile());
            query.Step(20);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));

            Drain(_flow.SubmitNickname("별토끼", () => _saved++));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(_stale, Is.EqualTo(1), "겹친 조회의 답은 버리므로 한 번 더 조회하게 한다");

            _held.Clear();
            query.Finish();
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"), "바꾸기 전에 읽은 조회의 답을 넣지 않는다");
        }

        [Test]
        public void ProfileQuerySentBeforeTheChangeAndAnsweredWhileItIsOut_AsksForAFreshOne()
        {
            // 조회가 먼저 나가 있고, 바꾸는 요청을 기다리는 사이에 그 답(늘어난 정성)이 온다.
            _held.Add(ProfilePath);
            _held.Add(ProfileEditFlow.AvatarPath);
            Answer(ProfilePath, Ok(Profile(AccountA, "달토끼", 2, 45)));
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile(AccountA, "달토끼", 5, 30)));
            var query = new Runner(ServerSession.LoadProfile());
            query.Step(20);
            var change = new Runner(_flow.SubmitAvatar(5, () => _saved++));
            change.Step(20);

            _held.Remove(ProfilePath);
            query.Finish();
            Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(45));

            _held.Clear();
            change.Finish();
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
            Assert.That(_stale, Is.EqualTo(1), "바꾼 응답의 잔액이 그 조회보다 묵었을 수 있어 다시 조회하게 한다");
        }

        [Test]
        public void ProfileQuerySentWhileTheChangeIsOut_AsksForAFreshOne()
        {
            _held.Add(ProfileEditFlow.AvatarPath);
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile(AccountA, "달토끼", 5, 30)));
            var change = new Runner(_flow.SubmitAvatar(5, () => _saved++));
            change.Step(20);

            // 바꾸는 요청이 나가 있는 사이 정성이 늘어 조회가 한 번 다녀갔다.
            Answer(ProfilePath, Ok(Profile(AccountA, "달토끼", 2, 45)));
            Drain(ServerSession.LoadProfile());
            Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(45));

            _held.Clear();
            change.Finish();
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
            Assert.That(_stale, Is.EqualTo(1), "바꾼 응답의 잔액이 그 조회보다 묵었을 수 있어 다시 조회하게 한다");
        }

        [Test]
        public void NicknameInAnAnswerSentBeforeTheChange_CannotBringTheOldNameBack()
        {
            // 전시관 조회처럼 내 닉네임이 실려 오는 요청이 바꾸기 전에 나갔다.
            int sentAt = ServerSession.ProfileRevision;
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));
            Drain(_flow.SubmitNickname("별토끼"));

            string shown = ServerSession.ObserveNickname(_client, AccountA, "달토끼", sentAt);

            Assert.That(shown, Is.EqualTo("별토끼"), "부른 쪽도 세션의 지금 이름을 쓴다");
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));

            // 바꾼 뒤에 보낸 요청의 닉네임은 전과 같이 받는다(다른 기기에서 바꾼 이름).
            Assert.That(ServerSession.ObserveNickname(_client, AccountA, "해토끼", ServerSession.ProfileRevision), Is.EqualTo("해토끼"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("해토끼"));
        }

        [Test]
        public void AnswerForAnotherAccount_IsNotApplied()
        {
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountB, "별토끼", 2, 30)));

            Drain(_flow.SubmitNickname("별토끼", () => _saved++));

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(_flow.NicknameFailure, Is.EqualTo(NicknameFailure.Unreachable));
        }

        [Test]
        public void AnswerAfterTheSessionMovedToAnotherClient_IsNotApplied()
        {
            _held.Add(ProfileEditFlow.NicknamePath);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile(AccountA, "별토끼", 2, 30)));
            var request = new Runner(_flow.SubmitNickname("별토끼", () => _saved++));
            request.Step(20);

            var next = new JamkkaebiApiClient("https://example.invalid", Token(AccountB), Transport);
            ServerSession.Open(next);
            _held.Clear();
            request.Finish();

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
            Assert.That(ServerSession.Account.Nickname, Is.Null);
            Assert.That(_saved, Is.EqualTo(0));
            Assert.That(_flow.Busy, Is.False);
        }

        [Test]
        public void ChangeProfile_WithoutAClientAnswersNull()
        {
            ServerSession.Close();
            ServerApiResult result = Ok();
            bool applied = true;

            Drain(ServerSession.ChangeProfile(ProfileEditFlow.NicknamePath, new JObject(), (value, entered) => { result = value; applied = entered; }));

            Assert.That(result, Is.Null);
            Assert.That(applied, Is.False);
            Assert.That(_sent, Is.Empty);
            Assert.Throws<ArgumentNullException>(() => Drain(ServerSession.ChangeProfile(ProfileEditFlow.NicknamePath, new JObject(), null)));
        }

        // ---------- 서버 없는 서버 모드 ----------

        private void Answer(string path, ServerApiResult result)
        {
            if (!_responses.TryGetValue(path, out Queue<ServerApiResult> queue)) _responses[path] = queue = new Queue<ServerApiResult>();
            queue.Enqueue(result);
        }

        /// <summary>경로마다 줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다. 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            _bodies.Add(body);
            while (_held.Contains(path)) yield return null;
            completed(_responses.TryGetValue(path, out Queue<ServerApiResult> queue) && queue.Count > 0
                ? queue.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private static ServerApiResult Ok(JToken data = null) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static JObject Profile(string friendCode, string nickname, int? spiritId, int jeongseong) => new JObject
        {
            ["friendCode"] = friendCode,
            ["nickname"] = nickname,
            ["spiritId"] = spiritId.HasValue ? new JValue(spiritId.Value) : JValue.CreateNull(),
            ["jeongseong"] = jeongseong
        };

        private static void Drain(IEnumerator routine) => new Runner(routine).Finish();

        /// <summary>코루틴을 손으로 돌린다. 안쪽 코루틴은 끝날 때까지 안쪽부터 돌린다.</summary>
        private sealed class Runner
        {
            private readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();

            public Runner(IEnumerator routine) => _stack.Push(routine);

            public bool Done => _stack.Count == 0;

            public void Step(int steps)
            {
                for (int i = 0; i < steps && _stack.Count > 0; i++)
                {
                    IEnumerator top = _stack.Peek();
                    if (!top.MoveNext()) _stack.Pop();
                    else if (top.Current is IEnumerator inner) _stack.Push(inner);
                }
            }

            public void Finish()
            {
                Step(1000);
                Assert.That(Done, Is.True, "요청이 끝나지 않았습니다");
            }
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
