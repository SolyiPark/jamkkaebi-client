using System;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 건물 상세 응답 읽기와, 그 응답·도감 카탈로그를 건물 상세 화면의 값으로 바꾸는 규칙을 확인한다.
    /// 유물 고정 정보는 게임의 것(<see cref="WorkbenchRelicSeed"/>)을 그대로 쓴다: 삼국 시대 유물의 relicId는 1·2·3이다.
    /// </summary>
    public sealed class BuildingDetailDataTests
    {
        private CollectionCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<CollectionCatalog>();
            _catalog.Configure(
                new[]
                {
                    new CollectionEraDefinition("samguk", "삼국", "기원전 57 ~ 935", "세 나라가 겨루던 시대.", "석굴암", Color.red),
                    new CollectionEraDefinition("goryeo", "고려", "", "푸른 빛의 시대.", "개성 만월대", Color.green)
                },
                new[]
                {
                    new CollectionRelicDefinition("samguk-turtle-water-dropper", "samguk", "거북이 모양 연적", "거북이", "", "", Color.blue),
                    new CollectionRelicDefinition("samguk-incense-burner", "samguk", "금동대향로", "향산이", "", "", Color.blue),
                    new CollectionRelicDefinition("goryeo-celadon", "goryeo", "상감 청자 매병", "구름결", "", "", Color.blue),
                    new CollectionRelicDefinition("samguk-unknown-to-the-seed", "samguk", "이름 모를 토기", "", "", "", Color.blue)
                });
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_catalog);

        private static JObject Response() => JObject.Parse(@"{
            'buildingId':1,'era':'THREE_KINGDOMS','name':'석굴암','level':3,'maxLevel':5,
            'story':'토함산 자락에 돌을 쌓아 올렸다.','acquiredAt':'2026-12-01T23:30:00','displayed':true,'balance':12,
            'nextLevel':{'level':4,'cost':30}}");

        // ---------- 응답 읽기 ----------

        [Test]
        public void ParseReadsNameStoryAndAcquiredDateAndIgnoresLevelFields()
        {
            BuildingDetail detail = BuildingDetail.Parse(Response(), 1);

            Assert.That(detail.BuildingId, Is.EqualTo(1));
            Assert.That(detail.Name, Is.EqualTo("석굴암"));
            Assert.That(detail.Story, Is.EqualTo("토함산 자락에 돌을 쌓아 올렸다."));
            Assert.That(detail.AcquiredAt, Is.EqualTo(new DateTime(2026, 12, 1, 23, 30, 0)), "한국 시간 그대로다");
        }

        [Test]
        public void ParseAcceptsAResponseWithOnlyTheId()
        {
            BuildingDetail detail = BuildingDetail.Parse(JObject.Parse("{'buildingId':2,'name':'  ','acquiredAt':'어제'}"), 2);

            Assert.That(detail.Name, Is.Null);
            Assert.That(detail.Story, Is.Null);
            Assert.That(detail.AcquiredAt, Is.Null, "읽지 못한 시각은 모르는 값이다");
        }

        [TestCase("{}")]
        [TestCase("[]")]
        [TestCase("{'buildingId':'1'}")]
        [TestCase("{'buildingId':2}")]
        [TestCase("{'buildingId':99999999999}")]
        public void ParseRejectsAMissingOrDifferentBuilding(string json)
        {
            Assert.Throws<FormatException>(() => BuildingDetail.Parse(JToken.Parse(json), 1));
        }

        [Test]
        public void ParseRejectsMissingData()
        {
            Assert.Throws<FormatException>(() => BuildingDetail.Parse(null, 1));
        }

        // ---------- 화면 값 ----------

        [Test]
        public void ServerDetailFillsNameDateAndStoryAndTheCatalogFillsEraAndResidents()
        {
            BuildingDetailData data = BuildingDetailDataBuilder.Build(1, "목록 이름", BuildingDetail.Parse(Response(), 1), false,
                _catalog, WorkbenchRelicSeed.Instance, relicId => relicId == 2 ? "지어 준 이름" : null, true);

            Assert.That(data.Name, Is.EqualTo("석굴암"));
            Assert.That(data.EraLine, Is.EqualTo("삼국 · 기원전 57 ~ 935"));
            Assert.That(data.AcquiredLine, Is.EqualTo("획득일 2026.12.01"));
            Assert.That(data.Story, Is.EqualTo("토함산 자락에 돌을 쌓아 올렸다."));
            Assert.That(data.CanEdit, Is.True);
            Assert.That(data.Residents, Has.Count.EqualTo(3), "그 시대의 유물만 나온다");
            Assert.That(data.Residents[0].RelicId, Is.EqualTo(1));
            Assert.That(data.Residents[0].SpiritName, Is.EqualTo("거북이"), "지어 준 이름을 모르면 도감의 기본 이름");
            Assert.That(data.Residents[0].RelicName, Is.EqualTo("거북이 모양 연적"));
            Assert.That(data.Residents[1].RelicId, Is.EqualTo(2));
            Assert.That(data.Residents[1].SpiritName, Is.EqualTo("지어 준 이름"));
            Assert.That(data.Residents[2].RelicId, Is.Zero, "유물 고정 정보에 없는 유물");
            Assert.That(data.Residents[2].SpiritName, Is.EqualTo(DokkaebiDetailDataBuilder.FallbackName));
        }

        [Test]
        public void WhileLoadingDateAndStoryWaitAndTheNameComesFromTheHome()
        {
            BuildingDetailData data = BuildingDetailDataBuilder.Build(2, "홈의 이름", null, true, _catalog,
                WorkbenchRelicSeed.Instance, null, false);

            Assert.That(data.Name, Is.EqualTo("홈의 이름"));
            Assert.That(data.EraLine, Is.EqualTo("고려"), "보조 문구가 없으면 시대 이름만");
            Assert.That(data.AcquiredLine, Is.EqualTo("획득일 " + BuildingDetailData.Waiting));
            Assert.That(data.Story, Is.EqualTo(BuildingDetailData.Waiting));
            Assert.That(data.CanEdit, Is.False);
            Assert.That(data.Residents, Has.Count.EqualTo(1));
            Assert.That(data.Residents[0].SpiritName, Is.EqualTo("구름결"));
        }

        [Test]
        public void WithoutAServerDetailTheDateIsUnknownAndTheEraDescriptionStandsIn()
        {
            BuildingDetailData data = BuildingDetailDataBuilder.Build(1, null, null, false, _catalog, null, null, true);

            Assert.That(data.Name, Is.EqualTo("석굴암"), "이름을 못 받았으면 도감의 건물 이름");
            Assert.That(data.AcquiredLine, Is.EqualTo("획득일 " + BuildingDetailData.Unknown));
            Assert.That(data.Story, Is.EqualTo("세 나라가 겨루던 시대."));
            Assert.That(data.Residents[0].RelicId, Is.Zero, "유물 고정 정보가 없으면 relicId를 모른다");
            Assert.That(data.Residents[0].SpiritName, Is.EqualTo("거북이"));
        }

        [Test]
        public void BuildingOutsideTheCatalogHasNoEraOrResidents()
        {
            BuildingDetailData beyond = BuildingDetailDataBuilder.Build(9, null, null, false, _catalog, WorkbenchRelicSeed.Instance, null, true);
            BuildingDetailData none = BuildingDetailDataBuilder.Build(1, " ", null, false, null, null, null, true);

            Assert.That(beyond.Name, Is.EqualTo(BuildingDetailDataBuilder.FallbackName));
            Assert.That(beyond.EraLine, Is.EqualTo(BuildingDetailData.Unknown));
            Assert.That(beyond.Story, Is.Empty);
            Assert.That(beyond.Residents, Is.Empty);
            Assert.That(none.EraLine, Is.EqualTo(BuildingDetailData.Unknown));
            Assert.That(none.Residents, Is.Empty);
        }

        [Test]
        public void BuildRejectsABadIdOrAnotherBuildingsDetail()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                BuildingDetailDataBuilder.Build(0, null, null, false, _catalog, null, null, true));
            Assert.Throws<ArgumentException>(() =>
                BuildingDetailDataBuilder.Build(2, null, BuildingDetail.Parse(Response(), 1), false, _catalog, null, null, true));
        }
    }
}
