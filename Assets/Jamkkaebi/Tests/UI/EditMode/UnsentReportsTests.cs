using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>정산을 받지 못한 정화 결과를 누구에게 돌려주고 언제 버리는지 검사합니다.</summary>
    public sealed class UnsentReportsTests
    {
        private static readonly PlayReport Success = new PlayReport(PlayResult.Success, null, 8, 1, 20, 1);

        [SetUp]
        public void SetUp() => UnsentReports.Clear();

        [TearDown]
        public void TearDown() => UnsentReports.Clear();

        private static UnsentReport Held(object owner, string token = "play-1") =>
            new UnsentReport(owner, new PurificationSession(token, 8, EntryRoute.First, Phase.Unseal,
                MinigameDifficulty.Normal, SealMedium.Rust, 42), Success, null, "봉인 해제", "유물");

        [Test]
        public void HeldReport_ComesBackToTheSameOwner_UntilItIsCleared()
        {
            UnsentReport held = Held("KM-1");
            UnsentReports.Hold(held);

            // 계정은 문자열이라 값이 같으면 같은 주인이다(다시 로그인하면 문자열 객체는 다르다).
            Assert.That(UnsentReports.Find(new string("KM-1".ToCharArray())), Is.SameAs(held));
            Assert.That(held.CareBefore, Is.SameAs(SpiritDialogueState.Unknown), "관리 전 상태를 모르면 모르는 값으로 둔다");

            UnsentReports.Clear("play-other");
            Assert.That(UnsentReports.Find("KM-1"), Is.SameAs(held), "다른 판을 치워도 남는다");
            UnsentReports.Clear("play-1");
            Assert.That(UnsentReports.Find("KM-1"), Is.Null);
        }

        [Test]
        public void UnknownOwner_GetsNothing_ButLeavesTheReport()
        {
            UnsentReport held = Held("KM-1");
            UnsentReports.Hold(held);

            Assert.That(UnsentReports.Find(null), Is.Null, "계정을 아직 모르면 주지 않는다");
            Assert.That(UnsentReports.Find("KM-1"), Is.SameAs(held), "그래도 버리지는 않는다");
        }

        [Test]
        public void AnotherOwner_GetsNothing_AndTheReportIsDropped()
        {
            UnsentReports.Hold(Held("KM-1"));

            Assert.That(UnsentReports.Find("KM-2"), Is.Null);
            Assert.That(UnsentReports.Find("KM-1"), Is.Null, "다른 계정이 들어오면 앞 계정의 판은 버린다");
        }

        [Test]
        public void NewReport_ReplacesTheHeldOne()
        {
            UnsentReports.Hold(Held("KM-1", "play-1"));
            UnsentReport second = Held("KM-1", "play-2");
            UnsentReports.Hold(second);

            Assert.That(UnsentReports.Find("KM-1"), Is.SameAs(second));
        }

        [Test]
        public void MissingParts_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => UnsentReports.Hold(null));
            Assert.Throws<ArgumentNullException>(() => Held(null));
            Assert.Throws<ArgumentNullException>(() => new UnsentReport("KM-1", null, Success, null, null, null));
        }
    }
}
