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
        private const int PlainRelic = 1;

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
            Assume.That(_lines.Find(PlainRelic), Is.SameAs(_lines.fallback), "정령 1에는 자료가 없어 공용 대사를 쓴다");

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
            var lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            lines.spirits.Add(new SpiritLines { relicId = PlainRelic, name = "새 정령", stories = new List<string> { "하나", "둘", "셋" } });

            var service = new NpcDialogueService(_personas, lines, _actions, _clock);

            Assert.That(service.HasStories(PlainRelic), Is.True);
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

        // ---------- 인자 검사와 빈 구현 ----------

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _source.Request(0, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown, _ => true));
            Assert.Throws<ArgumentNullException>(() => _source.Request(StoryRelic, SpiritDialogueInput.Tap, null, _ => true));
            Assert.Throws<ArgumentNullException>(() =>
                _source.Request(StoryRelic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown, null));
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
        }
    }
}
