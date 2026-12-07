using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 모의 백엔드가 정산에 얹는 보상. 서버 RewardCalculator의 계산 방식에 2026-12-05 재화 기획값을 넣어 흉내 낸다.
    /// </summary>
    /// <remarks>
    /// 실제 보상은 서버가 정하고 클라이언트는 서버 모드에서 계산하지 않는다. 서버 수치가 바뀌면 여기도 함께 맞춘다.
    /// 기획 기준은 보통 한 판(약 45초) = 정성 5이고, 하루 4판으로 상자 하나(20)를 산다. 완벽·보너스 타일은 덤이다.
    /// 성공한 판만 받는다: 난이도별 클리어 정성 × (완벽이면 <see cref="PlayReport.PerfectMultiplier"/>)을 반올림하고,
    /// 캔 보너스 타일마다 정성을 더한다. 완벽은 경로와 관계없이 손상 없이 성공한 판이다(<see cref="PlayReport.Perfect"/>).
    /// </remarks>
    public static class MockSettlementRewards
    {
        public const int BonusTileJeongseong = 1;

        /// <summary>난이도별 클리어 정성(배율이 아닌 값). 난이도 선택 카드와 같은 표(<see cref="DifficultyClearRewards"/>)를 쓴다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">표에 없는 난이도인 경우.</exception>
        public static int ClearJeongseongOf(MinigameDifficulty difficulty) =>
            DifficultyClearRewards.JeongseongOf(difficulty)
            ?? throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, "존재하지 않는 난이도입니다.");

        /// <summary>이번 판으로 얻는 정성. 실패면 0이다.</summary>
        /// <exception cref="ArgumentNullException">report가 null인 경우.</exception>
        public static int JeongseongOf(MinigameDifficulty difficulty, PlayReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            if (report.Result != PlayResult.Success) return 0;
            double perfectFactor = report.Perfect ? PlayReport.PerfectMultiplier : 1;
            // 서버는 BigDecimal HALF_UP으로 반올림한다. 0.5는 위로 올린다(완벽이면 쉬움 3, 보통 8, 어려움 12).
            int cleared = (int)Math.Round(ClearJeongseongOf(difficulty) * perfectFactor, MidpointRounding.AwayFromZero);
            return cleared + report.BonusJeongseong * BonusTileJeongseong;
        }
    }
}
