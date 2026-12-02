using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Npc.Memory;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 관리 뒤 감사 대사를 확인한다: 관리 성공 때 감사가 남는지, 감사 대사에 관리 전·뒤의 값이 들어가는지,
    /// 화면이 띄운 뒤에만 지워지는지, 여러 번의 관리가 한 번의 감사로 묶이는지, 앱을 다시 켜도 남는지.
    /// 패키지의 실제 대사 자료와 규칙 기반 생성기로 돌린다.
    /// </summary>
    public class NpcCareThanksTests
    {
        private const int Relic = 2;
        private const int OtherRelic = 8;

        private static readonly DateTime LongAgo = new DateTime(2026, 11, 9, 15, 30, 0, DateTimeKind.Utc);
        private static readonly DateTime JustNow = new DateTime(2026, 11, 29, 2, 0, 0, DateTimeKind.Utc);

        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private TextStore _file;
        private NpcDialogueService _service;
        private NpcSpiritDialogueSource _source;

        [SetUp]
        public void SetUp()
        {
            // 한국 시간 2026-11-29 12시.
            _clock = new GameClock(() => new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc), () => TimeSpan.Zero);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            _file = new TextStore();
            Restart();
        }

        /// <summary>앱을 켠 것에 해당한다. 같은 파일을 읽어 새 서비스를 만든다.</summary>
        private void Restart()
        {
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, new NpcMemoryArchive(_file));
            _source = new NpcSpiritDialogueSource(_service);
        }

        private static SpiritDialogueState State(Clarity clarity, DateTime lastPurifiedAt, int careCount = 0) =>
            new SpiritDialogueState(clarity, lastPurifiedAt, careCount);

        /// <summary>관리를 마친 뒤 화면이 아는 상태: 선명하고 방금 정화했다.</summary>
        private static SpiritDialogueState AfterCare(int careCount = 1) => State(Clarity.Clear, JustNow, careCount);

        /// <summary>감사를 청하고 화면이 받은 대사를 돌려준다.</summary>
        private SpiritDialogueLine Thank(int relicId, bool show = true)
        {
            SpiritDialogueLine received = null;
            _source.Request(relicId, SpiritDialogueInput.Care, AfterCare(), line => { received = line; return show; }).MoveNext();
            return received;
        }

        private NpcMemorySaveData.Spirit Saved(int relicId) =>
            JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).spirits.SingleOrDefault(spirit => spirit.relicId == relicId);

        // ---------- 남기기와 전하기 ----------

        [Test]
        public void CareLeavesThanksThatAreGivenOnceTheScreenShowsThem()
        {
            Assert.That(_source.OwesThanks(Relic), Is.False);

            _source.RememberCare(Relic, State(Clarity.Faded, LongAgo), Clarity.Clear);

            Assert.That(_source.OwesThanks(Relic), Is.True);
            Assert.That(_source.OwesThanks(OtherRelic), Is.False, "다른 정령의 감사가 아니다");

            SpiritDialogueLine line = Thank(Relic);

            Assert.That(line.IsSilent, Is.False);
            Assert.That(_source.OwesThanks(Relic), Is.False, "띄운 뒤에는 다시 전하지 않는다");
        }

        [Test]
        public void ThanksStayWhenTheLineWasDroppedOrCancelled()
        {
            _source.RememberCare(Relic, State(Clarity.Faded, LongAgo), Clarity.Clear);

            Thank(Relic, show: false);
            Assert.That(_source.OwesThanks(Relic), Is.True, "화면이 버린 감사는 다음에 다시 전한다");

            IEnumerator cancelled = _source.Request(Relic, SpiritDialogueInput.Care, AfterCare(), _ => true);
            _source.Cancel(Relic);
            cancelled.MoveNext();
            Assert.That(_source.OwesThanks(Relic), Is.True, "취소된 감사도 남는다");

            // 인사나 안부를 띄운 것으로는 감사를 전한 것이 되지 않는다.
            _source.Request(Relic, SpiritDialogueInput.Tap, AfterCare(), _ => true).MoveNext();
            Assert.That(_source.OwesThanks(Relic), Is.True);

            Thank(Relic);
            Assert.That(_source.OwesThanks(Relic), Is.False);
        }

        // ---------- 감사 대사에 넘기는 값 ----------

        [Test]
        public void ThanksCarryTheValuesBeforeAndAfterTheCareNotTheCurrentOnes()
        {
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Faded);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, AfterCare(careCount: 13));

            Assert.That(input.Input, Is.EqualTo(NpcInputs.Care));
            Assert.That(input.Clarity, Is.EqualTo("RESEALED"), "관리 전 선명도다. 화면이 아는 지금 값(선명)이 아니다");
            Assert.That(input.LastPurifiedAt, Is.EqualTo(new DateTime(2026, 11, 10, 0, 30, 0)),
                "관리 전의 마지막 정화 시각을 한국 시간으로 넘긴다");
            Assert.That(input.ClarityAfterCare, Is.EqualTo("FADED"), "관리 뒤 선명도는 정산 결과의 값이다");
            Assert.That(input.CareCount, Is.EqualTo(13), "관리 횟수는 화면이 아는 지금 값이다");
        }

        [Test]
        public void OtherInputsKeepUsingTheCurrentState()
        {
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Clear);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.AskStatus, AfterCare());

            Assert.That(input.Clarity, Is.EqualTo("CLEAR"));
            Assert.That(input.LastPurifiedAt, Is.EqualTo(GameClock.ToKorea(JustNow)));
            Assert.That(input.ClarityAfterCare, Is.Null, "감사 입력이 아니면 넘기지 않는다");
        }

        [Test]
        public void ThanksWithoutARememberedCareFallBackToTheCurrentState()
        {
            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, State(Clarity.Faded, JustNow, 2));

            Assert.That(input.Clarity, Is.EqualTo("FADED"));
            Assert.That(input.ClarityAfterCare, Is.Null, "관리 뒤를 모르면 비운다. 생성기가 선명으로 본다");
            Assert.That(Thank(Relic).IsSilent, Is.False, "남겨 둔 것이 없어도 실패하지 않는다");
        }

        [Test]
        public void UnknownValuesBeforeTheCareAreLeftEmpty()
        {
            // 작업대가 정령 상세를 모른 채 정산을 받았다.
            _source.RememberCare(Relic, SpiritDialogueState.Unknown, null);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, AfterCare());

            Assert.That(input.Clarity, Is.EqualTo("CLEAR"), "관리 전 선명도를 모르면 화면의 값으로 대신한다");
            Assert.That(input.LastPurifiedAt, Is.Null, "관리 전 정화 시각을 모르면 방금 정화한 시각으로 채우지 않는다");
            Assert.That(input.ClarityAfterCare, Is.Null);
            Assert.That(Thank(Relic).IsSilent, Is.False);
        }

        [Test]
        public void PartialCareThanksWithThePartialLines()
        {
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Faded);
            var partial = new List<string>();
            foreach (string action in new[] { NpcActions.ThankCalm, NpcActions.ThankJoyful })
                partial.AddRange(_lines.Find(Relic).FindLines(action, "partial") ?? new List<string>());
            Assume.That(partial, Is.Not.Empty, "아직 선명이 아닐 때의 감사 대사 묶음");

            SpiritDialogueLine line = Thank(Relic);

            Assert.That(partial, Does.Contain(line.Text), "관리 뒤 선명도를 넘겨야 '아직 흐리다'는 감사가 나온다");
        }

        // ---------- 여러 번의 관리 ----------

        [Test]
        public void CaresBeforeTheThanksAreBundledIntoOne()
        {
            // 재봉인 → 흐려짐, 이어서 흐려짐 → 선명.
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Faded);
            _source.RememberCare(Relic, State(Clarity.Faded, JustNow, 1), Clarity.Clear);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, AfterCare(careCount: 2));

            Assert.That(input.Clarity, Is.EqualTo("RESEALED"), "관리 전은 처음 값");
            Assert.That(input.LastPurifiedAt, Is.EqualTo(GameClock.ToKorea(LongAgo)));
            Assert.That(input.ClarityAfterCare, Is.EqualTo("CLEAR"), "관리 뒤는 마지막 값");

            Thank(Relic);
            Assert.That(_source.OwesThanks(Relic), Is.False, "한 번의 감사로 끝난다");
        }

        [Test]
        public void CareAfterTheThanksStartsANewOne()
        {
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Clear);
            Thank(Relic);

            _source.RememberCare(Relic, State(Clarity.Faded, JustNow, 1), Clarity.Clear);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, AfterCare(careCount: 2));
            Assert.That(input.Clarity, Is.EqualTo("FADED"), "이미 전한 감사의 값이 다음 감사에 섞이지 않는다");
        }

        // ---------- 앱을 다시 켜도 남는다 ----------

        [Test]
        public void ThanksSurviveARestartAndAreClearedInTheFileOnceGiven()
        {
            _source.RememberCare(Relic, State(Clarity.Resealed, LongAgo), Clarity.Faded);

            NpcMemorySaveData.Thanks saved = Saved(Relic).thanks;
            Assert.That(saved.pending, Is.True, "관리한 그 자리에서 남긴다. 정화하고 앱을 꺼도 감사를 본다");
            Assert.That(saved.kind, Is.EqualTo(NpcMemoryArchive.CareKind));
            Assert.That(saved.clarityBefore, Is.EqualTo("RESEALED"));
            Assert.That(saved.clarityAfter, Is.EqualTo("FADED"));
            Assert.That(JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).version, Is.EqualTo(NpcMemorySaveData.CurrentVersion));

            Restart();

            Assert.That(_source.OwesThanks(Relic), Is.True);
            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Care, AfterCare());
            Assert.That(input.Clarity, Is.EqualTo("RESEALED"));
            Assert.That(input.LastPurifiedAt, Is.EqualTo(GameClock.ToKorea(LongAgo)), "정화 시각도 그대로 되살아난다");
            Assert.That(input.ClarityAfterCare, Is.EqualTo("FADED"));

            Thank(Relic);
            Assert.That(Saved(Relic), Is.Null, "전한 뒤에는 파일에서도 지운다. 남길 것이 없는 정령은 적지 않는다");

            Restart();
            Assert.That(_source.OwesThanks(Relic), Is.False);
        }

        [Test]
        public void ThanksHaveNoDeadlineAndSurviveTheMemoryCleanup()
        {
            _source.RememberCare(Relic, State(Clarity.Faded, LongAgo), Clarity.Clear);
            // 정령 8의 이야기를 들어 기억을 하나 만든 뒤, 두 달이 지난 서버 날짜로 다시 저장되게 한다.
            // 기억은 서버 날짜로 남긴다. 기기 날짜로 남긴 기억은 서버 날짜를 받을 때 고쳐 적혀 오래된 것이 되지 않는다.
            _clock.Sync(new DateTime(2026, 11, 29), new DateTime(2026, 11, 29, 12, 0, 0), null);
            _source.Request(OtherRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown, _ => true).MoveNext();
            _clock.Sync(new DateTime(2027, 2, 1), new DateTime(2027, 2, 1, 12, 0, 0), null);
            _source.Request(OtherRelic, SpiritDialogueInput.ListenStory, SpiritDialogueState.Unknown, _ => true).MoveNext();
            Assume.That(Saved(OtherRelic).memories, Has.Count.EqualTo(1), "오래된 기억은 정리됐다");

            Restart();

            Assert.That(_source.OwesThanks(Relic), Is.True, "감사에는 기한이 없다. 회수해 둔 정령을 다시 꺼낸 뒤에도 전한다");
        }

        [Test]
        public void OlderFilesAndUnknownKindsOweNothing()
        {
            _file.Text = "{\"version\":2,\"spirits\":[{\"relicId\":2,\"memories\":[],\"toldStories\":[0]}," +
                         "{\"relicId\":8,\"toldStories\":[1],\"thanks\":{\"pending\":true,\"kind\":\"first\",\"clarityAfter\":\"CLEAR\"}}," +
                         "{\"relicId\":9,\"thanks\":{\"pending\":true,\"kind\":\"care\",\"clarityBefore\":\"?\",\"lastPurifiedAtBefore\":\"어제\"}}]}";

            Restart();

            Assert.That(_source.OwesThanks(2), Is.False, "감사 항목이 없는 예전 파일");
            Assert.That(_source.OwesThanks(8), Is.False, "어떤 대사로 전할지 모르는 종류는 버린다");
            Assert.That(_source.OwesThanks(9), Is.True, "값을 읽지 못해도 감사 자체는 잃지 않는다");
            NpcContextInput input = _service.InputFor(9, SpiritDialogueInput.Care, AfterCare());
            Assert.That(input.LastPurifiedAt, Is.Null);
            Assert.That(input.ClarityAfterCare, Is.Null);
        }

        // ---------- 인자 검사와 빈 구현 ----------

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _source.RememberCare(0, SpiritDialogueState.Unknown, null));
            Assert.Throws<ArgumentNullException>(() => _source.RememberCare(Relic, null, Clarity.Clear));
            Assert.Throws<ArgumentException>(() => _source.RememberCare(Relic, SpiritDialogueState.Unknown, (Clarity)99));
            Assert.Throws<ArgumentException>(() => new NpcCareThanks((Clarity)99, null, null));

            var silent = new SilentSpiritDialogueSource();
            silent.RememberCare(Relic, SpiritDialogueState.Unknown, Clarity.Clear);
            Assert.That(silent.OwesThanks(Relic), Is.False, "대사가 없는 빈 구현은 감사를 남기지 않는다");
            Assert.Throws<ArgumentNullException>(() => silent.RememberCare(Relic, null, null));
        }

        /// <summary>파일 대신 글을 들고 있는 대역.</summary>
        private sealed class TextStore : INpcLineStore
        {
            public string Text { get; set; }

            public string Read() => Text;

            public void Write(string text) => Text = text;
        }
    }
}
