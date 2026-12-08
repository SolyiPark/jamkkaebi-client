using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>백엔드 응답을 작업대 화면 값으로 바꾸는 규칙을 검사합니다.</summary>
    public sealed class WorkbenchViewDataBuilderTests
    {
        private static readonly DateTime LastPurifiedAt = new DateTime(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

        private WorkbenchViewDataBuilder _builder;

        [SetUp]
        public void SetUp()
        {
            _builder = new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);
        }

        private static WorkbenchSnapshot Snapshot(int capacity, WorkbenchSlot[] slots, params WorkbenchSpirit[] spirits) =>
            new WorkbenchSnapshot(capacity, slots, spirits, 9 - slots.Length - spirits.Length);

        private static PlayPlan FirstPlan(Phase from)
        {
            Phase[] remaining = new[] { Phase.Unseal, Phase.Recall, Phase.Guard }.Where(p => p >= from).ToArray();
            return new PlayPlan(EntryRoute.First, remaining, new[] { MinigameDifficulty.Normal }, null);
        }

        private static RelicDetail InProgressDetail(int relicId, Phase current) =>
            new RelicDetail(relicId, RelicStatus.InProgress, null, null, null, null, 0, FirstPlan(current));

        private static RelicDetail SpiritDetail(int relicId, string name, Clarity clarity, Phase[] remaining,
            MinigameDifficulty[] allowed, int careCount) =>
            new RelicDetail(relicId, RelicStatus.Completed, name, clarity, LastPurifiedAt,
                clarity == Clarity.Resealed ? (DateTime?)null
                : LastPurifiedAt + TimeSpan.FromDays(clarity == Clarity.Clear ? 7 : 14), careCount,
                new PlayPlan(EntryRoute.Care, remaining, allowed, clarity));

        // ---------- 생성자 ----------

        /// <summary>null 인자를 거부하는지 검사합니다.</summary>
        [Test]
        public void Constructor_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new WorkbenchViewDataBuilder(null, IntimacyPolicy.Default, RestorePolicy.Default));
            Assert.Throws<ArgumentNullException>(() =>
                new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, null, RestorePolicy.Default));
            Assert.Throws<ArgumentNullException>(() =>
                new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, null));
        }

        // ---------- 홈 ----------

        /// <summary>기억 회복 전 슬롯은 별칭, 뒤에는 "실제 이름의 도깨비"를 제목으로 쓰는지 검사합니다.</summary>
        [Test]
        public void Home_SlotTitleFollowsRevealLevel()
        {
            WorkbenchHomeData home = _builder.Home(Snapshot(3, new[]
            {
                new WorkbenchSlot(2, RevealLevel.Silhouette, Phase.Unseal),
                new WorkbenchSlot(5, RevealLevel.Form, Phase.Recall),
                new WorkbenchSlot(8, RevealLevel.Named, Phase.Guard)
            }));

            CollectionAssert.AreEqual(new[] { "백제, 향이 스민 산맥", "고려, 살결에 새긴 구름", "마패의 도깨비" },
                home.Slots.Select(s => s.Title));
            CollectionAssert.AreEqual(new[] { "삼국", "고려", "조선" }, home.Slots.Select(s => s.EraName));
            Assert.AreEqual(Phase.Recall, home.Slots[1].NextPhase);
        }

        /// <summary>빈칸이 있으면 등록 버튼을 보이고, 가득 차면 숨기며 안내 문구가 바뀌는지 검사합니다.</summary>
        [Test]
        public void Home_RegisterButtonAndGuide()
        {
            WorkbenchHomeData empty = _builder.Home(Snapshot(3, new WorkbenchSlot[0]));
            Assert.IsTrue(empty.CanRegister);
            Assert.AreEqual(WorkbenchText.RegisterNewRelic, empty.Guide);

            WorkbenchHomeData some = _builder.Home(Snapshot(3, new[] { new WorkbenchSlot(1, RevealLevel.Silhouette, Phase.Unseal) }));
            Assert.IsTrue(some.CanRegister);
            Assert.AreEqual(WorkbenchText.ChooseRelic, some.Guide);

            WorkbenchHomeData full = _builder.Home(Snapshot(1, new[] { new WorkbenchSlot(1, RevealLevel.Silhouette, Phase.Unseal) }));
            Assert.IsFalse(full.CanRegister);
            Assert.AreEqual(WorkbenchText.WorkbenchFull, full.Guide);
        }

        /// <summary>정령 카드는 응답의 정령 이름과 카탈로그의 실제 유물 이름을, 응답 순서대로 담는지 검사합니다.</summary>
        [Test]
        public void Home_SpiritCards()
        {
            WorkbenchHomeData home = _builder.Home(Snapshot(3, new WorkbenchSlot[0],
                new WorkbenchSpirit(9, "냥이", Clarity.Resealed, 2),
                new WorkbenchSpirit(2, "향산이", Clarity.Clear, 0)));

            CollectionAssert.AreEqual(new[] { 9, 2 }, home.Spirits.Select(s => s.RelicId));
            Assert.AreEqual("냥이", home.Spirits[0].SpiritName);
            Assert.AreEqual("묘작도", home.Spirits[0].RelicName);
            Assert.AreEqual("깜깜", home.Spirits[0].ClarityName);
        }

        /// <summary>정령 카드가 카드 띠 색을 고를 시대와 바탕 그림을 고를 봉인 매개체를 카탈로그에서 담는지 검사합니다.</summary>
        [Test]
        public void Home_SpiritCards_CarryEraAndSealMedium()
        {
            WorkbenchHomeData home = _builder.Home(Snapshot(3, new WorkbenchSlot[0],
                new WorkbenchSpirit(9, "냥이", Clarity.Clear, 0),
                new WorkbenchSpirit(5, "구름결", Clarity.Faded, 1),
                new WorkbenchSpirit(98, "새정령", Clarity.Clear, 0)));

            Assert.AreEqual("조선", home.Spirits[0].EraName);
            Assert.AreEqual(SealMedium.Soot, home.Spirits[0].SealMedium);
            Assert.AreEqual("고려", home.Spirits[1].EraName);
            Assert.AreEqual(SealMedium.Fog, home.Spirits[1].SealMedium);
            Assert.AreEqual(WorkbenchText.UnknownEra, home.Spirits[2].EraName, "모르는 유물은 시대 미상");
            Assert.IsNull(home.Spirits[2].SealMedium, "모르는 유물은 매개체를 정하지 않는다");
        }

        /// <summary>홈이 작업대 슬롯 수를 담아, 진행 중 유물이 없는 칸을 빈 슬롯으로 그릴 수 있는지 검사합니다.</summary>
        [Test]
        public void Home_CarriesCapacity()
        {
            WorkbenchHomeData home = _builder.Home(Snapshot(3, new[] { new WorkbenchSlot(2, RevealLevel.Silhouette, Phase.Unseal) }));

            Assert.AreEqual(3, home.Capacity);
            Assert.AreEqual(1, home.Slots.Count);
        }

        /// <summary>모르는 relicId는 예외 없이 "알 수 없는 유물"로 보여 주는지 검사합니다.</summary>
        [Test]
        public void Home_UnknownRelic_ShownAsUnknown()
        {
            WorkbenchHomeData home = _builder.Home(Snapshot(3,
                new[] { new WorkbenchSlot(99, RevealLevel.Named, Phase.Guard) },
                new WorkbenchSpirit(98, "새정령", Clarity.Clear, 0)));

            Assert.AreEqual(WorkbenchText.UnknownRelic, home.Slots[0].Title);
            Assert.AreEqual(WorkbenchText.UnknownEra, home.Slots[0].EraName);
            Assert.IsFalse(home.Slots[0].IsKnown);
            Assert.AreEqual("새정령", home.Spirits[0].SpiritName);
            Assert.AreEqual(WorkbenchText.UnknownRelic, home.Spirits[0].RelicName);
        }

        // ---------- 진행 표시 ----------

        /// <summary>최초 정화 진행 표시: 앞은 완료, 지금은 현재, 뒤는 잠김.</summary>
        [TestCase(Phase.Unseal, new[] { PhaseStepState.Current, PhaseStepState.Locked, PhaseStepState.Locked })]
        [TestCase(Phase.Recall, new[] { PhaseStepState.Done, PhaseStepState.Current, PhaseStepState.Locked })]
        [TestCase(Phase.Guard, new[] { PhaseStepState.Done, PhaseStepState.Done, PhaseStepState.Current })]
        public void FirstRouteSteps(Phase current, PhaseStepState[] expected)
        {
            IReadOnlyList<PhaseStep> steps = WorkbenchViewDataBuilder.FirstRouteSteps(current);

            CollectionAssert.AreEqual(expected, steps.Select(s => s.State));
            CollectionAssert.AreEqual(new[] { "봉인 해제", "기억 회복", "오염 관리" }, steps.Select(s => s.Name));
        }

        /// <summary>복구 진행 표시(재봉인 → 흐려짐 → 선명): 지금 선명도가 현재, 그보다 나쁜 칸은 완료, 좋은 칸은 잠김.</summary>
        [TestCase(Clarity.Resealed, new[] { PhaseStepState.Current, PhaseStepState.Locked, PhaseStepState.Locked })]
        [TestCase(Clarity.Faded, new[] { PhaseStepState.Done, PhaseStepState.Current, PhaseStepState.Locked })]
        [TestCase(Clarity.Clear, new[] { PhaseStepState.Done, PhaseStepState.Done, PhaseStepState.Current })]
        public void ClaritySteps(Clarity current, PhaseStepState[] expected)
        {
            IReadOnlyList<ClarityStep> steps = WorkbenchViewDataBuilder.ClaritySteps(current);

            CollectionAssert.AreEqual(expected, steps.Select(s => s.State));
            CollectionAssert.AreEqual(new[] { "깜깜", "흐릿", "반짝" }, steps.Select(s => s.Name));
        }

        /// <summary>난이도 카드의 "흐릿 → 반짝": 시간만 초기화하면 그대로, 한 단계 복구는 한 칸 위, 전체 복구는 반짝인지 검사합니다.</summary>
        [TestCase(Clarity.Clear, RestoreEffect.RefreshOnly, Clarity.Clear)]
        [TestCase(Clarity.Resealed, RestoreEffect.OneStep, Clarity.Faded)]
        [TestCase(Clarity.Faded, RestoreEffect.OneStep, Clarity.Clear)]
        [TestCase(Clarity.Resealed, RestoreEffect.Full, Clarity.Clear)]
        public void ClarityAfter(Clarity before, RestoreEffect effect, Clarity expected)
        {
            Assert.AreEqual(expected, WorkbenchViewDataBuilder.ClarityAfter(before, effect));
        }

        /// <summary>한 단계 위 선명도까지 남았다는 안내와 다음 변화 안내 문장을 검사합니다. 남은 날은 올림이고 하루가 안 남으면 "하루 안에"입니다.</summary>
        [Test]
        public void ClarityNotice_Texts()
        {
            DateTime now = LastPurifiedAt;

            Assert.AreEqual("7일 뒤 흐릿해져요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Clear, now + TimeSpan.FromDays(7), now));
            // 방금 흐려짐으로 오른 정령: 화면을 그릴 때는 몇 초가 지나 있어도 7일로 보인다.
            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 7일 뒤 깜깜해져요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Faded, now + TimeSpan.FromDays(7) - TimeSpan.FromSeconds(3), now));
            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 6일 뒤 깜깜해져요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Faded, now + TimeSpan.FromDays(6), now));
            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 2일 뒤 깜깜해져요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Faded, now + TimeSpan.FromDays(1.2), now));
            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 하루 안에 깜깜해져요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Faded, now + TimeSpan.FromHours(23), now));
            Assert.AreEqual("흐릿 상태까지 한 단계 남았어요",
                WorkbenchViewDataBuilder.ClarityNotice(Clarity.Resealed, null, now));
        }

        // ---------- 유물 상세 ----------

        /// <summary>진행 중 유물 상세: 공개 단계에 맞는 제목, 시대, 진행 표시, 안내 문구.</summary>
        [Test]
        public void RelicDetail_InProgress()
        {
            RelicDetailData data = _builder.RelicDetail(InProgressDetail(2, Phase.Recall));

            Assert.AreEqual(RevealLevel.Form, data.RevealLevel);
            Assert.AreEqual("백제, 향이 스민 산맥", data.Title);
            Assert.AreEqual("삼국", data.EraName);
            Assert.AreEqual("완료하면 도깨비의 색이 돌아와요", data.Notice);
            CollectionAssert.AreEqual(new[] { PhaseStepState.Done, PhaseStepState.Current, PhaseStepState.Locked },
                data.Steps.Select(s => s.State));
            Assert.AreEqual(WorkbenchText.PurifyButton, data.PurifyButton);
            Assert.AreEqual(DifficultyClearRewards.JeongseongOf(MinigameDifficulty.Normal), data.Jeongseong,
                "난이도가 하나뿐인 최초 정화는 그 난이도로 받는 정성을 버튼에 보인다");
        }

        /// <summary>기억 회복을 마치면 상세 제목(도깨비 이름 칸)이 "실제 이름의 도깨비"로 바뀌는지 검사합니다.</summary>
        [Test]
        public void RelicDetail_AfterRecall_ShowsRealName()
        {
            Assert.AreEqual("금동대향로의 도깨비", _builder.RelicDetail(InProgressDetail(2, Phase.Guard)).Title);
        }

        /// <summary>안내 문구는 이번 페이즈를 마치면 생기는 변화(모습 → 색 → 이름)인지 검사합니다.</summary>
        [Test]
        public void RelicDetail_NoticeIsPhaseReward()
        {
            Assert.AreEqual("완료하면 도깨비의 모습이 나타나요", _builder.RelicDetail(InProgressDetail(2, Phase.Unseal)).Notice);
            Assert.AreEqual("완료하면 도깨비의 색이 돌아와요", _builder.RelicDetail(InProgressDetail(2, Phase.Recall)).Notice);
            Assert.AreEqual("완료하면 도깨비가 완전히 깨어나요",
                _builder.RelicDetail(InProgressDetail(2, Phase.Guard)).Notice);
        }

        /// <summary>완료한 정령을 유물 상세로 만들려고 하면 거부하는지 검사합니다.</summary>
        [Test]
        public void RelicDetail_Completed_Throws()
        {
            RelicDetail spirit = SpiritDetail(2, "향산이", Clarity.Clear, new[] { Phase.Guard },
                new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 0);

            Assert.Throws<ArgumentException>(() => _builder.RelicDetail(spirit));
            Assert.Throws<ArgumentException>(() => _builder.SpiritDetail(InProgressDetail(2, Phase.Unseal), LastPurifiedAt));
        }

        // ---------- 정령 상세 ----------

        /// <summary>
        /// 흐려진 정령 상세: 이름, 실제 유물 이름, 시대, 선명도, 복구 진행, 경과일, 정화 버튼, 난이도 버튼 셋.
        /// 난이도 버튼은 늘 셋이고, 계획이 허용하지 않는 쉬움은 고를 수 없으며 그 이유를 가진다.
        /// </summary>
        [Test]
        public void SpiritDetail_Faded()
        {
            RelicDetail detail = SpiritDetail(8, "번개", Clarity.Faded, new[] { Phase.Recall },
                new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 4);

            SpiritDetailData data = _builder.SpiritDetail(detail, LastPurifiedAt + TimeSpan.FromDays(7.5));

            Assert.AreEqual("번개", data.SpiritName);
            Assert.AreEqual("마패", data.RelicName);
            Assert.AreEqual("조선", data.EraName);
            Assert.AreEqual("흐릿", data.ClarityName);
            CollectionAssert.AreEqual(new[] { PhaseStepState.Done, PhaseStepState.Current, PhaseStepState.Locked },
                data.ClaritySteps.Select(s => s.State));
            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 7일 뒤 깜깜해져요", data.ClarityNotice);
            Assert.AreEqual("유물 정화하기", data.PurifyButton);
            Assert.AreEqual(detail.ClarityChangesAt, data.ClarityChangesAt);
            Assert.IsTrue(data.DifficultySelectable);
            CollectionAssert.AreEqual(new[] { "쉬움", "보통", "어려움" }, data.Difficulties.Select(d => d.Name));
            CollectionAssert.AreEqual(new[] { "흐릿해질 때까지 시간 초기화", "한 단계 복구", "전체 복구" },
                data.Difficulties.Select(d => d.EffectText));
            CollectionAssert.AreEqual(new[] { false, true, true }, data.Difficulties.Select(d => d.Enabled));
            Assert.AreEqual("복구 중에는 쉬움을 고를 수 없어요", data.Difficulties[0].DisabledReason);
            Assert.IsNull(data.Difficulties[1].DisabledReason);
            CollectionAssert.AreEqual(new int?[] { 2, 5, 8 }, data.Difficulties.Select(d => d.Jeongseong),
                "고를 수 없는 난이도도 받는 정성을 가진다");
        }

        /// <summary>
        /// 재봉인에서 흐려짐으로 막 오른 정령: 마지막 정화(오늘)와 다음 변화 시각(7일 뒤)이 따로 오고,
        /// 빌더가 다음 변화 시각으로 안내를 만드는지 검사합니다(마지막 정화 + 14일로 계산하면 "14일 뒤"가 된다).
        /// </summary>
        [Test]
        public void SpiritDetail_SteppedToFaded_UsesClarityChangesAt()
        {
            DateTime now = LastPurifiedAt;
            RelicDetail detail = new RelicDetail(8, RelicStatus.Completed, "번개", Clarity.Faded, now,
                now + TimeSpan.FromDays(7), 1,
                new PlayPlan(EntryRoute.Care, new[] { Phase.Recall }, new[] { MinigameDifficulty.Normal }, Clarity.Faded));

            SpiritDetailData data = _builder.SpiritDetail(detail, now);

            Assert.AreEqual("반짝 상태까지 한 단계 남았어요 · 7일 뒤 깜깜해져요", data.ClarityNotice);
        }

        /// <summary>친밀도는 돌봄 횟수로 계산하는지 검사합니다(기본 정책: 3회에 Lv.2).</summary>
        [Test]
        public void SpiritDetail_IntimacyFromCareCount()
        {
            RelicDetail detail = SpiritDetail(2, "향산이", Clarity.Clear, new[] { Phase.Guard },
                new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 4);

            IntimacyGauge gauge = _builder.SpiritDetail(detail, LastPurifiedAt).Intimacy;

            Assert.AreEqual(IntimacyPolicy.Default.GaugeOf(4).Level, gauge.Level);
            Assert.AreEqual(2, gauge.Level);
        }

        /// <summary>
        /// 남은 시간은 하루 이상이면 "N일 HH:MM", 하루 안이면 "HH:MM:SS"이고, 초는 올림이며 지난 시각은 0인지 검사합니다.
        /// </summary>
        [Test]
        public void Countdown_Formats()
        {
            Assert.AreEqual("2일 03:04", WorkbenchText.Countdown(new TimeSpan(2, 3, 4, 5)));
            Assert.AreEqual("1일 00:00", WorkbenchText.Countdown(TimeSpan.FromDays(1)));
            Assert.AreEqual("23:59:59", WorkbenchText.Countdown(TimeSpan.FromDays(1) - TimeSpan.FromSeconds(1)));
            Assert.AreEqual("00:00:01", WorkbenchText.Countdown(TimeSpan.FromMilliseconds(200)), "초는 올림");
            Assert.AreEqual("00:00:00", WorkbenchText.Countdown(TimeSpan.Zero));
            Assert.AreEqual("00:00:00", WorkbenchText.Countdown(TimeSpan.FromMinutes(-3)), "지난 시각");
            Assert.AreEqual("깜깜 상태까지 00:10:00", WorkbenchText.ClarityCountdown(Clarity.Resealed, TimeSpan.FromMinutes(10)));
        }

        /// <summary>선명하면 세 난이도를 모두 고를 수 있고, 재봉인이면 남은 시간이 없는지 검사합니다.</summary>
        [Test]
        public void SpiritDetail_ClearEnablesAll_ResealedHasNoCountdown()
        {
            SpiritDetailData clear = _builder.SpiritDetail(SpiritDetail(2, "향산이", Clarity.Clear, new[] { Phase.Guard },
                new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 0), LastPurifiedAt);
            Assert.IsTrue(clear.Difficulties.All(d => d.Enabled));
            Assert.IsNotNull(clear.ClarityChangesAt);

            SpiritDetailData resealed = _builder.SpiritDetail(SpiritDetail(2, "향산이", Clarity.Resealed,
                new[] { Phase.Unseal, Phase.Recall }, new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 0),
                LastPurifiedAt);
            Assert.IsNull(resealed.ClarityChangesAt);
        }

        /// <summary>모르는 정령도 응답의 이름은 그대로 쓰고 유물 이름·시대만 대체하는지 검사합니다.</summary>
        [Test]
        public void SpiritDetail_UnknownRelic()
        {
            RelicDetail detail = SpiritDetail(99, "새정령", Clarity.Resealed, new[] { Phase.Unseal, Phase.Recall },
                new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard }, 0);

            SpiritDetailData data = _builder.SpiritDetail(detail, LastPurifiedAt + TimeSpan.FromDays(20));

            Assert.AreEqual("새정령", data.SpiritName);
            Assert.AreEqual(WorkbenchText.UnknownRelic, data.RelicName);
            Assert.AreEqual(WorkbenchText.UnknownEra, data.EraName);
            Assert.AreEqual("유물 정화하기", data.PurifyButton);
        }

        // ---------- 정산 결과 ----------

        private static PlayPlan Plan(Phase from) => FirstPlan(from);

        /// <summary>봉인 해제 성공: 형태 공개와 다음 단계를 알리고, 확인하면 상세로 돌아가는지(Finished 아님) 검사합니다.</summary>
        [Test]
        public void Settlement_FirstSuccess()
        {
            SettlementData data = _builder.Settlement(2,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false, RevealLevel.Form));

            Assert.IsTrue(data.Succeeded);
            Assert.AreEqual("정화 성공", data.Title);
            CollectionAssert.AreEqual(new[] { "유물의 형태가 드러났어요.", "다음 단계 · 기억 회복" }, data.Lines);
            Assert.IsFalse(data.Finished);
        }

        /// <summary>서버가 알려 준 정성을 다음 행동 줄 뒤에 적는지, 모르면 적지 않는지, 완벽 정화는 적지 않는지(결과 창이 알린다) 검사합니다.</summary>
        [Test]
        public void Settlement_ListsTheRewardWhenKnown()
        {
            SettlementData Of(SettlementReward reward) => _builder.Settlement(2,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false, RevealLevel.Form, null, reward));

            CollectionAssert.AreEqual(new[] { "유물의 형태가 드러났어요.", "다음 단계 · 기억 회복" }, Of(null).Lines, "모르면 적지 않는다");
            CollectionAssert.AreEqual(new[] { "유물의 형태가 드러났어요.", "다음 단계 · 기억 회복", "정성 +36" },
                Of(new SettlementReward(36, false)).Lines);
            CollectionAssert.AreEqual(new[] { "유물의 형태가 드러났어요.", "다음 단계 · 기억 회복", "정성 +54" },
                Of(new SettlementReward(54, true)).Lines, "완벽 정화는 적지 않는다");
        }

        /// <summary>실패한 판은 얻은 정성이 0이라 보상 줄이 없는지 검사합니다.</summary>
        [Test]
        public void Settlement_FailureWithNoReward_AddsNoRewardLine()
        {
            SettlementData data = _builder.Settlement(2, new SettlementResult(PlayResult.Failure, NextAction.Retry,
                Plan(Phase.Unseal), false, null, null, new SettlementReward(0, false)));

            Assert.AreEqual(1, data.Lines.Count);
            StringAssert.StartsWith("다시 도전하세요", data.Lines[0]);
        }

        /// <summary>기억 회복 성공: 실제 이름을 공개하는지 검사합니다.</summary>
        [Test]
        public void Settlement_RecallReveal()
        {
            SettlementData data = _builder.Settlement(2,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Guard), false, RevealLevel.Named));

            Assert.AreEqual("정체가 드러났어요 · 금동대향로", data.Lines[0]);
        }

        /// <summary>
        /// 성공 화면은 최초 정화면 오른 공개 단계, 관리 플레이면 오른 선명도로 바뀌고, 모습이 그대로면 같은 모습이며,
        /// 실패면 만들지 않는지(결과 패널) 검사합니다.
        /// </summary>
        [Test]
        public void SuccessShow_LooksBeforeAndAfter()
        {
            SuccessShowData unseal = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Silhouette,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false, RevealLevel.Form));
            Assert.AreEqual(2, unseal.RelicId);
            Assert.AreEqual(DokkaebiLook.Silhouette, unseal.Before);
            Assert.AreEqual(DokkaebiLook.Form, unseal.After);
            Assert.AreEqual("도깨비의 모습이 나타났어요", unseal.Line);

            SuccessShowData recall = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Form,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Guard), false, RevealLevel.Named));
            Assert.AreEqual(DokkaebiLook.Color, recall.After);
            Assert.AreEqual("도깨비의 색이 돌아왔어요", recall.Line);

            SuccessShowData guard = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Color,
                new SettlementResult(PlayResult.Success, NextAction.Done, null, true, null));
            Assert.AreEqual(DokkaebiLook.Color, guard.Before, "오염 관리 완료는 모습이 그대로");
            Assert.AreEqual(DokkaebiLook.Color, guard.After);
            Assert.AreEqual("도깨비가 완전히 깨어났어요!\n이제 도깨비를 전시관에 놓을 수 있어요", guard.Line, "두 줄로 쓴다");

            PlayPlan next = new PlayPlan(EntryRoute.Care, new[] { Phase.Recall },
                new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard }, Clarity.Faded);
            SuccessShowData care = WorkbenchViewDataBuilder.SuccessShow(8, EntryRoute.Care, DokkaebiLook.Resealed,
                new SettlementResult(PlayResult.Success, NextAction.ContinueRestore, next, false, null, Clarity.Faded));
            Assert.AreEqual(DokkaebiLook.Resealed, care.Before);
            Assert.AreEqual(DokkaebiLook.Faded, care.After);
            Assert.AreEqual("도깨비의 색이 돌아왔어요", care.Line);

            SuccessShowData unknown = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false, RevealLevel.Form));
            Assert.AreEqual(DokkaebiLook.Form, unknown.Before, "이전 모습을 모르면 성공 후 모습에서 시작");

            Assert.IsNull(WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Silhouette,
                new SettlementResult(PlayResult.Failure, NextAction.Retry, Plan(Phase.Unseal), false, null)));
        }

        /// <summary>
        /// 성공 화면의 가진 정성: 판을 시작할 때의 값과 얻은 정성을 알면 그 값에서 얻은 만큼 세어 올리고,
        /// 둘 중 하나라도 모르면 그리지 않는지, 떠오르는 "+N"은 얻은 양만으로 정하는지 검사합니다.
        /// </summary>
        [Test]
        public void SuccessShow_JeongseongRange()
        {
            SettlementResult rewarded = new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false,
                RevealLevel.Form, reward: new SettlementReward(36, false));
            SettlementResult unknownReward = new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall),
                false, RevealLevel.Form);

            Assert.AreEqual((120, 156), WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null, rewarded, 120).Jeongseong);
            Assert.IsNull(WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null, rewarded).Jeongseong, "시작 값을 모르면 없다");
            Assert.IsNull(WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null, unknownReward, 120).Jeongseong,
                "얻은 양을 모르면 없다");
            // 떠오르는 "+N"은 시작 값을 몰라도 얻은 양만 알면 보인다.
            Assert.AreEqual(36, WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null, rewarded).Gained);
            Assert.AreEqual(0, WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, null, unknownReward, 120).Gained);
        }

        /// <summary>
        /// 도장 연출의 매듭 줄: 최초 정화는 플레이한 페이즈 전·후 두 줄(오염 관리를 마치면 모두 끝남),
        /// 관리는 플레이 전 선명도부터 오른 선명도까지 한 단계씩이고, 오르지 않으면 줄이 없는지 검사합니다.
        /// </summary>
        [Test]
        public void SuccessShow_KnotStates()
        {
            SuccessShowData unseal = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Silhouette,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase, Plan(Phase.Recall), false, RevealLevel.Form));
            Assert.AreEqual(2, unseal.KnotStates.Count);
            Assert.AreEqual("Unseal", unseal.KnotStates[0][0].Id);
            Assert.AreEqual("봉인 해제", unseal.KnotStates[0][0].Name);
            Assert.AreEqual(PhaseStepState.Current, unseal.KnotStates[0][0].State);
            Assert.AreEqual(PhaseStepState.Done, unseal.KnotStates[1][0].State);
            Assert.AreEqual(PhaseStepState.Current, unseal.KnotStates[1][1].State);

            SuccessShowData guard = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Color,
                new SettlementResult(PlayResult.Success, NextAction.Done, null, true, null));
            Assert.AreEqual(2, guard.KnotStates.Count);
            Assert.AreEqual(PhaseStepState.Current, guard.KnotStates[0][2].State);
            Assert.IsTrue(guard.KnotStates[1].All(step => step.State == PhaseStepState.Done), "오염 관리를 마치면 모두 끝남");

            SuccessShowData oneStep = WorkbenchViewDataBuilder.SuccessShow(8, EntryRoute.Care, DokkaebiLook.Resealed,
                new SettlementResult(PlayResult.Success, NextAction.ContinueRestore,
                    new PlayPlan(EntryRoute.Care, new[] { Phase.Recall }, new[] { MinigameDifficulty.Normal }, Clarity.Faded),
                    false, null, Clarity.Faded));
            Assert.AreEqual(2, oneStep.KnotStates.Count);
            Assert.AreEqual("Resealed", oneStep.KnotStates[0][0].Id);
            Assert.AreEqual(PhaseStepState.Current, oneStep.KnotStates[0][0].State);
            Assert.AreEqual(PhaseStepState.Current, oneStep.KnotStates[1][1].State);

            SuccessShowData full = WorkbenchViewDataBuilder.SuccessShow(8, EntryRoute.Care, DokkaebiLook.Resealed,
                new SettlementResult(PlayResult.Success, NextAction.Done, null, false, null, Clarity.Clear));
            Assert.AreEqual(3, full.KnotStates.Count, "전체 복구는 두 번 찍는다");
            Assert.AreEqual(PhaseStepState.Current, full.KnotStates[2][2].State);

            SuccessShowData refresh = WorkbenchViewDataBuilder.SuccessShow(8, EntryRoute.Care, DokkaebiLook.Color,
                new SettlementResult(PlayResult.Success, NextAction.Done, null, false, null, Clarity.Clear));
            Assert.AreEqual(0, refresh.KnotStates.Count, "선명도가 오르지 않으면 찍지 않는다");
        }

        /// <summary>복구 한 단계를 깨면 오른 선명도와 남은 복구를 알리는지 검사합니다.</summary>
        [Test]
        public void Settlement_ContinueRestore()
        {
            PlayPlan next = new PlayPlan(EntryRoute.Care, new[] { Phase.Recall },
                new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard }, Clarity.Faded);

            SettlementData data = _builder.Settlement(8,
                new SettlementResult(PlayResult.Success, NextAction.ContinueRestore, next, false, null));

            CollectionAssert.AreEqual(new[] { "흐릿 상태까지 회복했어요.", "남은 복구 · 기억 회복" }, data.Lines);
            Assert.IsFalse(data.Finished);
        }

        /// <summary>오염 관리까지 마치면 정령이 깨어났다고 알리고 홈으로 가는지(Finished) 검사합니다.</summary>
        [Test]
        public void Settlement_CompletedNow()
        {
            SettlementData data = _builder.Settlement(2,
                new SettlementResult(PlayResult.Success, NextAction.Done, null, true, null));

            Assert.IsTrue(data.Finished);
            CollectionAssert.Contains(data.Lines, "최초 정화를 모두 마쳤어요. 정령이 깨어났어요!");
            // 이름은 기억 회복에서 이미 공개됐다. 완료 화면에서 정체 공개 문장을 다시 보이지 않는다.
            Assert.IsFalse(data.Lines.Any(line => line.StartsWith("정체가 드러났어요")));
        }

        /// <summary>실패는 다시 도전할 페이즈를 알리는지 검사합니다.</summary>
        [Test]
        public void Settlement_Failure()
        {
            SettlementData data = _builder.Settlement(2,
                new SettlementResult(PlayResult.Failure, NextAction.Retry, Plan(Phase.Unseal), false, null));

            Assert.IsFalse(data.Succeeded);
            Assert.AreEqual("정화 실패", data.Title);
            CollectionAssert.AreEqual(new[] { "다시 도전하세요 · 봉인 해제" }, data.Lines);
            Assert.IsFalse(data.Finished);
        }

        // ---------- 서버 시드 ----------

        /// <summary>서버 시드와 같은 유물 9종이 relicId 1~9로 들어 있는지 검사합니다.</summary>
        [Test]
        public void Seed_HasServerRelics()
        {
            WorkbenchRelicSeed seed = WorkbenchRelicSeed.Instance;

            Assert.AreEqual(9, seed.Count);
            for (int id = 1; id <= 9; id++) Assert.IsTrue(seed.TryFind(id, out _), $"relicId {id}");
            Assert.IsFalse(seed.TryFind(10, out WorkbenchRelicInfo missing));
            Assert.IsNull(missing);

            Assert.IsTrue(seed.TryFind(2, out WorkbenchRelicInfo incense));
            Assert.AreEqual("금동대향로", incense.RealName);
            Assert.AreEqual("향산이", incense.DefaultSpiritName);
            Assert.IsTrue(seed.TryFind(7, out WorkbenchRelicInfo pin));
            Assert.AreEqual("봉 뒤꽂이", pin.RealName);
        }
    }
}
