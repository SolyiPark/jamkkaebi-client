using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 난이도별 클리어 정성의 기획값(2026-12-05): 쉬움 2, 보통 5, 어려움 8. 보통 한 판(약 45초)이 정성 5다.
    /// </summary>
    /// <remarks>
    /// 실제 보상은 서버가 정한다. 서버는 판을 시작하기 전에 난이도별 보상을 알려 주지 않으므로,
    /// 난이도 선택 카드는 이 표로 성공하면 받는 정성을 보여 주고, 모의 백엔드도 이 표로 정산한다(<see cref="MockSettlementRewards"/>).
    /// 완벽(×1.5)과 보너스 타일은 판이 끝나야 정해지므로 이 값에 넣지 않는다. 서버 수치가 바뀌면 여기도 함께 맞춘다.
    /// </remarks>
    public static class DifficultyClearRewards
    {
        private static readonly IReadOnlyDictionary<MinigameDifficulty, int> Rewards =
            new Dictionary<MinigameDifficulty, int>
            {
                [MinigameDifficulty.Easy] = 2,
                [MinigameDifficulty.Normal] = 5,
                [MinigameDifficulty.Hard] = 8
            };

        /// <summary>그 난이도로 성공하면 받는 정성(완벽·보너스 타일 제외). 표에 없는 난이도면 null.</summary>
        public static int? JeongseongOf(MinigameDifficulty difficulty) =>
            Rewards.TryGetValue(difficulty, out int reward) ? reward : (int?)null;
    }
}
