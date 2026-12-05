using System;

namespace Jamkkaebi.Scripts.Gameplay.Purification
{
    /// <summary>한 판의 정산으로 얻은 것. 서버가 계산해 준 값이며 클라이언트는 계산하지 않는다.</summary>
    public sealed class SettlementReward
    {
        /// <summary>이번 판으로 얻은 정성. 기본 보상·난이도 배율·보너스 타일·완벽 보너스가 모두 들어간 값이다.</summary>
        public int Jeongseong { get; }

        /// <summary>손상 없이 마쳐 완벽 보너스를 받았는지.</summary>
        public bool Perfect { get; }

        /// <summary>이 도깨비의 연속 완벽 정화 수. 최초 정화처럼 세지 않는 판이면 null.</summary>
        public int? PerfectStreak { get; }

        /// <exception cref="ArgumentOutOfRangeException">jeongseong이나 perfectStreak이 음수인 경우.</exception>
        public SettlementReward(int jeongseong, bool perfect, int? perfectStreak = null)
        {
            if (jeongseong < 0) throw new ArgumentOutOfRangeException(nameof(jeongseong), "정성은 0 이상입니다.");
            if (perfectStreak < 0) throw new ArgumentOutOfRangeException(nameof(perfectStreak), "연속 완벽 수는 0 이상입니다.");
            Jeongseong = jeongseong;
            Perfect = perfect;
            PerfectStreak = perfectStreak;
        }
    }
}
