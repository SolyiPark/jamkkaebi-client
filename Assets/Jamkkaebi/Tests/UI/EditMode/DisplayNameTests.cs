using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 다른 사용자가 지은 이름이 화면 글자의 서식 태그나 줄바꿈으로 해석되지 않게 다듬는지 검사합니다.
    /// 서버 응답을 화면 데이터로 바꾸는 자리마다 적용됐는지도 함께 봅니다.
    /// </summary>
    public sealed class DisplayNameTests
    {
        /// <summary>꺾쇠는 지우고 제어 문자·줄 구분자는 공백으로 바꾸는지 검사합니다.</summary>
        [TestCase("<b>굵게</b>", "b굵게/b")]
        [TestCase("<size=1>가", "size=1가")]
        [TestCase("가\n나\n다", "가 나 다")]
        [TestCase("탭\t문자", "탭 문자")]
        [TestCase("줄\u2028구분", "줄 구분")]
        [TestCase("\n앞뒤\r\n", "앞뒤")]
        public void Clean_RemovesMarkupAndBreaks(string input, string expected)
        {
            Assert.AreEqual(expected, DisplayName.Clean(input));
        }

        /// <summary>문제없는 이름은 그대로 두는지 검사합니다(이모지·기호·가운데 공백 포함).</summary>
        [TestCase("잠깨비")]
        [TestCase("도깨비😀!")]
        [TestCase("잠 깨비")]
        [TestCase("a&b=c")]
        public void Clean_KeepsOrdinaryNames(string input)
        {
            Assert.AreEqual(input, DisplayName.Clean(input));
            Assert.IsFalse(DisplayName.HasDisallowed(input));
        }

        /// <summary>null은 null로 두고, 남는 글자가 없으면 대체 글자를 주는지 검사합니다(첫 글자를 뽑는 화면이 빈 이름을 받지 않게).</summary>
        [Test]
        public void Clean_HandlesNullAndEmptyResult()
        {
            Assert.IsNull(DisplayName.Clean(null));
            Assert.AreEqual(DisplayName.Fallback, DisplayName.Clean("<>"));
            Assert.AreEqual(DisplayName.Fallback, DisplayName.Clean("\n\t"));
        }

        /// <summary>쓸 수 없는 글자가 없는 입력도 앞뒤 공백을 자르고, 빈 값이면 대체 글자를 주는지 검사합니다.</summary>
        [TestCase("", DisplayName.Fallback)]
        [TestCase("   ", DisplayName.Fallback)]
        [TestCase("  잠깨비 ", "잠깨비")]
        public void Clean_TrimsAndFallsBackWithoutDisallowedCharacters(string input, string expected)
        {
            Assert.AreEqual(expected, DisplayName.Clean(input));
        }

        /// <summary>친구 프로필의 닉네임이 다듬어져 들어오는지 검사합니다.</summary>
        [Test]
        public void FriendProfile_UsesCleanNickname()
        {
            var player = new JObject { ["friendCode"] = "H2RX9KTA", ["nickname"] = "<b>굵게</b>" };
            Assert.AreEqual("b굵게/b", FriendsServerMapper.Profile(player).Name);

            player["nickname"] = "가\n나\n다";
            Assert.AreEqual("가 나 다", FriendsServerMapper.Profile(player).Name);
        }

        /// <summary>친구 전시관 방문 응답의 도깨비 이름이 다듬어져 들어오는지 검사합니다.</summary>
        [Test]
        public void VisitSnapshot_UsesCleanSpiritName()
        {
            JObject payload = JObject.Parse(@"{
                'owner': {'friendCode': 'H2RX9KTA'},
                'spirits': [{'relicId': 8, 'spiritName': '<i>기울</i>', 'position': {'x': 2, 'y': 4}}],
                'buildings': [],
                'grid': {'width': 7, 'height': 7}, 'giftState': 'AVAILABLE', 'visitRewardAvailable': true
            }");
            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            Assert.AreEqual("i기울/i", snapshot.Placements.Single().Name);
        }

        /// <summary>작업대의 이름 변경 응답이 다듬어져 들어오는지 검사합니다.</summary>
        [Test]
        public void WorkbenchRenameResult_UsesCleanSpiritName()
        {
            JObject data = JObject.Parse("{'relic': {'spiritName': '줄\\n바꿈'}}");
            Assert.AreEqual("줄 바꿈", WorkbenchServerMapper.SpiritName(data));
        }
    }
}
