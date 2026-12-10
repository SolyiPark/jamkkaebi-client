using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 이름을 고치는 화면을 열 때 이름 짓기 반응의 대사를 미리 만드는 길을 확인한다: 미리 만드는 견본이 이름을 저장한 뒤 화면이 청하는
    /// 요청과 같은 상황인지, 만들어 둔 대사가 실제 이름으로 채워져 나오는지, 만들 일이 없는 구성에서 아무 일도 하지 않는지.
    /// 실제 모델과 LLMUnity는 돌리지 않는다. 모델 런타임은 받은 이름을 넣은 정해진 대사를 바로 돌려주는 대역이다.
    /// 기기에서 이름을 치는 동안 대사가 다 만들어지는지, 실제 모델의 대사가 검사를 얼마나 통과하는지는 여기서 알 수 없다.
    /// </summary>
    public class NpcNamingPrefetchTests
    {
        private const int Relic = 2;
        // 패키지 자료에서 정령 2의 페르소나 이름이자 서버 시드의 기본 이름.
        private const string DefaultName = "향산이";
        private const int PlainRelic = 99; // 패키지 자료에 페르소나가 없는 번호
        private const int WaitMs = 20000;
        // 일어나지 않아야 하는 일을 지켜보는 시간.
        private const int QuietMs = 300;

        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private ForbiddenCatalog _forbidden;
        private NamingBackend _backend;
        private NpcDialogueService _service;

        [SetUp]
        public void SetUp()
        {
            // 한국 시간 2026-12-01 12시.
            _clock = new GameClock(() => new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), () => TimeSpan.Zero);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            _forbidden = NpcContentLoader.FromResources<ForbiddenCatalog>("Npc/forbidden");
            Assume.That(_personas.Find(Relic)?.name, Is.EqualTo(DefaultName));
            Assume.That(_personas.Find(PlainRelic), Is.Null);
            _backend = new NamingBackend();
        }

        [TearDown]
        public void TearDown() => _service?.Dispose();

        /// <summary>모델 없이 만든다. 견본의 상황만 볼 때 쓴다.</summary>
        private void StartWithoutModel() =>
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, null, _forbidden);

        private void Start(bool prefetches)
        {
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", prefetches);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, null);
            Assert.That(_service.ModelLoad.Wait(WaitMs), Is.True);
        }

        private static SpiritDialogueState State() => new SpiritDialogueState(Clarity.Clear, null, 3);

        private static bool WaitFor(Func<bool> condition, int milliseconds = WaitMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline) return false;
                Thread.Sleep(10);
            }
            return true;
        }

        /// <summary>이름을 고치는 화면을 열었을 때 미리 만들 견본들의 상황(보관 열쇠).</summary>
        private List<string> TemplateKeys(string currentName) =>
            _service.NamingTemplates(Relic, State(), currentName, DefaultName).Select(NpcLineCache.TemplateKeyOf).ToList();

        /// <summary>남겨 둔 이름 짓기 반응을 화면이 청할 때의 요청. 띄우지 않고 마무리해 남겨 둔 반응은 그대로다.</summary>
        private ReactionRequest AskedRequest()
        {
            NpcDialogueTurn turn = _service.Begin(Relic, SpiritDialogueInput.Name, State());
            _service.Finish(turn, null);
            return turn.Context.Request;
        }

        /// <summary>보관한 미리 만든 대사 수. 디버그 화면이 읽는 한 줄에서 얻는다.</summary>
        private int StoredLines()
        {
            Match match = Regex.Match(_service.ReportProgress(), @"보관한 대사 (\d+)개");
            return match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        // ---------- 견본과 화면이 청하는 요청의 상황 ----------

        [Test]
        public void TemplatesForADefaultNameMatchTheFirstNamingTheScreenAsksFor()
        {
            StartWithoutModel();
            List<string> keys = TemplateKeys(DefaultName);
            Assert.That(keys, Is.Not.Empty);
            Assert.That(keys, Is.Unique, "상황마다 견본 하나다");

            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            ReactionRequest asked = AskedRequest();

            Assert.That(asked.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.First));
            Assert.That(keys, Does.Contain(NpcLineCache.TemplateKeyOf(asked)), "견본 이름으로 만든 대사를 실제 이름의 요청이 같은 상황으로 찾는다");
        }

        [Test]
        public void TemplatesForAGivenNameMatchBothARenameAndARestore()
        {
            StartWithoutModel();
            List<string> keys = TemplateKeys("솔바람");

            _service.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);
            ReactionRequest renamed = AskedRequest();
            Assert.That(renamed.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.Rename));
            Assert.That(keys, Does.Contain(NpcLineCache.TemplateKeyOf(renamed)));

            StartAgainWithoutModel();
            _service.RememberNaming(Relic, "솔바람", DefaultName, DefaultName, true);
            ReactionRequest restored = AskedRequest();
            Assert.That(restored.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.Restore));
            Assert.That(keys, Does.Contain(NpcLineCache.TemplateKeyOf(restored)), "지어 준 이름이 보이는 화면은 되돌림의 대사도 만들어 둔다");
        }

        private void StartAgainWithoutModel()
        {
            _service.Dispose();
            StartWithoutModel();
        }

        // ---------- 로딩 때 알리기(Expect)에 든 이름 짓기 견본 (npc-v0.10.0) ----------

        /// <summary>로딩 때 그 정령을 알리며 미리 만들 견본 가운데 이름 짓기 반응의 것.</summary>
        private List<ReactionRequest> LoadingNamingTemplates(string currentName) =>
            _service.ExpectedTemplates(Relic, State(), currentName, DefaultName)
                .Where(template => template.FindFact(NpcFactKeys.NameChange) != null).ToList();

        [Test]
        public void LoadingTemplatesForAGivenNameAreARenameNotAFirstNaming()
        {
            StartWithoutModel();
            List<ReactionRequest> naming = LoadingNamingTemplates("솔바람");
            Assert.That(naming, Is.Not.Empty, "npc-v0.10.0부터 로딩 때의 견본에 이름 짓기가 든다");
            Assert.That(naming.Select(template => template.FindFact(NpcFactKeys.NameChange)), Has.None.EqualTo(NpcNaming.First),
                "이미 이름을 지어 준 정령에게 처음 지어 줌의 대사를 만들지 않는다");

            _service.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);
            ReactionRequest renamed = AskedRequest();
            Assert.That(naming.Select(NpcLineCache.TemplateKeyOf), Does.Contain(NpcLineCache.TemplateKeyOf(renamed)),
                "로딩 때 만든 대사를 이름을 바꾼 뒤의 요청이 같은 상황으로 찾는다");
        }

        [Test]
        public void LoadingTemplatesForADefaultNameAreTheFirstNaming()
        {
            StartWithoutModel();
            List<ReactionRequest> naming = LoadingNamingTemplates(DefaultName);
            Assert.That(naming, Is.Not.Empty);
            Assert.That(naming.Select(template => template.FindFact(NpcFactKeys.NameChange)), Has.All.EqualTo(NpcNaming.First));

            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            Assert.That(naming.Select(NpcLineCache.TemplateKeyOf), Does.Contain(NpcLineCache.TemplateKeyOf(AskedRequest())));
        }

        [Test]
        public void LoadingTemplatesKeepTheFirstNamingThatIsStillOwed()
        {
            StartWithoutModel();
            // 처음 지어 준 이름을 저장했지만 반응을 아직 보이지 못했다. 서버는 이미 새 이름을 준다.
            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            List<ReactionRequest> naming = LoadingNamingTemplates("솔바람");

            ReactionRequest asked = AskedRequest();
            Assert.That(asked.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.First));
            Assert.That(naming.Select(NpcLineCache.TemplateKeyOf), Does.Contain(NpcLineCache.TemplateKeyOf(asked)),
                "남아 있는 반응은 처음 지어 줌이므로, 이름을 고치는 화면과 같은 규칙으로 그 반응의 견본을 만든다");
        }

        [Test]
        public void TemplatesFollowTheFirstNameOfAReactionThatHasNotBeenShownYet()
        {
            StartWithoutModel();
            // 처음 지어 준 이름의 반응을 아직 보이지 못했다. 화면에는 지어 준 이름이 보인다.
            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);

            List<string> keys = TemplateKeys("솔바람");

            // 보이기 전에 다시 바꾼 이름은 한 번의 반응으로 묶이고, 그 반응은 처음 이름(기본 이름)에서 바뀐 것이라 처음 지어 줌이다.
            _service.RememberNaming(Relic, "솔바람", "달무리", DefaultName, false);
            ReactionRequest asked = AskedRequest();
            Assert.That(asked.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.First));
            Assert.That(keys, Does.Contain(NpcLineCache.TemplateKeyOf(asked)), "화면의 이름이 아니라 남겨 둔 반응의 처음 이름으로 견본을 만든다");
        }

        [Test]
        public void TemplatesUseTheDefaultNameGivenNowOverTheOneOfAReactionLeftBehind()
        {
            StartWithoutModel();
            // 처음 지어 준 이름의 반응을 남긴 뒤 서버가 알려 주는 기본 이름이 달라졌다.
            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);

            List<string> keys = _service.NamingTemplates(Relic, State(), "솔바람", "달무리").Select(NpcLineCache.TemplateKeyOf).ToList();

            // 저장할 때 반응은 새로 받은 기본 이름을 먼저 쓴다. 그 이름으로 비워 저장하면 되돌림이다.
            _service.RememberNaming(Relic, "솔바람", "달무리", "달무리", true);
            ReactionRequest asked = AskedRequest();
            Assert.That(asked.FindFact(NpcFactKeys.NameChange), Is.EqualTo(NpcNaming.Restore));
            Assert.That(keys, Does.Contain(NpcLineCache.TemplateKeyOf(asked)), "견본도 반응과 같은 순서로 기본 이름을 고른다");
        }

        [Test]
        public void SpiritWithoutPersonaHasNoTemplatesAndBadArgumentsAreRejected()
        {
            StartWithoutModel();

            Assert.That(_service.NamingTemplates(PlainRelic, State(), "기본이", "기본이"), Is.Empty);
            Assert.That(_service.NamingTemplates(Relic, State(), null, null), Is.Not.Empty, "이름을 몰라도 페르소나의 이름을 기본 이름으로 보고 만든다");
            Assert.Throws<ArgumentOutOfRangeException>(() => _service.NamingTemplates(0, State(), DefaultName, DefaultName));
            Assert.Throws<ArgumentNullException>(() => _service.NamingTemplates(Relic, null, DefaultName, DefaultName));
            Assert.Throws<ArgumentOutOfRangeException>(() => _service.ExpectNaming(0, State(), DefaultName, DefaultName));
            Assert.Throws<ArgumentNullException>(() => _service.ExpectNaming(Relic, null, DefaultName, DefaultName));

            var silent = new SilentSpiritDialogueSource();
            silent.ExpectNaming(Relic, State(), DefaultName, DefaultName);
            Assert.Throws<ArgumentOutOfRangeException>(() => silent.ExpectNaming(0, State(), DefaultName, DefaultName));
            Assert.Throws<ArgumentNullException>(() => silent.ExpectNaming(Relic, null, DefaultName, DefaultName));
        }

        // ---------- 미리 만들기와 꺼내 쓰기 ----------

        [Test]
        public void LineMadeWhileTheNameIsTypedIsServedWithTheSavedName()
        {
            Start(prefetches: true);
            var source = new NpcSpiritDialogueSource(_service);
            int templates = _service.NamingTemplates(Relic, State(), DefaultName, DefaultName).Count;

            source.ExpectNaming(Relic, State(), DefaultName, DefaultName);

            Assert.That(WaitFor(() => _backend.NamingCalls > 0), Is.True, "화면을 열면 뒤에서 이름 짓기 대사를 만들기 시작한다");
            Assert.That(WaitFor(() => StoredLines() > 0), Is.True, "견본 이름으로 만든 대사를 보관한다");

            _service.RememberNaming(Relic, DefaultName, "솔바람", DefaultName, false);
            NpcDialogueTurn turn = _service.Begin(Relic, SpiritDialogueInput.Name, State());
            Assume.That(turn.Context.Request.FindFact(NpcFactKeys.NameHook), Is.Null, "보통 이름의 견본을 쓰는 이름이어야 한다");
            // 보통 이름의 견본이 찰 때까지 기다린다(견본은 하나씩 차례로 만든다).
            Assert.That(WaitFor(() => _backend.SampleNames.Contains("누리봄")), Is.True);
            Assert.That(WaitFor(() => _backend.Idle(QuietMs)), Is.True, "상황마다 1개씩만 만들고 멈춘다");
            int callsBeforeAsking = _backend.Calls;

            Task<NpcResponse> asking = _service.RequestAsync(turn, CancellationToken.None, null);
            Assert.That(asking.Wait(WaitMs), Is.True);
            NpcResponse response = asking.Result;
            _service.Finish(turn, response);

            Assert.That(NpcRequestManager.IsPrefetched(response), Is.True, $"미리 만든 대사로 바로 답한다. 실제: {response.Note}");
            Assert.That(_backend.Calls, Is.EqualTo(callsBeforeAsking), "답하느라 모델을 다시 부르지 않는다");
            Assert.That(response.Reaction.Line, Does.Contain("솔바람"), "이름 칸을 저장한 이름으로 채운다");
            Assert.That(response.Reaction.Line, Does.Not.Contain("누리봄"), "견본 이름은 남지 않는다");
            Assert.That(_service.OwesNaming(Relic), Is.False, "띄웠으니 보인 것이다");
            Assert.That(StoredLines(), Is.LessThanOrEqualTo(templates), "드물게 쓰는 반응이라 보관 한도까지 채우지 않는다");
        }

        [Test]
        public void NothingIsMadeAheadWithoutAPrefetchingModelOrAPersona()
        {
            Start(prefetches: false);
            _service.ExpectNaming(Relic, State(), DefaultName, DefaultName);
            Assert.That(WaitFor(() => _backend.Calls > 0 || _backend.Prepares > 0, QuietMs), Is.False,
                "LM Studio 같은 그 자리 생성 모델은 미리 만들지도 미리 읽히지도 않는다");

            _service.Dispose();
            Start(prefetches: true);
            _service.ExpectNaming(PlainRelic, State(), "기본이", "기본이");
            Assert.That(WaitFor(() => _backend.Calls > 0 || _backend.Prepares > 0, QuietMs), Is.False,
                "페르소나가 없는 정령은 모델을 쓰지 않는다");

            _service.Dispose();
            StartWithoutModel();
            _service.ExpectNaming(Relic, State(), DefaultName, DefaultName);
            Assert.That(_service.MakesLinesAhead, Is.False, "모델이 없으면 할 일이 없다");
        }

        [Test]
        public void ExpectingANamingReadsThatSpiritIntoTheModelFirst()
        {
            Start(prefetches: true);

            _service.ExpectNaming(Relic, State(), DefaultName, DefaultName);

            Assert.That(WaitFor(() => _backend.Prepares > 0), Is.True,
                "그 정령의 말투를 먼저 읽힌다. 읽히지 않으면 모델이 다른 정령을 읽어 둔 동안 미리 만들기가 미뤄진다");
        }

        /// <summary>
        /// 이름 짓기 프롬프트에는 받은 이름을 넣은 대사를, 그 밖의 프롬프트에는 인사를 바로 돌려주는 모델 런타임 대역.
        /// 돌려주는 대사는 패키지의 출력 검사를 통과하도록 고른 한 문장이다. 실제 모델의 대사가 아니다.
        /// </summary>
        private sealed class NamingBackend : INpcModelBackend
        {
            private static readonly Regex GivenName = new Regex(@"받은 이름\W{0,4}([가-힣A-Za-z0-9]+)", RegexOptions.CultureInvariant);

            private readonly object _gate = new object();
            private readonly HashSet<string> _sampleNames = new HashSet<string>();
            private int _calls;
            private int _namingCalls;
            private int _prepares;
            private long _lastCallTicks = DateTime.UtcNow.Ticks;
            private volatile bool _loaded;

            public int Calls => Volatile.Read(ref _calls);
            public int NamingCalls => Volatile.Read(ref _namingCalls);
            public int Prepares => Volatile.Read(ref _prepares);
            public bool IsLoaded => _loaded;

            /// <summary>이름 짓기 프롬프트에서 읽은 견본 이름들.</summary>
            public HashSet<string> SampleNames
            {
                get { lock (_gate) return new HashSet<string>(_sampleNames); }
            }

            /// <summary>마지막으로 불린 뒤 이만큼(ms) 조용했는지.</summary>
            public bool Idle(int milliseconds) =>
                DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastCallTicks) > TimeSpan.FromMilliseconds(milliseconds).Ticks;

            public Task LoadAsync(CancellationToken ct)
            {
                _loaded = true;
                return Task.CompletedTask;
            }

            public void Unload() => _loaded = false;

            public Task<string> CompleteAsync(NpcPrompt prompt, CancellationToken ct)
            {
                Interlocked.Increment(ref _calls);
                Interlocked.Exchange(ref _lastCallTicks, DateTime.UtcNow.Ticks);
                Match match = GivenName.Match(prompt.User ?? "");
                if (!match.Success)
                    return Task.FromResult("{\"action\":\"greet\",\"target\":\"player\",\"line\":\"호호, 왔구나!\"}");

                Interlocked.Increment(ref _namingCalls);
                string name = match.Groups[1].Value;
                lock (_gate) _sampleNames.Add(name);
                return Task.FromResult("{\"action\":\"like_name\",\"target\":\"player\",\"line\":\"" + name + ", 소리가 참 좋아서 신나!\"}");
            }

            public Task PrepareAsync(string system, CancellationToken ct)
            {
                Interlocked.Increment(ref _prepares);
                return Task.CompletedTask;
            }
        }
    }
}
