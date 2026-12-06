using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 서버 없이 작업대를 돌려 보는 모의 백엔드. 상태는 메모리에만 둔다.
    /// 서버의 멱등 규칙(requestId, sessionToken)과 세션 대체 규칙을 흉내 낸다.
    /// </summary>
    public sealed class MockWorkbenchBackend : IWorkbenchBackend
    {
        // 2026-12-05 재화 기획값. 중복 유물은 한 판, 상자 구매는 보통 4판 값이다(MockSettlementRewards).
        public const int DuplicateJeongseong = 5;
        public const int PurchasePrice = 20;
        /// <summary>무료 상자는 연 때부터 이만큼 지나야 다시 생긴다.</summary>
        public static readonly TimeSpan FreeBoxInterval = TimeSpan.FromHours(24);
        /// <summary>모의 계정이 처음 가진 선물 상자 수. 열면 하나씩 쓰고 다시 생기지 않는다.</summary>
        public const int StartingGifts = 1;
        // 서버 BuildingMaster.MAX_LEVEL과 같다. 강화 비용은 BuildingLevelCosts의 기획값을 쓴다.
        public const int MaxBuildingLevel = BuildingLevelCosts.MaxLevel;

        private readonly RelicInventory _inventory;
        private readonly PlayPlanner _planner;
        private readonly PurificationSettlement _settlement;
        // 3레벨 건물이 있는 시대의 유물은 선명이 하루 더 간다(BuildingLevelEffects). 그 유물의 계획·정산·선명도는 이 쌍으로 계산한다.
        // 정령 목록 정렬(인벤토리)은 기본 정책 그대로라 경계 근처의 순서는 서버와 조금 다를 수 있다.
        private readonly PlayPlanner _boostedPlanner;
        private readonly PurificationSettlement _boostedSettlement;
        private readonly int _totalRelics;
        private readonly IWorkbenchRelicCatalog _catalog;
        private readonly System.Random _random;
        private readonly Func<DateTime> _clock;
        private readonly float _delaySeconds;

        // requestId → 그 탭에서 처음 연 결과
        private readonly Dictionary<string, BoxOpenOutcome> _openedBoxes = new();
        // sessionToken → 시작했지만 아직 보고하지 않은 판
        private readonly Dictionary<string, PendingPlay> _pending = new();
        // sessionToken → 이미 정산한 판
        private readonly Dictionary<string, SettledPlay> _settled = new();
        // relicId → 사용자가 지은 정령 이름. 없으면 기본 이름을 쓴다.
        private readonly Dictionary<int, string> _customNames = new();
        // buildingId → 지금 레벨. 없으면 1(처음 받은 그대로).
        private readonly Dictionary<int, int> _buildingLevels = new();
        private int _dropReportResponses;
        // 마지막으로 무료 상자를 연 때. 연 적이 없으면 null(바로 열 수 있다).
        private DateTime? _freeOpenedAt;
        // 쓰지 않은 선물 상자 수. 열 때마다 하나씩 쓰고 다시 생기지 않는다.
        private int _gifts = StartingGifts;
        private int _jeongseong = DefaultStartingJeongseong;

        /// <summary>처음 가진 정성. 건물 하나를 최대 레벨까지 한 번에 올려 볼 수 있는 양이다(20 + 30).</summary>
        public const int DefaultStartingJeongseong = 50;

        /// <summary>
        /// 개발용. 모의 계정이 가진 정성. 중복 유물로 늘고 상자 구매·건물 강화로 준다.
        /// 모의 상자는 잔액으로 구매를 막지 않으므로 구매로는 0 아래로 내려가지 않게만 한다.
        /// 정화에 성공하면 서버처럼 보상(<see cref="MockSettlementRewards"/>)만큼 는다. 바뀌면 <see cref="JeongseongChanged"/>로 알린다.
        /// </summary>
        public int Jeongseong
        {
            get => _jeongseong;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                if (value == _jeongseong) return;
                _jeongseong = value;
                JeongseongChanged?.Invoke(value);
            }
        }

        /// <summary>개발용. 모의 정성이 바뀌면 새 잔액을 알린다. 모의 모드의 셸이 듣고 프로필 바에 그린다.</summary>
        public event Action<int> JeongseongChanged;
        
        /// <summary>
        /// 개발용. 0보다 크면 보고를 정산한 뒤 응답만 실패로 돌려준다(응답 유실 흉내). 한 번 흉내 낼 때마다 1 줄어든다.
        /// 재전송이 같은 정산을 받는지 확인할 때 쓴다.
        /// </summary>
        public int DropReportResponses
        {
            get => _dropReportResponses;
            set
            {
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                _dropReportResponses = value;
            }
        }

        /// <param name="totalRelics">전체 유물 수. relicId는 1..totalRelics에서 뽑는다.</param>
        /// <param name="catalog">relic ID로 유물 기본 이름과 봉인 매개체를 찾는 카탈로그</param>
        /// <param name="clock">지금 시각. 테스트에서 시간을 움직이려고 주입한다.</param>
        /// <param name="delaySeconds">가짜 네트워크 지연. 테스트에서는 0.</param>
        public MockWorkbenchBackend(RelicInventory inventory, PlayPlanner planner, int totalRelics,
            IWorkbenchRelicCatalog catalog, System.Random random, Func<DateTime> clock, float delaySeconds = 0.3f)
        {
            if (inventory  == null) throw new ArgumentNullException(nameof(inventory));
            if (planner  == null) throw new ArgumentNullException(nameof(planner));
            if (totalRelics <= 0) throw new ArgumentOutOfRangeException(nameof(totalRelics));
            // 가진 유물이 모두 뽑기 범위 안에 있어야 lockedCount(전체 - 보유)가 음수가 되지 않는다.
            // relicId는 OwnedRelic이 1 이상을 보장하므로 위쪽 경계만 본다. 0은 "범위 밖 없음"이다.
            int outOfRange = inventory.RelicIds.FirstOrDefault(id => id > totalRelics);
            if (outOfRange != 0)
                throw new ArgumentException($"relicId {outOfRange}가 뽑기 범위 1..{totalRelics} 밖에 있습니다.", nameof(inventory));
            // 정령 정렬(인벤토리)과 응답의 선명도(계획기)가 같은 기준을 쓰도록 짝을 맞춘다.
            if (!ReferenceEquals(inventory.ClarityPolicy, planner.ClarityPolicy))
                throw new ArgumentException("인벤토리와 계획기는 같은 선명도 정책을 써야 합니다.", nameof(planner));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (random  == null) throw new ArgumentNullException(nameof(random));
            if (clock  == null) throw new ArgumentNullException(nameof(clock));
            if (delaySeconds < 0f) throw new ArgumentOutOfRangeException(nameof(delaySeconds));
            
            _inventory = inventory;
            _planner = planner;
            _settlement = new PurificationSettlement(planner);
            _boostedPlanner = planner.WithClarityPolicy(planner.ClarityPolicy.Extended(BuildingLevelEffects.ClarityBonus));
            _boostedSettlement = new PurificationSettlement(_boostedPlanner);
            _totalRelics = totalRelics;
            _catalog = catalog;
            _random  = random;
            _clock = clock;
            _delaySeconds = delaySeconds;
        }

        public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed)
        {
            // 서버까지 다녀오는 시간 흉내내기
            yield return Delay();

            DateTime now = _clock();
            IReadOnlyList<OwnedRelic> slotRelics = _inventory.WorkbenchSlots();
            IReadOnlyList<OwnedRelic> ownedSpirits = _inventory.SpiritsByCareOrder(now);
            IEnumerable<WorkbenchSlot> slots =
                slotRelics.Select(r => new WorkbenchSlot(r.RelicId, r.RevealLevel, r.CurrentPhase));
            IEnumerable<WorkbenchSpirit> spirits = ownedSpirits.Select(s =>
                new WorkbenchSpirit(s.RelicId, SpiritNameOf(s.RelicId), PlannerFor(s.RelicId).ClarityPolicy.ClarityOf(s, now),
                    s.CareCount));

            WorkbenchSnapshot snapshot;
            try
            {
                snapshot = new WorkbenchSnapshot(_inventory.WorkbenchCapacity, slots, spirits,
                    _totalRelics - _inventory.Count, OwnedBuildings());
            }
            catch (Exception e)
            {
                failed(e.Message);
                yield break;
            }
            
            completed(snapshot);
        }

        public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed)
        {
            // 서버까지 다녀오는 시간 흉내내기
            yield return Delay();

            if (!_inventory.TryGet(relicId, out OwnedRelic relic))
            {
                failed($"가진 유물이 아니에요.");
                yield break;
            }
            
            DateTime now = _clock();
            
            // 선명도와 다음 변화 시각은 최초 정화를 모두 마친 도깨비에게만 있다.
            // 계획·목록과 같은 계산(기기 시각 역행 처리 포함)을 쓴다.
            // 다음 변화 시각은 서버처럼 건물의 선명 유지 효과를 넣어 계산한다.
            PlayPlanner planner = PlannerFor(relic.RelicId);
            Clarity? clarity = null;
            DateTime? changesAt = null;
            if (relic.IsCompleted)
            {
                clarity = planner.ClarityPolicy.ClarityOf(relic, now);
                changesAt = planner.ClarityPolicy.NextChangeAt(relic, now);
            }

            // 정령 이름은 최초 정화를 마친 뒤에만 공개한다(서버 RelicCard와 같음).
            string spiritName = relic.IsCompleted ? SpiritNameOf(relic.RelicId) : null;

            RelicDetail detail;
            try
            {
                detail = new RelicDetail(relic.RelicId, relic.Status, spiritName, clarity, relic.LastPurifiedAt,
                    changesAt, relic.CareCount, planner.PlanFor(relic, now),
                    relic.IsCompleted && _catalog.TryFind(relic.RelicId, out WorkbenchRelicInfo info) ? info.DefaultSpiritName : null);
            }
            catch (Exception e)
            {
                // 기본 이름 함수가 빈 이름을 주는 등 응답을 만들 수 없으면 실패로 알린다.
                failed(e.Message);
                yield break;
            }
            
            completed(detail);
        }

        /// <summary>
        /// 모의 상자는 하루 구매 제한도 잔액도 없다. 구매는 늘 눌러 볼 수 있게 열어 둔다. 선물 상자는 처음에 <see cref="StartingGifts"/>개
        /// 있고 열면 하나씩 쓴다. 무료 상자는 서버처럼 연 뒤 <see cref="FreeBoxInterval"/>이 지나야 다시 생긴다. 작업대가 가득 찼는지는 실제 값이다.
        /// </summary>
        public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed)
        {
            yield return Delay();
            completed(CurrentBoxStatus());
        }

        private BoxStatus CurrentBoxStatus()
        {
            DateTime? next = _freeOpenedAt + FreeBoxInterval;
            bool free = !next.HasValue || _clock() >= next.Value;
            return new BoxStatus(free, free ? null : next, _gifts > 0, PurchasePrice, 0, null, _inventory.IsWorkbenchFull, null);
        }

        public IEnumerator OpenBox(BoxSource source, string requestId,
            Action<BoxOpenOutcome> completed, Action<string> failed)
        {
            yield return Delay();

            if (!Enum.IsDefined(typeof(BoxSource), source))
            {
                failed("상자를 열 수 없어요.");
                yield break;
            }
            if (string.IsNullOrEmpty(requestId))
            {
                failed("상자를 열 수 없어요.");
                yield break;
            }
            
            if (_openedBoxes.TryGetValue(requestId, out BoxOpenOutcome cached))
            {
                completed(cached);
                yield break;
            }

            if (_inventory.IsWorkbenchFull)
            {
                failed("작업대가 가득 찼어요. 진행 중인 정화를 먼저 완료해주세요.");
                yield break;
            }

            DateTime now = _clock();
            if (source == BoxSource.Free && _freeOpenedAt.HasValue && now < _freeOpenedAt.Value + FreeBoxInterval)
            {
                failed("무료 상자는 아직 열 수 없어요.");
                yield break;
            }
            if (source == BoxSource.Gift && _gifts <= 0)
            {
                failed("받은 선물 상자가 없어요.");
                yield break;
            }
            int acquiredRelicId = _random.Next(1, _totalRelics + 1);
            AcquireResult result = _inventory.Acquire(acquiredRelicId, now);
            
            int jGained = result == AcquireResult.Duplicate ? DuplicateJeongseong : 0;
            int jSpent = source == BoxSource.Purchase ? PurchasePrice : 0;
            Jeongseong = Math.Max(0, _jeongseong + jGained - jSpent);
            if (source == BoxSource.Free) _freeOpenedAt = now;
            if (source == BoxSource.Gift) _gifts--;

            BoxOpenOutcome outcome = new BoxOpenOutcome(result, acquiredRelicId, jGained, jSpent, CurrentBoxStatus());
            _openedBoxes.Add(requestId, outcome);
            
            completed(outcome);
        }

        public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
            Action<PurificationSession> completed, Action<string> failed)
        {
            yield return Delay();

            if (!_inventory.TryGet(relicId, out OwnedRelic relic))
            {
                failed("가진 유물이 아니에요.");
                yield break;
            }
            
            DateTime now = _clock();
            PlayPlan plan = PlannerFor(relicId).PlanFor(relic, now);
            MinigameDifficulty chosen;

            if (!_catalog.TryFind(relicId, out WorkbenchRelicInfo info))
            {
                failed($"{WorkbenchText.UnknownRelic}");
                yield break;
            }

            SealMedium medium = info.SealMedium;

            if (!difficulty.HasValue)
            {
                if (plan.DifficultySelectable)
                {
                    failed("난이도를 골라 주세요.");
                    yield break;
                }

                chosen = plan.AllowedDifficulties[0];
            }
            else
            {
                if (plan.Allows(difficulty.Value))
                {
                    chosen = difficulty.Value;
                }
                else
                {
                    failed("이 난이도는 플레이 할 수 없어요.");
                    yield break;
                }
            }

            IReadOnlyList<string> targets = _pending
                .Where(p => p.Value.RelicId == relicId)
                .Select(p => p.Key)
                .ToList();

            foreach (string t in targets)
            {
                _pending.Remove(t);
            }

            string token = Guid.NewGuid().ToString();
            PendingPlay play = new PendingPlay(relicId, plan, chosen);
            
            _pending.Add(token, play);

            long seed = _random.Next();

            // 서버는 건물의 돋보기·손상도 완화 효과를 보드에 넣어 보낸다. 모의는 보드가 없어 미니게임이 난이도 표 보드에 더하게 넘긴다.
            // 돋보기는 관리 플레이에만, 손상도 완화는 그 시대 유물의 모든 플레이에 적용한다.
            int buildingLevel = BuildingLevelOfRelic(relicId);
            int scoutBonus = plan.Route == EntryRoute.Care ? BuildingLevelEffects.ScoutBonusAt(buildingLevel) : 0;
            int threatHitBonus = BuildingLevelEffects.ThreatHitBonusAt(buildingLevel);
            completed(new PurificationSession(token, relicId, plan.Route, plan.Phase, chosen, medium, seed, null,
                scoutBonus, threatHitBonus));
        }

        public IEnumerator ReportPurification(string sessionToken, PlayReport report,
            Action<SettlementResult> completed, Action<string> failed)
        {
            yield return Delay();

            if (string.IsNullOrEmpty(sessionToken))
            {
                failed("결과를 확인할 수 없어요.");
                yield break;
            }
            if (report == null)
            {
                failed("결과를 확인할 수 없어요.");
                yield break;
            }

            if (_settled.TryGetValue(sessionToken, out SettledPlay settled))
            {
                if (settled.Report.SameAs(report))
                {
                    if (TryDropResponse(failed)) yield break;
                    completed(settled.Settlement);
                    yield break;
                }
                else
                {
                    failed("이미 결과가 기록된 판이에요.");
                    yield break;
                }
            }

            if (!_pending.TryGetValue(sessionToken, out PendingPlay pending))
            {
                failed("결과를 확인할 수 없어요.");
                yield break;
            }

            if (!_inventory.TryGet(pending.RelicId, out OwnedRelic relic))
            {
                failed("유물을 찾을 수 없어요.");
                yield break;
            }
            DateTime now = _clock();
            
            SettlementResult settlement = SettlementFor(pending.RelicId)
                .Settle(relic, pending.Plan, pending.Difficulty, report.Result, now);
            settlement = settlement.WithReward(RewardFor(pending, report));
            // 서버처럼, 한 시대의 마지막 유물을 깨운 판에 그 시대의 건물을 준다.
            if (settlement.CompletedNow && EraIsComplete(pending.RelicId, out int buildingId))
                settlement = settlement.WithAwardedBuilding(new AwardedBuilding(buildingId));
            SettledPlay play = new SettledPlay(report, settlement);
            
            _pending.Remove(sessionToken);
            _settled.Add(sessionToken, play);
            if (settlement.Reward.Jeongseong > 0) Jeongseong = _jeongseong + settlement.Reward.Jeongseong;

            if (TryDropResponse(failed)) yield break;
            completed(settlement);
        }

        /// <summary>
        /// 이번 판의 보상(서버 RewardCalculator와 같은 계산). 완벽은 경로와 관계없이 손상 없이 성공한 판이다.
        /// 같은 판을 다시 보고하면 정산을 그대로 돌려주므로 한 판에 한 번만 부른다.
        /// </summary>
        private static SettlementReward RewardFor(PendingPlay pending, PlayReport report) =>
            new SettlementReward(MockSettlementRewards.JeongseongOf(pending.Difficulty, report), report.Perfect);

        /// <summary>
        /// 유물이 속한 시대의 유물을 모두 깨웠는지. 건물 번호는 카탈로그에 시대가 처음 나오는 순서(1부터)다.
        /// 건물 이름은 이 카탈로그에 없어 주지 않는다.
        /// </summary>
        private bool EraIsComplete(int relicId, out int buildingId)
        {
            buildingId = 0;
            if (!_catalog.TryFind(relicId, out WorkbenchRelicInfo target)) return false;
            List<string> eras = new List<string>();
            bool complete = true;
            for (int id = 1; id <= _catalog.Count; id++)
            {
                if (!_catalog.TryFind(id, out WorkbenchRelicInfo info)) continue;
                if (!eras.Contains(info.EraName)) eras.Add(info.EraName);
                if (info.EraName != target.EraName) continue;
                if (!_inventory.TryGet(id, out OwnedRelic owned) || !owned.IsCompleted) complete = false;
            }
            buildingId = eras.IndexOf(target.EraName) + 1;
            return complete;
        }

        /// <summary>유물이 속한 시대의 번호(= 건물 번호, 카탈로그에 시대가 처음 나오는 순서). 카탈로그에 없으면 null.</summary>
        private int? EraIdOf(int relicId)
        {
            if (!_catalog.TryFind(relicId, out WorkbenchRelicInfo target)) return null;
            List<string> eras = new List<string>();
            for (int id = 1; id <= _catalog.Count; id++)
            {
                if (_catalog.TryFind(id, out WorkbenchRelicInfo info) && !eras.Contains(info.EraName)) eras.Add(info.EraName);
            }
            return eras.IndexOf(target.EraName) + 1;
        }

        /// <summary>유물을 모두 깨운 시대의 건물들.</summary>
        private List<AwardedBuilding> OwnedBuildings()
        {
            List<AwardedBuilding> buildings = new List<AwardedBuilding>();
            for (int id = 1; id <= _catalog.Count; id++)
            {
                if (!EraIsComplete(id, out int buildingId) || buildings.Any(b => b.BuildingId == buildingId)) continue;
                buildings.Add(new AwardedBuilding(buildingId, null, LevelOf(buildingId), MaxBuildingLevel));
            }
            return buildings;
        }

        private bool OwnsBuilding(int buildingId) => OwnedBuildings().Any(b => b.BuildingId == buildingId);

        private int LevelOf(int buildingId) => _buildingLevels.TryGetValue(buildingId, out int level) ? level : 1;

        /// <summary>유물 시대의 건물 레벨. 그 시대 건물을 아직 받지 않았으면 0.</summary>
        private int BuildingLevelOfRelic(int relicId) =>
            EraIdOf(relicId) is int era && OwnsBuilding(era) ? LevelOf(era) : 0;

        /// <summary>유물의 계획기. 그 시대 건물에 선명 유지 효과가 있으면 선명이 더 오래가는 계획기다.</summary>
        private PlayPlanner PlannerFor(int relicId) =>
            BuildingLevelEffects.ClarityBonusAt(BuildingLevelOfRelic(relicId)) > TimeSpan.Zero ? _boostedPlanner : _planner;

        private PurificationSettlement SettlementFor(int relicId) =>
            ReferenceEquals(PlannerFor(relicId), _boostedPlanner) ? _boostedSettlement : _settlement;

        /// <summary>서버 nextLevelOf와 같다. 최대 레벨이면 null.</summary>
        private BuildingNextLevel NextLevelOf(int level, int balance)
        {
            if (level >= MaxBuildingLevel) return null;
            int next = level + 1;
            int? cost = BuildingLevelCosts.CostOf(next);
            return new BuildingNextLevel(next, cost, cost.HasValue && balance >= cost.Value);
        }

        public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed)
        {
            yield return Delay();

            if (!OwnsBuilding(buildingId))
            {
                failed("보유하지 않은 건물입니다.");
                yield break;
            }
            int level = LevelOf(buildingId);
            int balance = _jeongseong;
            completed(new BuildingLevelInfo(buildingId, null, level, MaxBuildingLevel, balance, NextLevelOf(level, balance)));
        }

        /// <summary>서버 levelUp과 같다. 지금 레벨과 같은 목표는 다시 보낸 요청으로 보고 정성을 쓰지 않는다.</summary>
        public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
            Action<string> failed)
        {
            yield return Delay();

            if (!OwnsBuilding(buildingId))
            {
                failed("보유하지 않은 건물입니다.");
                yield break;
            }
            int current = LevelOf(buildingId);
            if (targetLevel == current)
            {
                int kept = _jeongseong;
                completed(new BuildingLevelUpResult(current, 0, kept, NextLevelOf(current, kept)));
                yield break;
            }
            if (targetLevel != current + 1)
            {
                failed("건물 레벨이 바뀌었습니다. 새로고침 후 다시 시도해주세요.");
                yield break;
            }
            int balance = _jeongseong;
            if (targetLevel > MaxBuildingLevel || !(BuildingLevelCosts.CostOf(targetLevel) is int cost) || balance < cost)
            {
                failed("정성이 부족합니다.");
                yield break;
            }

            balance -= cost;
            _buildingLevels[buildingId] = targetLevel;
            Jeongseong = balance;
            completed(new BuildingLevelUpResult(targetLevel, cost, balance, NextLevelOf(targetLevel, balance)));
        }

        public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed)
        {
            yield return Delay();

            if (!_inventory.TryGet(relicId, out OwnedRelic relic))
            {
                failed("가진 유물이 아니에요.");
                yield break;
            }
            // 이름은 최초 정화를 마친 정령에게만 있다(서버 requireCompleted).
            if (!relic.IsCompleted)
            {
                failed("정화를 모두 마친 정령만 이름을 지을 수 있어요.");
                yield break;
            }
            if (!SpiritNameRule.TryNormalize(name, out string normalized, out string error))
            {
                failed(error);
                yield break;
            }

            if (normalized == null) _customNames.Remove(relicId);
            else _customNames[relicId] = normalized;

            completed(SpiritNameOf(relicId));
        }

        /// <summary>서버 spiritNameOf와 같다. 사용자 이름이 있으면 그것, 없으면 기본 이름. 찾지 못하면 작업대 고정 문구를 돌려준다.</summary>
        private string SpiritNameOf(int relicId)
        {
            if (_customNames.TryGetValue(relicId, out string custom)) return custom;
            return (_catalog.TryFind(relicId, out WorkbenchRelicInfo relic)
                ? relic.DefaultSpiritName
                : WorkbenchText.UnknownRelic);
        }

        private IEnumerator Delay()
        {
            if (_delaySeconds > 0f) yield return new WaitForSecondsRealtime(_delaySeconds);
        }

        /// <summary>시작했지만 아직 보고하지 않은 판. 시작 시점의 계획을 들고 있는다.</summary>
        private sealed class PendingPlay
        {
            public int RelicId { get; }
            public PlayPlan Plan { get; }
            public MinigameDifficulty Difficulty { get; }

            public PendingPlay(int relicId, PlayPlan plan, MinigameDifficulty difficulty)
            {
                RelicId = relicId;
                Plan = plan;
                Difficulty = difficulty;
            }
        }

        /// <summary>이미 정산한 판. 같은 보고가 다시 오면 Settlement를 그대로 돌려준다.</summary>
        private sealed class SettledPlay
        {
            public PlayReport Report { get; }
            public SettlementResult Settlement { get; }

            public SettledPlay(PlayReport report, SettlementResult settlement)
            {
                Report = report;
                Settlement = settlement;
            }
        }

        /// <summary>DropReportResponses 횟수가 남아 있으면 횟수를 1만큼 줄이고 true. 횟수가 0이면 false.</summary>
        private bool TryDropResponse(Action<string> failed)
        {
            if (DropReportResponses == 0) return false;
            DropReportResponses -= 1;
            failed("응답을 받지 못했어요. (모의 응답 유실)");
            return true;
        }
    }
}