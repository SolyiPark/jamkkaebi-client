using System;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    /// <summary>
    /// 로컬 서버(jamkkaebi-server main 677c295, 2026-11-20)가 실제로 돌려준 친구·요청·추천·차단 응답을 그대로 저장해 두고,
    /// 친구 탭 변환 코드가 서버 시각을 정해진 형식으로 표시하는지 검증합니다. 서버 없이 돕니다.
    /// 응답 원본은 LocalServerFixtures 폴더의 json 파일입니다.
    /// </summary>
    public sealed class LocalServerSocialResponseTests
    {
        /// <summary>저장해 둔 서버 응답을 읽어 성공 응답의 data 부분을 반환합니다.</summary>
        private static JToken Data(string name)
        {
            string path = Path.Combine(Application.dataPath, "Jamkkaebi/Tests/UI/EditMode/LocalServerFixtures", name + ".json");
            var result = ServerApiResult.Parse(File.ReadAllText(path), 200);
            Assert.IsTrue(result.Success, name);
            return result.Data;
        }

        /// <summary>요청 만료 시각과 차단 시각은 기기 언어 설정과 무관하게 yyyy-MM-dd HH:mm 형식으로 표시합니다.</summary>
        [Test]
        public void RequestExpiryAndBlockTimesUseFixedFormat()
        {
            var state = FriendsServerMapper.Create(Data("friends"), Data("received"), Data("sent"), Data("recommendations"), Data("blocks"));

            StringAssert.Contains("2026-12-04 16:27", state.Received[0].LastSeen);
            StringAssert.Contains("2026-12-04 16:27", state.Sent[0].LastSeen);
            StringAssert.Contains("2026-11-20 16:27", state.Blocked[0].LastSeen);
        }

        /// <summary>요청 탭은 서버의 만료 시각으로 "N일 후 만료"를 쓴다. 날짜만 세고 시각은 보지 않는다.</summary>
        [Test]
        public void RequestExpiryCountsDaysLeft()
        {
            var state = FriendsServerMapper.Create(Data("friends"), Data("received"), Data("sent"), Data("recommendations"), Data("blocks"));
            DateTime? expires = state.RequestExpiry(state.Received[0]);

            Assert.That(expires, Is.EqualTo(new DateTime(2026, 12, 4, 16, 27, 1)).Within(TimeSpan.FromSeconds(1)));
            Assert.That(FriendsPreviewState.ExpiryLabel(expires, new DateTime(2026, 11, 21, 23, 59, 0)), Is.EqualTo("13일 후 만료"));
            Assert.That(FriendsPreviewState.ExpiryLabel(expires, new DateTime(2026, 12, 4, 0, 1, 0)), Is.EqualTo("오늘 만료"));
            Assert.That(FriendsPreviewState.ExpiryLabel(expires, new DateTime(2026, 12, 5)), Is.EqualTo("만료됨"));
            Assert.That(FriendsPreviewState.ExpiryLabel(null, DateTime.Now), Is.Empty);
        }

        /// <summary>프로필 그림을 고른 친구는 spiritId를, 기본 그림인 친구는 키가 없으므로 null을 갖습니다.</summary>
        [Test]
        public void ProfileReadsSpiritIdOnlyWhenPresent()
        {
            var chosen = JToken.Parse("{'friendCode':'H2RX9KTA','nickname':'도토리','spiritId':5}");
            var plain = JToken.Parse("{'friendCode':'K7QM3PVX','nickname':'새벽이'}");

            Assert.That(FriendsServerMapper.Profile(chosen).SpiritId, Is.EqualTo(5));
            Assert.That(FriendsServerMapper.Profile(plain).SpiritId, Is.Null);
        }
    }
}
