using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>유물 상세 조회 결과가 도깨비 상세 화면의 이름·배지·수치 요약·버튼 구성으로 바뀌는 규칙을 확인한다.</summary>
    public sealed class DokkaebiDetailDataTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

        /// <summary>Now(한국 시간 29일 12시)의 한국 달력 날짜.</summary>
        private static readonly DateTime Today = new DateTime(2026, 11, 29);

        private HeldRelicDetailBackend _backend;

        [SetUp]
        public void SetUp() => _backend = new HeldRelicDetailBackend(() => Now);

        /// <summary>모의 백엔드의 상세에서 관리 횟수와 마지막 정화 시각만 바꾼 상세.</summary>
        private RelicDetail With(int relicId, int careCount, DateTime lastPurifiedAt)
        {
            RelicDetail source = _backend.DetailOf(relicId);
            return new RelicDetail(relicId, source.Status, source.SpiritName, source.Clarity, lastPurifiedAt,
                source.ClarityChangesAt, careCount, source.NextPlay);
        }

        [Test]
        public void MissingDetailShowsUnknownInsteadOfZero()
        {
            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(2, "달빛", null, Today);

            Assert.That(data.Name, Is.EqualTo("달빛"));
            Assert.That(data.Clarity, Is.Null);
            Assert.That(data.ClarityLabel, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(data.Summary, Is.EqualTo("Lv.– · 관리 –회 · 마지막 관리 –"));
            Assert.That(data.Summary, Does.Not.Contain("0"));
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.False);
        }

        [Test]
        public void MissingNameFallsBackToAGenericOne()
        {
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, null, Today).Name, Is.EqualTo(DokkaebiDetailDataBuilder.FallbackName));
            Assert.That(DokkaebiDetailDataBuilder.Build(2, "  ", null, Today).Name, Is.EqualTo(DokkaebiDetailDataBuilder.FallbackName));
        }

        [Test]
        public void ClearSpiritShowsAllChoicesWithoutEmphasis()
        {
            RelicDetail detail = _backend.DetailOf(2);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Clear));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(2, "목록 이름", detail, Today);

            Assert.That(data.Name, Is.EqualTo(detail.SpiritName), "상세가 오면 상세의 이름을 쓴다");
            Assert.That(data.ClarityLabel, Is.EqualTo("선명"));
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.False);
        }

        [Test]
        public void FadedSpiritKeepsChoicesAndEmphasizesWorkbench()
        {
            RelicDetail detail = _backend.DetailOf(8);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Faded));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(8, null, detail, Today);

            Assert.That(data.ClarityLabel, Is.EqualTo("흐려짐"));
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.True);
        }

        [Test]
        public void ResealedSpiritLeavesOnlyTheWorkbenchButton()
        {
            RelicDetail detail = _backend.DetailOf(9);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Resealed));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(9, null, detail, Today);

            Assert.That(data.ClarityLabel, Is.EqualTo("재봉인"));
            Assert.That(data.ShowAskStatus, Is.False);
            Assert.That(data.ShowListenStory, Is.False);
            Assert.That(data.EmphasizeWorkbench, Is.True);
        }

        [TestCase(0, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(12, 4)]
        public void SummaryShowsIntimacyLevelAndCareCount(int careCount, int level)
        {
            RelicDetail detail = With(2, careCount, Now - TimeSpan.FromDays(3));

            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, detail, Today).Summary,
                Is.EqualTo($"Lv.{level} · 관리 {careCount}회 · 마지막 관리 3일 전"));
        }

        [Test]
        public void LastCareCountsKoreanCalendarDaysAndNeverGoesNegative()
        {
            // 같은 날 새벽 1시에 관리했으면 오늘이다.
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, With(2, 0, Now - TimeSpan.FromHours(11)), Today).Summary,
                Does.EndWith("오늘 관리"));
            // 전날 밤 11시. 24시간이 지나지 않았어도 달력으로는 어제다. 대사가 세는 날 수와 같다.
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, With(2, 0, Now - TimeSpan.FromHours(13)), Today).Summary,
                Does.EndWith("마지막 관리 1일 전"));
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, With(2, 0, Now - TimeSpan.FromHours(49)), Today).Summary,
                Does.EndWith("마지막 관리 2일 전"));
            // 기기 시계가 서버보다 늦어 마지막 정화가 내일로 보이는 경우.
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, With(2, 0, Now + TimeSpan.FromHours(13)), Today).Summary,
                Does.EndWith("오늘 관리"));
        }

        [Test]
        public void SpiritWithoutStoriesDoesNotOfferListening()
        {
            // 상세 조회 전에도, 온 뒤에도 숨긴다. 안부 묻기는 그대로다.
            DokkaebiDetailData unknown = DokkaebiDetailDataBuilder.Build(2, null, null, Today, hasStories: false);
            DokkaebiDetailData clear = DokkaebiDetailDataBuilder.Build(2, null, _backend.DetailOf(2), Today, hasStories: false);

            Assert.That(unknown.ShowListenStory, Is.False);
            Assert.That(clear.ShowListenStory, Is.False);
            Assert.That(unknown.ShowAskStatus && clear.ShowAskStatus, Is.True);
            Assert.That(DokkaebiDetailDataBuilder.Build(9, null, _backend.DetailOf(9), Today, hasStories: true).ShowListenStory,
                Is.False, "재봉인이면 이야기가 있어도 작업대 버튼만 남는다");
        }

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DokkaebiDetailDataBuilder.Build(0, null, null, Today));
            Assert.Throws<ArgumentException>(() => DokkaebiDetailDataBuilder.Build(8, null, _backend.DetailOf(2), Today),
                "다른 유물의 상세를 섞어 쓰면 안 된다");
            Assert.Throws<ArgumentException>(() => new DokkaebiDetailData(2, "", null, "–", "요약", true, true, false));
            Assert.Throws<ArgumentException>(() => new DokkaebiDetailData(2, "이름", (Clarity)9, "–", "요약", true, true, false));
        }
    }
}
