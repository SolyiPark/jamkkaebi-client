using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using Jamkkaebi.Tests.UI.Support;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>유물 상세 조회 결과가 도깨비 상세 화면의 이름·시대·선명도 칩·친밀도 게이지·남은 시간·버튼 구성으로 바뀌는 규칙을 확인한다.</summary>
    public sealed class DokkaebiDetailDataTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);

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
            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(2, "달빛", null);

            Assert.That(data.Name, Is.EqualTo("달빛"));
            Assert.That(data.Clarity, Is.Null);
            Assert.That(data.ClarityLabel, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(data.Intimacy, Is.Null, "모르는 친밀도를 0으로 채우지 않는다");
            Assert.That(data.ClarityChangesAt, Is.Null);
            Assert.That(data.Era, Is.EqualTo(0), "시대는 상세 없이도 작업대 유물 정보로 안다(2 금동대향로 = 삼국)");
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.False);
        }

        [Test]
        public void MissingNameFallsBackToAGenericOne()
        {
            Assert.That(DokkaebiDetailDataBuilder.Build(2, null, null).Name, Is.EqualTo(DokkaebiDetailDataBuilder.FallbackName));
            Assert.That(DokkaebiDetailDataBuilder.Build(2, "  ", null).Name, Is.EqualTo(DokkaebiDetailDataBuilder.FallbackName));
        }

        [Test]
        public void ClearSpiritShowsAllChoicesWithoutEmphasis()
        {
            RelicDetail detail = _backend.DetailOf(2);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Clear));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(2, "목록 이름", detail);

            Assert.That(data.Name, Is.EqualTo(detail.SpiritName), "상세가 오면 상세의 이름을 쓴다");
            Assert.That(data.ClarityLabel, Is.EqualTo("반짝"));
            Assert.That(data.ClarityChangesAt, Is.EqualTo(detail.ClarityChangesAt), "작업대처럼 다음 선명도까지 남은 시간을 센다");
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.False);
        }

        [Test]
        public void FadedSpiritKeepsChoicesAndEmphasizesWorkbench()
        {
            RelicDetail detail = _backend.DetailOf(8);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Faded));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(8, null, detail);

            Assert.That(data.ClarityLabel, Is.EqualTo("흐릿"));
            Assert.That(data.Era, Is.EqualTo(2), "8 마패 = 조선");
            Assert.That(data.ShowAskStatus && data.ShowListenStory, Is.True);
            Assert.That(data.EmphasizeWorkbench, Is.True);
        }

        [Test]
        public void ResealedSpiritLeavesOnlyTheWorkbenchButton()
        {
            RelicDetail detail = _backend.DetailOf(9);
            Assume.That(detail.Clarity, Is.EqualTo(Clarity.Resealed));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(9, null, detail);

            Assert.That(data.ClarityLabel, Is.EqualTo("깜깜"));
            Assert.That(data.ClarityChangesAt, Is.Null, "재봉인은 더 떨어지지 않아 작업대처럼 남은 시간을 쓰지 않는다");
            Assert.That(data.Intimacy, Is.Not.Null);
            Assert.That(data.ShowAskStatus, Is.False);
            Assert.That(data.ShowListenStory, Is.False);
            Assert.That(data.EmphasizeWorkbench, Is.True);
        }

        [TestCase(0, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(12, 4)]
        public void IntimacyIsTheWorkbenchGaugeOfTheCareCount(int careCount, int level)
        {
            RelicDetail detail = With(2, careCount, Now - TimeSpan.FromDays(3));

            DokkaebiDetailData data = DokkaebiDetailDataBuilder.Build(2, null, detail);

            Assert.That(data.Intimacy, Is.Not.Null);
            Assert.That(data.Intimacy.Value.Level, Is.EqualTo(level));
            Assert.That(data.Intimacy.Value, Is.EqualTo(IntimacyPolicy.Default.GaugeOf(careCount)), "작업대 정령 상세의 게이지와 같은 값이다");
        }

        [Test]
        public void SpiritWithoutStoriesDoesNotOfferListening()
        {
            // 상세 조회 전에도, 온 뒤에도 숨긴다. 안부 묻기는 그대로다.
            DokkaebiDetailData unknown = DokkaebiDetailDataBuilder.Build(2, null, null, hasStories: false);
            DokkaebiDetailData clear = DokkaebiDetailDataBuilder.Build(2, null, _backend.DetailOf(2), hasStories: false);

            Assert.That(unknown.ShowListenStory, Is.False);
            Assert.That(clear.ShowListenStory, Is.False);
            Assert.That(unknown.ShowAskStatus && clear.ShowAskStatus, Is.True);
            Assert.That(DokkaebiDetailDataBuilder.Build(9, null, _backend.DetailOf(9), hasStories: true).ShowListenStory,
                Is.False, "재봉인이면 이야기가 있어도 작업대 버튼만 남는다");
        }

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DokkaebiDetailDataBuilder.Build(0, null, null));
            Assert.Throws<ArgumentException>(() => DokkaebiDetailDataBuilder.Build(8, null, _backend.DetailOf(2)),
                "다른 유물의 상세를 섞어 쓰면 안 된다");
            Assert.Throws<ArgumentException>(() => new DokkaebiDetailData(2, "", -1, null, "–", null, null, true, true, false));
            Assert.Throws<ArgumentException>(() => new DokkaebiDetailData(2, "이름", -1, (Clarity)9, "–", null, null, true, true, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DokkaebiDetailData(2, "이름", 3, null, "–", null, null, true, true, false));
        }
    }
}
