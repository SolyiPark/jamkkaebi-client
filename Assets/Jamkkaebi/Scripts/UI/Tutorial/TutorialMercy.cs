using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼의 봐주기. 첫 도깨비를 깨우는 동안 같은 페이즈를 여러 번 실패해 막히지 않게, 몇 번 실패한 뒤의 실패는 성공으로 넘긴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>튜토리얼을 시작했고(빈 계정) 아직 마치지 않은 계정의 최초 정화만 해당한다. 관리 플레이와 포기는 넘기지 않는다.</item>
    /// <item>그 페이즈를 <see cref="FailuresBeforeMercy"/>번 실패한 뒤의 실패를 넘긴다. 실패 횟수는 계정 기록에 페이즈별로 남는다.</item>
    /// <item>넘긴 판은 손상도·도구 수를 그대로 둔 성공 보고로 보낸다. 서버는 성공 보고의 손상도를 가리지 않는다(최소 플레이 시간·도구 한도만 본다).</item>
    /// </list>
    /// </remarks>
    public static class TutorialMercy
    {
        /// <summary>이만큼 실패한 뒤의 실패를 넘긴다.</summary>
        public const int FailuresBeforeMercy = 1;

        /// <summary>
        /// 끝난 판을 보고 넘길지 정한다. 넘기지 않는 튜토리얼 중의 실패는 횟수를 센다.
        /// </summary>
        /// <param name="record">지금 계정의 기록. null이면 넘기지 않는다.</param>
        /// <param name="route">판에 들어온 길.</param>
        /// <param name="phase">판의 페이즈.</param>
        /// <param name="report">끝난 판의 보고.</param>
        /// <returns>넘기면 미니게임에 보일 글, 아니면 null.</returns>
        public static string Judge(TutorialRecord record, EntryRoute route, Phase phase, PlayReport report)
        {
            if (record == null || report == null) return null;
            if (route != EntryRoute.First || report.Result != PlayResult.Failure || report.FailReason == FailReason.GaveUp)
                return null;
            if (!record.Has(TutorialMilestone.Began) || record.Has(TutorialMilestone.Finished)) return null;
            if (record.FailuresOf(phase) < FailuresBeforeMercy)
            {
                record.AddFailure(phase);
                return null;
            }
            // 마지막 페이즈는 다음 단계가 아니라 도깨비가 깨어나는 판이다.
            return phase == Phase.Guard ? TutorialText.MercyLast : TutorialText.Mercy;
        }

        /// <summary>넘긴 판의 보고. 실패를 성공으로 바꾸고 도구 수·손상도·보너스는 그대로 둔다.</summary>
        public static PlayReport Forgiven(PlayReport report) =>
            new PlayReport(PlayResult.Success, null, report.TapsUsed, report.ScoutsUsed, report.Damage, report.BonusJeongseong);
    }
}
