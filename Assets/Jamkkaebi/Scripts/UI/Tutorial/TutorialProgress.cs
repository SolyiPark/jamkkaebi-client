using System;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 지금 안내할 튜토리얼 단계를 정한다. 단계를 따로 저장하지 않고 작업대 상태와 기록에서 계산하므로,
    /// 앱을 중간에 꺼도 다음 실행에서 같은 자리부터 이어진다.
    /// </summary>
    public static class TutorialProgress
    {
        /// <summary>
        /// 아직 아무것도 하지 않은 계정인지. 정화 중인 유물도 깨운 도깨비도 없으면 그렇다.
        /// </summary>
        /// <remarks>셸은 로그인에서 새로 가입했는지를 전해 받지 못한다. 그래서 가입 여부 대신 이 상태로 시작을 정한다.</remarks>
        public static bool IsFreshAccount(int slotCount, int spiritCount) => slotCount == 0 && spiritCount == 0;

        /// <summary>
        /// 작업대만 보고 지금 시작을 남길 계정인지. 아직 시작도 끝도 하지 않은 빈 계정이면 그렇다.
        /// </summary>
        /// <remarks>
        /// 서버 계정은 홈 배치를 받아야 단계를 정할 수 있는데, 그 사이 상자를 열면 빈 계정이 아니게 되어 안내를 영영 건너뛴다.
        /// 빈 계정인지는 작업대만으로 알 수 있으므로 홈 배치를 기다리지 않고 먼저 시작을 남긴다.
        /// </remarks>
        /// <exception cref="ArgumentNullException">record가 null인 경우.</exception>
        public static bool BeginsNow(TutorialRecord record, int slotCount, int spiritCount)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            return !record.Has(TutorialMilestone.Began) && !record.Has(TutorialMilestone.Finished)
                   && IsFreshAccount(slotCount, spiritCount);
        }

        /// <summary>지금 안내할 단계.</summary>
        /// <param name="record">그 계정의 기록.</param>
        /// <param name="slotCount">작업대에서 최초 정화 중인 유물 수.</param>
        /// <param name="spiritCount">최초 정화를 마쳐 깨어난 도깨비 수.</param>
        /// <param name="placedSpiritCount">홈에 세운 도깨비 수.</param>
        /// <returns>
        /// 시작하지 않은 계정이 빈 상태가 아니면 이미 게임을 진행한 계정으로 보고 <see cref="TutorialStep.Done"/>이다.
        /// 부르는 쪽은 결과가 Done이 아닌데 <see cref="TutorialMilestone.Began"/>이 없으면 남기고,
        /// Done인데 <see cref="TutorialMilestone.Finished"/>가 없으면 남긴다.
        /// </returns>
        /// <exception cref="ArgumentNullException">record가 null인 경우.</exception>
        /// <exception cref="ArgumentOutOfRangeException">수가 음수인 경우.</exception>
        public static TutorialStep Decide(TutorialRecord record, int slotCount, int spiritCount, int placedSpiritCount)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (slotCount < 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
            if (spiritCount < 0) throw new ArgumentOutOfRangeException(nameof(spiritCount));
            if (placedSpiritCount < 0) throw new ArgumentOutOfRangeException(nameof(placedSpiritCount));

            if (record.Has(TutorialMilestone.Finished)) return TutorialStep.Done;
            // 처음 만났을 때 이미 무언가 가진 계정은 안내하지 않는다.
            if (!record.Has(TutorialMilestone.Began) && !IsFreshAccount(slotCount, spiritCount)) return TutorialStep.Done;

            if (!record.Has(TutorialMilestone.GreetingSeen)) return TutorialStep.Greeting;

            if (spiritCount == 0) return slotCount == 0 ? TutorialStep.OpenBox : TutorialStep.Purify;

            // 말을 걸어 봤으면 그 뒤에 도깨비를 회수해도 배치로 되돌아가지 않는다.
            if (!record.Has(TutorialMilestone.TalkedToSpirit))
                return placedSpiritCount == 0 ? TutorialStep.PlaceSpirit : TutorialStep.TalkToSpirit;

            return record.Has(TutorialMilestone.CollectionIntroSeen) ? TutorialStep.Done : TutorialStep.CollectionIntro;
        }
    }
}
