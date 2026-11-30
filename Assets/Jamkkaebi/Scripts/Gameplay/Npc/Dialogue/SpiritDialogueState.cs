using System;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사를 요청하는 화면이 이미 알고 있는 정령의 상태. 화면이 유물 상세 조회로 얻은 값을 그대로 넘겨,
    /// 대사 쪽이 같은 조회를 다시 보내지 않게 한다. 모르는 값은 null로 두고 모의 값으로 채우지 않는다.
    /// </summary>
    public sealed class SpiritDialogueState
    {
        /// <summary>아는 것이 없는 상태. 유물 상세 조회가 실패했거나 아직 없을 때 넘긴다.</summary>
        public static readonly SpiritDialogueState Unknown = new SpiritDialogueState(null, null, null);

        /// <summary>선명도. 모르면 null.</summary>
        public Clarity? Clarity { get; }

        /// <summary>마지막 정화 시각(UTC). 모르면 null.</summary>
        public DateTime? LastPurifiedAt { get; }

        /// <summary>이 정령을 관리한 누적 횟수. 주인을 닉네임으로 부를지를 이 값으로 정한다. 모르면 null.</summary>
        public int? CareCount { get; }

        /// <exception cref="ArgumentException">clarity가 정의되지 않은 값인 경우.</exception>
        /// <exception cref="ArgumentOutOfRangeException">careCount가 음수인 경우.</exception>
        public SpiritDialogueState(Clarity? clarity, DateTime? lastPurifiedAt, int? careCount)
        {
            if (clarity.HasValue && !Enum.IsDefined(typeof(Clarity), clarity.Value))
                throw new ArgumentException($"선명도 {clarity}은(는) 정의되지 않았습니다.", nameof(clarity));
            if (careCount < 0) throw new ArgumentOutOfRangeException(nameof(careCount), "관리 횟수는 0 이상이어야 합니다.");
            Clarity = clarity;
            LastPurifiedAt = lastPurifiedAt;
            CareCount = careCount;
        }
    }
}
