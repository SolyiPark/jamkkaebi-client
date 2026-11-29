using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>유물 상세 조회 결과를 도깨비 상세 화면의 값으로 바꾼다. 조회가 없으면 모르는 값을 0으로 채우지 않는다.</summary>
    public static class DokkaebiDetailDataBuilder
    {
        /// <summary>이름을 어디서도 얻지 못했을 때 머리띠에 보이는 글자.</summary>
        public const string FallbackName = "도깨비";

        /// <summary>
        /// 화면 값을 만든다.
        /// </summary>
        /// <param name="fallbackName">상세 조회가 없을 때 쓸 이름(홈의 보유 목록에서 읽은 이름). 없으면 null.</param>
        /// <param name="detail">유물 상세. 아직 오지 않았거나 실패했으면 null. 최초 정화 중인 유물이면 모르는 값으로 다룬다.</param>
        /// <param name="now">지금 시각. 백엔드와 같은 시계를 써야 경과일이 맞는다.</param>
        /// <param name="intimacy">친밀도 기준. 생략하면 기본 기준.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">detail이 다른 유물의 것인 경우.</exception>
        public static DokkaebiDetailData Build(int relicId, string fallbackName, RelicDetail detail, DateTime now,
            IntimacyPolicy intimacy = null)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (detail != null && detail.RelicId != relicId)
                throw new ArgumentException($"유물 {detail.RelicId}의 상세를 도깨비 {relicId}에 쓸 수 없습니다.", nameof(detail));

            string name = string.IsNullOrWhiteSpace(fallbackName) ? FallbackName : fallbackName;
            if (detail == null || detail.Status != RelicStatus.Completed)
                return new DokkaebiDetailData(relicId, name, null, DokkaebiDetailData.Unknown,
                    Summary(DokkaebiDetailData.Unknown, DokkaebiDetailData.Unknown, $"마지막 관리 {DokkaebiDetailData.Unknown}"),
                    showAskStatus: true, showListenStory: true, emphasizeWorkbench: false);

            // 완료한 정령은 RelicDetail 생성자가 이름·선명도·마지막 정화 시각을 보장한다.
            Clarity clarity = detail.Clarity.Value;
            int level = (intimacy ?? IntimacyPolicy.Default).GaugeOf(detail.CareCount).Level;
            int days = WorkbenchViewDataBuilder.DaysBetween(detail.LastPurifiedAt.Value, now);
            bool resealed = clarity == Clarity.Resealed;

            return new DokkaebiDetailData(relicId, detail.SpiritName, clarity, WorkbenchText.ClarityName(clarity),
                Summary(level.ToString(), detail.CareCount.ToString(), LastCare(days)),
                showAskStatus: !resealed, showListenStory: !resealed, emphasizeWorkbench: clarity != Clarity.Clear);
        }

        /// <summary>"마지막 관리 n일 전". 하루가 지나지 않았으면 "오늘 관리".</summary>
        public static string LastCare(int days) => days <= 0 ? "오늘 관리" : $"마지막 관리 {days}일 전";

        private static string Summary(string level, string careCount, string lastCare) =>
            $"Lv.{level} · 관리 {careCount}회 · {lastCare}";
    }
}
