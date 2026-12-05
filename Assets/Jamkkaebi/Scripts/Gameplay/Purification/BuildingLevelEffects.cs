using System;

namespace Jamkkaebi.Scripts.Gameplay.Purification
{
    /// <summary>
    /// 건물 레벨이 주는 상시 효과. 그 건물 시대의 도깨비 3종에만 적용된다(2026-12-05 기획 확정).
    /// <list type="bullet">
    /// <item>Lv.1: 위협 타일 손상도 25% 완화(위협 타일 하나에 33.3% → 25%라 3번째가 아니라 4번째에 실패한다).</item>
    /// <item>Lv.2: 관리 플레이의 돋보기 +1.</item>
    /// <item>Lv.3: 선명 유지 +1일(선명 → 흐려짐 7일이 8일. 흐려짐 → 재봉인 간격은 그대로라 재봉인도 하루 늦다).</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// 실제 적용은 서버가 한다(보드의 돋보기 수·허용 위협 수, 선명도와 다음 변화 시각). 이 표는 화면 문구와 모의 백엔드가 쓴다.
    /// 효과는 레벨이 오르면 쌓인다. 3레벨은 2레벨 효과도 가진다.
    /// </remarks>
    public static class BuildingLevelEffects
    {
        /// <summary>위협 타일 손상도가 줄어드는 레벨.</summary>
        public const int DamageReliefLevel = 1;

        /// <summary>
        /// 위협 타일 하나의 손상도를 줄이는 비율(%). 화면 문구에 쓴다.
        /// 손상도는 열린 위협 수 ÷ 허용 위협 수라서, 25% 완화는 허용 위협 수를 3에서 4로 늘리는 것과 같다(1/3 × 0.75 = 1/4).
        /// </summary>
        public const int DamageReliefPercent = 25;

        /// <summary>손상도 완화로 늘어나는 허용 위협 수.</summary>
        public const int ThreatHitBonus = 1;

        /// <summary>돋보기가 늘어나는 레벨.</summary>
        public const int ScoutBonusLevel = 2;

        /// <summary>선명 유지 기간이 늘어나는 레벨.</summary>
        public const int ClarityBonusLevel = 3;

        /// <summary>관리 플레이에 더하는 돋보기 수.</summary>
        public const int ScoutBonus = 1;

        /// <summary>선명이 유지되는 기간에 더하는 시간.</summary>
        public static readonly TimeSpan ClarityBonus = TimeSpan.FromDays(1);

        /// <summary>그 레벨에서 모든 플레이에 더하는 허용 위협 수. 건물이 없으면(레벨 0) 0.</summary>
        public static int ThreatHitBonusAt(int level) => level >= DamageReliefLevel ? ThreatHitBonus : 0;

        /// <summary>그 레벨에서 관리 플레이에 더하는 돋보기 수. 건물이 없으면(레벨 0) 0.</summary>
        public static int ScoutBonusAt(int level) => level >= ScoutBonusLevel ? ScoutBonus : 0;

        /// <summary>그 레벨에서 선명 유지에 더하는 시간. 건물이 없으면(레벨 0) 0.</summary>
        public static TimeSpan ClarityBonusAt(int level) => level >= ClarityBonusLevel ? ClarityBonus : TimeSpan.Zero;
    }
}
