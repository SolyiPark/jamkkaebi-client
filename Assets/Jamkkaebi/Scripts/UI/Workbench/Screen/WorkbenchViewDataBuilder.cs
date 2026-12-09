using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 백엔드 응답을 화면에 그릴 값으로 바꾼다. 순수 계산이라 EditMode 테스트 대상이다.
    /// 모르는 relicId는 예외 없이 "알 수 없는 유물"로 보여 준다(서버에 새 유물이 먼저 생긴 경우).
    /// </summary>
    public sealed class WorkbenchViewDataBuilder
    {
        private static readonly Phase[] AllPhases = { Phase.Unseal, Phase.Recall, Phase.Guard };
        private static readonly Clarity[] AllClarities = { Clarity.Resealed, Clarity.Faded, Clarity.Clear };
        private static readonly MinigameDifficulty[] AllDifficulties =
            { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard };

        private readonly IWorkbenchRelicCatalog _catalog;
        private readonly IntimacyPolicy _intimacy;
        private readonly RestorePolicy _restore;

        public WorkbenchViewDataBuilder(IWorkbenchRelicCatalog catalog, IntimacyPolicy intimacy, RestorePolicy restore)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _intimacy = intimacy ?? throw new ArgumentNullException(nameof(intimacy));
            _restore = restore ?? throw new ArgumentNullException(nameof(restore));
        }

        /// <summary>
        /// 작업대 홈. 빈칸이 있으면 전시관의 상자로 가는 안내 칸(<see cref="WorkbenchHomeData.CanRegister"/>)을 보인다.
        /// 상자는 작업대에서 열지 않는다.
        /// </summary>
        /// <param name="buildingName">백엔드가 건물 이름을 주지 않았을 때 쓸 이름(도감의 건물 이름). 없으면 "건물".</param>
        public WorkbenchHomeData Home(WorkbenchSnapshot snapshot, Func<int, string> buildingName = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            List<SlotCardData> slots = snapshot.Slots.Select(slot =>
            {
                bool known = _catalog.TryFind(slot.RelicId, out WorkbenchRelicInfo info);
                return new SlotCardData(slot.RelicId, slot.RevealLevel, TitleOf(info, slot.RevealLevel),
                    known ? info.EraName : WorkbenchText.UnknownEra, slot.CurrentPhase, known);
            }).ToList();

            List<SpiritCardData> spirits = snapshot.Spirits.Select(spirit =>
            {
                bool known = _catalog.TryFind(spirit.RelicId, out WorkbenchRelicInfo info);
                return new SpiritCardData(spirit.RelicId, spirit.SpiritName, RealNameOf(spirit.RelicId), spirit.Clarity,
                    known ? info.EraName : WorkbenchText.UnknownEra, known ? info.SealMedium : (SealMedium?)null);
            }).ToList();

            string guide = snapshot.IsFull ? WorkbenchText.WorkbenchFull
                : slots.Count > 0 ? WorkbenchText.ChooseRelic
                : WorkbenchText.RegisterNewRelic;

            // 건물은 번호(= 시대 순서)대로 둔다.
            List<BuildingCardData> buildings = snapshot.Buildings?
                .OrderBy(building => building.BuildingId)
                .Select(building => new BuildingCardData(building.BuildingId,
                    building.Name ?? buildingName?.Invoke(building.BuildingId), EraOfBuilding(building.BuildingId),
                    building.Level))
                .ToList();

            return new WorkbenchHomeData(slots.AsReadOnly(), spirits.AsReadOnly(), !snapshot.IsFull, guide,
                snapshot.LockedCount, snapshot.Capacity, buildings?.AsReadOnly());
        }

        /// <summary>건물 강화 팝업. 버튼은 서버가 올릴 수 있다고 한 경우(다음 레벨 비용이 정해졌고 넉넉함)에만 켠다.</summary>
        /// <param name="fallbackName">백엔드가 이름을 주지 않았을 때 쓸 이름(도감의 건물 이름). 없으면 "건물".</param>
        public BuildingLevelUpData BuildingLevelUp(BuildingLevelInfo detail, string fallbackName = null)
        {
            if (detail == null) throw new ArgumentNullException(nameof(detail));

            string name = detail.Name ?? (string.IsNullOrWhiteSpace(fallbackName) ? WorkbenchText.UnknownBuilding : fallbackName);
            string era = EraOfBuilding(detail.BuildingId);
            BuildingNextLevel next = detail.Next;
            string hint = next == null ? WorkbenchText.BuildingMaxLevel
                : !next.Cost.HasValue ? WorkbenchText.NextCostUndecided
                : !next.Affordable ? WorkbenchText.NotEnoughJeongseong
                : null;

            // 다음 레벨 줄은 서버가 준 비용을, 나머지 줄은 기획 표를 쓴다(서버는 다음 레벨 비용만 준다).
            var rows = new List<BuildingLevelRow>();
            for (int level = 1; level <= detail.MaxLevel; level++)
            {
                (string Text, string Emphasis)? effect = WorkbenchText.BuildingEffectRow(level);
                int? cost = next != null && level == next.Level ? next.Cost : BuildingLevelCosts.CostOf(level);
                rows.Add(new BuildingLevelRow(level, effect?.Text, effect?.Emphasis, cost, level <= detail.Level));
            }

            return new BuildingLevelUpData(detail.BuildingId, name, era ?? WorkbenchText.UnknownEra, detail.Level,
                detail.MaxLevel, rows.AsReadOnly(), next?.Cost, next != null && next.Affordable, next?.Level, hint);
        }

        /// <summary>새로 받은 건물을 알림 창의 문장으로 바꾼다.</summary>
        /// <param name="fallbackName">백엔드가 이름을 주지 않았을 때 쓸 이름(도감의 건물 이름). 이것도 없으면 "건물"이라고 한다.</param>
        public BuildingNoticeData BuildingNotice(AwardedBuilding building, string fallbackName = null)
        {
            if (building == null) throw new ArgumentNullException(nameof(building));

            string name = building.Name ?? (string.IsNullOrWhiteSpace(fallbackName) ? WorkbenchText.UnknownBuilding : fallbackName);
            string era = EraOfBuilding(building.BuildingId);
            List<string> lines = new List<string>
            {
                era == null ? "한 시대의 유물을 모두 깨워 건물을 얻었어요." : $"{era}의 유물을 모두 깨워 건물을 얻었어요.",
                "홈에서 배치할 수 있어요."
            };
            return new BuildingNoticeData(building.BuildingId, WorkbenchText.BuildingAwardedTitle, name, lines.AsReadOnly());
        }

        /// <summary>건물 번호는 카탈로그에 시대가 처음 나오는 순서(1부터)다. 모르는 번호면 null.</summary>
        private string EraOfBuilding(int buildingId)
        {
            List<string> eras = new List<string>();
            for (int relicId = 1; relicId <= _catalog.Count; relicId++)
                if (_catalog.TryFind(relicId, out WorkbenchRelicInfo info) && !eras.Contains(info.EraName)) eras.Add(info.EraName);
            return buildingId >= 1 && buildingId <= eras.Count ? eras[buildingId - 1] : null;
        }

        /// <summary>정산 결과를 결과 화면 문장으로 바꾼다. 다음 페이즈는 정산이 새로 만든 계획을 따른다.</summary>
        public SettlementData Settlement(int relicId, SettlementResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            bool succeeded = result.Result == PlayResult.Success;
            List<string> lines = new List<string>();
            _catalog.TryFind(relicId, out WorkbenchRelicInfo info);

            if (result.Revealed == RevealLevel.Form) lines.Add("유물의 형태가 드러났어요.");
            if (result.Revealed == RevealLevel.Named)
                lines.Add($"정체가 드러났어요 · {info?.RealName ?? WorkbenchText.UnknownRelic}");

            if (result.CompletedNow)
            {
                lines.Add("최초 정화를 모두 마쳤어요. 정령이 깨어났어요!");
                lines.Add("이제 전시관에 배치할 수 있어요.");
            }
            else
            {
                switch (result.Next)
                {
                    case NextAction.NextPhase:
                        lines.Add($"다음 단계 · {WorkbenchText.PhaseName(result.NextPlan.Phase)}");
                        break;
                    case NextAction.ContinueRestore:
                        // 관리 계획에는 선명도가 있다. 이번 판으로 오른 선명도다.
                        lines.Add($"{WorkbenchText.ClarityName(result.NextPlan.Clarity.Value)} 상태까지 회복했어요.");
                        lines.Add($"남은 복구 · {WorkbenchText.PhaseName(result.NextPlan.Phase)}");
                        break;
                    case NextAction.Retry:
                        lines.Add($"다시 도전하세요 · {WorkbenchText.PhaseName(result.NextPlan.Phase)}");
                        break;
                    case NextAction.Done:
                        lines.Add("정령이 다시 반짝여요.");
                        break;
                }
            }

            // 얻은 것은 서버가 알려 준 판에만 적는다. 0이면 줄을 만들지 않는다(실패한 판).
            SettlementReward reward = result.Reward;
            if (reward != null)
            {
                if (reward.Jeongseong > 0) lines.Add(WorkbenchText.RewardJeongseong(reward.Jeongseong));
            }

            return new SettlementData(relicId, succeeded, succeeded ? "정화 성공" : "정화 실패", lines.AsReadOnly(),
                result.NextPlan == null);
        }

        /// <summary>공개 단계에 맞는 도깨비 모습.</summary>
        public static DokkaebiLook LookOf(RevealLevel level) => level switch
        {
            RevealLevel.Silhouette => DokkaebiLook.Silhouette,
            RevealLevel.Form => DokkaebiLook.Form,
            _ => DokkaebiLook.Color
        };

        /// <summary>선명도에 맞는 정령 모습.</summary>
        public static DokkaebiLook LookOf(Clarity clarity) => clarity switch
        {
            Clarity.Faded => DokkaebiLook.Faded,
            Clarity.Resealed => DokkaebiLook.Resealed,
            _ => DokkaebiLook.Color
        };

        /// <summary>
        /// 이 정산으로 그날 처음 성공해 연속 일수가 늘었으면 그 연출의 값. 아니면 null.
        /// </summary>
        /// <remarks>
        /// 서버가 알려 준 정산 뒤의 기록(<paramref name="after"/>)이 오늘 성공했고, 정산 전에는 오늘 성공하지 않았거나 일수가 달랐으면 늘었다고 본다.
        /// 그날 첫 성공은 어제까지 이어진 일수(끊겼으면 0)에 하루를 더하므로 늘기 전 일수는 정산 뒤 일수보다 하루 적다.
        /// 정산 전 기록을 모르면(프로필을 받지 못함·모의 모드) 그날 처음인지 알 수 없어 보이지 않는다.
        /// </remarks>
        /// <param name="before">보고를 보낼 때 세션이 알던 기록.</param>
        /// <param name="after">정산 응답을 받은 뒤 세션이 아는 기록.</param>
        public static StreakShowData StreakShow(SuccessStreak before, SuccessStreak after)
        {
            if (before == null || after == null || !after.SucceededToday || after.Days < 1) return null;
            if (before.SucceededToday && before.Days == after.Days) return null;
            return new StreakShowData(after.Days - 1, after.Days);
        }

        /// <summary>
        /// 성공 화면(결과 패널 대신). 최초 정화는 오른 공개 단계(<see cref="SettlementResult.Revealed"/>),
        /// 관리 플레이는 오른 선명도(<see cref="SettlementResult.Clarity"/>)가 성공 후 모습이다.
        /// 모습이 그대로인 성공(오염 관리 완료 등)은 같은 모습을 보인다. 실패면 null(결과 패널을 쓴다).
        /// </summary>
        /// <param name="before">정화를 시작할 때 상세 화면이 보여 주던 모습. 모르면 성공 후 모습에서 시작한다.</param>
        /// <param name="jeongseongBefore">
        /// 판을 시작할 때 가진 정성. 알고 정산이 얻은 정성을 알려 주면 성공 화면이 이 값에서 얻은 만큼 세어 올린다.
        /// 끝 값은 화면에 보일 값일 뿐 잔액의 출처가 아니다(잔액은 프로필이 다시 조회해 정한다).
        /// </param>
        /// <exception cref="ArgumentNullException">result가 null인 경우.</exception>
        public static SuccessShowData SuccessShow(int relicId, EntryRoute route, DokkaebiLook? before, SettlementResult result,
            int? jeongseongBefore = null)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (result.Result != PlayResult.Success) return null;

            DokkaebiLook? after = null;
            string line = null;
            var knots = new List<IReadOnlyList<KnotStep>>();
            if (route == EntryRoute.First)
            {
                if (result.Revealed.HasValue) after = LookOf(result.Revealed.Value);
                // 최초 정화의 페이즈는 오른 공개 단계로 안다: 흑백 = 봉인 해제, 원래 색 = 기억 회복, 완료 = 오염 관리.
                Phase? played = result.CompletedNow ? Phase.Guard
                    : result.Revealed == RevealLevel.Form ? Phase.Unseal
                    : result.Revealed == RevealLevel.Named ? Phase.Recall
                    : (Phase?)null;
                if (played.HasValue)
                {
                    line = WorkbenchText.PhaseDone(played.Value);
                    knots.Add(Knots(FirstRouteSteps(played.Value)));
                    // 오염 관리를 마치면 세 매듭이 모두 끝난다.
                    knots.Add(played == Phase.Guard
                        ? AllPhases.Select(phase => new KnotStep(phase.ToString(), WorkbenchText.PhaseName(phase),
                            PhaseStepState.Done)).ToList().AsReadOnly()
                        : Knots(FirstRouteSteps(played.Value + 1)));
                }
            }
            else if (result.Clarity.HasValue)
            {
                after = LookOf(result.Clarity.Value);
                line = WorkbenchText.ClarityRestored(result.Clarity.Value);
                // 관리는 플레이 전 선명도에서 오른 선명도까지 한 단계씩 찍는다(전체 복구면 두 번). 오르지 않았으면 찍지 않는다.
                Clarity? from = before switch
                {
                    DokkaebiLook.Resealed => Clarity.Resealed,
                    DokkaebiLook.Faded => Clarity.Faded,
                    DokkaebiLook.Color => Clarity.Clear,
                    _ => null
                };
                if (from.HasValue && result.Clarity.Value < from.Value)
                    for (Clarity clarity = from.Value; clarity >= result.Clarity.Value; clarity--)
                        knots.Add(Knots(ClaritySteps(clarity)));
            }
            DokkaebiLook end = after ?? before ?? DokkaebiLook.Color;
            (int, int)? jeongseong = jeongseongBefore is int start && start >= 0 && result.Reward != null
                ? (start, start + result.Reward.Jeongseong)
                : ((int, int)?)null;
            // 얻은 정성은 알약 옆에서 "+N"으로 떠오른다. 완벽 정화는 미니게임 결과 창이 이미 알려 주므로 여기서는 다시 적지 않는다.
            int gained = Math.Max(0, result.Reward?.Jeongseong ?? 0);
            return new SuccessShowData(relicId, before ?? end, end, line, knots.AsReadOnly(), gained, jeongseong);
        }

        /// <summary>최초 정화 중인 유물의 상세. 완료한 정령은 SpiritDetail을 쓴다.</summary>
        public RelicDetailData RelicDetail(RelicDetail detail)
        {
            if (detail == null) throw new ArgumentNullException(nameof(detail));
            if (detail.Status != RelicStatus.InProgress)
                throw new ArgumentException("최초 정화 중인 유물이 아닙니다. SpiritDetail을 쓰세요.", nameof(detail));

            // 진행 중이면 다음 계획의 페이즈가 곧 다음에 할 페이즈다.
            Phase current = detail.NextPlay.Phase;
            RevealLevel reveal = RevealLevelExtensions.From(detail.Status, current);
            _catalog.TryFind(detail.RelicId, out WorkbenchRelicInfo info);
            // 최초 정화는 난이도를 고르지 않는다. 계획의 난이도가 하나면 그 난이도로 성공했을 때 받는 정성을 버튼에 보인다
            // (서버가 미리 알려 주지 않아 난이도 선택 카드와 같은 기획값 표를 쓴다).
            IReadOnlyList<MinigameDifficulty> allowed = detail.NextPlay.AllowedDifficulties;
            int? jeongseong = allowed.Count == 1 ? DifficultyClearRewards.JeongseongOf(allowed[0]) : null;

            return new RelicDetailData(detail.RelicId, reveal, TitleOf(info, reveal),
                info?.EraName ?? WorkbenchText.UnknownEra, FirstRouteSteps(current), WorkbenchText.PurifyButton, jeongseong);
        }

        /// <summary>최초 정화를 마친 정령의 상세.</summary>
        public SpiritDetailData SpiritDetail(RelicDetail detail, DateTime now)
        {
            if (detail == null) throw new ArgumentNullException(nameof(detail));
            if (detail.Status != RelicStatus.Completed)
                throw new ArgumentException("최초 정화를 마친 정령이 아닙니다. RelicDetail을 쓰세요.", nameof(detail));

            _catalog.TryFind(detail.RelicId, out WorkbenchRelicInfo info);
            PlayPlan plan = detail.NextPlay;

            // 완료한 정령은 RelicDetail 생성자가 선명도를 보장한다.
            Clarity clarity = detail.Clarity.Value;

            // 난이도 버튼은 늘 셋 다 보이고, 계획이 허용하지 않는 것은 회색으로 둔다. 효과를 모르는 난이도는 뺀다.
            // 받는 정성은 서버가 미리 알려 주지 않아 기획값 표로 보여 준다.
            List<DifficultyOption> difficulties = AllDifficulties
                .Where(d => _restore.TryGetEffect(d, out _))
                .Select(d => new DifficultyOption(d, _restore.EffectOf(d), plan.Allows(d), DifficultyClearRewards.JeongseongOf(d)))
                .ToList();

            return new SpiritDetailData(detail.RelicId, detail.SpiritName, info?.RealName ?? WorkbenchText.UnknownRelic,
                info?.EraName ?? WorkbenchText.UnknownEra, clarity, _intimacy.GaugeOf(detail.CareCount),
                ClaritySteps(clarity), ClarityNotice(clarity, detail.ClarityChangesAt, now),
                WorkbenchText.PurifyButton, difficulties.AsReadOnly(), detail.ClarityChangesAt);
        }

        /// <summary>최초 정화 진행: 지금 페이즈 앞은 완료, 지금은 현재, 뒤는 잠김.</summary>
        private static IReadOnlyList<KnotStep> Knots(IEnumerable<PhaseStep> steps) =>
            steps.Select(step => new KnotStep(step.Phase.ToString(), step.Name, step.State)).ToList().AsReadOnly();

        private static IReadOnlyList<KnotStep> Knots(IEnumerable<ClarityStep> steps) =>
            steps.Select(step => new KnotStep(step.Clarity.ToString(), step.Name, step.State)).ToList().AsReadOnly();

        public static IReadOnlyList<PhaseStep> FirstRouteSteps(Phase current)
        {
            return AllPhases.Select(phase => new PhaseStep(phase,
                    phase < current ? PhaseStepState.Done
                    : phase == current ? PhaseStepState.Current
                    : PhaseStepState.Locked))
                .ToList().AsReadOnly();
        }

        /// <summary>복구 진행: 재봉인 → 흐려짐 → 선명 중 지금 선명도가 현재, 그보다 나쁜 칸은 완료, 좋은 칸은 잠김.</summary>
        public static IReadOnlyList<ClarityStep> ClaritySteps(Clarity current)
        {
            // Clarity 값은 선명 0 → 재봉인 2라 클수록 나쁘다. 화면은 나쁜 쪽부터 보인다.
            return AllClarities.Select(clarity => new ClarityStep(clarity,
                    clarity > current ? PhaseStepState.Done
                    : clarity == current ? PhaseStepState.Current
                    : PhaseStepState.Locked))
                .ToList().AsReadOnly();
        }

        /// <summary>이 효과로 정화에 성공하면 될 선명도. 시간만 초기화하면 그대로, 한 단계 복구면 한 칸 위, 전체 복구면 선명이다.</summary>
        public static Clarity ClarityAfter(Clarity clarity, RestoreEffect effect) => effect switch
        {
            RestoreEffect.OneStep => clarity.StepUp(),
            RestoreEffect.Full => Clarity.Clear,
            _ => clarity
        };

        /// <summary>
        /// 선명까지 남은 단계와 다음 변화 안내. 재봉인은 더 떨어지지 않으므로 남은 단계만 알린다.
        /// 남은 날은 24시간 단위 올림이다(방금 오른 정령은 7일 - 몇 초가 남아도 "7일 뒤"). 하루가 안 남았으면 "하루 안에"라고 쓴다.
        /// </summary>
        public static string ClarityNotice(Clarity clarity, DateTime? changesAt, DateTime now)
        {
            string remaining = WorkbenchText.StepsToClear(clarity);
            if (clarity == Clarity.Resealed || !changesAt.HasValue) return remaining;

            double days = (changesAt.Value - now).TotalDays;
            string change = WorkbenchText.ClarityChangeIn(days < 1 ? 0 : (int)Math.Ceiling(days), clarity.StepDown());
            return remaining == null ? change : $"{remaining} · {change}";
        }

        /// <summary>
        /// 최초 정화 중인 유물의 이름 칸(슬롯 말풍선·유물 상세). 기억을 되찾기 전에는 별칭, 되찾은 뒤에는 "○○의 도깨비"다.
        /// </summary>
        private static string TitleOf(WorkbenchRelicInfo info, RevealLevel reveal)
        {
            if (info == null) return WorkbenchText.UnknownRelic;
            return reveal.ShowsRealName() ? WorkbenchText.DokkaebiOf(info.RealName) : info.PoeticAlias;
        }

        private string RealNameOf(int relicId) =>
            _catalog.TryFind(relicId, out WorkbenchRelicInfo info) ? info.RealName : WorkbenchText.UnknownRelic;
    }
}
