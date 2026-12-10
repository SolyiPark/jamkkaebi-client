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
    /// 이름 짓기 반응을 확인한다: 이름 저장이 성공했을 때 남는지, 처음 지어 줌·바꿈·되돌림이 갈리는지,
    /// 여러 번 바꾼 것이 한 번의 반응으로 묶이는지, 화면이 띄운 뒤에만 지워지는지, 앱을 다시 켜도 남는지.
    /// 패키지의 실제 대사 자료와 규칙 기반 생성기로 돌린다.
    /// </summary>
    public class NpcNamingReactionTests
    {
        private const int Relic = 2;
        // 패키지 자료에서 정령 2의 페르소나 이름이자 서버 시드의 기본 이름.
        private const string DefaultName = "향산이";
        private const int OtherRelic = 8;
        // 패키지 자료에 페르소나가 없는 정령.
        private const int RelicWithoutPersona = 999;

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
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, new NpcMemoryArchive(_file), null,
                NpcContentLoader.FromResources<ForbiddenCatalog>("Npc/forbidden"));
            _source = new NpcSpiritDialogueSource(_service);
        }

        /// <summary>입력 하나를 청하고 화면이 받은 대사를 돌려준다.</summary>
        private SpiritDialogueLine Ask(int relicId, SpiritDialogueInput input, bool show = true)
        {
            SpiritDialogueLine received = null;
            _source.Request(relicId, input, new SpiritDialogueState(Clarity.Clear, null, 0),
                line => { received = line; return show; }).MoveNext();
            return received;
        }

        /// <summary>이름 짓기 반응을 청했을 때 생성기가 본 "바뀐 꼴"(name_first·name_rename·name_restore). 후보가 없으면 null.</summary>
        private string ChangeOf(int relicId)
        {
            NpcDialogueTurn turn = _service.Begin(relicId, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            string change = turn.Context.Request.Candidates.Count > 0 ? turn.Context.KeyFact : null;
            _service.Finish(turn, null);
            return change;
        }

        private NpcMemorySaveData.Spirit Saved(int relicId) =>
            JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).spirits.SingleOrDefault(spirit => spirit.relicId == relicId);

        /// <summary>
        /// 그 정령이 이름 짓기에 쓸 수 있는 기본 대사 전부(바뀐 꼴과 기뻐할 거리의 모든 변형, 공용 대사 포함).
        /// npc-v0.10.0부터 풀에 받은 이름을 넣는 칸({이름}{조사:이라는}) 대사가 있어, 받은 이름으로 칸을 채운 글로 돌려준다.
        /// 채울 수 없는 대사(닮은 것 칸 등)는 뺀다.
        /// </summary>
        private List<string> NamingLines(int relicId, string name)
        {
            var values = new SlotValues { SpiritName = name };
            var all = new List<string>();
            foreach (string variant in NpcNaming.Changes.Concat(NpcNaming.Hooks))
            {
                IEnumerable<string> pool = (_lines.Find(relicId).FindLines(NpcActions.LikeName, variant) ?? new List<string>())
                    .Concat(_lines.fallback.FindLines(NpcActions.LikeName, variant) ?? new List<string>());
                all.AddRange(pool.Select(line => NpcLineSlots.Fill(line, values)).Where(text => text != null));
            }
            return all;
        }

        // ---------- 남기기와 보이기 ----------

        [Test]
        public void NamingLeavesAReactionThatIsGivenOnceTheScreenShowsIt()
        {
            Assert.That(_source.OwesNaming(Relic), Is.False);

            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);

            Assert.That(_source.OwesNaming(Relic), Is.True);
            Assert.That(_source.OwesNaming(OtherRelic), Is.False, "다른 정령의 것이 아니다");
            Assert.That(_source.OwesThanks(Relic), Is.False, "감사와는 다른 것이다");
            Assert.That(_source.OwesAwakening(Relic), Is.False);

            SpiritDialogueLine line = Ask(Relic, SpiritDialogueInput.Name);

            Assert.That(NamingLines(Relic, "솔바람"), Does.Contain(line.Text), "이름 짓기 기본 대사 가운데 하나다");
            Assert.That(line.Action, Is.EqualTo(SpiritDialogueAction.Positive));
            Assert.That(_source.OwesNaming(Relic), Is.False, "띄웠으니 보인 것이다");
            Assert.That(_service.Memory.RecordsOf(Relic), Is.Empty, "이름을 받은 일은 대화 기억에 남기지 않는다");
        }

        [Test]
        public void ReactionStaysWhenTheLineWasDroppedOrCancelled()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);

            Ask(Relic, SpiritDialogueInput.Name, show: false);
            Assert.That(_source.OwesNaming(Relic), Is.True, "화면이 버린 대사는 보인 것이 아니다");

            // 답이 오기 전에 화면을 닫은 경우. 코루틴을 돌리지 않고 취소한다.
            _source.Request(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown, _ => true);
            _source.Cancel(Relic);
            Assert.That(_source.OwesNaming(Relic), Is.True);

            Ask(Relic, SpiritDialogueInput.Tap);
            Assert.That(_source.OwesNaming(Relic), Is.True, "다른 대사를 띄운 것으로는 지워지지 않는다");
        }

        [Test]
        public void TheRememberedNamesAreHandedToTheGenerator()
        {
            _source.RememberNaming(Relic, " 향산이 ", " 솔바람 ", DefaultName, false);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);

            Assert.That(input.Input, Is.EqualTo(NpcInputs.Name));
            Assert.That(input.SpiritName, Is.EqualTo("솔바람"), "앞뒤 공백은 다듬는다");
            Assert.That(input.PreviousSpiritName, Is.EqualTo(DefaultName));
            Assert.That(input.DefaultSpiritName, Is.EqualTo(DefaultName));
            Assert.That(input.SpiritNameReset, Is.False);

            NpcContextInput tap = _service.InputFor(Relic, SpiritDialogueInput.Tap, SpiritDialogueState.Unknown);
            Assert.That(tap.SpiritName, Is.Null, "다른 입력에는 이름을 넘기지 않는다");
            Assert.That(tap.PreviousSpiritName, Is.Null);
        }

        // ---------- 무엇이 바뀌었는가 ----------

        [Test]
        public void FirstNameRenameAndRestoreAreToldApart()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            Assert.That(ChangeOf(Relic), Is.EqualTo("name_" + NpcNaming.First), "기본 이름에서 처음 지어 준 이름");
            Ask(Relic, SpiritDialogueInput.Name);

            _source.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);
            Assert.That(ChangeOf(Relic), Is.EqualTo("name_" + NpcNaming.Rename), "지어 준 이름을 다른 이름으로");
            Ask(Relic, SpiritDialogueInput.Name);

            _source.RememberNaming(Relic, "달무리", DefaultName, DefaultName, true);
            Assert.That(ChangeOf(Relic), Is.EqualTo("name_" + NpcNaming.Restore), "기본 이름으로 되돌림");
        }

        [Test]
        public void UnknownDefaultNameFallsBackToThePersonaName()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", null, false);

            Assert.That(ChangeOf(Relic), Is.EqualTo("name_" + NpcNaming.First), "기본 이름을 몰라도 페르소나 이름으로 가른다");
        }

        [Test]
        public void SpiritWithoutPersonaReactsWithTheSharedLines()
        {
            Assume.That(_personas.Find(RelicWithoutPersona), Is.Null);
            _source.RememberNaming(RelicWithoutPersona, "기본이", "새이름", "기본이", false);

            Assert.That(ChangeOf(RelicWithoutPersona), Is.EqualTo("name_" + NpcNaming.First));
            SpiritDialogueLine line = Ask(RelicWithoutPersona, SpiritDialogueInput.Name);

            Assert.That(NamingLines(RelicWithoutPersona, "새이름"), Does.Contain(line.Text));
            Assert.That(_source.OwesNaming(RelicWithoutPersona), Is.False);
        }

        [Test]
        public void SavingTheSameNameLeavesNothing()
        {
            _source.RememberNaming(Relic, "솔바람", "솔바람", DefaultName, false);

            Assert.That(_source.OwesNaming(Relic), Is.False, "바뀐 것이 없으면 반응하지 않는다");
            Assert.That(_file.Text, Is.Null, "남길 것이 없으니 파일도 쓰지 않는다");
        }

        [Test]
        public void AskingWithoutARememberedNamingShowsNothing()
        {
            SpiritDialogueLine line = Ask(Relic, SpiritDialogueInput.Name);

            Assert.That(line.Text, Is.Null.Or.Empty, "남겨 둔 이름이 없으면 띄울 것이 없다");
        }

        // ---------- 여러 번 바꾸면 한 번으로 묶는다 ----------

        [Test]
        public void RenamesBeforeTheReactionAreBundledIntoOne()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            _source.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            Assert.That(input.PreviousSpiritName, Is.EqualTo(DefaultName), "바꾸기 전은 처음 이름이다");
            Assert.That(input.SpiritName, Is.EqualTo("달무리"), "지금 이름은 마지막 이름이다");
            Assert.That(ChangeOf(Relic), Is.EqualTo("name_" + NpcNaming.First), "기본 이름에서 달무리로: 처음 지어 준 것이다");

            Ask(Relic, SpiritDialogueInput.Name);
            Assert.That(_source.OwesNaming(Relic), Is.False, "한 번만 반응한다");
        }

        [Test]
        public void GoingBackToTheFirstNameClearsTheReaction()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            Assume.That(_source.OwesNaming(Relic), Is.True);

            _source.RememberNaming(Relic, "솔바람", DefaultName, DefaultName, true);

            Assert.That(_source.OwesNaming(Relic), Is.False, "처음 이름으로 돌아왔으니 바뀐 것이 없다");
            Assert.That(Saved(Relic), Is.Null, "파일에서도 지운다");
        }

        [Test]
        public void RenameAfterTheReactionStartsANewOne()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            Ask(Relic, SpiritDialogueInput.Name);

            _source.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);

            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            Assert.That(input.PreviousSpiritName, Is.EqualTo("솔바람"), "이미 보인 반응의 값이 다음 반응에 섞이지 않는다");
        }

        [Test]
        public void RenameWhileTheLineIsBeingMadeKeepsTheNewerReaction()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            // 대사를 만드는 사이(화면이 띄우기 전) 작업대의 늦은 저장 응답이 도착한 경우.
            NpcDialogueTurn turn = _service.Begin(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            NpcResponse made = _service.RequestAsync(turn, System.Threading.CancellationToken.None, null).Result;
            Assume.That(made.ShouldShow, Is.True);
            _source.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);

            _service.Finish(turn, made);

            Assert.That(_source.OwesNaming(Relic), Is.True, "예전 이름의 대사를 띄운 것으로 새 이름의 반응까지 지우지 않는다");
            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            Assert.That(input.SpiritName, Is.EqualTo("달무리"));
            Assert.That(Saved(Relic).naming.name, Is.EqualTo("달무리"), "파일에도 새 이름의 반응이 남아 있다");

            Ask(Relic, SpiritDialogueInput.Name);
            Assert.That(_source.OwesNaming(Relic), Is.False, "새 이름의 대사를 띄우면 지운다");
        }

        [Test]
        public void SavingTheSameNameAgainWhileTheLineIsBeingMadeStillClearsTheReaction()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            NpcDialogueTurn turn = _service.Begin(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            NpcResponse made = _service.RequestAsync(turn, System.Threading.CancellationToken.None, null).Result;
            Assume.That(made.ShouldShow, Is.True);
            string saved = _file.Text;
            // 대사를 만드는 사이 같은 이름을 한 번 더 저장했다. 달라진 것이 없다.
            _source.RememberNaming(Relic, "솔바람", "솔바람", DefaultName, false);
            Assert.That(_file.Text, Is.EqualTo(saved), "달라진 것이 없으면 다시 쓰지 않는다");

            _service.Finish(turn, made);

            Assert.That(_source.OwesNaming(Relic), Is.False, "이미 보인 반응을 다음에 또 보이지 않는다");
        }

        // ---------- 감사와 함께 ----------

        [Test]
        public void NamingAndThanksAreKeptApart()
        {
            _source.RememberAwakening(Relic);
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            _source.RememberCare(Relic, new SpiritDialogueState(Clarity.Faded, null, 0), Clarity.Clear);

            Ask(Relic, SpiritDialogueInput.Name);

            Assert.That(_source.OwesNaming(Relic), Is.False);
            Assert.That(_source.OwesAwakening(Relic), Is.True, "이름 짓기 반응을 보여도 감사는 남는다");
            Assert.That(_source.OwesThanks(Relic), Is.True);

            Ask(Relic, SpiritDialogueInput.Awaken);
            Ask(Relic, SpiritDialogueInput.Care);
            Assert.That(Saved(Relic), Is.Null, "모두 전한 뒤에는 남길 것이 없다");
        }

        // ---------- 앱을 다시 켜도 남는다 ----------

        [Test]
        public void ReactionSurvivesARestartAndIsClearedInTheFileOnceGiven()
        {
            _source.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);

            NpcMemorySaveData.Naming saved = Saved(Relic).naming;
            Assert.That(saved.pending, Is.True, "이름을 저장한 그 자리에서 남긴다");
            Assert.That(saved.previousName, Is.EqualTo(DefaultName));
            Assert.That(saved.name, Is.EqualTo("솔바람"));
            Assert.That(saved.defaultName, Is.EqualTo(DefaultName));
            Assert.That(saved.reset, Is.False);
            Assert.That(JsonUtility.FromJson<NpcMemorySaveData>(_file.Text).version, Is.EqualTo(NpcMemorySaveData.CurrentVersion));

            Restart();

            Assert.That(_source.OwesNaming(Relic), Is.True);
            NpcContextInput input = _service.InputFor(Relic, SpiritDialogueInput.Name, SpiritDialogueState.Unknown);
            Assert.That(input.SpiritName, Is.EqualTo("솔바람"));
            Assert.That(input.PreviousSpiritName, Is.EqualTo(DefaultName));

            Ask(Relic, SpiritDialogueInput.Name);
            Assert.That(Saved(Relic), Is.Null, "보인 뒤에는 파일에서도 지운다");

            Restart();
            Assert.That(_source.OwesNaming(Relic), Is.False);
        }

        [Test]
        public void OlderFilesAndUnusableEntriesOweNoNaming()
        {
            _file.Text = "{\"version\":4,\"spirits\":[{\"relicId\":2,\"awakenThanks\":true}," +
                         "{\"relicId\":8,\"naming\":{\"pending\":true,\"previousName\":\"같은이름\",\"name\":\"같은이름\"}}," +
                         "{\"relicId\":9,\"naming\":{\"pending\":false,\"name\":\"새이름\"}}]}";

            Restart();

            Assert.That(_source.OwesNaming(2), Is.False, "항목이 없는 예전 파일");
            Assert.That(_source.OwesAwakening(2), Is.True, "예전 파일의 다른 표시는 그대로 읽는다");
            Assert.That(_source.OwesNaming(8), Is.False, "바뀐 것이 없는 값은 띄울 수 없어 없는 것으로 본다");
            Assert.That(_source.OwesNaming(9), Is.False);
        }

        [Test]
        public void ArchiveKeepsNamingsOfSpiritsWithNothingElse()
        {
            var archive = new NpcMemoryArchive(_file);
            var namings = new Dictionary<int, NpcNamingReaction> { [Relic] = new NpcNamingReaction(null, "솔바람", "  ", true) };
            archive.Save(new NpcMemoryStore(), new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, NpcCareThanks>(),
                new int[0], namings);

            Assert.That(archive.TryLoad(out _, out _, out _, out IReadOnlyCollection<int> awakenings,
                out IReadOnlyDictionary<int, NpcNamingReaction> loaded), Is.True);
            Assert.That(awakenings, Is.Empty);
            Assert.That(loaded.Keys, Is.EqualTo(new[] { Relic }));
            Assert.That(loaded[Relic].PreviousName, Is.Null, "모르는 값은 빈 글로 적고 모르는 값으로 읽는다");
            Assert.That(loaded[Relic].Name, Is.EqualTo("솔바람"));
            Assert.That(loaded[Relic].DefaultName, Is.Null);
            Assert.That(loaded[Relic].Reset, Is.True);

            // 이름 짓기 반응을 넘기지 않는 예전 방식으로 남기면 없는 것으로 쓴다.
            archive.Save(new NpcMemoryStore(), new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, NpcCareThanks>(),
                new int[0]);
            Assert.That(archive.TryLoad(out _, out _, out _, out _, out loaded), Is.True);
            Assert.That(loaded, Is.Empty);
        }

        // ---------- 인자 검사와 빈 구현 ----------

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _source.RememberNaming(0, "가", "나", null, false));
            var archive = new NpcMemoryArchive(_file);
            Assert.Throws<ArgumentNullException>(() => archive.Save(new NpcMemoryStore(),
                new Dictionary<int, IReadOnlyList<int>>(), new Dictionary<int, NpcCareThanks>(), new int[0], null));

            var silent = new SilentSpiritDialogueSource();
            silent.RememberNaming(Relic, "가", "나", null, false);
            Assert.That(silent.OwesNaming(Relic), Is.False, "대사가 없는 빈 구현은 반응을 남기지 않는다");
            Assert.Throws<ArgumentOutOfRangeException>(() => silent.RememberNaming(0, "가", "나", null, false));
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
