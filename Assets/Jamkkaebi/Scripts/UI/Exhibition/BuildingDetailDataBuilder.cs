using System;
using System.Collections.Generic;
using System.Globalization;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 건물 상세 조회 결과와 도감 카탈로그를 건물 상세 화면의 값으로 바꾼다. 모르는 값을 지어내지 않는다.
    /// </summary>
    /// <remarks>
    /// 건물의 시대는 buildingId로 찾는다. buildingId는 카탈로그의 시대 순서(1부터)이고 서버 시드의 건물 번호와 같다
    /// (<see cref="ExhibitionInventory.UnlockedBuildings"/>와 같은 규칙, <c>Docs/collection-integration.md</c>).
    /// 함께 지내는 도깨비는 그 시대에 속한 유물 전부다. 건물은 그 시대의 유물을 모두 마쳐야 받으므로 모두 깨어난 도깨비다.
    /// </remarks>
    public static class BuildingDetailDataBuilder
    {
        /// <summary>이름을 어디서도 얻지 못했을 때 보이는 글자.</summary>
        public const string FallbackName = "건물";

        /// <summary>화면 값을 만든다.</summary>
        /// <param name="fallbackName">상세 조회가 없을 때 쓸 이름(홈에 놓인 건물의 이름). 없으면 null.</param>
        /// <param name="detail">건물 상세. 아직 오지 않았거나 실패했거나 서버가 없으면 null.</param>
        /// <param name="loading">상세 조회의 답을 기다리는 중인지. 그동안 획득일과 이야기는 기다리는 글자다.</param>
        /// <param name="catalog">도감 카탈로그. 없으면 시대와 도깨비를 모르는 값으로 둔다.</param>
        /// <param name="relics">유물 고정 정보. 도감 종류 ID로 relicId를 찾는 데 쓴다. 없으면 도감의 기본 이름만 쓴다.</param>
        /// <param name="spiritNameOf">relicId로 주인이 지어 준 도깨비 이름을 찾는다. 모르면 null을 돌려준다. 생략하면 도감의 기본 이름만 쓴다.</param>
        /// <param name="canEdit">배치·회전 버튼을 보일지.</param>
        /// <exception cref="ArgumentOutOfRangeException">buildingId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">detail이 다른 건물의 것인 경우.</exception>
        public static BuildingDetailData Build(int buildingId, string fallbackName, BuildingDetail detail, bool loading,
            CollectionCatalog catalog, IWorkbenchRelicCatalog relics, Func<int, string> spiritNameOf, bool canEdit)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            if (detail != null && detail.BuildingId != buildingId)
                throw new ArgumentException($"건물 {detail.BuildingId}의 상세를 건물 {buildingId}에 쓸 수 없습니다.", nameof(detail));

            CollectionEraDefinition era = catalog != null && buildingId <= catalog.Eras.Count ? catalog.Eras[buildingId - 1] : null;
            string name = detail?.Name ?? (string.IsNullOrWhiteSpace(fallbackName) ? era?.BuildingName : fallbackName);
            if (string.IsNullOrWhiteSpace(name)) name = FallbackName;

            string eraLine = era == null || string.IsNullOrWhiteSpace(era.Name) ? BuildingDetailData.Unknown
                : string.IsNullOrWhiteSpace(era.Period) ? era.Name : $"{era.Name} · {era.Period}";
            string acquired = detail?.AcquiredAt != null
                ? detail.AcquiredAt.Value.ToString("yyyy.MM.dd", CultureInfo.InvariantCulture)
                : loading ? BuildingDetailData.Waiting : BuildingDetailData.Unknown;
            // 서버의 건물 이야기를 받지 못했으면(모의 모드, 조회 실패) 도감의 시대 설명을 대신 보인다.
            string story = detail?.Story ?? (loading ? BuildingDetailData.Waiting : era?.Description);

            var residents = new List<BuildingResident>();
            if (era != null)
                foreach (CollectionRelicDefinition relic in catalog.Relics)
                {
                    if (relic == null || relic.EraId != era.Id || string.IsNullOrWhiteSpace(relic.Name)) continue;
                    int relicId = RelicIdOf(relics, relic.Id);
                    string owned = relicId > 0 ? spiritNameOf?.Invoke(relicId) : null;
                    string spiritName = !string.IsNullOrWhiteSpace(owned) ? owned
                        : !string.IsNullOrWhiteSpace(relic.SpiritName) ? relic.SpiritName : DokkaebiDetailDataBuilder.FallbackName;
                    residents.Add(new BuildingResident(relicId, spiritName, relic.Name, relic.SpiritIllustration,
                        relic.Thumbnail ? relic.Thumbnail : relic.Illustration, relic.Accent));
                }

            return new BuildingDetailData(buildingId, name, eraLine, "획득일 " + acquired, story, residents, canEdit);
        }

        /// <summary>도감 종류 ID가 같은 유물의 relicId. 유물 번호는 1부터 전체 유물 수까지다. 없으면 0.</summary>
        private static int RelicIdOf(IWorkbenchRelicCatalog relics, string collectionId)
        {
            if (relics == null) return 0;
            for (int relicId = 1; relicId <= relics.Count; relicId++)
                if (relics.TryFind(relicId, out WorkbenchRelicInfo info) && info.CollectionId == collectionId) return relicId;
            return 0;
        }
    }
}
