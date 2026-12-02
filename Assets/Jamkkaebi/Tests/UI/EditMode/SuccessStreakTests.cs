using System;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>서버 응답의 연속 정화 성공 기록(<c>successStreak</c>)을 읽는 규칙을 검사합니다.</summary>
    public sealed class SuccessStreakTests
    {
        [Test]
        public void Read_TakesTheThreeValues()
        {
            SuccessStreak streak = SuccessStreak.Read(JObject.Parse(
                "{\"friendCode\":\"AAAA1111\",\"successStreak\":{\"days\":3,\"bestDays\":7,\"succeededToday\":true}}"));

            Assert.That(streak, Is.Not.Null);
            Assert.That(streak.Days, Is.EqualTo(3));
            Assert.That(streak.BestDays, Is.EqualTo(7));
            Assert.That(streak.SucceededToday, Is.True);
        }

        /// <summary>그 값을 주기 전의 서버(키 없음)와 모양이 다른 응답은 "모름"으로 읽는지 검사합니다.</summary>
        [TestCase("{}")]
        [TestCase("{\"successStreak\":null}")]
        [TestCase("{\"successStreak\":5}")]
        [TestCase("{\"successStreak\":{\"days\":3,\"bestDays\":7}}")]
        [TestCase("{\"successStreak\":{\"days\":\"3\",\"bestDays\":7,\"succeededToday\":true}}")]
        [TestCase("{\"successStreak\":{\"days\":-1,\"bestDays\":7,\"succeededToday\":true}}")]
        [TestCase("{\"successStreak\":{\"days\":3,\"bestDays\":99999999999999999999,\"succeededToday\":true}}")]
        [TestCase("{\"successStreak\":{\"days\":3,\"bestDays\":7,\"succeededToday\":1}}")]
        public void Read_ReturnsNullForMissingOrMalformedValues(string json)
        {
            Assert.That(SuccessStreak.Read(JObject.Parse(json)), Is.Null);
        }

        [Test]
        public void Read_ReturnsNullWithoutAnObject()
        {
            Assert.That(SuccessStreak.Read(null), Is.Null);
            Assert.That(SuccessStreak.Read(new JArray()), Is.Null);
        }

        [Test]
        public void BestDays_IsNeverBelowDays()
        {
            Assert.That(new SuccessStreak(4, 2, true).BestDays, Is.EqualTo(4));
        }

        [Test]
        public void NegativeDays_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SuccessStreak(-1, 0, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SuccessStreak(0, -1, false));
        }

        [Test]
        public void Equality_ComparesTheValues()
        {
            Assert.That(new SuccessStreak(3, 7, true), Is.EqualTo(new SuccessStreak(3, 7, true)));
            Assert.That(new SuccessStreak(3, 7, true), Is.Not.EqualTo(new SuccessStreak(3, 7, false)));
            Assert.That(new SuccessStreak(3, 7, true).Equals(null), Is.False);
        }
    }
}
