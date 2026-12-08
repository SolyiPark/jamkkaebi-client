using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// NPC 대사 생성기를 게임 상태와 잇는 부분을 확인한다: 생성기에 넘기는 입력값, 이야기 유무 판정, 몸짓 대응,
    /// 그리고 요청마다 마무리를 한 번만 하는지(띄움, 화면이 버림, 취소, 새 요청에 밀림).
    /// 패키지에 들어 있는 실제 대사 자료와 규칙 기반 생성기로 돌린다. 모델은 쓰지 않는다.
    /// </summary>
    public class NpcDialogueServiceTests
    {
        // 자료가 있는 정령과 없는 정령. 패키지 자료가 바뀌면 SetUp의 전제 검사가 먼저 알려 준다.
        private const int StoryRelic = 2;
        private const int PlainRelic = 99; // 패키지 자료에 없는 번호(npc-v0.4.0부터 1~9 모두 자료가 있다)

        private DateTime _device;
        private TimeSpan _uptime;
        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private NpcDialogueService _service;
        private NpcSpiritDialogueSource _source;

        [SetUp]
        public void SetUp()
        {
            _device = new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc);
            _uptime = TimeSpan.Zero;
            _clock = new GameClock(() => _device, () => _uptime);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            Assume.That(_personas, Is.Not.Null, "패키지의 페르소나 자료");
            Assume.That(_lines, Is.Not.Null, "패키지의 기본 대사 자료");
            Assume.That(_actions, Is.Not.Null, "패키지의 행동 자료");
            Assume.That(_lines.Find(StoryRelic).stories, Has.Count.EqualTo(3), "정령 2에는 고정 이야기 3개가 있다");
            Assume.That(_lines.Find(PlainRelic), Is.SameAs(_lines.fallback), "자료에 없는 번호는 공용 대사를 쓴다");

            _service = new NpcDialogueService(_personas, _lines, _actions, _clock);
            _source = new NpcSpiritDialogueSource(_service);
        }

        private static SpiritDialogueState Clear(DateTime lastPurifiedAt, int careCount = 0) =>
            new SpiritDialogueState(Clarity.Clear, lastPurifiedAt, careCount);

        /// <summary>요청을 보내고 코루틴을 끝까지 돌린 뒤 화면이 받은 대사를 돌려준다. 받지 못했으면 null.</summary>
        private SpiritDialogueLine Ask(int relicId, SpiritDialogueInput input, bool show = true, SpiritDialogueState state = null)
        {
            SpiritDialogueLine received = null;
            IEnumerator routine = _source.Request(relicId, input, state ?? SpiritDialogueState.Unknown,
                line => { received = line; return show; });
            Assert.That(routine.MoveNext(), Is.False, "규칙 기반 기본 대사는 프레임을 넘기지 않고 그 자리에서 온다");
            return received;
        }

        // ---------- 생성기에 넘기는 입력값 ----------

        [Test]
        public void InputCarriesKoreanDateTimeAndTheStateTheScreenKnows()
        {
            // 한국 시간 30일 0시 30분에 정화했다. UTC로는 29일이다.
            var purifiedAt = new DateTime(2026, 11, 29, 15, 30, 0, DateTimeKind.Utc);
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 34, 10), "달토끼");

            NpcContextInput input = _service.InputFor(StoryRelic, SpiritDialogueInput.AskStatus,
                new SpiritDialogueState(Clarity.Faded, purifiedAt, 12));

            Assert.That(input.RelicId, Is.EqualTo(StoryRelic));
            Assert.That(input.Mode, Is.EqualTo(InteractionMode.Owner));
            Assert.That(input.Input, Is.EqualTo(NpcInputs.AskStatus));
            Assert.That(input.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(input.Now, Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10)), "한국 시간 그대로 넘긴다");
            Assert.That(input.Clarity, Is.EqualTo("FADED"));
            Assert.That(input.LastPurifiedAt, Is.EqualTo(new DateTime(2026, 11, 30, 0, 30, 0)),
                "한국 시간으로 되돌려 넘긴다. UTC 그대로면 하루 앞선 날로 세어진다");
            Assert.That((input.Today - input.LastPurifiedAt.Value.Date).Days, Is.Zero, "오늘 정화한 것으로 세어진다");
            Assert.That(input.CareCount, Is.EqualTo(12));
            Assert.That(input.Nickname, Is.EqualTo("달토끼"));
            Assert.That(input.Memory, Is.Empty);
            Assert.That(input.ClarityAfterCare, Is.Null, "감사 입력이 아니면 넘기지 않는다");
            Assert.That(input.AwakeningStage, Is.Null);
            Assert.That(input.RealStory, Is.Null);
        }

        [Test]
        public void InputBeforeServerTimeUsesTheDeviceClockInKoreanTime()
        {
            NpcContextInput input = _service.InputFor(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown);

            Assert.That(input.Today, Is.EqualTo(new DateTime(2026, 11, 29)), "오늘은 비우지 않는다");
            Assert.That(input.Now, Is.EqualTo(new DateTime(2026, 11, 29, 12, 0, 0)));
            Assert.That(input.Nickname, Is.Null, "닉네임이 없으면 패키지가 '발굴자'로 부른다");
        }

        [Test]
        public void UnknownStateLeavesTheValuesEmptyInsteadOfMockOnes()
        {
            NpcContextInput input = _service.InputFor(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown);

            Assert.That(input.Clarity, Is.Null);
            Assert.That(input.LastPurifiedAt, Is.Null);
            Assert.That(input.CareCount, Is.Null);
        }

        [Test]
        public void NamesFollowThePackageContract()
        {
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.Tap), Is.EqualTo("tap"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.AskStatus), Is.EqualTo("ask_status"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.Care), Is.EqualTo("care"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.ListenStory), Is.EqualTo("listen_story"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.Awaken), Is.EqualTo("awaken"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.Name), Is.EqualTo("name"));
            Assert.That(NpcDialogueService.InputName(SpiritDialogueInput.Visit), Is.EqualTo("visit"));
            Assert.That(NpcDialogueService.ClarityName(Clarity.Clear), Is.EqualTo("CLEAR"));
            Assert.That(NpcDialogueService.ClarityName(Clarity.Faded), Is.EqualTo("FADED"));
            Assert.That(NpcDialogueService.ClarityName(Clarity.Resealed), Is.EqualTo("RESEALED"));
            Assert.Throws<ArgumentException>(() => NpcDialogueService.InputName((SpiritDialogueInput)99));
            Assert.Throws<ArgumentException>(() => NpcDialogueService.ClarityName((Clarity)99));
        }

        // ---------- 이야기 유무와 몸짓 ----------

        [Test]
        public void StoriesAreOfferedOnlyWhereThePackageDataHasThem()
        {
            foreach (SpiritLines spirit in _lines.spirits)
                Assert.That(_source.HasStories(spirit.relicId), Is.EqualTo(spirit.stories.Count > 0), $"정령 {spirit.relicId}");
            Assert.That(_source.HasStories(StoryRelic), Is.True);
            Assert.That(_source.HasStories(PlainRelic), Is.False, "자료 없는 정령은 공용 대사를 쓰고 이야기가 없다");
            Assert.That(_source.HasStories(999), Is.False);
        }

        [Test]
        public void StoriesAppearWithoutCodeChangesWhenDataIsAdded()
        {
            NpcDialogueService service = WithAddedSpirit(personaStories: 3, storyLines: 3);

            Assert.That(service.HasStories(PlainRelic), Is.True);
        }

        /// <summary>자료 없는 정령에 페르소나의 이야기와 기본 대사의 이야기 대사를 주어진 수만큼 더한 서비스.</summary>
        private NpcDialogueService WithAddedSpirit(int personaStories, int storyLines)
        {
            var personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            var lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            if (personaStories > 0)
            {
                var persona = new Persona { relicId = PlainRelic, name = "새 정령" };
                for (int i = 0; i < personaStories; i++)
                    persona.stories.Add(new StoryPiece { topic = "주제 " + i, fact = "사실 " + i });
                personas.personas.Add(persona);
            }
            if (storyLines > 0)
            {
                var spirit = new SpiritLines { relicId = PlainRelic, name = "새 정령" };
                for (int i = 0; i < storyLines; i++) spirit.stories.Add("이야기 " + i);
                lines.spirits.Add(spirit);
            }
            return new NpcDialogueService(personas, lines, _actions, _clock);
        }

        [Test]
        public void StoriesAreNotOfferedUnlessTheyCanBeReservedAndReturned()
        {
            // 이야기 대사만 있고 페르소나의 이야기가 없으면, 생성기가 되돌릴 수 없게 순서를 넘겨 버린 이야기를 건너뛴다.
            Assert.That(WithAddedSpirit(personaStories: 0, storyLines: 3).HasStories(PlainRelic), Is.False);
            // 페르소나의 이야기만 있으면 띄울 이야기 대사가 없다.
            Assert.That(WithAddedSpirit(personaStories: 3, storyLines: 0).HasStories(PlainRelic), Is.False);
            // 고른 번호에 이야기 대사가 없는 경우가 생긴다.
            Assert.That(WithAddedSpirit(personaStories: 3, storyLines: 2).HasStories(PlainRelic), Is.False);
            Assert.That(WithAddedSpirit(personaStories: 2, storyLines: 3).HasStories(PlainRelic), Is.True);
        }

        [Test]
        public void EveryOfferedSpiritGetsADroppedStoryBack()
        {
            // 패키지 자료에서 이야기를 내놓는 정령 모두와, 자료를 새로 더한 정령.
            var cases = new List<(NpcDialogueService service, int relicId, int count)>();
            foreach (SpiritLines spirit in _lines.spirits)
                if (_service.HasStories(spirit.relicId)) cases.Add((_service, spirit.relicId, spirit.stories.Count));
            cases.Add((WithAddedSpirit(personaStories: 3, storyLines: 3), PlainRelic, 3));
            Assume.That(cases, Has.Count.GreaterThan(1));

            foreach ((NpcDialogueService service, int relicId, int count) in cases)
            {
                var source = new NpcSpiritDialogueSource(service);
                string Listen(bool show)
                {
                    string text = null;
                    source.Request(relicId, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                        line => { text = line.Text; return show; }).MoveNext();
                    return text;
                }

                var told = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    string dropped = Listen(show: false);
                    string shown = Listen(show: true);
                    Assert.That(shown, Is.EqualTo(dropped), $"정령 {relicId}: 버려진 이야기는 다음에 다시 나온다");
                    told.Add(shown);
                }
                Assert.That(told, Is.Unique, $"정령 {relicId}: 버려진 이야기 때문에 건너뛰거나 되풀이하지 않는다");
            }
        }

        [Test]
        public void ActionsMapToTheAnimationsInThePackageData()
        {
            foreach (ActionDefinition action in _actions.actions)
            {
                SpiritDialogueAction expected = action.animation == "Positive" ? SpiritDialogueAction.Positive
                    : action.animation == "Struggle" ? SpiritDialogueAction.Struggle
                    : SpiritDialogueAction.Idle;
                Assert.That(_service.ActionOf(action.id), Is.EqualTo(expected), action.id);
            }
            Assert.That(_service.ActionOf(NpcActions.ThankJoyful), Is.EqualTo(SpiritDialogueAction.Positive));
            Assert.That(_service.ActionOf(NpcActions.WanderGreet), Is.EqualTo(SpiritDialogueAction.Idle),
                "걷기는 상세 화면에서 서 있는 것으로 다룬다");
            Assert.That(_service.ActionOf("없는 행동"), Is.EqualTo(SpiritDialogueAction.Idle));
            Assert.That(_service.ActionOf(null), Is.EqualTo(SpiritDialogueAction.Idle));
        }

        // ---------- 대사 ----------

        [TestCase(SpiritDialogueInput.Tap)]
        [TestCase(SpiritDialogueInput.AskStatus)]
        [TestCase(SpiritDialogueInput.ListenStory)]
        public void SpiritWithDataAnswersEveryChoiceWithALine(SpiritDialogueInput input)
        {
            SpiritDialogueLine line = Ask(StoryRelic, input,
                state: Clear(new DateTime(2026, 11, 20, 3, 0, 0, DateTimeKind.Utc)));

            Assert.That(line, Is.Not.Null);
            Assert.That(line.IsSilent, Is.False);
            Assert.That(line.Action, Is.EqualTo(SpiritDialogueAction.Idle));
        }

        [TestCase(SpiritDialogueInput.Tap)]
        [TestCase(SpiritDialogueInput.AskStatus)]
        public void SpiritWithoutDataAnswersWithTheSharedDefaultLines(SpiritDialogueInput input)
        {
            SpiritDialogueLine line = Ask(PlainRelic, input);

            Assert.That(line, Is.Not.Null);
            Assert.That(line.IsSilent, Is.False, "자료가 없어도 실패하지 않고 공용 기본 대사로 답한다");
        }

        [Test]
        public void FailedDetailStillGetsAGreetingAndAnAnswer()
        {
            // 유물 상세 조회가 실패하면 선명도·정화 시각·관리 횟수를 모른 채 요청한다.
            Assert.That(Ask(StoryRelic, SpiritDialogueInput.Tap).IsSilent, Is.False);
            Assert.That(Ask(StoryRelic, SpiritDialogueInput.AskStatus).IsSilent, Is.False);
        }

        [Test]
        public void ResealedSpiritAsksToBeCared()
        {
            SpiritDialogueLine line = Ask(StoryRelic, SpiritDialogueInput.AskStatus,
                state: new SpiritDialogueState(Clarity.Resealed, new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), 0));

            List<string> pool = _lines.Find(StoryRelic).FindLines(NpcActions.AnswerStatus, "faded");
            Assume.That(pool, Is.Not.Null.And.Not.Empty, "흐려짐·재봉인 안부 대사 묶음");
            Assert.That(pool, Does.Contain(line.Text), "선명도를 넘겨야 닦아 달라는 부탁이 나온다");
            Assert.That(line.AsksForCare, Is.True, "패키지가 정화 부탁이라고 알린 대사는 시무룩한 동작으로 나간다");
        }

        // 정화 부탁인지는 패키지의 값(ReactionResult.AsksCare)을 그대로 따른다: 안부 답하기이고 흐려짐·재봉인일 때만이다.
        [TestCase(SpiritDialogueInput.AskStatus, Clarity.Faded, true)]
        [TestCase(SpiritDialogueInput.AskStatus, Clarity.Resealed, true)]
        [TestCase(SpiritDialogueInput.AskStatus, Clarity.Clear, false)]
        [TestCase(SpiritDialogueInput.Tap, Clarity.Faded, false)]
        [TestCase(SpiritDialogueInput.Tap, Clarity.Resealed, false)]
        public void OnlyStatusAnswerOfAFadedSpiritAsksForCare(SpiritDialogueInput input, Clarity clarity, bool expected)
        {
            SpiritDialogueLine line = Ask(StoryRelic, input,
                state: new SpiritDialogueState(clarity, new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), 0));

            Assert.That(line.IsSilent, Is.False);
            Assert.That(line.AsksForCare, Is.EqualTo(expected));
        }

        [Test]
        public void StatusAnswerWithUnknownStateDoesNotAskForCare()
        {
            Assert.That(Ask(StoryRelic, SpiritDialogueInput.AskStatus).AsksForCare, Is.False);
        }

        // ---------- 마무리는 요청마다 한 번 ----------

        [Test]
        public void StoriesAdvanceOnlyWhenTheScreenShowedThem()
        {
            List<string> stories = _lines.Find(StoryRelic).stories;

            string first = Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text;
            string second = Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text;
            // 화면이 늦게 온 대사를 버렸다. 들려준 것으로 남기지 않는다.
            string dropped = Ask(StoryRelic, SpiritDialogueInput.ListenStory, show: false).Text;
            string third = Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text;

            Assert.That(new[] { first, second, third }, Is.EquivalentTo(stories), "세 이야기를 겹치지 않게 차례로 들려준다");
            Assert.That(dropped, Is.EqualTo(third), "버려진 이야기는 다음에 다시 나온다");
        }

        [Test]
        public void ShownStoryIsRememberedAndADroppedOneIsNot()
        {
            Ask(StoryRelic, SpiritDialogueInput.ListenStory, show: false);
            Assert.That(_service.Memory.RecordsOf(StoryRelic), Is.Empty, "버려진 이야기는 기억에 남기지 않는다");

            Ask(StoryRelic, SpiritDialogueInput.ListenStory);
            Assert.That(_service.Memory.RecordsOf(StoryRelic), Has.Count.EqualTo(1));
            Assert.That(_service.Memory.RecordsOf(StoryRelic)[0].ActionId, Is.EqualTo(NpcActions.TellStory));
            Assert.That(_service.Memory.RecordsOf(StoryRelic)[0].SavedOn, Is.EqualTo(new DateTime(2026, 11, 29)));

            Ask(StoryRelic, SpiritDialogueInput.Tap);
            Assert.That(_service.Memory.RecordsOf(StoryRelic), Has.Count.EqualTo(1), "인사는 기억에 남기지 않는다");
        }

        [Test]
        public void CancelledRequestIsNeverDeliveredAndItsStoryComesBack()
        {
            int delivered = 0;
            IEnumerator cancelled = _source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                _ => { delivered++; return true; });

            // 화면이 코루틴을 돌리기 전에 닫혔다.
            _source.Cancel(StoryRelic);
            _source.Cancel(StoryRelic);

            Assert.That(cancelled.MoveNext(), Is.False);
            Assert.That(delivered, Is.Zero, "취소된 요청은 화면에 알리지 않는다");
            Assert.That(_service.Memory.RecordsOf(StoryRelic), Is.Empty);

            List<string> stories = _lines.Find(StoryRelic).stories;
            var told = new List<string>();
            for (int i = 0; i < stories.Count; i++) told.Add(Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text);
            Assert.That(told, Is.EquivalentTo(stories), "취소된 요청이 고른 이야기도 빠지지 않고 나온다");
        }

        [Test]
        public void NewerRequestSupersedesTheOlderOneOfTheSameSpirit()
        {
            var delivered = new List<string>();
            IEnumerator older = _source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                line => { delivered.Add("앞:" + line.Text); return true; });
            IEnumerator newer = _source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                line => { delivered.Add("뒤:" + line.Text); return true; });

            Assert.That(newer.MoveNext(), Is.False);
            Assert.That(older.MoveNext(), Is.False);

            Assert.That(delivered, Has.Count.EqualTo(1), "밀려난 요청은 화면에 알리지 않는다");
            Assert.That(delivered[0], Does.StartWith("뒤:"));
            Assert.That(_service.Memory.RecordsOf(StoryRelic), Has.Count.EqualTo(1), "띄운 요청 하나만 기억에 남는다");

            List<string> stories = _lines.Find(StoryRelic).stories;
            var told = new List<string> { delivered[0].Substring(2) };
            for (int i = 1; i < stories.Count; i++) told.Add(Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text);
            Assert.That(told, Is.EquivalentTo(stories), "밀려난 요청이 고른 이야기를 되돌려 순서가 어긋나지 않는다");
        }

        [Test]
        public void RequestsOfDifferentSpiritsDoNotCancelEachOther()
        {
            var delivered = new List<int>();
            IEnumerator first = _source.Request(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown,
                _ => { delivered.Add(StoryRelic); return true; });
            IEnumerator second = _source.Request(PlainRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown,
                _ => { delivered.Add(PlainRelic); return true; });
            _source.Cancel(999);

            first.MoveNext();
            second.MoveNext();

            Assert.That(delivered, Is.EqualTo(new[] { StoryRelic, PlainRelic }));
        }

        [Test]
        public void FinishRunsOnceEvenWhenTheScreenThrowsWhileShowing()
        {
            IEnumerator routine = _source.Request(StoryRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown,
                _ => throw new InvalidOperationException("화면 오류"));

            Assert.Throws<InvalidOperationException>(() => routine.MoveNext());
            // 띄우지 못한 것으로 마무리됐다. 뒤이은 취소가 다시 마무리하지 않는다.
            _source.Cancel(StoryRelic);

            Assert.That(_service.Memory.RecordsOf(StoryRelic), Is.Empty);
            List<string> stories = _lines.Find(StoryRelic).stories;
            var told = new List<string>();
            for (int i = 0; i < stories.Count; i++) told.Add(Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text);
            Assert.That(told, Is.EquivalentTo(stories));
        }

        // ---------- 손님 관람(친구 전시관의 도깨비) ----------

        /// <summary>손님으로 인사를 청하고 코루틴을 끝까지 돌린 뒤 화면이 받은 대사를 돌려준다. 받지 못했으면 null.</summary>
        private SpiritDialogueLine Visit(int relicId, SpiritVisitor visitor, bool show = true)
        {
            SpiritDialogueLine received = null;
            IEnumerator routine = _source.RequestVisit(relicId, visitor, line => { received = line; return show; });
            Assert.That(routine.MoveNext(), Is.False, "규칙 기반 기본 대사는 프레임을 넘기지 않고 그 자리에서 온다");
            return received;
        }

        [Test]
        public void VisitInputIsTheGuestSceneWithOnlyTheVisitorsRecord()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 34, 10), "달토끼");
            var visitor = new SpiritVisitor("손님", new[] { new DateTime(2026, 11, 30, 9, 0, 0), new DateTime(2026, 11, 27) }, 5);

            NpcContextInput input = _service.VisitInputFor(StoryRelic, visitor);

            Assert.That(input.RelicId, Is.EqualTo(StoryRelic));
            Assert.That(input.Mode, Is.EqualTo(InteractionMode.Visitor));
            Assert.That(input.Input, Is.EqualTo(NpcInputs.Visit));
            Assert.That(input.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(input.Now, Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10)));
            Assert.That(input.Nickname, Is.EqualTo("손님"), "응답이 준 손님의 닉네임이 먼저다");
            Assert.That(input.VisitDates, Is.EqualTo(new[] { new DateTime(2026, 11, 30), new DateTime(2026, 11, 27) }),
                "방문한 날은 날짜만 넘긴다");
            Assert.That(input.RecentVisitDays, Is.EqualTo(5));
            // 친구의 도깨비이므로 주인 장면의 값과 내 도깨비와의 기억은 넘기지 않는다.
            Assert.That(input.Clarity, Is.Null);
            Assert.That(input.LastPurifiedAt, Is.Null);
            Assert.That(input.CareCount, Is.Null);
            Assert.That(input.Memory, Is.Null.Or.Empty);
            Assert.That(input.SpiritName, Is.Null);
        }

        [Test]
        public void VisitorWithoutANicknameIsCalledByTheGameClocksNickname()
        {
            Assert.That(_service.VisitInputFor(StoryRelic, SpiritVisitor.Unknown).Nickname, Is.Null,
                "서버 시각을 받기 전이면 닉네임이 없다. 패키지가 '발굴자'로 부른다");

            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 0, 0), "달토끼");
            NpcContextInput input = _service.VisitInputFor(StoryRelic, SpiritVisitor.Unknown);

            Assert.That(input.Nickname, Is.EqualTo("달토끼"), "손님은 곧 나다");
            Assert.That(input.VisitDates, Is.Null);
            Assert.That(input.RecentVisitDays, Is.Null);
        }

        [Test]
        public void FirstVisitIsGreetedAndARegularVisitorIsRecognized()
        {
            _clock.Sync(new DateTime(2026, 11, 30), new DateTime(2026, 11, 30, 21, 0, 0), "달토끼");
            List<string> greet = _lines.Find(StoryRelic).FindLines(NpcActions.WanderGreet, "");
            List<string> recall = _lines.Find(StoryRelic).FindLines(NpcActions.WanderRecall, "");
            Assume.That(greet, Is.Not.Null.And.Not.Empty, "처음 온 친구 인사 묶음");
            Assume.That(recall, Is.Not.Null.And.Not.Empty, "단골 알아보기 묶음");

            SpiritDialogueLine first = Visit(StoryRelic, new SpiritVisitor(null, new[] { new DateTime(2026, 11, 30) }, null));
            SpiritDialogueLine again = Visit(StoryRelic,
                new SpiritVisitor(null, new[] { new DateTime(2026, 11, 30), new DateTime(2026, 11, 25) }, null));
            SpiritDialogueLine counted = Visit(StoryRelic, new SpiritVisitor(null, null, 3));
            SpiritDialogueLine unknown = Visit(StoryRelic, SpiritVisitor.Unknown);

            Assert.That(greet, Does.Contain(first.Text), "오늘 처음 온 친구는 반긴다");
            Assert.That(recall, Does.Contain(again.Text), "최근 30일에 두 번 온 친구는 알아본다");
            Assert.That(recall, Does.Contain(counted.Text), "방문한 날들을 모르면 방문한 날 수로 알아본다");
            Assert.That(greet, Does.Contain(unknown.Text), "방문 기록을 모르면 처음 온 친구로 맞는다");
            Assert.That(first.Action, Is.EqualTo(SpiritDialogueAction.Idle), "걷기 몸짓은 상세 화면에서 서 있는 것으로 다룬다");
            Assert.That(first.AsksForCare, Is.False, "손님에게는 정화를 부탁하지 않는다");
        }

        [Test]
        public void VisitLeavesTheOwnersMemoryAndStoriesAlone()
        {
            List<string> stories = _lines.Find(StoryRelic).stories;
            string first = Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text;

            Visit(StoryRelic, new SpiritVisitor(null, new[] { new DateTime(2026, 11, 29) }, null));
            Visit(StoryRelic, SpiritVisitor.Unknown, show: false);

            Assert.That(_service.Memory.RecordsOf(StoryRelic), Has.Count.EqualTo(1), "손님 인사는 내 도깨비와의 기억에 남기지 않는다");
            var told = new List<string> { first };
            for (int i = 1; i < stories.Count; i++) told.Add(Ask(StoryRelic, SpiritDialogueInput.ListenStory).Text);
            Assert.That(told, Is.EquivalentTo(stories), "손님 인사가 끼어도 이야기 순서는 그대로다");
        }

        [Test]
        public void NewerVisitSupersedesTheOlderRequestOfTheSameSpirit()
        {
            var delivered = new List<string>();
            IEnumerator older = _source.RequestVisit(StoryRelic, SpiritVisitor.Unknown, _ => { delivered.Add("앞"); return true; });
            IEnumerator newer = _source.RequestVisit(StoryRelic, SpiritVisitor.Unknown, _ => { delivered.Add("뒤"); return true; });

            Assert.That(newer.MoveNext(), Is.False);
            Assert.That(older.MoveNext(), Is.False);

            Assert.That(delivered, Is.EqualTo(new[] { "뒤" }), "밀려난 요청은 화면에 알리지 않는다");
        }

        [Test]
        public void CancelledVisitIsNeverDelivered()
        {
            int delivered = 0;
            IEnumerator cancelled = _source.RequestVisit(StoryRelic, SpiritVisitor.Unknown, _ => { delivered++; return true; });

            _source.Cancel(StoryRelic);

            Assert.That(cancelled.MoveNext(), Is.False);
            Assert.That(delivered, Is.Zero, "주인으로 청했든 손님으로 청했든 같은 취소로 버린다");
        }

        [Test]
        public void VisitIsRequestedOnlyAsAGuest()
        {
            Assert.Throws<ArgumentException>(() =>
                _source.Request(StoryRelic, SpiritDialogueInput.Visit, SpiritDialogueState.Unknown, _ => true));
            Assert.Throws<ArgumentException>(() =>
                _service.InputFor(StoryRelic, SpiritDialogueInput.Visit, SpiritDialogueState.Unknown));
            Assert.Throws<ArgumentException>(() =>
                new SilentSpiritDialogueSource().Request(StoryRelic, SpiritDialogueInput.Visit, SpiritDialogueState.Unknown, _ => true));
        }

        [Test]
        public void VisitorKeepsOnlyCalendarDatesAndDropsABlankNickname()
        {
            var visitor = new SpiritVisitor("  ", new[] { new DateTime(2026, 11, 30, 23, 59, 0) }, null);

            Assert.That(visitor.Nickname, Is.Null);
            Assert.That(visitor.VisitDates, Is.EqualTo(new[] { new DateTime(2026, 11, 30) }));
            Assert.That(SpiritVisitor.Unknown.Nickname, Is.Null);
            Assert.That(SpiritVisitor.Unknown.VisitDates, Is.Null);
            Assert.That(SpiritVisitor.Unknown.RecentVisitDays, Is.Null);
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpiritVisitor(null, null, -1));
        }

        // ---------- 인자 검사와 빈 구현 ----------

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _source.Request(0, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown, _ => true));
            Assert.Throws<ArgumentNullException>(() => _source.Request(StoryRelic, SpiritDialogueInput.Tap, null, _ => true));
            Assert.Throws<ArgumentNullException>(() =>
                _source.Request(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => _source.RequestVisit(0, SpiritVisitor.Unknown, _ => true));
            Assert.Throws<ArgumentNullException>(() => _source.RequestVisit(StoryRelic, null, _ => true));
            Assert.Throws<ArgumentNullException>(() => _source.RequestVisit(StoryRelic, SpiritVisitor.Unknown, null));
            Assert.Throws<ArgumentNullException>(() => _service.VisitInputFor(StoryRelic, null));
            Assert.Throws<ArgumentNullException>(() => new NpcSpiritDialogueSource(null));
            Assert.Throws<ArgumentNullException>(() => new NpcDialogueService(_personas, _lines, _actions, null));
            Assert.Throws<ArgumentNullException>(() => SpiritDialogueSources.CreateNpc(null));
            Assert.Throws<ArgumentException>(() => new SpiritDialogueState((Clarity)99, null, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpiritDialogueState(Clarity.Clear, null, -1));
        }

        [Test]
        public void DefaultSourceIsBuiltFromThePackageData()
        {
            ISpiritDialogueSource source = SpiritDialogueSources.CreateNpc(_clock);

            Assert.That(source.HasStories(StoryRelic), Is.True);
            SpiritDialogueLine received = null;
            source.Request(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown,
                line => { received = line; return true; }).MoveNext();
            Assert.That(received, Is.Not.Null);
            Assert.That(received.IsSilent, Is.False);
        }

        [Test]
        public void SilentSourceAnswersWithNoLineAndOffersNoStories()
        {
            var silent = new SilentSpiritDialogueSource();
            SpiritDialogueLine received = null;

            IEnumerator routine = silent.Request(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown,
                line => { received = line; return true; });
            silent.Cancel(StoryRelic);

            Assert.That(received, Is.Not.Null, "그 자리에서 답한다");
            Assert.That(received.IsSilent, Is.True);
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(silent.HasStories(StoryRelic), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => silent.Request(0, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown, _ => true));

            SpiritDialogueLine greeted = null;
            IEnumerator visit = silent.RequestVisit(StoryRelic, SpiritVisitor.Unknown, line => { greeted = line; return true; });
            Assert.That(greeted, Is.Not.Null, "손님 인사도 그 자리에서 답한다");
            Assert.That(greeted.IsSilent, Is.True);
            Assert.That(visit.MoveNext(), Is.False);
            Assert.Throws<ArgumentNullException>(() => silent.RequestVisit(StoryRelic, null, _ => true));
        }
    }
}
