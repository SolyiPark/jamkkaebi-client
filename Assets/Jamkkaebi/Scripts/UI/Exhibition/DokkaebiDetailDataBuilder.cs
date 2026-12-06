using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>유물 상세 조회 결과를 도깨비 상세 화면의 값으로 바꾼다. 조회가 없으면 모르는 값을 0으로 채우지 않는다.</summary>
    public static class DokkaebiDetailDataBuilder
    {
        /// <summary>이름을 어디서도 얻지 못했을 때 이름 자리에 보이는 글자.</summary>
        public const string FallbackName = "도깨비";

        /// <summary>
        /// 화면 값을 만든다.
        /// </summary>
        /// <param name="fallbackName">상세 조회가 없을 때 쓸 이름(홈의 보유 목록에서 읽은 이름). 없으면 null.</param>
        /// <param name="detail">유물 상세. 아직 오지 않았거나 실패했으면 null. 최초 정화 중인 유물이면 모르는 값으로 다룬다.</param>
        /// <param name="intimacy">친밀도 기준. 생략하면 기본 기준.</param>
        /// <param name="hasStories">그 정령에게 들려줄 이야기가 있는지. 없으면 이야기 듣기를 내놓지 않는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">detail이 다른 유물의 것인 경우.</exception>
        public static DokkaebiDetailData Build(int relicId, string fallbackName, RelicDetail detail, IntimacyPolicy intimacy = null,
            bool hasStories = true)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (detail != null && detail.RelicId != relicId)
                throw new ArgumentException($"유물 {detail.RelicId}의 상세를 도깨비 {relicId}에 쓸 수 없습니다.", nameof(detail));

            string name = string.IsNullOrWhiteSpace(fallbackName) ? FallbackName : fallbackName;
            int era = EraOf(relicId);
            if (detail == null || detail.Status != RelicStatus.Completed)
                return new DokkaebiDetailData(relicId, name, era, null, DokkaebiDetailData.Unknown, null, null,
                    showAskStatus: true, showListenStory: hasStories, emphasizeWorkbench: false);

            // 완료한 정령은 RelicDetail 생성자가 이름·선명도를 보장한다.
            Clarity clarity = detail.Clarity.Value;
            IntimacyGauge gauge = (intimacy ?? IntimacyPolicy.Default).GaugeOf(detail.CareCount);
            bool resealed = clarity == Clarity.Resealed;

            // 남은 시간은 작업대 정령 상세처럼 재봉인(더 떨어지지 않음)이면 세지 않는다.
            return new DokkaebiDetailData(relicId, detail.SpiritName, era, clarity, WorkbenchText.ClarityName(clarity), gauge,
                resealed ? null : detail.ClarityChangesAt,
                showAskStatus: !resealed, showListenStory: !resealed && hasStories, emphasizeWorkbench: clarity != Clarity.Clear);
        }

        /// <summary>relicId의 시대 번호(삼국·고려·조선 = 0·1·2). 작업대 유물 정보로 정한다. 모르면 -1.</summary>
        public static int EraOf(int relicId) =>
            WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info) ? WorkbenchHomeView.EraIndexOf(info.EraName) : -1;
    }
}
