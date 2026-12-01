using System;
using Jamkkaebi.Scripts.Gameplay.Data;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 관리(정화)해 준 정령이 주인에게 아직 전하지 못한 감사. 작업대에서 관리 플레이가 성공하면 남기고,
    /// 도깨비 상세 화면이 감사 대사를 실제로 띄우면 지운다. 기한은 없고, 그 정령을 회수해 두었어도 남는다.
    /// </summary>
    /// <remarks>
    /// 감사 대사는 "어떤 상태에서 어디까지 맑아졌는지"를 말한다. 그래서 관리 전의 값과 관리 뒤의 값을 함께 담는다.
    /// 감사를 전하기 전에 여러 번 관리했으면 한 번의 감사로 묶는다: 관리 전은 처음 값, 관리 뒤는 마지막 값이다
    /// (재봉인 → 흐려짐, 이어서 흐려짐 → 선명이면 "재봉인 → 선명").
    /// </remarks>
    public sealed class NpcCareThanks
    {
        /// <summary>관리 전 선명도. 모르면 null.</summary>
        public Clarity? ClarityBefore { get; }

        /// <summary>관리 전의 마지막 정화 시각(UTC). 모르면 null.</summary>
        public DateTime? LastPurifiedAtBefore { get; }

        /// <summary>관리 뒤 선명도. 모르면 null이고, 대사 생성기는 선명으로 본다.</summary>
        public Clarity? ClarityAfter { get; }

        /// <exception cref="ArgumentException">선명도가 정의되지 않은 값인 경우.</exception>
        public NpcCareThanks(Clarity? clarityBefore, DateTime? lastPurifiedAtBefore, Clarity? clarityAfter)
        {
            if (clarityBefore.HasValue && !Enum.IsDefined(typeof(Clarity), clarityBefore.Value))
                throw new ArgumentException($"선명도 {clarityBefore}은(는) 정의되지 않았습니다.", nameof(clarityBefore));
            if (clarityAfter.HasValue && !Enum.IsDefined(typeof(Clarity), clarityAfter.Value))
                throw new ArgumentException($"선명도 {clarityAfter}은(는) 정의되지 않았습니다.", nameof(clarityAfter));
            ClarityBefore = clarityBefore;
            LastPurifiedAtBefore = lastPurifiedAtBefore;
            ClarityAfter = clarityAfter;
        }

        /// <summary>감사를 전하기 전에 다시 관리했을 때의 감사. 관리 전 값은 그대로 두고 관리 뒤 값만 바꾼다.</summary>
        /// <exception cref="ArgumentException">clarityAfter가 정의되지 않은 값인 경우.</exception>
        public NpcCareThanks CaredAgain(Clarity? clarityAfter) =>
            new NpcCareThanks(ClarityBefore, LastPurifiedAtBefore, clarityAfter);
    }
}
