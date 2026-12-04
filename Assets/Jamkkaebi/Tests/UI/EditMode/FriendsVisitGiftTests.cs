using System;
using System.Collections;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>친구 전시관 방문 화면의 선물 버튼이 "보냄"으로 바뀌는 조건을 검사합니다.</summary>
    public sealed class FriendsVisitGiftTests
    {
        private static FriendProfile Friend(string giftState) =>
            new FriendProfile("도토리", "H2RX9KTA", 1, 0, giftState: giftState);

        private static ServerApiResult Ok(string dataJson) =>
            new ServerApiResult(true, "S000", "성공", dataJson == null ? null : JToken.Parse(dataJson.Replace('\'', '"')), 200);

        /// <summary>
        /// 친구 화면의 변경 요청 가운데 정성을 주는 응답(방문 보상, 선물)만 프로필을 다시 묻게 하는지,
        /// 실패한 응답과 정성과 무관한 응답(친구 요청, 차단)은 아닌지 검사합니다.
        /// </summary>
        [Test]
        public void OnlyResponsesThatGrantJeongseongAskForTheProfileAgain()
        {
            Assert.IsTrue(FriendsPresenter.GrantsJeongseong(Ok("{'jeongseongGained':5,'visitRewardClaimed':true}")), "방문 보상");
            Assert.IsTrue(FriendsPresenter.GrantsJeongseong(Ok("{'jeongseongGained':3,'giftState':'SENT'}")), "선물");
            Assert.IsTrue(FriendsPresenter.GrantsJeongseong(Ok("{'jeongseongGained':0,'visitRewardClaimed':true}")), "0이어도 서버 값을 다시 읽는다");

            Assert.IsFalse(FriendsPresenter.GrantsJeongseong(Ok("{'status':'ACCEPTED'}")), "친구 요청 수락");
            Assert.IsFalse(FriendsPresenter.GrantsJeongseong(Ok(null)), "본문 없는 성공(차단 해제 등)");
            Assert.IsFalse(FriendsPresenter.GrantsJeongseong(Ok("[]")));
            Assert.IsFalse(FriendsPresenter.GrantsJeongseong(
                new ServerApiResult(false, "F010", "이미 받았습니다.", JToken.Parse("{\"jeongseongGained\":5}"), 409)), "실패한 요청");
            Assert.IsFalse(FriendsPresenter.GrantsJeongseong(null));
        }

        /// <summary>
        /// 방문 보상 명령(전시 백엔드)이 성공하면 세션에 프로필이 묵었다고 한 번 알리고, 실패하거나 형식이 틀린 응답에는 알리지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void ServerVisitReward_MarksTheProfileStaleOnlyOnSuccess()
        {
            ServerApiResult next = null;
            IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
            {
                completed(next);
                yield break;
            }
            string token = Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"AAAA1111\",\"exp\":4102444800}") + ".signature";
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", token, Transport);
            var backend = new ServerExhibitionBackend(client);
            ServerSession.Close();
            ServerSession.Open(client);
            int stale = 0;
            Action count = () => stale++;
            ServerSession.ProfileStale += count;
            try
            {
                int gained = -1;
                string error = null;
                void Claim()
                {
                    IEnumerator claim = backend.ClaimVisitReward("H2RX9KTA", amount => gained = amount, message => error = message);
                    Drain(claim);
                }

                next = new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요.");
                Claim();
                Assert.IsNotNull(error);
                Assert.AreEqual(0, stale, "실패한 요청");

                next = Ok("{'jeongseongGained':'5','visitRewardClaimed':true}");
                Claim();
                Assert.AreEqual(0, stale, "형식이 틀린 응답");

                next = Ok("{'jeongseongGained':5,'visitRewardClaimed':true}");
                Claim();
                Assert.AreEqual(5, gained);
                Assert.AreEqual(1, stale);
            }
            finally
            {
                ServerSession.ProfileStale -= count;
                ServerSession.Close();
            }
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private static string Base64Url(string text) =>
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>
        /// 서버 모드에서 이 친구에게 선물한 뒤에는 보낸 것으로 보는지 검사합니다.
        /// 서버 모드의 받는 사람 표시는 친구 코드가 아니라 "SERVER_SENT"라, 코드 비교로는 알 수 없습니다.
        /// </summary>
        [Test]
        public void ServerMode_SentToThisFriend_IsSent()
        {
            // 선물 직후: 목록 재조회로 프로필은 SENT, 방문 스냅샷은 방문했을 때의 AVAILABLE 그대로다.
            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("SENT"), "SERVER_SENT", true, "AVAILABLE"));
            // 선물한 뒤 다시 방문: 스냅샷도 SENT다.
            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("SENT"), "SERVER_SENT", true, "SENT"));
            // 목록 재조회가 실패해 프로필이 옛 값이어도 스냅샷이 SENT면 보낸 것이다.
            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), "SERVER_SENT", true, "SENT"));
        }

        /// <summary>서버 모드에서 다른 친구에게 보냈거나 아직 보내지 않았으면 이 친구에게 보낸 것이 아닌지 검사합니다.</summary>
        [TestCase("DONE_TODAY", "SERVER_SENT", "DONE_TODAY")]
        [TestCase("AVAILABLE", null, "AVAILABLE")]
        [TestCase("RECEIVER_FULL", null, "RECEIVER_FULL")]
        [TestCase("AVAILABLE", null, null)]
        public void ServerMode_NotSentToThisFriend_IsNotSent(string profileState, string recipient, string snapshotState)
        {
            Assert.IsFalse(FriendsPresenter.GiftSentTo(Friend(profileState), recipient, true, snapshotState));
        }

        /// <summary>모의 모드는 지금처럼 선물한 친구의 코드로 판단하는지 검사합니다.</summary>
        [Test]
        public void MockMode_UsesRecipientCode()
        {
            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), "H2RX9KTA", false, "AVAILABLE"));
            Assert.IsFalse(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), "K7QM3PVX", false, "AVAILABLE"));
            Assert.IsFalse(FriendsPresenter.GiftSentTo(Friend("SENT"), null, false, "SENT"));
        }

        /// <summary>
        /// 선물은 성공했는데 목록 재조회가 실패해 프로필과 스냅샷이 모두 옛 값이어도,
        /// 방금 보낸 친구는 보낸 것으로 보고 다른 친구는 그렇지 않은지 검사합니다.
        /// </summary>
        [Test]
        public void ServerMode_ReloadFailedAfterGift_UsesRecordedRecipient()
        {
            var state = new FriendsPreviewState(new System.DateTime(2026, 11, 29));
            state.ClearForServer();
            state.MarkServerGiftSent("h2rx-9kta");
            Assert.AreEqual("H2RX9KTA", state.ServerGiftCode);

            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), state.GiftRecipient, true, "AVAILABLE", state.ServerGiftCode));
            var other = new FriendProfile("새벽이", "K7QM3PVX", 1, 0);
            Assert.IsFalse(FriendsPresenter.GiftSentTo(other, state.GiftRecipient, true, "AVAILABLE", state.ServerGiftCode));

            // 서버 상태를 다시 받으면 기록은 지워지고 서버 값만 본다.
            state.ClearForServer();
            Assert.IsNull(state.ServerGiftCode);
        }

        /// <summary>
        /// 방문 화면을 연 채로 날짜가 바뀌어 목록이 오늘 값으로 다시 왔으면, 어제 스냅샷의 SENT 를 쓰지 않는지 검사합니다.
        /// 스냅샷이 목록보다 새 값이면(다른 기기에서 선물한 뒤 방문) 그대로 씁니다.
        /// </summary>
        [Test]
        public void StaleSnapshot_IsIgnoredOnceListReloads()
        {
            // 방문(3번째 요청) 뒤에 요청한 목록(4번째)이 반영돼 있다 → 스냅샷 값은 버린다.
            string stale = FriendsPresenter.CurrentSnapshotGiftState("SENT", 3, 4);
            Assert.IsNull(stale);
            Assert.IsFalse(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), null, true, stale));

            // 목록(3번째)보다 방문(4번째)을 나중에 요청했다 → 스냅샷 값을 쓴다.
            // 목록 응답이 방문 응답보다 늦게 도착해도 요청 순서는 그대로라 결과가 같다.
            string current = FriendsPresenter.CurrentSnapshotGiftState("SENT", 4, 3);
            Assert.AreEqual("SENT", current);
            Assert.IsTrue(FriendsPresenter.GiftSentTo(Friend("AVAILABLE"), null, true, current));
        }

        /// <summary>프로필이 없으면 보낸 것으로 보지 않는지 검사합니다.</summary>
        [Test]
        public void NullProfile_IsNotSent()
        {
            Assert.IsFalse(FriendsPresenter.GiftSentTo(null, "SERVER_SENT", true, "SENT"));
        }
    }
}
