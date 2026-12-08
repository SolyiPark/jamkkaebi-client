using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 서버 연결 전 작업대 화면을 띄우는 모의 백엔드 구성. 정령 목록이 보이도록 정령 네 마리로 시작하고,
    /// 뽑기 없이 최초 정화 상세를 볼 수 있게 작업대 칸에 봉인 해제 전 유물 하나를 둔다.
    /// 조선 유물 셋(7 봉이·8·9)을 모두 깨운 상태라 조선 건물을 처음부터 가진다(건물 탭·강화·전시관 배치를 바로 본다).
    /// 상태는 Play 세션 동안 메모리에만 있다.
    /// </summary>
    public static class WorkbenchDemo
    {
        public static MockWorkbenchBackend CreateBackend(Func<DateTime> clock, float delaySeconds = 0.3f)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));

            DateTime now = clock();
            OwnedRelic[] relics =
            {
                Spirit(2, now - TimeSpan.FromDays(3)),   // 선명
                Spirit(7, now - TimeSpan.FromDays(5)),   // 선명(봉이). 조선 유물이 다 모여 조선 건물을 준다.
                Spirit(8, now - TimeSpan.FromDays(10)),  // 흐려짐
                Spirit(9, now - TimeSpan.FromDays(20)),  // 재봉인
                // 최초 정화 중(봉인 해제 전, 실루엣). 고려 유물이라 시대 칩도 함께 본다.
                new OwnedRelic(4, now - TimeSpan.FromHours(1), RelicStatus.InProgress, Phase.Unseal, null, null, 0)
            };

            RelicInventory inventory = new RelicInventory(ClarityPolicy.Default, RelicInventory.DefaultWorkbenchCapacity, relics);
            PlayPlanner planner = new PlayPlanner(ClarityPolicy.Default, RestorePolicy.Default, MinigameDifficulty.Normal);
            return new MockWorkbenchBackend(inventory, planner, WorkbenchRelicSeed.Instance.Count, WorkbenchRelicSeed.Instance,
                new Random(), clock, delaySeconds);
        }

        /// <summary>
        /// 아무것도 갖지 않은 새 계정으로 시작하는 모의 백엔드. 튜토리얼처럼 첫 접속 흐름을 서버 없이 볼 때 쓴다.
        /// 정성·선물 상자·무료 상자는 <see cref="CreateBackend"/>와 같다.
        /// </summary>
        public static MockWorkbenchBackend CreateEmptyBackend(Func<DateTime> clock, float delaySeconds = 0.3f)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));

            RelicInventory inventory = new RelicInventory(ClarityPolicy.Default, RelicInventory.DefaultWorkbenchCapacity,
                Array.Empty<OwnedRelic>());
            PlayPlanner planner = new PlayPlanner(ClarityPolicy.Default, RestorePolicy.Default, MinigameDifficulty.Normal);
            return new MockWorkbenchBackend(inventory, planner, WorkbenchRelicSeed.Instance.Count, WorkbenchRelicSeed.Instance,
                new Random(), clock, delaySeconds);
        }

        private static OwnedRelic Spirit(int relicId, DateTime lastPurifiedAt) =>
            new OwnedRelic(relicId, lastPurifiedAt - TimeSpan.FromDays(1), RelicStatus.Completed, Phase.Guard,
                lastPurifiedAt, lastPurifiedAt, 0);
    }
}
