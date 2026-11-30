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
        /// <param name="today">오늘의 한국 달력 날짜(<see cref="GameClock.Today"/>). 대사가 세는 날 수와 같은 기준이다.</param>
        /// <param name="intimacy">친밀도 기준. 생략하면 기본 기준.</param>
        /// <param name="hasStories">그 정령에게 들려줄 이야기가 있는지. 없으면 이야기 듣기를 내놓지 않는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentException">detail이 다른 유물의 것인 경우.</exception>
        public static DokkaebiDetailData Build(int relicId, string fallbackName, RelicDetail detail, DateTime today,
            IntimacyPolicy intimacy = null, bool hasStories = true)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (detail != null && detail.RelicId != relicId)
                throw new ArgumentException($"유물 {detail.RelicId}의 상세를 도깨비 {relicId}에 쓸 수 없습니다.", nameof(detail));

            string name = string.IsNullOrWhiteSpace(fallbackName) ? FallbackName : fallbackName;
            if (detail == null || detail.Status != RelicStatus.Completed)
                return new DokkaebiDetailData(relicId, name, null, DokkaebiDetailData.Unknown,
                    Summary(DokkaebiDetailData.Unknown, DokkaebiDetailData.Unknown, $"마지막 관리 {DokkaebiDetailData.Unknown}"),
                    showAskStatus: true, showListenStory: hasStories, emphasizeWorkbench: false);

            // 완료한 정령은 RelicDetail 생성자가 이름·선명도·마지막 정화 시각을 보장한다.
            Clarity clarity = detail.Clarity.Value;
            int level = (intimacy ?? IntimacyPolicy.Default).GaugeOf(detail.CareCount).Level;
            // 작업대 상세(24시간 단위)와 달리 한국 달력 날짜끼리 뺀다. 같은 화면의 대사와 숫자가 어긋나지 않게 한다.
            int days = GameClock.DaysSince(detail.LastPurifiedAt.Value, today);
            bool resealed = clarity == Clarity.Resealed;

            return new DokkaebiDetailData(relicId, detail.SpiritName, clarity, WorkbenchText.ClarityName(clarity),
                Summary(level.ToString(), detail.CareCount.ToString(), LastCare(days)),
                showAskStatus: !resealed, showListenStory: !resealed && hasStories, emphasizeWorkbench: clarity != Clarity.Clear);
        }

        /// <summary>"마지막 관리 n일 전". 오늘 관리했으면 "오늘 관리".</summary>
        public static string LastCare(int days) => days <= 0 ? "오늘 관리" : $"마지막 관리 {days}일 전";

        private static string Summary(string level, string careCount, string lastCare) =>
            $"Lv.{level} · 관리 {careCount}회 · {lastCare}";
    }
}
