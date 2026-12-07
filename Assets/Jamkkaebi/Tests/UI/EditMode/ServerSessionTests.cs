using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using SealMedium = Jamkkaebi.Scripts.Gameplay.Data.SealMedium;
using SealMediumCatalog = Jamkkaebi.Scripts.Gameplay.Minigame.Presentation.SealMediumCatalog;
using SealMediumData = Jamkkaebi.Scripts.Gameplay.Minigame.Presentation.SealMediumData;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 서버 세션(공용 클라이언트 하나와 지금 계정), 클라이언트의 토큰 변경 알림, 프로필 응답을 프로필 바의 값으로 바꾸는 규칙을 검사합니다.
    /// 전송 경계를 바꿔 끼운 클라이언트와 테스트가 지어낸 토큰을 씁니다. 실제 HTTP가 아니므로 서버 검증이 아닙니다.
    /// </summary>
    public sealed class ServerSessionTests
    {
        private const string AccountA = "AAAA1111";
        private const string AccountB = "BBBB2222";

        private readonly List<string> _sent = new List<string>();
        private readonly Queue<ServerApiResult> _responses = new Queue<ServerApiResult>();
        private int _accountChanges;
        // 응답을 돌려주기 직전에 한 번 부른다. 요청이 나가 있는 사이에 일어난 일을 흉내 낸다.
        private Action _beforeResponse;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _responses.Clear();
            _accountChanges = 0;
            _beforeResponse = null;
            ServerSession.AccountChanged += CountAccountChange;
        }

        [TearDown]
        public void TearDown()
        {
            ServerSession.AccountChanged -= CountAccountChange;
            ServerSession.Close();
        }

        private void CountAccountChange() => _accountChanges++;

        // ---------- 세션과 클라이언트 ----------

        [Test]
        public void Open_HoldsTheClientAndReadsTheAccountFromTheToken()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));

            ServerSession.Open(client);

            Assert.That(ServerSession.Api, Is.SameAs(client));
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
            Assert.That(ServerSession.Account.Nickname, Is.Null, "닉네임은 프로필을 받기 전에는 모른다");
            Assert.That(_accountChanges, Is.EqualTo(1));
        }

        [Test]
        public void Open_WithoutAReadableTokenHasNoAccount()
        {
            ServerSession.Open(Client(null));

            Assert.That(ServerSession.Api, Is.Not.Null);
            Assert.That(ServerSession.Account, Is.Null);
        }

        [Test]
        public void Close_DropsTheClientAndStopsListeningToIt()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);

            ServerSession.Close();
            client.SetTokens(Token(AccountB), null);

            Assert.That(ServerSession.Api, Is.Null);
            Assert.That(ServerSession.Account, Is.Null, "내려놓은 클라이언트의 토큰이 바뀌어도 세션은 따라가지 않는다");
        }

        [Test]
        public void Open_ReplacingTheClientStopsListeningToTheOldOne()
        {
            JamkkaebiApiClient first = Client(Token(AccountA));
            ServerSession.Open(first);
            ServerSession.Open(Client(Token(AccountB)));

            first.SetTokens(null, null);

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
        }

        // ---------- 토큰 변경 알림 ----------

        [Test]
        public void TokensChanged_FiresOnlyWhenATokenActuallyChanges()
        {
            JamkkaebiApiClient client = Client("access");
            int changes = 0;
            client.TokensChanged += () => changes++;

            client.SetTokens("access", null);
            Assert.That(changes, Is.EqualTo(0), "같은 값을 다시 넣으면 알리지 않는다");
            client.SetTokens("access", "refresh");
            Assert.That(changes, Is.EqualTo(1));
            client.SetTokens(null, null);
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void TokensChanged_FiresOnceForAReissue()
        {
            JamkkaebiApiClient client = Client("expired");
            client.SetTokens("expired", "refresh-0");
            int changes = 0;
            client.TokensChanged += () => changes++;
            _responses.Enqueue(Fail("A004"));
            _responses.Enqueue(Ok(new JObject { ["accessToken"] = "access-1", ["refreshToken"] = "refresh-1" }));
            _responses.Enqueue(Ok());

            ServerApiResult result = null;
            Drain(client.Send("GET", "/api/a", null, value => result = value));

            Assert.That(result.Success, Is.True);
            Assert.That(changes, Is.EqualTo(1), "재발급 한 번에 알림 한 번");
            CollectionAssert.AreEqual(new[] { "/api/a", "/api/auth/reissue", "/api/a" }, _sent);
        }

        [Test]
        public void TokensChanged_FiresWhenTheServerRejectsTheToken([Values("A003", "A005")] string code)
        {
            JamkkaebiApiClient client = Client("access");
            int changes = 0;
            client.TokensChanged += () => changes++;
            _responses.Enqueue(Fail(code));

            Drain(client.Send("GET", "/api/a", null, _ => { }));

            Assert.That(client.Authenticated, Is.False);
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void TokensChanged_FiresForExchangeAndLogout()
        {
            JamkkaebiApiClient client = Client(null);
            int changes = 0;
            client.TokensChanged += () => changes++;

            _responses.Enqueue(Ok(new JObject { ["accessToken"] = Token(AccountA), ["refreshToken"] = "refresh-1" }));
            Drain(client.Exchange("handoff", "verifier", _ => { }));
            Assert.That(changes, Is.EqualTo(1), "교환");

            _responses.Enqueue(Ok());
            Drain(client.Logout(_ => { }));
            Assert.That(changes, Is.EqualTo(2), "로그아웃");
            Assert.That(client.Authenticated, Is.False);
        }

        // ---------- 토큰이 바뀔 때의 지금 계정 ----------

        [Test]
        public void Reissue_ForTheSameAccountKeepsTheNickname()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 2));
            AccountIdentity before = ServerSession.Account;
            _accountChanges = 0;

            client.SetTokens(Token(AccountA, "reissued"), "refresh-1");

            Assert.That(ServerSession.Account, Is.SameAs(before));
            Assert.That(_accountChanges, Is.EqualTo(0));
        }

        [Test]
        public void TokenOfAnotherAccount_ReplacesTheAccountWithoutCarryingTheNickname()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 2));

            client.SetTokens(Token(AccountB), "refresh-b");

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
            Assert.That(ServerSession.Account.Nickname, Is.Null, "앞 계정의 닉네임을 넘겨받지 않는다");
            Assert.That(ServerSession.Account.SpiritId, Is.Null);
        }

        [Test]
        public void ClearedTokens_LeaveNoAccount()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            _accountChanges = 0;

            client.SetTokens(null, null);

            Assert.That(ServerSession.Account, Is.Null);
            Assert.That(ServerSession.Api, Is.SameAs(client), "클라이언트는 그대로 두고 계정만 비운다");
            Assert.That(_accountChanges, Is.EqualTo(1));
        }

        // ---------- 프로필 ----------

        [Test]
        public void LoadProfile_FillsTheNicknameAndAvatarWithOneRequest()
        {
            ServerSession.Open(Client(Token(AccountA)));
            _responses.Enqueue(Ok(Profile(AccountA, "달토끼", 8)));

            ServerApiResult result = null;
            Drain(ServerSession.LoadProfile(value => result = value));

            Assert.That(result.Success, Is.True);
            CollectionAssert.AreEqual(new[] { "/api/users/me" }, _sent);
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(8));
        }

        [Test]
        public void ApplyProfile_ReadsAMissingOrNullSpiritAsNoAvatar()
        {
            ServerSession.Open(Client(Token(AccountA)));

            Assert.That(ServerSession.ApplyProfile(new JObject { ["friendCode"] = AccountA, ["nickname"] = "달토끼" }), Is.True);
            Assert.That(ServerSession.Account.SpiritId, Is.Null, "키가 없으면 고르지 않은 것이다");

            Assert.That(ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 3)), Is.True);
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(3));

            Assert.That(ServerSession.ApplyProfile(Profile(AccountA, "달토끼", null)), Is.True);
            Assert.That(ServerSession.Account.SpiritId, Is.Null, "null이면 기본 그림으로 되돌린 것이다");

            var zero = new JObject { ["friendCode"] = AccountA, ["nickname"] = "달토끼", ["spiritId"] = 0 };
            Assert.That(ServerSession.ApplyProfile(zero), Is.True);
            Assert.That(ServerSession.Account.SpiritId, Is.Null, "유물 번호가 아닌 값은 고르지 않은 것으로 읽는다");
        }

        [Test]
        public void ApplyProfile_CleansTheNicknameForDisplay()
        {
            ServerSession.Open(Client(Token(AccountA)));

            ServerSession.ApplyProfile(Profile(AccountA, "<b>달\n토끼</b>", null));

            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("b달 토끼/b"));
        }

        [Test]
        public void ApplyProfile_OfAnotherAccountIsRefusedWithAWarning()
        {
            ServerSession.Open(Client(Token(AccountA)));
            AccountIdentity before = ServerSession.Account;
            LogAssert.Expect(LogType.Warning, new Regex("토큰의 계정과 달라"));

            bool applied = ServerSession.ApplyProfile(Profile(AccountB, "남의이름", 2));

            Assert.That(applied, Is.False);
            Assert.That(ServerSession.Account, Is.SameAs(before), "다른 계정의 프로필을 지금 계정에 넣지 않는다");
        }

        [Test]
        public void ApplyProfile_WithoutAFriendCodeIsRefused()
        {
            ServerSession.Open(Client(Token(AccountA)));
            LogAssert.Expect(LogType.Warning, new Regex("친구 코드가 없어"));

            Assert.That(ServerSession.ApplyProfile(new JObject { ["nickname"] = "달토끼" }), Is.False);
            Assert.That(ServerSession.Account.Nickname, Is.Null);
        }

        [Test]
        public void ApplyProfile_TellsTheAccountWhenTheTokenCannot()
        {
            ServerSession.Open(Client("not-a-jwt"));
            Assert.That(ServerSession.Account, Is.Null);

            Assert.That(ServerSession.ApplyProfile(Profile(AccountA, "달토끼", null)), Is.True);

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
        }

        [Test]
        public void LoadProfile_FailureLeavesTheAccountAndDoesNotRetry()
        {
            ServerSession.Open(Client(Token(AccountA)));
            _responses.Enqueue(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));

            ServerApiResult result = null;
            Drain(ServerSession.LoadProfile(value => result = value));

            Assert.That(result.Success, Is.False);
            Assert.That(_sent.Count, Is.EqualTo(1), "실패했다고 다시 보내지 않는다");
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountA));
            Assert.That(ServerSession.Account.Nickname, Is.Null);
        }

        [Test]
        public void LoadProfile_AnswerForAnEarlierSessionIsDropped()
        {
            ServerSession.Open(Client(Token(AccountA)));
            IEnumerator request = ServerSession.LoadProfile(_ => Assert.Fail("앞 세션의 응답을 알리면 안 된다"));
            _responses.Enqueue(Ok(Profile(AccountA, "달토끼", 2)));

            // 앞 세션의 클라이언트로 요청을 시작한 뒤, 응답이 오기 전에 세션의 클라이언트가 바뀐다.
            Assert.That(request.MoveNext(), Is.True);
            var sending = (IEnumerator)request.Current;
            ServerSession.Open(Client(Token(AccountB)));
            Drain(sending);
            Assert.That(request.MoveNext(), Is.False);
            CollectionAssert.AreEqual(new[] { "/api/users/me" }, _sent);

            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
            Assert.That(ServerSession.Account.Nickname, Is.Null);
        }

        [Test]
        public void LoadProfile_WithoutAClientSendsNothing()
        {
            Drain(ServerSession.LoadProfile(_ => Assert.Fail("모의 모드에서는 부르지 않는다")));

            Assert.That(_sent, Is.Empty);
        }

        // ---------- 다른 응답의 닉네임 ----------

        [Test]
        public void ObserveNickname_FromTheSessionClientBecomesTheOneNickname()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 5));

            Assert.That(ServerSession.ObserveNickname(client, AccountA, "별토끼"), Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5), "닉네임만 바꾼다");

            Assert.That(ServerSession.ObserveNickname(client, AccountA, null), Is.EqualTo("별토끼"),
                "닉네임이 없는 응답은 세션의 닉네임을 지우지 않고, 부른 쪽은 세션의 값을 쓴다");
        }

        [Test]
        public void ObserveNickname_FromAnotherClientLeavesTheSessionAlone()
        {
            ServerSession.Open(Client(Token(AccountA)));
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", null));

            Assert.That(ServerSession.ObserveNickname(Client(Token(AccountB)), AccountB, "남의이름"), Is.EqualTo("남의이름"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
        }

        [Test]
        public void ObserveNickname_ForARequestSentAsAnotherAccountIsSkipped()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            // 요청은 계정 A로 나갔고, 응답이 오기 전에 같은 클라이언트의 토큰이 계정 B의 것으로 바뀌었다.
            client.SetTokens(Token(AccountB), null);

            Assert.That(ServerSession.ObserveNickname(client, AccountA, "달토끼"), Is.Null,
                "부른 쪽에도 앞 계정의 닉네임이 아니라 지금 계정의 닉네임을 돌려준다");
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
            Assert.That(ServerSession.Account.Nickname, Is.Null, "앞 계정의 닉네임을 새 계정에 넣지 않는다");

            // 로그아웃된 뒤에 온 응답도 마찬가지다.
            client.SetTokens(null, null);
            Assert.That(ServerSession.ObserveNickname(client, AccountB, "별토끼"), Is.Null);
            Assert.That(ServerSession.Account, Is.Null);
        }

        [Test]
        public void ApplyProfile_AfterTheTokensWereClearedDoesNotBringTheAccountBack()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            client.SetTokens(null, null);

            Assert.That(ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 2)), Is.False);
            Assert.That(ServerSession.Account, Is.Null, "로그아웃된 뒤에 온 프로필 응답으로 계정을 다시 채우지 않는다");
        }

        // ---------- 연속 정화 성공 기록 ----------

        [Test]
        public void ApplyProfile_TakesTheSuccessStreak()
        {
            ServerSession.Open(Client(Token(AccountA)));
            JObject profile = Profile(AccountA, "달토끼", null);
            profile["successStreak"] = Streak(3, 7, false);

            Assert.That(ServerSession.ApplyProfile(profile), Is.True);

            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(3, 7, false)));

            // 그 값을 주지 않는 응답이면 모르는 것으로 둔다.
            Assert.That(ServerSession.ApplyProfile(Profile(AccountA, "달토끼", null)), Is.True);
            Assert.That(ServerSession.Account.SuccessStreak, Is.Null);
        }

        [Test]
        public void ObserveSuccessStreak_UpdatesTheAccountAndKeepsTheRest()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", 5));
            int before = _accountChanges;

            Assert.That(ServerSession.ObserveSuccessStreak(client, AccountA, new SuccessStreak(1, 1, true)), Is.True);

            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(1, 1, true)));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
            Assert.That(_accountChanges, Is.EqualTo(before + 1));

            // 같은 값이면 알리지 않는다.
            Assert.That(ServerSession.ObserveSuccessStreak(client, AccountA, new SuccessStreak(1, 1, true)), Is.True);
            Assert.That(_accountChanges, Is.EqualTo(before + 1));

            // 닉네임만 바뀌어도 연속 기록은 남는다.
            ServerSession.ObserveNickname(client, AccountA, "별토끼");
            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(1, 1, true)));
        }

        /// <summary>
        /// 프로필 조회가 나가 있는 사이 정산 응답이 연속 기록을 알렸으면, 늦게 온 조회의 연속 기록(정산 전에 읽은 값)으로 덮어쓰지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void LoadProfile_DoesNotOverwriteAStreakObservedWhileItWasOut()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            JObject stale = Profile(AccountA, "별토끼", 5);
            stale["successStreak"] = Streak(3, 7, false);
            _responses.Enqueue(new ServerApiResult(true, "OK", "프로필을 조회했습니다.", stale, 200));
            _beforeResponse = () => ServerSession.ObserveSuccessStreak(client, AccountA, new SuccessStreak(4, 7, true));

            Drain(ServerSession.LoadProfile());

            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(4, 7, true)), "정산이 알린 값이 남는다");
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"), "닉네임과 그림은 조회의 값을 쓴다");
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));

            // 그 뒤에 내보낸 조회는 평소대로 넣는다.
            JObject fresh = Profile(AccountA, "별토끼", 5);
            fresh["successStreak"] = Streak(4, 7, false);
            _responses.Enqueue(new ServerApiResult(true, "OK", "프로필을 조회했습니다.", fresh, 200));
            Drain(ServerSession.LoadProfile());
            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(4, 7, false)));
        }

        /// <summary>
        /// 프로필 조회 둘이 겹쳐 나가 있을 때, 나중에 내보낸 조회의 응답을 넣은 뒤에 온 먼저 내보낸 조회의 응답(묵은 값)은 넣지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void LoadProfile_IgnoresAnOlderRequestThatAnswersAfterANewerOne()
        {
            ServerSession.Open(Client(Token(AccountA)));
            JObject today = Profile(AccountA, "별토끼", 5);
            today["successStreak"] = Streak(3, 7, false);
            JObject yesterday = Profile(AccountA, "달토끼", null);
            yesterday["successStreak"] = Streak(3, 7, true);
            // 응답은 나중에 내보낸 조회가 먼저 받는다.
            _responses.Enqueue(new ServerApiResult(true, "OK", "프로필을 조회했습니다.", today, 200));
            _responses.Enqueue(new ServerApiResult(true, "OK", "프로필을 조회했습니다.", yesterday, 200));
            int completed = 0;
            _beforeResponse = () => Drain(ServerSession.LoadProfile(_ => completed++));

            Drain(ServerSession.LoadProfile(_ => completed++));

            Assert.That(completed, Is.EqualTo(2), "넣지 않은 조회도 끝났음은 알린다");
            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(3, 7, false)));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
        }

        [Test]
        public void ObserveSuccessStreak_IgnoresOtherClientsOtherAccountsAndMissingValues()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            ServerSession.ObserveSuccessStreak(client, AccountA, new SuccessStreak(2, 2, true));
            int before = _accountChanges;

            Assert.That(ServerSession.ObserveSuccessStreak(Client(Token(AccountA)), AccountA, new SuccessStreak(9, 9, true)), Is.False,
                "세션의 클라이언트가 받은 응답이 아니다");
            Assert.That(ServerSession.ObserveSuccessStreak(client, AccountB, new SuccessStreak(9, 9, true)), Is.False,
                "요청을 보낸 뒤 계정이 바뀌었다");
            Assert.That(ServerSession.ObserveSuccessStreak(client, AccountA, null), Is.False, "응답에 값이 없으면 지우지 않는다");

            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(2, 2, true)));
            Assert.That(_accountChanges, Is.EqualTo(before));
        }

        // ---------- 정성 잔액 ----------

        /// <summary>프로필 응답의 정성 잔액이 지금 계정에 들어가고, 그 값이 없거나 0 이상의 정수가 아니면 모르는 것으로 두는지 검사합니다.</summary>
        [Test]
        public void ApplyProfile_TakesTheJeongseongBalance()
        {
            ServerSession.Open(Client(Token(AccountA)));
            JObject profile = Profile(AccountA, "달토끼", null);
            profile["jeongseong"] = 1250;

            Assert.That(ServerSession.ApplyProfile(profile), Is.True);
            Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(1250));

            profile["jeongseong"] = 0;
            ServerSession.ApplyProfile(profile);
            Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(0), "0은 아는 값이다");

            foreach (JToken broken in new JToken[] { "1250", 12.5, -1, 3000000000L, JValue.CreateNull() })
            {
                profile["jeongseong"] = broken;
                Assert.That(ServerSession.ApplyProfile(profile), Is.True, "잔액을 못 읽어도 나머지는 넣는다");
                Assert.That(ServerSession.Account.Jeongseong, Is.Null, broken.ToString());
            }

            // 그 값을 주지 않는 응답(옛 서버)이면 모르는 것으로 둔다.
            ServerSession.ApplyProfile(Profile(AccountA, "달토끼", null));
            Assert.That(ServerSession.Account.Jeongseong, Is.Null);
        }

        /// <summary>다른 응답이 연속 기록이나 닉네임을 알려도 잔액이 남고, 다른 계정으로 바뀌면 앞 계정의 잔액을 넘기지 않는지 검사합니다.</summary>
        [Test]
        public void Jeongseong_StaysThroughOtherUpdatesButNotAcrossAccounts()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            JObject profile = Profile(AccountA, "달토끼", null);
            profile["jeongseong"] = 40;
            ServerSession.ApplyProfile(profile);

            ServerSession.ObserveSuccessStreak(client, AccountA, new SuccessStreak(1, 1, true));
            ServerSession.ObserveNickname(client, AccountA, "별토끼");
            Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(40));

            client.SetTokens(Token(AccountB), "refresh-b");
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(AccountB));
            Assert.That(ServerSession.Account.Jeongseong, Is.Null);
        }

        /// <summary>프로필이 묵었다는 알림이 세션의 클라이언트가 로그인돼 있을 때만 나가고, 세션의 값은 건드리지 않는지 검사합니다.</summary>
        [Test]
        public void MarkProfileStale_IsRaisedOnlyForTheSignedInSessionClient()
        {
            JamkkaebiApiClient client = Client(Token(AccountA));
            ServerSession.Open(client);
            JObject profile = Profile(AccountA, "달토끼", null);
            profile["jeongseong"] = 40;
            ServerSession.ApplyProfile(profile);
            int stale = 0;
            Action count = () => stale++;
            ServerSession.ProfileStale += count;
            try
            {
                Assert.That(ServerSession.MarkProfileStale(client), Is.True);
                Assert.That(stale, Is.EqualTo(1));
                Assert.That(ServerSession.Account.Jeongseong, Is.EqualTo(40), "받은 양을 더해 맞추지 않는다");

                Assert.That(ServerSession.MarkProfileStale(Client(Token(AccountA))), Is.False, "세션의 클라이언트가 받은 응답이 아니다");
                Assert.That(ServerSession.MarkProfileStale(null), Is.False);
                client.SetTokens(null, null);
                Assert.That(ServerSession.MarkProfileStale(client), Is.False, "로그인이 풀렸으면 물을 프로필이 없다");
                Assert.That(stale, Is.EqualTo(1));
            }
            finally
            {
                ServerSession.ProfileStale -= count;
            }
        }

        [Test]
        public void AccountIdentity_RefusesANegativeBalance()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AccountIdentity(AccountA, "달토끼", null, null, -1));
        }

        /// <summary>프로필 바의 값에 잔액이 들어가고, 모르면 씬의 값으로 메우지 않고 모르는 것으로 두는지 검사합니다.</summary>
        [Test]
        public void AccountProfile_CarriesTheBalanceOnlyWhenKnown()
        {
            var defaults = new ProfileData { nickname = "닉네임", JeongseongKnown = true, Jeongseong = 999 };

            ProfileData known = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", null, null, 0), defaults, null, null);
            Assert.That(known.JeongseongKnown, Is.True);
            Assert.That(known.Jeongseong, Is.EqualTo(0));

            ProfileData unknown = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼"), defaults, null, null);
            Assert.That(unknown.JeongseongKnown, Is.False, "모르는 잔액을 기본값으로 메우지 않는다");
        }

        [Test]
        public void AccountProfile_UsesTheSuccessStreakWhenKnown()
        {
            var defaults = new ProfileData { nickname = "닉네임", consecutiveDays = 12 };
            CollectionCatalog catalog = CatalogWithSpirit("goryeo-celadon", null);
            try
            {
                ProfileData shown = AccountProfile.Create(
                    new AccountIdentity(AccountA, "달토끼", null, new SuccessStreak(3, 7, false)), defaults, catalog, WorkbenchRelicSeed.Instance);

                Assert.That(shown.consecutiveDays, Is.EqualTo(3));
                Assert.That(shown.succeededToday, Is.False);

                ProfileData broken = AccountProfile.Create(
                    new AccountIdentity(AccountA, "달토끼", null, new SuccessStreak(0, 7, false)), defaults, catalog, WorkbenchRelicSeed.Instance);
                Assert.That(broken.consecutiveDays, Is.EqualTo(0), "끊긴 기록은 0일이고 씬의 값으로 돌아가지 않는다");

                ProfileData unknown = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼"), defaults, catalog, WorkbenchRelicSeed.Instance);
                Assert.That(unknown.consecutiveDays, Is.EqualTo(12), "모르면 씬의 값을 둔다");
                Assert.That(unknown.succeededToday, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        private static JObject Streak(int days, int bestDays, bool succeededToday) => new JObject
        {
            ["days"] = days,
            ["bestDays"] = bestDays,
            ["succeededToday"] = succeededToday
        };

        // ---------- 프로필 바의 값 ----------

        [Test]
        public void AccountProfile_UsesTheNicknameAndKeepsTheSceneValuesForTheRest()
        {
            Sprite fallback = NewSprite();
            var defaults = new ProfileData { nickname = "닉네임", consecutiveDays = 12, avatar = fallback };
            CollectionCatalog catalog = CatalogWithSpirit("goryeo-celadon", null);
            try
            {
                ProfileData shown = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", 5), defaults, catalog,
                    WorkbenchRelicSeed.Instance);

                Assert.That(shown.nickname, Is.EqualTo("달토끼"));
                Assert.That(shown.consecutiveDays, Is.EqualTo(12), "연속 일수는 건드리지 않는다");
                Assert.That(shown.avatar, Is.SameAs(fallback), "카탈로그에 도깨비 그림이 없으면 기본 그림");

                ProfileData unknown = AccountProfile.Create(new AccountIdentity(AccountA), defaults, catalog, WorkbenchRelicSeed.Instance);
                Assert.That(unknown.nickname, Is.EqualTo("닉네임"), "닉네임을 모르면 씬의 글자를 둔다");
                Assert.That(unknown.avatar, Is.SameAs(fallback));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                DestroySprite(fallback);
            }
        }

        [Test]
        public void AccountProfile_FindsTheChosenDokkaebiInTheCatalog()
        {
            Sprite spirit = NewSprite();
            // 서버의 유물 5번은 도감의 goryeo-celadon이다(WorkbenchRelicSeed).
            CollectionCatalog catalog = CatalogWithSpirit("goryeo-celadon", spirit);
            var defaults = new ProfileData();
            try
            {
                Assert.That(AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", 5), defaults, catalog,
                    WorkbenchRelicSeed.Instance).avatar, Is.SameAs(spirit));
                Assert.That(AccountProfile.FindAvatar(6, catalog, WorkbenchRelicSeed.Instance), Is.Null, "카탈로그에 없는 종류");
                Assert.That(AccountProfile.FindAvatar(999, catalog, WorkbenchRelicSeed.Instance), Is.Null, "모르는 유물 번호");
                Assert.That(AccountProfile.FindAvatar(null, catalog, WorkbenchRelicSeed.Instance), Is.Null, "고르지 않음");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                DestroySprite(spirit);
            }
        }

        [Test]
        public void AccountProfile_UsesTheBakedDefaultCircleWhenNoDokkaebiIsChosen()
        {
            Sprite fallback = NewSprite();
            Sprite defaultCircle = NewSprite();
            var defaults = new ProfileData { avatar = fallback };
            try
            {
                // 고르지 않은 계정(null)에도 구운 기본 그림을 찾는다.
                ProfileData shown = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼"), defaults, null, null,
                    circles: id => id.HasValue ? null : defaultCircle);
                Assert.That(shown.avatar, Is.SameAs(defaultCircle));
                Assert.That(shown.AvatarIsCircle, Is.True);

                // 구운 그림이 없으면 씬의 기본 그림을 그대로 둔다.
                ProfileData plain = AccountProfile.Create(new AccountIdentity(AccountA, "달토끼"), defaults, null, null,
                    circles: _ => null);
                Assert.That(plain.avatar, Is.SameAs(fallback));
                Assert.That(plain.AvatarIsCircle, Is.False);
            }
            finally
            {
                DestroySprite(fallback);
                DestroySprite(defaultCircle);
            }
        }

        [Test]
        public void AccountProfile_LaysTheChosenDokkaebisSealMediumTileBehindTheAvatar()
        {
            Sprite spirit = NewSprite();
            Sprite fogTile = NewSprite();
            Sprite fallback = NewSprite();
            // 서버의 유물 5번(goryeo-celadon)의 봉인 매개체는 안개다(WorkbenchRelicSeed). 목록에는 안개만 넣는다.
            CollectionCatalog catalog = CatalogWithSpirit("goryeo-celadon", spirit);
            SealMediumData fog = ScriptableObject.CreateInstance<SealMediumData>();
            SetPrivateField(fog, "_sealMedium", SealMedium.Fog);
            SetPrivateField(fog, "_tileSprite", fogTile);
            SealMediumCatalog mediums = ScriptableObject.CreateInstance<SealMediumCatalog>();
            SetPrivateField(mediums, "_sealMediums", new[] { fog });
            var defaults = new ProfileData { avatarBackdrop = fallback };
            try
            {
                Assert.That(AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", 5), defaults, catalog,
                    WorkbenchRelicSeed.Instance, mediums).avatarBackdrop, Is.SameAs(fogTile), "고른 도깨비의 매개체 타일");

                Assert.That(AccountProfile.Create(new AccountIdentity(AccountA, "달토끼"), defaults, catalog,
                    WorkbenchRelicSeed.Instance, mediums).avatarBackdrop, Is.SameAs(fallback), "고르지 않으면 기본 바탕");
                Assert.That(AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", 6), defaults, catalog,
                    WorkbenchRelicSeed.Instance, mediums).avatarBackdrop, Is.SameAs(fallback),
                    "도깨비 그림을 못 찾아 기본 그림을 쓰면 바탕도 기본으로 둔다(6번도 안개지만 카탈로그에 그림이 없다)");
                Assert.That(AccountProfile.Create(new AccountIdentity(AccountA, "달토끼", 5), defaults, catalog,
                    WorkbenchRelicSeed.Instance).avatarBackdrop, Is.SameAs(fallback), "매개체 목록이 없으면 기본 바탕");

                Assert.That(AccountProfile.FindBackdrop(5, WorkbenchRelicSeed.Instance, mediums), Is.SameAs(fogTile));
                Assert.That(AccountProfile.FindBackdrop(8, WorkbenchRelicSeed.Instance, mediums), Is.Null,
                    "목록에 없는 매개체(8번 마패는 녹)는 예외 없이 null");
                Assert.That(AccountProfile.FindBackdrop(999, WorkbenchRelicSeed.Instance, mediums), Is.Null, "모르는 유물 번호");
                Assert.That(AccountProfile.FindBackdrop(null, WorkbenchRelicSeed.Instance, mediums), Is.Null, "고르지 않음");
            }
            finally
            {
                Object.DestroyImmediate(mediums);
                Object.DestroyImmediate(fog);
                Object.DestroyImmediate(catalog);
                DestroySprite(spirit);
                DestroySprite(fogTile);
                DestroySprite(fallback);
            }
        }

        [Test]
        public void AccountProfile_FindLook_PairsThePortraitWithItsSealMediumsAwakenedBackground()
        {
            Sprite portrait = NewSprite();
            Sprite fogTile = NewSprite();
            Sprite fogAwakened = NewSprite();
            WorkbenchHomeArt art = ScriptableObject.CreateInstance<WorkbenchHomeArt>();
            art.portraits.Add(new WorkbenchHomeArt.Portrait { relicId = 5, sprite = portrait });
            SealMediumData fog = ScriptableObject.CreateInstance<SealMediumData>();
            SetPrivateField(fog, "_sealMedium", SealMedium.Fog);
            SetPrivateField(fog, "_tileSprite", fogTile);
            SetPrivateField(fog, "_awakenedBackgroundSprite", fogAwakened);
            SealMediumCatalog mediums = ScriptableObject.CreateInstance<SealMediumCatalog>();
            SetPrivateField(mediums, "_sealMediums", new[] { fog });
            try
            {
                // 유물 5번(goryeo-celadon)의 매개체는 안개다.
                AvatarLook look = AccountProfile.FindLook(5, art, WorkbenchRelicSeed.Instance, mediums);
                Assert.That(look.HasPortrait, Is.True);
                Assert.That(look.Portrait.sprite, Is.SameAs(portrait));
                Assert.That(look.Backdrop, Is.SameAs(fogAwakened), "타일이 아니라 미니게임의 깨어난 배경을 깐다");

                AvatarLook noPortrait = AccountProfile.FindLook(2, art, WorkbenchRelicSeed.Instance, mediums);
                Assert.That(noPortrait.HasPortrait, Is.False, "그림 묶음에 없는 도깨비");
                Assert.That(AccountProfile.FindLook(5, null, WorkbenchRelicSeed.Instance, null).HasPortrait, Is.False, "그림 묶음이 없음");
                Assert.That(AccountProfile.FindLook(5, null, WorkbenchRelicSeed.Instance, null).Backdrop, Is.Null);
                AvatarLook none = AccountProfile.FindLook(null, art, WorkbenchRelicSeed.Instance, mediums);
                Assert.That(none.HasPortrait, Is.False, "기본 그림은 재료가 없다");
                Assert.That(none.Backdrop, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(mediums);
                Object.DestroyImmediate(fog);
                Object.DestroyImmediate(art);
                DestroySprite(portrait);
                DestroySprite(fogTile);
                DestroySprite(fogAwakened);
            }
        }

        // ---------- 도구 ----------

        private JamkkaebiApiClient Client(string accessToken) =>
            new JamkkaebiApiClient("https://example.invalid", accessToken, Transport);

        /// <summary>줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            Action before = _beforeResponse;
            _beforeResponse = null;
            before?.Invoke();
            completed(_responses.Count > 0
                ? _responses.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
            yield break;
        }

        private static ServerApiResult Ok(JToken data = null) => new ServerApiResult(true, "OK", "성공", data, 200);
        private static ServerApiResult Fail(string code) => new ServerApiResult(false, code, "실패", status: 401);

        private static JObject Profile(string friendCode, string nickname, int? spiritId) => new JObject
        {
            ["friendCode"] = friendCode,
            ["nickname"] = nickname,
            ["spiritId"] = spiritId.HasValue ? new JValue(spiritId.Value) : JValue.CreateNull()
        };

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

        private static CollectionCatalog CatalogWithSpirit(string relicId, Sprite spirit)
        {
            var catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
            catalog.Configure(
                new[] { new CollectionEraDefinition("goryeo", "고려", "", "", "", Color.white) },
                new[] { new CollectionRelicDefinition(relicId, "goryeo", "유물", "도깨비", "", "", Color.white, spiritIllustration: spirit) });
            return catalog;
        }

        /// <summary>ScriptableObject의 직렬화 필드를 채운다(SealMediumCatalogTests와 같은 방식).</summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"{target.GetType().Name}에 '{fieldName}' 필드가 없습니다.");
            field.SetValue(target, value);
        }

        private static Sprite NewSprite()
        {
            var texture = new Texture2D(2, 2);
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        private static void DestroySprite(Sprite sprite)
        {
            Texture2D texture = sprite.texture;
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        /// <param name="salt">같은 계정의 다른 토큰을 만들 때 넣는 값.</param>
        private static string Token(string subject, string salt = "") =>
            Base64Url("{\"alg\":\"HS256\"}") + "." +
            Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800,\"jti\":\"" + salt + "\"}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
