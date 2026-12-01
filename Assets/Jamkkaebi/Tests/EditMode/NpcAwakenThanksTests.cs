using System;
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
    /// 처음 깨어남의 감사를 확인한다: 최초 정화를 마쳤을 때 남는지, 정해진 대사로 답하는지, 화면이 띄운 뒤에만 지워지는지,
    /// 관리 감사와 함께 남을 때 서로 건드리지 않는지, 앱을 다시 켜도 남는지.
    /// 패키지의 실제 대사 자료와 규칙 기반 생성기로 돌린다.
    /// </summary>
    public class NpcAwakenThanksTests
    {
        private const int Relic = 2;
        private const int OtherRelic = 8;
        // 패키지 자료에 페르소나가 없는 정령. 공용 대사로 답한다.
        private const int RelicWithoutPersona = 999;

        private static readonly DateTime LongAgo = new DateTime(2026, 11, 9, 15, 30, 0, DateTimeKind.Utc);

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
            // 한국 시간 2026-12-01 12시.
            _clock = new GameClock(() => new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), () => TimeSpan.Zero);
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

        /// <summary>입력 하나를 청하고 화면이 받은 대사를 돌려준다.</summary>
        private SpiritDialogueLine Ask(int relicId, SpiritDialogueInput input, bool show = true)
        {
            SpiritDialogueLine received = null;
            _source.Request(relicId, input, SpiritDialogueState.Unknown, line => { received = line; return show; }).MoveNext();
            return received;
        }

        private NpcMemorySaveData.Spirit Saved(int relicId) =>
            JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).spirits.SingleOrDefault(spirit => spirit.relicId == relicId);

        private List<string> AwakenLines(int relicId) =>
            _lines.Find(relicId).FindLines(NpcActions.ThankAwaken, "") ?? _lines.fallback.FindLines(NpcActions.ThankAwaken, "");

        // ---------- 남기기와 전하기 ----------

        [Test]
        public void AwakeningLeavesThanksThatAreGivenOnceTheScreenShowsThem()
        {
            Assert.That(_source.OwesAwakening(Relic), Is.False);

            _source.RememberAwakening(Relic);

            Assert.That(_source.OwesAwakening(Relic), Is.True);
            Assert.That(_source.OwesAwakening(OtherRelic), Is.False, "다른 정령의 것이 아니다");
            Assert.That(_source.OwesThanks(Relic), Is.False, "관리 감사와는 다른 것이다");

            SpiritDialogueLine line = Ask(Relic, SpiritDialogueInput.Awaken);

            Assert.That(AwakenLines(Relic), Does.Contain(line.Text), "검수한 처음 깨어남 대사 가운데 하나다");
            Assert.That(line.Action, Is.EqualTo(SpiritDialogueAction.Positive));
            Assert.That(_source.OwesAwakening(Relic), Is.False, "띄웠으니 전한 것이다");
        }

        [Test]
        public void AwakeningStaysWhenTheLineWasDroppedOrCancelled()
        {
            _source.RememberAwakening(Relic);

            Ask(Relic, SpiritDialogueInput.Awaken, show: false);
            Assert.That(_source.OwesAwakening(Relic), Is.True, "화면이 버린 대사는 전한 것이 아니다");

            // 답이 오기 전에 화면을 닫은 경우. 코루틴을 돌리지 않고 취소한다.
            _source.Request(Relic, SpiritDialogueInput.Awaken, SpiritDialogueState.Unknown, _ => true);
            _source.Cancel(Relic);
            Assert.That(_source.OwesAwakening(Relic), Is.True);

            Ask(Relic, SpiritDialogueInput.Tap);
            Assert.That(_source.OwesAwakening(Relic), Is.True, "다른 대사를 띄운 것으로는 지워지지 않는다");
        }

        [Test]
        public void AwakeningUsesTheFixedLinesAndLeavesNoMemory()
        {
            _source.RememberAwakening(Relic);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Awaken,
                new SpiritDialogueState(Clarity.Clear, LongAgo, 0));
            Assert.That(input.Input, Is.EqualTo(NpcInputs.Awaken));
            Assert.That(input.ClarityAfterCare, Is.Null, "관리 감사의 값을 넘기지 않는다");

            NpcDialogueTurn turn = _service.Begin(Relic, SpiritDialogueInput.Awaken, SpiritDialogueState.Unknown);
            Assert.That(turn.Context.Request.Candidates.Select(candidate => candidate.ActionId),
                Is.EqualTo(new[] { NpcActions.ThankAwaken }));
            _service.Finish(turn, null);

            Ask(Relic, SpiritDialogueInput.Awaken);
            Assert.That(_service.Memory.RecordsOf(Relic), Is.Empty, "처음 깨어남은 대화 기억에 남기지 않는다");
        }

        [Test]
        public void SpiritWithoutPersonaThanksWithTheSharedLines()
        {
            Assume.That(_personas.Find(RelicWithoutPersona), Is.Null);
            _source.RememberAwakening(RelicWithoutPersona);

            SpiritDialogueLine line = Ask(RelicWithoutPersona, SpiritDialogueInput.Awaken);

            Assert.That(_lines.fallback.FindLines(NpcActions.ThankAwaken, ""), Does.Contain(line.Text));
            Assert.That(_source.OwesAwakening(RelicWithoutPersona), Is.False);
        }

        [Test]
        public void RememberingTwiceIsOneThanks()
        {
            _source.RememberAwakening(Relic);
            string saved = _file.Text;
            _file.Text = null;

            _source.RememberAwakening(Relic);

            Assert.That(_file.Text, Is.Null, "이미 적혀 있으면 다시 쓰지 않는다");
            _file.Text = saved;
            Ask(Relic, SpiritDialogueInput.Awaken);
            Assert.That(_source.OwesAwakening(Relic), Is.False);
        }

        // ---------- 관리 감사와 함께 ----------

        [Test]
        public void AwakeningAndCareThanksAreKeptApart()
        {
            _source.RememberAwakening(Relic);
            _source.RememberCare(Relic, new SpiritDialogueState(Clarity.Faded, LongAgo, 0), Clarity.Clear);

            Ask(Relic, SpiritDialogueInput.Awaken);

            Assert.That(_source.OwesAwakening(Relic), Is.False);
            Assert.That(_source.OwesThanks(Relic), Is.True, "깨어남을 전해도 관리 감사는 다음에 열 때로 남는다");
            NpcContextInput care = _service.InputFor(Relic, SpiritDialogueInput.Care, SpiritDialogueState.Unknown);
            Assert.That(care.Clarity, Is.EqualTo("FADED"), "관리 감사의 값도 그대로다");

            Ask(Relic, SpiritDialogueInput.Care);
            Assert.That(_source.OwesThanks(Relic), Is.False);
        }

        [Test]
        public void CareThanksDoNotClearTheAwakening()
        {
            _source.RememberAwakening(Relic);
            _source.RememberCare(Relic, new SpiritDialogueState(Clarity.Faded, LongAgo, 0), Clarity.Clear);

            Ask(Relic, SpiritDialogueInput.Care);

            Assert.That(_source.OwesThanks(Relic), Is.False);
            Assert.That(_source.OwesAwakening(Relic), Is.True);
        }

        // ---------- 앱을 다시 켜도 남는다 ----------

        [Test]
        public void AwakeningSurvivesARestartAndIsClearedInTheFileOnceGiven()
        {
            _source.RememberAwakening(Relic);

            Assert.That(Saved(Relic).awakenThanks, Is.True, "정산을 받은 그 자리에서 남긴다. 정화하고 앱을 꺼도 감사를 본다");
            Assert.That(Saved(Relic).thanks.pending, Is.False, "관리 감사 자리에는 적지 않는다");
            Assert.That(JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).version, Is.EqualTo(NpcMemorySaveData.CurrentVersion));

            Restart();

            Assert.That(_source.OwesAwakening(Relic), Is.True);
            Ask(Relic, SpiritDialogueInput.Awaken);
            Assert.That(Saved(Relic), Is.Null, "전한 뒤에는 파일에서도 지운다. 남길 것이 없는 정령은 적지 않는다");

            Restart();
            Assert.That(_source.OwesAwakening(Relic), Is.False);
        }

        [Test]
        public void BothThanksSurviveARestartTogether()
        {
            _source.RememberAwakening(Relic);
            _source.RememberCare(Relic, new SpiritDialogueState(Clarity.Resealed, LongAgo, 0), Clarity.Faded);

            Restart();

            Assert.That(_source.OwesAwakening(Relic), Is.True);
            Assert.That(_source.OwesThanks(Relic), Is.True);

            Ask(Relic, SpiritDialogueInput.Awaken);
            Assert.That(Saved(Relic).awakenThanks, Is.False);
            Assert.That(Saved(Relic).thanks.pending, Is.True, "남은 관리 감사는 파일에 그대로 있다");
        }

        [Test]
        public void OlderFilesOweNoAwakening()
        {
            _file.Text = "{\"version\":3,\"spirits\":[{\"relicId\":2,\"memories\":[],\"toldStories\":[0]}," +
                         "{\"relicId\":8,\"thanks\":{\"pending\":true,\"kind\":\"care\",\"clarityBefore\":\"FADED\"}}]}";

            Restart();

            Assert.That(_source.OwesAwakening(2), Is.False, "표시가 없는 예전 파일");
            Assert.That(_source.OwesAwakening(8), Is.False);
            Assert.That(_source.OwesThanks(8), Is.True, "예전 파일의 관리 감사는 그대로 읽는다");
        }

        [Test]
        public void ArchiveKeepsAwakeningsOfSpiritsWithNothingElse()
        {
            var archive = new NpcMemoryArchive(_file);
            archive.Save(new NpcMemoryStore(), new Dictionary<int, IReadOnlyList<int>>(),
                new Dictionary<int, NpcCareThanks>(), new[] { OtherRelic, Relic, Relic });

            Assert.That(archive.TryLoad(out _, out _, out IReadOnlyDictionary<int, NpcCareThanks> thanks,
                out IReadOnlyCollection<int> awakenings), Is.True);
            Assert.That(awakenings, Is.EqualTo(new[] { Relic, OtherRelic }));
            Assert.That(thanks, Is.Empty);

            // 처음 깨어남을 넘기지 않는 예전 방식으로 남기면 표시가 없는 것으로 쓴다.
            archive.Save(new NpcMemoryStore(), new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, NpcCareThanks>());
            Assert.That(archive.TryLoad(out _, out _, out _, out awakenings), Is.True);
            Assert.That(awakenings, Is.Empty);
        }

        // ---------- 인자 검사와 빈 구현 ----------

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _source.RememberAwakening(0));
            var archive = new NpcMemoryArchive(_file);
            Assert.Throws<ArgumentNullException>(() => archive.Save(new NpcMemoryStore(),
                new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, NpcCareThanks>(), null));

            var silent = new SilentSpiritDialogueSource();
            silent.RememberAwakening(Relic);
            Assert.That(silent.OwesAwakening(Relic), Is.False, "대사가 없는 빈 구현은 감사를 남기지 않는다");
            Assert.Throws<ArgumentOutOfRangeException>(() => silent.RememberAwakening(0));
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
