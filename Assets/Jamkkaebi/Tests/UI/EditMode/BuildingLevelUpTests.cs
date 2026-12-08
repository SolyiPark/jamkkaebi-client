using System;
using System.Collections;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 작업대 건물 강화: 서버 응답 읽기, 모의 백엔드의 서버 규칙(멱등·레벨 불일치·정성 부족), 화면 값, 홈 건물 탭, 강화 팝업을 검사합니다.
    /// </summary>
    public sealed class BuildingLevelUpTests
    {
        private static readonly DateTime BaseTime = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

        // ---------- 그릇 ----------

        /// <summary>건물 그릇이 레벨을 기본 1, 최대 레벨을 지금 레벨로 두고, 잘못된 레벨을 거부하는지 검사합니다.</summary>
        [Test]
        public void AwardedBuilding_DefaultsAndValidation()
        {
            AwardedBuilding plain = new AwardedBuilding(2);
            Assert.AreEqual(1, plain.Level);
            Assert.AreEqual(1, plain.MaxLevel);

            AwardedBuilding leveled = new AwardedBuilding(2, "수덕사", 2, 3);
            Assert.AreEqual(2, leveled.Level);
            Assert.AreEqual(3, leveled.MaxLevel);

            Assert.Throws<ArgumentOutOfRangeException>(() => new AwardedBuilding(2, null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AwardedBuilding(2, null, 3, 2));
        }

        /// <summary>상세는 최대 레벨일 때만 다음 레벨이 없고, 다음 레벨은 지금 + 1이어야 하는지 검사합니다.</summary>
        [Test]
        public void LevelInfo_NextMustMatchLevel()
        {
            Assert.DoesNotThrow(() => new BuildingLevelInfo(1, null, 3, 3, 0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BuildingLevelInfo(1, null, 2, 3, 0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BuildingLevelInfo(1, null, 1, 3, 0, new BuildingNextLevel(3, 60, true)));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BuildingLevelInfo(1, null, 3, 3, 0, new BuildingNextLevel(4, 60, true)));
        }

        /// <summary>비용이 정해지지 않은 다음 레벨은 서버가 넉넉하다고 해도 올릴 수 없는 것으로 보는지 검사합니다.</summary>
        [Test]
        public void NextLevel_UndecidedCostIsNeverAffordable()
        {
            Assert.IsFalse(new BuildingNextLevel(2, null, true).Affordable);
            Assert.IsTrue(new BuildingNextLevel(2, 30, true).Affordable);
        }

        // ---------- 서버 응답 ----------

        private static JToken Data(string json) => JToken.Parse(json.Replace('\'', '"'));

        /// <summary>작업대 건물 목록에서 레벨·최대 레벨을 읽고, 없으면 1·지금 레벨로 두는지 검사합니다.</summary>
        [Test]
        public void Mapper_SnapshotReadsBuildingLevels()
        {
            WorkbenchSnapshot snapshot = WorkbenchServerMapper.Snapshot(Data(@"{
                'capacity':3,'slots':[],'spirits':[],'lockedCount':0,
                'buildings':[{'buildingId':1,'era':'THREE_KINGDOMS','name':'석굴암','level':2,'maxLevel':3},
                             {'buildingId':2}]}"));

            Assert.AreEqual(2, snapshot.Buildings[0].Level);
            Assert.AreEqual(3, snapshot.Buildings[0].MaxLevel);
            Assert.AreEqual("석굴암", snapshot.Buildings[0].Name);
            Assert.AreEqual(1, snapshot.Buildings[1].Level);
            Assert.AreEqual(1, snapshot.Buildings[1].MaxLevel);
        }

        /// <summary>건물 상세 응답의 레벨·정성·다음 레벨을 읽는지 검사합니다.</summary>
        [Test]
        public void Mapper_ReadsDetail()
        {
            BuildingLevelInfo detail = WorkbenchServerMapper.BuildingLevelInfoOf(Data(@"{
                'buildingId':2,'era':'GORYEO','name':'수덕사','level':1,'maxLevel':3,'story':'이야기',
                'acquiredAt':'2026-11-01T09:00:00','displayed':false,'balance':45,
                'nextLevel':{'level':2,'cost':30,'affordable':true}}"));

            Assert.AreEqual(2, detail.BuildingId);
            Assert.AreEqual("수덕사", detail.Name);
            Assert.AreEqual(1, detail.Level);
            Assert.AreEqual(3, detail.MaxLevel);
            Assert.AreEqual(45, detail.Balance);
            Assert.AreEqual(2, detail.Next.Level);
            Assert.AreEqual(30, detail.Next.Cost);
            Assert.IsTrue(detail.Next.Affordable);
        }

        /// <summary>최대 레벨이면 다음 레벨이 없고, 비용이 null이면 정해지지 않은 것으로 읽는지 검사합니다.</summary>
        [Test]
        public void Mapper_ReadsMaxLevelAndUndecidedCost()
        {
            BuildingLevelInfo max = WorkbenchServerMapper.BuildingLevelInfoOf(Data(@"{
                'buildingId':2,'level':3,'maxLevel':3,'balance':0,'nextLevel':null}"));
            Assert.IsNull(max.Next);

            BuildingLevelInfo undecided = WorkbenchServerMapper.BuildingLevelInfoOf(Data(@"{
                'buildingId':2,'level':1,'maxLevel':3,'balance':100,
                'nextLevel':{'level':2,'cost':null,'affordable':false}}"));
            Assert.IsNull(undecided.Next.Cost);
            Assert.IsFalse(undecided.Next.Affordable);
        }

        /// <summary>강화 응답을 읽고, 본문에 목표 레벨을 싣는지 검사합니다.</summary>
        [Test]
        public void Mapper_LevelUpBodyAndResult()
        {
            Assert.AreEqual(2, (int)WorkbenchServerMapper.LevelUpBody(2)["targetLevel"]);

            BuildingLevelUpResult result = WorkbenchServerMapper.LevelUpResult(Data(@"{
                'level':2,'spent':30,'balance':15,'nextLevel':{'level':3,'cost':60,'affordable':false}}"));
            Assert.AreEqual(2, result.Level);
            Assert.AreEqual(30, result.Spent);
            Assert.AreEqual(15, result.Balance);
            Assert.AreEqual(3, result.Next.Level);
            Assert.IsFalse(result.Next.Affordable);
        }

        /// <summary>빠진 값이나 맞지 않는 다음 레벨은 형식 오류로 보는지 검사합니다.</summary>
        [Test]
        public void Mapper_MalformedIsFormatError()
        {
            Assert.Throws<FormatException>(() => WorkbenchServerMapper.BuildingLevelInfoOf(Data(@"{
                'buildingId':2,'level':1,'maxLevel':3}")));
            Assert.Throws<FormatException>(() => WorkbenchServerMapper.BuildingLevelInfoOf(Data(@"{
                'buildingId':2,'level':1,'maxLevel':3,'balance':0,'nextLevel':null}")));
            Assert.Throws<FormatException>(() => WorkbenchServerMapper.LevelUpResult(Data(@"{
                'level':2,'spent':-1,'balance':0,'nextLevel':null}")));
            // 다음 레벨이 지금 레벨 + 1이 아니면 강화 결과도 형식 오류다.
            Assert.Throws<FormatException>(() => WorkbenchServerMapper.LevelUpResult(Data(@"{
                'level':2,'spent':30,'balance':15,'nextLevel':{'level':2,'cost':60,'affordable':false}}")));
        }

        // ---------- 모의 백엔드 ----------

        /// <summary>시대가 둘인 카탈로그. 1~3은 "가" 시대(건물 1), 4~6은 "나" 시대(건물 2).</summary>
        private sealed class TwoEraCatalog : IWorkbenchRelicCatalog
        {
            public int Count => 6;

            public bool TryFind(int relicId, out WorkbenchRelicInfo info)
            {
                info = relicId < 1 || relicId > Count ? null
                    : new WorkbenchRelicInfo(relicId, "relic-" + relicId, relicId <= 3 ? "가" : "나", "별칭" + relicId,
                        "유물" + relicId, "정령" + relicId, SealMedium.Root);
                return info != null;
            }
        }

        /// <summary>"가" 시대(1~3)를 모두 깨운 모의 백엔드. 건물 1을 가진다.</summary>
        private static MockWorkbenchBackend BackendOwningBuilding1()
        {
            OwnedRelic[] relics = Enumerable.Range(1, 3)
                .Select(id => new OwnedRelic(id, BaseTime, RelicStatus.Completed, Phase.Guard, BaseTime, BaseTime, 0))
                .ToArray();
            var inventory = new RelicInventory(ClarityPolicy.Default, 3, relics);
            var planner = new PlayPlanner(ClarityPolicy.Default, RestorePolicy.Default, MinigameDifficulty.Normal);
            return new MockWorkbenchBackend(inventory, planner, 6, new TwoEraCatalog(), new System.Random(1),
                () => BaseTime + TimeSpan.FromDays(1), 0f);
        }

        private sealed class CallResult<T>
        {
            public T Value;
            public string Error;
            public bool Succeeded;
        }

        private static CallResult<T> Run<T>(Func<Action<T>, Action<string>, IEnumerator> call)
        {
            var result = new CallResult<T>();
            int calls = 0;
            Drain(call(value => { result.Value = value; result.Succeeded = true; calls++; },
                error => { result.Error = error; calls++; }));
            Assert.AreEqual(1, calls, "completed와 failed 중 정확히 하나만 한 번 불려야 합니다.");
            return result;
        }

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        /// <summary>깨운 시대의 건물만 가지며, 처음 레벨은 1이고 정성은 시작값인지 검사합니다.</summary>
        [Test]
        public void Mock_OwnsOnlyCompletedEra()
        {
            MockWorkbenchBackend backend = BackendOwningBuilding1();

            WorkbenchSnapshot snapshot = Run<WorkbenchSnapshot>(backend.GetWorkbench).Value;
            Assert.AreEqual(1, snapshot.Buildings.Count);
            Assert.AreEqual(1, snapshot.Buildings[0].Level);
            Assert.AreEqual(MockWorkbenchBackend.MaxBuildingLevel, snapshot.Buildings[0].MaxLevel);

            BuildingLevelInfo detail = Run<BuildingLevelInfo>((c, f) => backend.GetBuilding(1, c, f)).Value;
            Assert.AreEqual(1, detail.Level);
            Assert.AreEqual(MockWorkbenchBackend.DefaultStartingJeongseong, detail.Balance);
            Assert.AreEqual(2, detail.Next.Level);
            Assert.AreEqual(20, detail.Next.Cost);
            Assert.IsTrue(detail.Next.Affordable);

            Assert.IsFalse(Run<BuildingLevelInfo>((c, f) => backend.GetBuilding(2, c, f)).Succeeded);
            Assert.IsFalse(Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(2, 2, c, f)).Succeeded);
        }

        /// <summary>
        /// 서버처럼 목표 레벨로 한 단계씩 올리고 정성을 쓰며, 같은 목표를 다시 보내면 정성을 쓰지 않고,
        /// 건너뛰는 목표는 거절하며, 최대 레벨이면 다음 레벨이 없는지 검사합니다.
        /// </summary>
        [Test]
        public void Mock_LevelUpFollowsServerRules()
        {
            MockWorkbenchBackend backend = BackendOwningBuilding1();

            BuildingLevelUpResult first = Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 2, c, f)).Value;
            Assert.AreEqual(2, first.Level);
            Assert.AreEqual(20, first.Spent);
            Assert.AreEqual(30, first.Balance);
            Assert.AreEqual(3, first.Next.Level);
            Assert.IsTrue(first.Next.Affordable);

            BuildingLevelUpResult again = Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 2, c, f)).Value;
            Assert.AreEqual(2, again.Level);
            Assert.AreEqual(0, again.Spent, "응답을 못 받고 다시 보낸 요청은 정성을 다시 쓰지 않는다");
            Assert.AreEqual(30, again.Balance);

            Assert.IsFalse(Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 4, c, f)).Succeeded);

            BuildingLevelUpResult last = Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 3, c, f)).Value;
            Assert.AreEqual(3, last.Level);
            Assert.AreEqual(30, last.Spent);
            Assert.AreEqual(0, last.Balance);
            Assert.IsNull(last.Next);

            Assert.IsFalse(Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 4, c, f)).Succeeded);
            Assert.AreEqual(3, Run<WorkbenchSnapshot>(backend.GetWorkbench).Value.Buildings[0].Level);
        }

        /// <summary>정성이 모자라면 거절하고 레벨·정성을 그대로 두는지 검사합니다.</summary>
        [Test]
        public void Mock_NotEnoughJeongseong_KeepsState()
        {
            MockWorkbenchBackend backend = BackendOwningBuilding1();
            backend.Jeongseong = 10;

            BuildingLevelInfo before = Run<BuildingLevelInfo>((c, f) => backend.GetBuilding(1, c, f)).Value;
            Assert.IsFalse(before.Next.Affordable);

            CallResult<BuildingLevelUpResult> refused =
                Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(1, 2, c, f));
            Assert.IsFalse(refused.Succeeded);
            Assert.AreEqual("정성이 부족합니다.", refused.Error);

            BuildingLevelInfo after = Run<BuildingLevelInfo>((c, f) => backend.GetBuilding(1, c, f)).Value;
            Assert.AreEqual(1, after.Level);
            Assert.AreEqual(10, after.Balance);
        }

        // ---------- 레벨 효과 ----------

        /// <summary>"가" 시대(1~3)를 모두 깨우고 "나" 시대 유물 4도 가진 모의 백엔드. 모두 같은 때 정화를 마쳤다.</summary>
        private static MockWorkbenchBackend BackendWithOtherEra(Func<DateTime> clock)
        {
            OwnedRelic[] relics = Enumerable.Range(1, 4)
                .Select(id => new OwnedRelic(id, BaseTime, RelicStatus.Completed, Phase.Guard, BaseTime, BaseTime, 0))
                .ToArray();
            var inventory = new RelicInventory(ClarityPolicy.Default, 3, relics);
            var planner = new PlayPlanner(ClarityPolicy.Default, RestorePolicy.Default, MinigameDifficulty.Normal);
            return new MockWorkbenchBackend(inventory, planner, 6, new TwoEraCatalog(), new System.Random(1), clock, 0f);
        }

        private static void LevelUpTo(MockWorkbenchBackend backend, int buildingId, int level)
        {
            for (int target = 2; target <= level; target++)
                Assert.IsTrue(Run<BuildingLevelUpResult>((c, f) => backend.LevelUpBuilding(buildingId, target, c, f)).Succeeded);
        }

        /// <summary>효과 표: 1레벨부터 허용 위협 +1(손상도 25% 완화), 2레벨부터 돋보기 +1, 3레벨부터 선명 유지 +1일이 쌓이는지 검사합니다.</summary>
        [Test]
        public void Effects_StackByLevel()
        {
            Assert.AreEqual(0, BuildingLevelEffects.ThreatHitBonusAt(0));
            Assert.AreEqual(1, BuildingLevelEffects.ThreatHitBonusAt(1));
            Assert.AreEqual(1, BuildingLevelEffects.ThreatHitBonusAt(3));
            // 25% 완화는 위협 하나의 손상도 1/3을 1/4로 줄이는 것이라 허용 위협 수가 하나 는다.
            int relieved = MinigameRules.AllowedThreatHits + BuildingLevelEffects.ThreatHitBonusAt(1);
            Assert.AreEqual(1.0 / MinigameRules.AllowedThreatHits * (100 - BuildingLevelEffects.DamageReliefPercent) / 100,
                1.0 / relieved, 1e-9);
            Assert.AreEqual(0, BuildingLevelEffects.ScoutBonusAt(0));
            Assert.AreEqual(0, BuildingLevelEffects.ScoutBonusAt(1));
            Assert.AreEqual(1, BuildingLevelEffects.ScoutBonusAt(2));
            Assert.AreEqual(1, BuildingLevelEffects.ScoutBonusAt(3));
            Assert.AreEqual(TimeSpan.Zero, BuildingLevelEffects.ClarityBonusAt(2));
            Assert.AreEqual(TimeSpan.FromDays(1), BuildingLevelEffects.ClarityBonusAt(3));
        }

        /// <summary>선명 유지 정책은 흐려짐·재봉인을 함께 미루고, 0이면 같은 정책을 돌려주며, 음수는 거절하는지 검사합니다.</summary>
        [Test]
        public void ClarityPolicy_Extended_DelaysBothBoundaries()
        {
            ClarityPolicy extended = ClarityPolicy.Default.Extended(TimeSpan.FromDays(1));
            Assert.AreEqual(TimeSpan.FromDays(8), extended.FadedAfter);
            Assert.AreEqual(TimeSpan.FromDays(15), extended.ResealedAfter);
            Assert.AreSame(ClarityPolicy.Default, ClarityPolicy.Default.Extended(TimeSpan.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => ClarityPolicy.Default.Extended(TimeSpan.FromDays(-1)));
        }

        /// <summary>돋보기 수만 바꾼 보드 설정이 다른 값을 그대로 두는지 검사합니다.</summary>
        [Test]
        public void BoardConfig_WithScoutToolLimit_KeepsOtherValues()
        {
            var board = new MinigameBoardConfig(8, 9, 3, 12, 4, 2, 1, 2, 3, 20, 3, 2);
            MinigameBoardConfig more = board.WithScoutToolLimit(4);
            Assert.AreEqual(4, more.ScoutToolLimit);
            Assert.AreEqual(board.Width, more.Width);
            Assert.AreEqual(board.Height, more.Height);
            Assert.AreEqual(board.ShapeCount, more.ShapeCount);
            Assert.AreEqual(board.ShapeCellTotal, more.ShapeCellTotal);
            Assert.AreEqual(board.ThreatTileCount, more.ThreatTileCount);
            Assert.AreEqual(board.HelperTileCount, more.HelperTileCount);
            Assert.AreEqual(board.BonusTileCount, more.BonusTileCount);
            Assert.AreEqual(board.ReinforcedOnShapeCount, more.ReinforcedOnShapeCount);
            Assert.AreEqual(board.ReinforcedOnFieldCount, more.ReinforcedOnFieldCount);
            Assert.AreEqual(board.DestructiveToolLimit, more.DestructiveToolLimit);
            Assert.AreEqual(board.AllowedThreatHits, more.AllowedThreatHits);

            MinigameBoardConfig relieved = board.WithAllowedThreatHits(3);
            Assert.AreEqual(3, relieved.AllowedThreatHits);
            Assert.AreEqual(board.ScoutToolLimit, relieved.ScoutToolLimit);
            Assert.AreEqual(board.ThreatTileCount, relieved.ThreatTileCount);
            Assert.AreEqual(board.DestructiveToolLimit, relieved.DestructiveToolLimit);
        }

        /// <summary>
        /// 건물이 있으면(1레벨) 그 시대 유물의 플레이에 허용 위협 +1을 실어 보내고(세션 → 미니게임 시작 값),
        /// 건물이 없는 시대의 유물이면 0인지 검사합니다.
        /// </summary>
        [Test]
        public void Mock_Level1_RelievesThreatDamageOfThatEra()
        {
            MockWorkbenchBackend backend = BackendWithOtherEra(() => BaseTime + TimeSpan.FromDays(1));

            PurificationSession relieved = StartCare(backend, 1);
            Assert.AreEqual(1, relieved.ThreatHitBonus);
            Assert.AreEqual(1, relieved.ToSetup().ThreatHitBonus, "미니게임 시작 값까지 넘어간다");
            Assert.AreEqual(0, StartCare(backend, 4).ThreatHitBonus, "건물이 없는 시대 유물에는 붙지 않는다");
        }

        /// <summary>
        /// 2레벨 건물이 있으면 그 시대 유물의 관리 플레이에만 돋보기 +1을 실어 보내고(세션 → 미니게임 시작 값),
        /// 1레벨이거나 다른 시대 유물이면 0인지 검사합니다.
        /// </summary>
        [Test]
        public void Mock_Level2_AddsScoutToCarePlaysOfThatEra()
        {
            MockWorkbenchBackend backend = BackendWithOtherEra(() => BaseTime + TimeSpan.FromDays(1));

            Assert.AreEqual(0, StartCare(backend, 1).ScoutBonus, "1레벨에는 돋보기 효과가 없다");

            LevelUpTo(backend, 1, 2);
            PurificationSession boosted = StartCare(backend, 1);
            Assert.AreEqual(EntryRoute.Care, boosted.Route);
            Assert.AreEqual(1, boosted.ScoutBonus);
            Assert.AreEqual(1, boosted.ToSetup().ScoutBonus, "미니게임 시작 값까지 넘어간다");
            Assert.AreEqual(0, StartCare(backend, 4).ScoutBonus, "다른 시대 유물에는 붙지 않는다");
        }

        private static PurificationSession StartCare(MockWorkbenchBackend backend, int relicId)
        {
            RelicDetail detail = Run<RelicDetail>((c, f) => backend.GetRelicDetail(relicId, c, f)).Value;
            MinigameDifficulty difficulty = detail.NextPlay.AllowedDifficulties[0];
            return Run<PurificationSession>((c, f) => backend.StartPurification(relicId, difficulty, c, f)).Value;
        }

        /// <summary>
        /// 3레벨 건물이 있으면 그 시대 유물의 선명이 하루 더 가서(흐려짐 8일) 7.5일째에도 선명이고, 다음 변화 시각도 하루 늦으며,
        /// 작업대 목록의 선명도도 같고, 다른 시대 유물은 그대로인지 검사합니다.
        /// </summary>
        [Test]
        public void Mock_Level3_ExtendsClarityOfThatEraOnly()
        {
            DateTime now = BaseTime + TimeSpan.FromDays(7.5);
            MockWorkbenchBackend backend = BackendWithOtherEra(() => now);

            RelicDetail before = Run<RelicDetail>((c, f) => backend.GetRelicDetail(1, c, f)).Value;
            Assert.AreEqual(Clarity.Faded, before.Clarity);

            LevelUpTo(backend, 1, 2);
            Assert.AreEqual(Clarity.Faded, Run<RelicDetail>((c, f) => backend.GetRelicDetail(1, c, f)).Value.Clarity,
                "2레벨에는 선명 유지 효과가 없다");

            LevelUpTo(backend, 1, 3);
            RelicDetail after = Run<RelicDetail>((c, f) => backend.GetRelicDetail(1, c, f)).Value;
            Assert.AreEqual(Clarity.Clear, after.Clarity);
            Assert.AreEqual(BaseTime + TimeSpan.FromDays(8), after.ClarityChangesAt);
            Assert.AreEqual(Clarity.Clear,
                Run<WorkbenchSnapshot>(backend.GetWorkbench).Value.Spirits.Single(s => s.RelicId == 1).Clarity);

            RelicDetail other = Run<RelicDetail>((c, f) => backend.GetRelicDetail(4, c, f)).Value;
            Assert.AreEqual(Clarity.Faded, other.Clarity, "다른 시대 유물은 그대로다");
            Assert.AreEqual(BaseTime + TimeSpan.FromDays(14), other.ClarityChangesAt);
        }

        // ---------- 화면 값 ----------

        private static WorkbenchViewDataBuilder Builder() =>
            new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);

        /// <summary>
        /// 홈의 건물 카드가 번호 순서이고, 이름이 없으면 도감 이름·"건물"로 채우며, 시대와 레벨 칩을 가지는지 검사합니다.
        /// 건물 목록을 모르면 null로 두는지도 검사합니다.
        /// </summary>
        [Test]
        public void Builder_HomeBuildingCards()
        {
            WorkbenchSnapshot snapshot = new WorkbenchSnapshot(3, Array.Empty<WorkbenchSlot>(), Array.Empty<WorkbenchSpirit>(), 0,
                new[] { new AwardedBuilding(3, null, 1, 3), new AwardedBuilding(2, "수덕사", 2, 3), new AwardedBuilding(9) });

            WorkbenchHomeData home = Builder().Home(snapshot, id => id == 3 ? "경복궁" : null);

            CollectionAssert.AreEqual(new[] { 2, 3, 9 }, home.Buildings.Select(b => b.BuildingId));
            CollectionAssert.AreEqual(new[] { "수덕사", "경복궁", WorkbenchText.UnknownBuilding }, home.Buildings.Select(b => b.Name));
            CollectionAssert.AreEqual(new[] { "고려", "조선", WorkbenchText.UnknownEra }, home.Buildings.Select(b => b.EraName));
            CollectionAssert.AreEqual(new[] { 2, 1, 1 }, home.Buildings.Select(b => b.Level));

            WorkbenchSnapshot unknown = new WorkbenchSnapshot(3, Array.Empty<WorkbenchSlot>(), Array.Empty<WorkbenchSpirit>(), 0);
            Assert.IsNull(Builder().Home(unknown).Buildings);
        }

        /// <summary>강화 팝업의 레벨 줄(효과·비용·잠김)과 버튼 상태·안내가 다음 레벨(비용·넉넉함·최대 레벨)을 따르는지 검사합니다.</summary>
        [Test]
        public void Builder_LevelUpData()
        {
            WorkbenchViewDataBuilder builder = Builder();

            BuildingLevelUpData ready = builder.BuildingLevelUp(
                new BuildingLevelInfo(2, null, 1, 3, 45, new BuildingNextLevel(2, 30, true)), "수덕사");
            Assert.AreEqual("수덕사", ready.Name);
            Assert.AreEqual(1, ready.Level);
            Assert.AreEqual(3, ready.MaxLevel);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ready.Rows.Select(r => r.Level));
            CollectionAssert.AreEqual(new[] { "위협 타일 손상도 33% → ", "돋보기 사용 횟수 ", "선명 상태 유지 기간 " },
                ready.Rows.Select(r => r.Text));
            CollectionAssert.AreEqual(new[] { "25%", "+1회", "+1일" }, ready.Rows.Select(r => r.Emphasis));
            CollectionAssert.AreEqual(new[] { true, false, false }, ready.Rows.Select(r => r.Unlocked), "올린 레벨까지만 열린다");
            CollectionAssert.AreEqual(new int?[] { 0, 30, 30 }, ready.Rows.Select(r => r.Cost),
                "다음 레벨은 서버 비용, 나머지는 기획 표");
            Assert.AreEqual(30, ready.NextCost);
            Assert.IsNull(ready.Hint, "올릴 수 있으면 안내가 없다");
            Assert.IsTrue(ready.CanLevelUp);
            Assert.AreEqual(2, ready.TargetLevel);

            BuildingLevelUpData poor = builder.BuildingLevelUp(
                new BuildingLevelInfo(2, "절", 2, 3, 15, new BuildingNextLevel(3, 60, false)));
            Assert.AreEqual("절", poor.Name);
            Assert.AreEqual(WorkbenchText.NotEnoughJeongseong, poor.Hint);
            CollectionAssert.AreEqual(new[] { true, true, false }, poor.Rows.Select(r => r.Unlocked));
            CollectionAssert.AreEqual(new int?[] { 0, 20, 60 }, poor.Rows.Select(r => r.Cost));
            Assert.AreEqual(60, poor.NextCost);
            Assert.IsFalse(poor.CanLevelUp);

            BuildingLevelUpData max = builder.BuildingLevelUp(new BuildingLevelInfo(2, null, 3, 3, 0, null));
            Assert.AreEqual(WorkbenchText.UnknownBuilding, max.Name);
            Assert.AreEqual(WorkbenchText.BuildingMaxLevel, max.Hint);
            Assert.IsTrue(max.Rows.All(r => r.Unlocked));
            Assert.IsNull(max.NextCost);
            Assert.IsFalse(max.CanLevelUp);
            Assert.IsNull(max.TargetLevel);

            BuildingLevelUpData undecided = builder.BuildingLevelUp(
                new BuildingLevelInfo(9, null, 1, 3, 100, new BuildingNextLevel(2, null, false)));
            Assert.AreEqual(WorkbenchText.NextCostUndecided, undecided.Hint);
            Assert.AreEqual(WorkbenchText.UnknownEra, undecided.EraName);
            Assert.IsNull(undecided.Rows[1].Cost, "서버가 비용을 정하지 않은 다음 레벨은 비용을 모른다");
            Assert.IsNull(undecided.NextCost);
            Assert.IsFalse(undecided.CanLevelUp);
            Assert.IsEmpty(new BuildingLevelUpData(1, "a", null, 1, 3, null, null, false, null).Rows, "줄을 주지 않으면 빈 목록");
        }

        /// <summary>강화 응답을 반영하면 레벨·정성·다음 레벨만 바뀌는지 검사합니다.</summary>
        [Test]
        public void LevelInfo_WithResult()
        {
            BuildingLevelInfo before = new BuildingLevelInfo(2, "수덕사", 1, 3, 45, new BuildingNextLevel(2, 30, true));
            BuildingLevelInfo after = before.With(new BuildingLevelUpResult(2, 30, 15, new BuildingNextLevel(3, 60, false)));

            Assert.AreEqual(2, after.BuildingId);
            Assert.AreEqual("수덕사", after.Name);
            Assert.AreEqual(2, after.Level);
            Assert.AreEqual(3, after.MaxLevel);
            Assert.AreEqual(15, after.Balance);
            Assert.AreEqual(3, after.Next.Level);
        }

        // ---------- 홈 건물 탭 ----------

        private static WorkbenchHomeData HomeWith(params BuildingCardData[] buildings) =>
            new WorkbenchHomeData(Array.Empty<SlotCardData>(), Array.Empty<SpiritCardData>(), true, WorkbenchText.ChooseRelic, 0, 3,
                buildings);

        private static Transform FindIn(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>건물 탭이 정령 카드 세 칸 너비의 건물 카드(이름·레벨 칩·그림)를 한 줄에 하나씩 그리고, 누르면 번호를 알리는지 검사합니다.</summary>
        [Test]
        public void HomeView_BuildingsTabShowsCardsAndRaisesSelection()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Texture2D texture = new Texture2D(8, 8);
            Sprite picture = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one / 2);
            try
            {
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 2400);
                var view = new WorkbenchHomeView((RectTransform)canvas.transform);
                view.BuildingIllustration = id => id == 2 ? picture : null;
                int selected = 0;
                view.BuildingSelected += id => selected = id;

                view.Render(HomeWith(new BuildingCardData(2, "<b>수덕사</b>", "고려", 2), new BuildingCardData(3, "경복궁", "조선", 1)));
                view.SelectTab(WorkbenchHomeView.ListTab.Buildings);

                Transform card = FindIn(canvas.transform, "Building_2");
                Assert.IsNotNull(card);
                Assert.IsNotNull(FindIn(canvas.transform, "Building_3"));
                TMP_Text name = FindIn(card, "BuildingName").GetComponent<TMP_Text>();
                Assert.AreEqual("<b>수덕사</b>", name.text);
                Assert.IsFalse(name.richText, "서버가 준 이름의 꺾쇠를 서식으로 읽지 않는다");
                Assert.IsNull(FindIn(card, "EraName"), "시안대로 띠에는 건물 이름만 쓴다(시대는 띠 색으로 보인다)");
                Assert.IsNull(FindIn(card, "Level"), "카드에는 레벨 칩을 그리지 않는다(강화 팝업의 별로 보인다)");
                Assert.AreEqual(picture, FindIn(card, "Illustration").GetComponent<Image>().sprite);
                Assert.IsNull(FindIn(FindIn(canvas.transform, "Building_3"), "Illustration"), "그림이 없으면 그림 자리를 만들지 않는다");

                // 건물 카드는 정령 카드 세 칸 너비(278 + 297.5 × 2)이고 한 줄에 한 장이라 다음 카드는 아래 줄에 온다.
                var first = (RectTransform)card;
                var second = (RectTransform)FindIn(canvas.transform, "Building_3");
                Assert.AreEqual(873, first.sizeDelta.x, .01f);
                Assert.AreEqual(first.anchoredPosition.x, second.anchoredPosition.x, .01f);
                Assert.AreEqual(370 + 25, first.anchoredPosition.y - second.anchoredPosition.y, .01f);

                card.GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(2, selected);
                Assert.IsNotNull(view.Scroll, "건물도 정령처럼 세로 스크롤 목록에 놓는다");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(picture);
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>건물이 없으면 얻는 법을, 목록을 모르면 불러오지 못했다고 알리는지 검사합니다.</summary>
        [Test]
        public void HomeView_BuildingsTabEmptyAndUnknown()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 2400);
                var view = new WorkbenchHomeView((RectTransform)canvas.transform);
                view.SelectTab(WorkbenchHomeView.ListTab.Buildings);

                view.Render(HomeWith());
                Assert.AreEqual(WorkbenchText.BuildingsEmpty, FindIn(canvas.transform, "Empty").GetComponent<TMP_Text>().text);

                view.Render(new WorkbenchHomeData(Array.Empty<SlotCardData>(), Array.Empty<SpiritCardData>(), true,
                    WorkbenchText.ChooseRelic, 0, 3));
                Assert.AreEqual(WorkbenchText.BuildingsUnknown, FindIn(canvas.transform, "Empty").GetComponent<TMP_Text>().text);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        // ---------- 강화 팝업 ----------

        private static BuildingLevelUpData PopupData(bool canLevelUp, int level = 1, int? nextCost = 50) =>
            new BuildingLevelUpData(2, "<b>수덕사</b>", "고려", level, 3, new[]
                {
                    new BuildingLevelRow(1, "위협 타일 손상도 33% → ", "25%", 0, true),
                    new BuildingLevelRow(2, "돋보기 사용 횟수 ", "+1회", 50, level >= 2),
                    new BuildingLevelRow(3, "선명 상태 유지 기간 ", "+1일", null, level >= 3)
                }, nextCost, canLevelUp, level < 3 ? level + 1 : (int?)null, canLevelUp ? null : WorkbenchText.NotEnoughJeongseong);

        /// <summary>연 줄은 체크, 잠긴 줄은 자물쇠를 줄 오른쪽 끝에 두고, 효과 문구는 예전처럼 팝업 가운데에 두는지 검사합니다.</summary>
        [Test]
        public void DetailView_LevelUpPopup_PutsTheLevelStateIconAtTheRightEnd()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                view.RenderBuilding(PopupData(false, level: 1));

                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                // 연 줄(레벨 1)은 체크, 잠긴 줄(레벨 2·3)은 자물쇠를 줄 오른쪽 끝의 같은 자리에 둔다
                for (int level = 1; level <= 3; level++)
                {
                    var row = (RectTransform)FindIn(popup, "Level_" + level);
                    var icon = (RectTransform)FindIn(row, level == 1 ? "Done" : "Lock");
                    Assert.IsNotNull(icon, $"레벨 {level} 줄의 상태 아이콘");
                    Assert.IsNull(FindIn(row, level == 1 ? "Lock" : "Done"), $"레벨 {level} 줄에는 다른 아이콘이 없다");
                    Assert.AreEqual(851 - 17, icon.anchoredPosition.x + icon.sizeDelta.x / 2, .01f, $"레벨 {level} 줄의 오른쪽 끝");
                    Assert.AreEqual(row.sizeDelta.y / 2, -icon.anchoredPosition.y + icon.sizeDelta.y / 2, .01f, $"레벨 {level} 줄의 세로 가운데");
                }

                TMP_Text effect = FindIn(FindIn(popup, "Level_1"), "Effect").GetComponent<TMP_Text>();
                RectTransform effectRect = effect.rectTransform;
                Assert.AreEqual(Jamkkaebi.Scripts.UI.Common.CommonPopup.Width / 2f - 51, effectRect.anchoredPosition.x + effectRect.sizeDelta.x / 2, .01f, "효과 문구는 팝업 가운데(예전 자리)");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
            }
        }

        /// <summary>레벨만큼 큰 별을 밝히고, 레벨 줄마다 별·효과·비용을 그리며, 올리지 않은 줄만 어둡게 잠그는지 검사합니다.</summary>
        [Test]
        public void DetailView_LevelUpPopup_DrawsLevelRows()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                view.RenderBuilding(PopupData(false, level: 2, nextCost: 100));

                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                Color bright = FindIn(popup, "Star_1").GetComponent<Image>().color;
                Assert.AreEqual(bright, FindIn(popup, "Star_2").GetComponent<Image>().color, "올린 레벨의 별은 밝다");
                Assert.AreNotEqual(bright, FindIn(popup, "Star_3").GetComponent<Image>().color, "아직 올리지 않은 레벨의 별은 어둡다");

                for (int level = 1; level <= 3; level++)
                {
                    Transform row = FindIn(popup, "Level_" + level);
                    Assert.IsNotNull(row);
                    Assert.AreEqual(level, row.Cast<Transform>().Count(child => child.name.StartsWith("Star_")), "레벨 수만큼 별을 그린다");
                    Assert.AreEqual(level == 3, FindIn(row, "Shade") != null, "올리지 않은 줄만 어둡게 덮는다");
                    Assert.AreEqual(level == 3, FindIn(row, "Lock") != null, "올리지 않은 줄만 자물쇠를 놓는다");
                }
                TMP_Text effect = FindIn(FindIn(popup, "Level_2"), "Effect").GetComponent<TMP_Text>();
                StringAssert.StartsWith("돋보기 사용 횟수 ", effect.text);
                StringAssert.Contains("+1회", effect.text);
                for (int level = 1; level <= 3; level++)
                    Assert.IsNull(FindIn(FindIn(popup, "Level_" + level), "Cost"), "줄에는 비용을 쓰지 않는다(해금 때 받는 정성으로 읽히지 않게)");

                Transform button = FindIn(popup, "LevelUp");
                Assert.AreEqual(WorkbenchText.LevelUpButton, FindIn(button, "Caption").GetComponent<TMP_Text>().text);
                Assert.AreEqual("100", FindIn(FindIn(button, "Cost"), "Amount").GetComponent<TMP_Text>().text, "버튼에 다음 레벨 비용");
                Assert.AreEqual("", FindIn(popup, "Status").GetComponent<TMP_Text>().text, "올릴 수 없는 이유를 글자로 남겨 두지 않는다");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
            }
        }

        /// <summary>최대 레벨이면 모든 줄이 열리고 버튼에 비용 칸이 없는지 검사합니다.</summary>
        [Test]
        public void DetailView_LevelUpPopup_MaxLevel()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                view.RenderBuilding(PopupData(false, level: 3, nextCost: null));

                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                Assert.IsNull(FindIn(popup, "Shade"), "최대 레벨이면 잠긴 줄이 없다");
                Assert.IsNull(FindIn(FindIn(popup, "LevelUp"), "Cost"), "다음 비용이 없으면 버튼에 비용 칸을 그리지 않는다");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
            }
        }

        /// <summary>
        /// 강화 팝업이 이름(서식 없이)·버튼을 그리고, 강화하기는 강화를, X는 뒤로를 알리며, 바깥은 아무것도 하지 않는지 검사합니다.
        /// 상태 줄은 ShowStatus가 쓴다.
        /// </summary>
        [Test]
        public void DetailView_LevelUpPopup()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                int levelUps = 0, backs = 0;
                view.LevelUpClicked += () => levelUps++;
                view.BackClicked += () => backs++;

                view.RenderBuilding(PopupData(true));

                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                Assert.IsNotNull(popup);
                TMP_Text name = FindIn(popup, "Building Name").GetComponent<TMP_Text>();
                Assert.AreEqual("<b>수덕사</b>", name.text);
                Assert.IsFalse(name.richText);
                Assert.AreEqual("", FindIn(popup, "Status").GetComponent<TMP_Text>().text, "올릴 수 있으면 안내가 없다");
                Assert.IsNull(FindIn(popup, "Building Picture"), "그림이 없으면 그림 자리를 만들지 않는다");

                FindIn(popup, "Dim").GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(0, backs, "바깥을 눌러도 닫지 않는다");

                Assert.IsTrue(view.Buttons["LevelUp"].interactable);
                view.Buttons["LevelUp"].onClick.Invoke();
                Assert.AreEqual(1, levelUps);

                view.ShowStatus(WorkbenchText.NotEnoughJeongseong);
                Assert.AreEqual(WorkbenchText.NotEnoughJeongseong, FindIn(popup, "Status").GetComponent<TMP_Text>().text);

                view.Buttons["BuildingClose"].onClick.Invoke();
                Assert.AreEqual(1, backs);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
            }
        }

        /// <summary>올릴 수 없으면 꺼진 버튼을 눌러도 강화하지 않고, 이유를 버튼 위에 띄웠다가 시간이 지나면 지우는지 검사합니다.</summary>
        [Test]
        public void DetailView_LevelUpDisabledShowsFloatingNotice()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                int levelUps = 0;
                view.LevelUpClicked += () => levelUps++;
                view.RenderBuilding(PopupData(false));
                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                Assert.IsNull(FindIn(popup, "BuildingNotice"), "누르기 전에는 안내가 없다");

                view.Buttons["LevelUp"].onClick.Invoke();

                Assert.AreEqual(0, levelUps, "올릴 수 없으면 강화를 알리지 않는다");
                Transform notice = FindIn(popup, "BuildingNotice");
                Assert.IsNotNull(notice, "꺼진 버튼을 누르면 안내가 뜬다");
                Assert.AreEqual(WorkbenchText.NotEnoughJeongseong, notice.GetComponentInChildren<TMP_Text>().text);
                Assert.AreEqual(WorkbenchText.NotEnoughJeongseong, view.Notice);

                view.Tick(DateTime.UtcNow, 0.6f);
                Assert.IsNotNull(FindIn(popup, "BuildingNotice"), "잠깐은 남아 있다");
                view.Tick(DateTime.UtcNow, 1f);
                Assert.IsNull(FindIn(popup, "BuildingNotice"), "시간이 지나면 사라진다");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
            }
        }

        /// <summary>강화 성공 연출: 새 별이 크고 투명하게 시작해 내려찍히고, 건물 그림이 부풀었다가 둘 다 원래 모습으로 끝나는지 검사합니다.</summary>
        [Test]
        public void DetailView_PlayLevelUpStampsStarAndPopsPicture()
        {
            var canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            Font font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            var texture = new Texture2D(4, 4);
            Sprite illustration = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(.5f, .5f));
            try
            {
                var view = new WorkbenchDetailView((RectTransform)canvas.transform, font);
                view.RenderBuilding(PopupData(true, level: 2), illustration);
                Transform popup = FindIn(canvas.transform, "BuildingPopup");
                Image star = FindIn(popup, "Star_2").GetComponent<Image>();
                Transform picture = FindIn(popup, "Building Picture");
                Vector3 starCenter = star.rectTransform.TransformPoint(star.rectTransform.rect.center);

                view.PlayLevelUp(2);

                Assert.IsTrue(view.LevelUpPlaying);
                Assert.Greater(star.rectTransform.localScale.x, 2f, "처음에는 크게 떠 있다");
                Assert.AreEqual(0f, star.color.a, 1e-4f, "처음에는 보이지 않는다");
                Assert.Less(Vector3.Distance(starCenter, star.rectTransform.position), 1e-3f, "가운데를 축으로 커지고 줄며 별 자리는 그대로다");
                Assert.IsNotNull(FindIn(popup, "Stamp Slot"), "찍히기 전에는 어두운 별 자리가 보인다");
                Assert.AreEqual(Vector3.one, picture.localScale, "찍히기 전에는 그림이 그대로다");

                view.Tick(DateTime.UtcNow, .1f + .25f + .1f); // 찍힌 뒤 0.1초
                Assert.AreEqual(1f, star.color.a, 1e-4f, "찍히면 다 보인다");
                Assert.Greater(picture.localScale.x, 1f, "찍히는 순간 그림이 부푼다");

                view.Tick(DateTime.UtcNow, 1f);
                Assert.IsFalse(view.LevelUpPlaying);
                Assert.AreEqual(Vector3.one, star.rectTransform.localScale);
                Assert.AreEqual(Vector3.one, picture.localScale);
                Assert.AreEqual(1f, star.color.a, 1e-4f);
                Assert.IsNull(FindIn(popup, "Stamp Slot"), "끝나면 어두운 별 자리를 지운다");

                Assert.DoesNotThrow(() => view.PlayLevelUp(9), "없는 레벨의 별은 무시한다");
                Assert.IsFalse(view.LevelUpPlaying);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                Object.DestroyImmediate(font);
                Object.DestroyImmediate(illustration);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
