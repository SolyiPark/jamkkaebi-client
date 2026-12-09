using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 대사 서비스에 모델을 붙였을 때의 흐름을 확인한다: 모델을 기다리는 동안의 생각 중 글, 모델의 대사, 준비 실패·시간 초과 때의 기본 대사,
    /// 기다리는 중의 취소, 미리 읽기, 그리고 LM Studio에 보내는 요청의 모양.
    /// 실제 모델이나 LM Studio 서버는 쓰지 않는다. 모델 런타임과 HTTP 응답은 테스트가 정하는 대역이다.
    /// </summary>
    public class NpcDialogueModelTests
    {
        // 페르소나가 있어 모델로 대사를 만드는 정령과, 없어서 늘 공용 기본 대사인 정령.
        private const int PersonaRelic = 9;
        private const int PlainRelic = 99; // 패키지 자료에 없는 번호(npc-v0.4.0부터 1~9 모두 자료가 있다)
        private const int WaitMs = 5000;

        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private ForbiddenCatalog _forbidden;
        private FakeBackend _backend;
        private NpcDialogueService _service;
        private NpcSpiritDialogueSource _source;

        [SetUp]
        public void SetUp()
        {
            _clock = new GameClock(() => new DateTime(2026, 11, 29, 3, 0, 0, DateTimeKind.Utc), () => TimeSpan.Zero);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            _forbidden = NpcContentLoader.FromResources<ForbiddenCatalog>("Npc/forbidden");
            Assume.That(_forbidden, Is.Not.Null, "패키지의 금칙어 자료");
            Assume.That(_personas.Find(PersonaRelic), Is.Not.Null);
            Assume.That(_personas.Find(PlainRelic), Is.Null);
            _backend = new FakeBackend();
        }

        [TearDown]
        public void TearDown()
        {
            _source?.Dispose();
        }

        private void Start(TimeSpan? timeout = null)
        {
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                timeout ?? TimeSpan.FromSeconds(30), "테스트 모델");
            Start(model);
        }

        private void Start(NpcDialogueModel model)
        {
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model);
            _source = new NpcSpiritDialogueSource(_service);
            Assert.That(_service.ModelLoad.Wait(WaitMs), Is.True, "모델 올리기가 끝나야 한다(실패로 끝나도 된다)");
        }

        private static string Out(string action, string line) =>
            "{\"action\":\"" + action + "\",\"target\":\"player\",\"line\":\"" + line + "\"}";

        private static SpiritDialogueState ClearState() =>
            new SpiritDialogueState(Clarity.Clear, new DateTime(2026, 11, 20, 3, 0, 0, DateTimeKind.Utc), 0);

        /// <summary>조건이 될 때까지 화면의 프레임을 넘기듯 코루틴을 돌린다. 모델 쪽 일은 다른 스레드에서 이어진다.</summary>
        private static bool Pump(IEnumerator routine, Func<bool> until)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMs);
            while (!until())
            {
                if (!routine.MoveNext()) return until();
                if (DateTime.UtcNow > deadline) return false;
                Thread.Sleep(5);
            }
            return true;
        }

        private static bool Finish(IEnumerator routine)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMs);
            while (routine.MoveNext())
            {
                if (DateTime.UtcNow > deadline) return false;
                Thread.Sleep(5);
            }
            return true;
        }

        private static bool WaitFor(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMs);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline) return false;
                Thread.Sleep(5);
            }
            return true;
        }

        // ---------- 모델의 대사와 생각 중 글 ----------

        [Test]
        public void ModelLineReplacesTheThinkingTextOnceItArrives()
        {
            const string modelLine = "히힛, 드디어 왔구나!";
            _backend.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start();
            Assume.That(_service.ModelReady, Is.True);
            var thinking = new List<string>();
            SpiritDialogueLine received = null;

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; }, thinking.Add);

            Assert.That(Pump(routine, () => thinking.Count > 0), Is.True, "모델을 기다리게 되면 생각 중 글을 알린다");
            Assert.That(thinking, Is.EqualTo(new[] { "음..." }));
            Assert.That(received, Is.Null, "모델이 답하기 전에는 대사를 돌려주지 않는다");

            _backend.Gate.SetResult(Out(NpcActions.Greet, modelLine));

            Assert.That(Finish(routine), Is.True);
            Assert.That(received, Is.Not.Null);
            Assert.That(received.Text, Is.EqualTo(modelLine), "기본 대사가 아니라 모델이 만든 대사를 띄운다");
            Assert.That(thinking, Has.Count.EqualTo(1), "생각 중 글은 한 번만 알린다");
            Assert.That(_backend.Calls, Is.EqualTo(1));
        }

        [Test]
        public void StoriesAndSpiritsWithoutPersonaNeverCallTheModel()
        {
            Start();
            var thinking = new List<string>();

            foreach ((int relicId, SpiritDialogueInput input) in new[]
                     {
                         (PersonaRelic, SpiritDialogueInput.ListenStory), (PlainRelic, SpiritDialogueInput.Tap),
                         (PlainRelic, SpiritDialogueInput.AskStatus)
                     })
            {
                SpiritDialogueLine received = null;
                IEnumerator routine = _source.Request(relicId, input, ClearState(), line => { received = line; return true; }, thinking.Add);
                Assert.That(Finish(routine), Is.True);
                Assert.That(received.IsSilent, Is.False, $"{relicId} {input}");
            }

            Assert.That(_backend.Calls, Is.Zero, "이야기는 고정 대사, 페르소나 없는 정령은 공용 기본 대사다");
            Assert.That(thinking, Is.Empty, "모델을 기다리지 않으면 생각 중 글도 없다");
        }

        // ---------- 모델을 쓰지 못할 때 ----------

        [Test]
        public void ModelThatFailedToLoadFallsBackToDefaultLinesAtOnce()
        {
            _backend.LoadFailure = new InvalidOperationException("연결할 수 없다");
            LogAssert.Expect(LogType.Warning, new Regex("NPC 대사 모델을 준비하지 못해 기본 대사로 답합니다.*테스트 모델.*연결할 수 없다"));
            Start();
            Assert.That(_service.ModelReady, Is.False);
            var thinking = new List<string>();
            SpiritDialogueLine received = null;

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; }, thinking.Add);

            Assert.That(routine.MoveNext(), Is.False, "기다리지 않고 그 자리에서 답한다");
            Assert.That(received.IsSilent, Is.False);
            Assert.That(_lines.Find(PersonaRelic).FindLines(NpcActions.Greet, ""), Does.Contain(received.Text));
            Assert.That(received.IsForgotLine, Is.False, "모델을 부르지 않은 기본 대사는 까먹은 말이 아니다");
            Assert.That(thinking, Is.Empty);
            Assert.That(_backend.Calls, Is.Zero);
        }

        [Test]
        public void ModelThatIsTooSlowGivesWayToAForgotLine()
        {
            _backend.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start(TimeSpan.FromMilliseconds(150));
            var thinking = new List<string>();
            SpiritDialogueLine received = null;
            // 시간 초과는 모델의 결과 없이 넘어간다. 그때도 기본 대사로 대신한 이유를 콘솔에 남긴다.
            LogAssert.Expect(LogType.Log, new Regex($"도깨비 {PersonaRelic}의 대사를 모델 대신 기본 대사로 답했습니다.*시간 초과"));

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; }, thinking.Add);

            Assert.That(Finish(routine), Is.True, "한도를 넘기면 모델을 더 기다리지 않는다");
            Assert.That(received, Is.Not.Null);
            // 모델을 부른 뒤의 실패라 기본 대사 대신 까먹은 말을 띄운다 (npc 0.7.0 ForgetOnFailure 기본값)
            Assert.That(NpcRequestManager.ForgotLines, Does.Contain(received.Text));
            Assert.That(received.IsForgotLine, Is.True, "화면이 실망한 목소리를 내도록 까먹은 말이라고 알린다");
            Assert.That(thinking, Is.EqualTo(new[] { "음..." }), "기다리는 동안에는 생각 중 글이 떠 있었다");
        }

        [Test]
        public void ModelOutputThatFailsTheChecksIsNotShown()
        {
            // 금칙어(밀어내기)가 든 대사. 출력 검사에 걸려 까먹은 말로 넘어간다.
            _backend.Reply = Out(NpcActions.Greet, "저리 가, 귀찮아.");
            Start();
            SpiritDialogueLine received = null;
            // 화면만 봐서는 기본 대사인지 알 수 없으므로, 모델의 대사를 버린 이유를 콘솔에 남긴다.
            LogAssert.Expect(LogType.Log, new Regex($"도깨비 {PersonaRelic}의 대사를 모델 대신 기본 대사로 답했습니다.*InvalidOutput"));

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; });

            Assert.That(Finish(routine), Is.True);
            Assert.That(received.Text, Does.Not.Contain("저리 가"));
            Assert.That(NpcRequestManager.ForgotLines, Does.Contain(received.Text));
            Assert.That(received.IsForgotLine, Is.True);
            Assert.That(_backend.Calls, Is.GreaterThan(0), "모델은 불렀다");
        }

        // ---------- 기다리는 중의 취소 ----------

        [Test]
        public void ClosingWhileTheModelIsThinkingDeliversNothingAndStopsTheModel()
        {
            _backend.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start();
            int delivered = 0;
            var thinking = new List<string>();
            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                _ => { delivered++; return true; }, thinking.Add);
            Assume.That(Pump(routine, () => thinking.Count > 0), Is.True);

            _source.Cancel(PersonaRelic);

            Assert.That(routine.MoveNext(), Is.False, "취소된 요청의 코루틴은 바로 끝난다");
            Assert.That(delivered, Is.Zero);
            Assert.That(WaitFor(() => _backend.Gate.Task.IsCanceled), Is.True, "모델에 가 있던 생성도 멈춘다");

            // 늦게라도 답이 오지 않는다.
            Thread.Sleep(50);
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(delivered, Is.Zero);
        }

        // ---------- 미리 읽기 ----------

        [Test]
        public void PrepareReadsTheSpiritsSystemPromptAheadOfTheFirstLine()
        {
            Start();

            _source.Prepare(PlainRelic);
            _source.Prepare(PersonaRelic);

            Assert.That(WaitFor(() => _backend.Prepared.Count > 0), Is.True, "화면을 열 때 그 정령의 말투를 모델에 미리 읽힌다");
            Thread.Sleep(50);
            Assert.That(_backend.Prepared, Has.Count.EqualTo(1), "페르소나가 없는 정령은 모델을 쓰지 않아 읽힐 것이 없다");
            Assert.That(_backend.Prepared[0], Is.EqualTo(new PromptAssembler(_personas, _actions).SystemFor(PersonaRelic)),
                "그 정령의 시스템 프롬프트 그대로다. 글자가 하나라도 다르면 모델이 이어 읽지 못한다");
        }

        [Test]
        public void ClosingBeforeAnyRequestStillStopsThePrepare()
        {
            // 화면을 열어 미리 읽기는 시작했지만, 상세 조회가 끝나기 전이라 대사 요청은 아직 보내지 않았다.
            _backend.PrepareGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start();
            _source.Prepare(PersonaRelic);
            Assume.That(WaitFor(() => _backend.Prepared.Count > 0), Is.True);
            Assume.That(_backend.PrepareGate.Task.IsCompleted, Is.False);

            // 다른 정령을 닫는 것으로는 멈추지 않는다.
            _source.Cancel(PlainRelic);
            Thread.Sleep(30);
            Assert.That(_backend.PrepareGate.Task.IsCompleted, Is.False);

            _source.Cancel(PersonaRelic);

            Assert.That(WaitFor(() => _backend.PrepareGate.Task.IsCanceled), Is.True,
                "보낸 요청이 없어도 닫을 때의 취소가 미리 읽기를 멈춘다");
        }

        [Test]
        public void FirstRequestDoesNotCancelThePrepare()
        {
            // 화면을 열며 시작한 미리 읽기가 아직 돌고 있는데 상세 조회가 끝나 첫 대사를 요청했다.
            _backend.PrepareGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start();
            _source.Prepare(PersonaRelic);
            Assume.That(WaitFor(() => _backend.Prepared.Count > 0), Is.True);
            SpiritDialogueLine received = null;

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; });
            // 요청을 보낸 뒤에도 미리 읽기가 그대로 도는지 본다. 줄을 세우는 것은 모델 런타임의 일이라 이 대역은 기다리게 하지 않는다.
            for (int i = 0; i < 10 && routine.MoveNext(); i++) Thread.Sleep(5);
            Thread.Sleep(50);

            Assert.That(_backend.PrepareGate.Task.IsCanceled, Is.False,
                "첫 대사 요청이 미리 읽기를 멈추면 미리 읽혀 둔 것이 쓸모없어진다");

            _backend.PrepareGate.SetResult(true);

            Assert.That(Finish(routine), Is.True);
            Assert.That(received, Is.Not.Null);
            Assert.That(received.IsSilent, Is.False);
            Assert.That(_backend.PrepareGate.Task.IsCanceled, Is.False, "대사를 띄운 뒤에도 미리 읽기를 멈춘 적이 없다");
        }

        [Test]
        public void PrepareDoesNothingWithoutAModelOrBeforeItIsReady()
        {
            _backend.LoadFailure = new InvalidOperationException("꺼져 있음");
            LogAssert.Expect(LogType.Warning, new Regex("준비하지 못해"));
            Start();
            _source.Prepare(PersonaRelic);

            var withoutModel = new NpcSpiritDialogueSource(new NpcDialogueService(_personas, _lines, _actions, _clock));
            withoutModel.Prepare(PersonaRelic);
            withoutModel.Dispose();

            Thread.Sleep(50);
            Assert.That(_backend.Prepared, Is.Empty);
        }

        // ---------- 정리 ----------

        [Test]
        public void DisposeUnloadsTheModelAndDropsPendingRequests()
        {
            _backend.Gate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Start();
            int delivered = 0;
            var thinking = new List<string>();
            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                _ => { delivered++; return true; }, thinking.Add);
            Assume.That(Pump(routine, () => thinking.Count > 0), Is.True);

            _source.Dispose();
            _source.Dispose();

            Assert.That(_backend.Unloads, Is.GreaterThan(0), "셸이 내려가면 모델을 내린다");
            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(delivered, Is.Zero);
            _source.Prepare(PersonaRelic);
            Thread.Sleep(30);
            Assert.That(_backend.Prepared, Is.Empty, "정리한 뒤에는 모델을 부르지 않는다");
        }

        // ---------- LM Studio ----------

        [Test]
        public void LmStudioModelTalksToTheLocalServerAndUsesItsLine()
        {
            const string modelLine = "히힛, 드디어 왔구나!";
            var http = new FakeLmStudio("kanana-1.5-2.1b-instruct") { Line = Out(NpcActions.Greet, modelLine) };
            NpcDialogueModel model = NpcDialogueModel.LmStudio(" kanana-1.5-2.1b-instruct ", _personas, _actions, _forbidden, http);
            Assert.That(model.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
            Assert.That(model.Description, Is.EqualTo("LM Studio http://127.0.0.1:1234 kanana-1.5-2.1b-instruct"));

            Start(model);

            Assert.That(_service.ModelReady, Is.True);
            Assert.That(http.Requests[0], Is.EqualTo("GET http://127.0.0.1:1234/v1/models"), "localhost가 아니라 127.0.0.1로 붙는다");
            Assert.That(http.Requests[1], Is.EqualTo("POST http://127.0.0.1:1234/v1/chat/completions"), "모델을 미리 올려 둔다");

            SpiritDialogueLine received = null;
            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; });
            Assert.That(Finish(routine), Is.True);

            Assert.That(received.Text, Is.EqualTo(modelLine));
            string body = http.Bodies[http.Bodies.Count - 1];
            Assert.That(body, Does.Contain("\"model\":\"kanana-1.5-2.1b-instruct\""));
            // 스키마 없이는 Kanana가 대사만 답해 출력 검사기(JSON 객체만 받음)가 모델의 대사를 모두 버린다.
            Assert.That(body, Does.Contain("response_format"), "Kanana에도 JSON 스키마를 넘긴다");
        }

        [Test]
        public void LmStudioSendsTheJsonSchemaToOtherModels()
        {
            var http = new FakeLmStudio("google/gemma-4-e2b") { Line = Out(NpcActions.Greet, "히힛, 왔구나!") };
            Start(NpcDialogueModel.LmStudio("google/gemma-4-e2b", _personas, _actions, _forbidden, http));

            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(), _ => true);
            Assert.That(Finish(routine), Is.True);

            Assert.That(http.Bodies[http.Bodies.Count - 1], Does.Contain("response_format"));
        }

        [Test]
        public void LmStudioWithoutThatModelOrTurnedOffLeavesTheGameOnDefaultLines()
        {
            var otherModel = new FakeLmStudio("다른 모델");
            LogAssert.Expect(LogType.Warning, new Regex("준비하지 못해 기본 대사로 답합니다.*LM Studio"));
            Start(NpcDialogueModel.LmStudio("google/gemma-4-e2b", _personas, _actions, _forbidden, otherModel));
            Assert.That(_service.ModelReady, Is.False);
            _source.Dispose();

            var turnedOff = new FakeLmStudio("google/gemma-4-e2b") { Failure = new HttpRequestException("연결이 거부됨") };
            LogAssert.Expect(LogType.Warning, new Regex("준비하지 못해 기본 대사로 답합니다.*LM Studio"));
            Start(NpcDialogueModel.LmStudio("google/gemma-4-e2b", _personas, _actions, _forbidden, turnedOff));
            Assert.That(_service.ModelReady, Is.False);

            SpiritDialogueLine received = null;
            IEnumerator routine = _source.Request(PersonaRelic, SpiritDialogueInput.Tap, ClearState(),
                line => { received = line; return true; });
            Assert.That(routine.MoveNext(), Is.False, "LM Studio가 꺼져 있어도 화면은 달라지지 않는다");
            Assert.That(received.IsSilent, Is.False);
        }

        [Test]
        public void ModelIsOnlyAttachedWhenTheEditorVariableIsSet()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(NpcDialogueModel.LmStudioModelVariable)))
                Assert.Ignore("이 PC에 LM Studio 환경 변수가 설정돼 있습니다.");

            NpcDialogueService service = NpcDialogueService.Create(_clock);

            Assert.That(service.ModelLoad.IsCompleted, Is.True);
            Assert.That(service.ModelReady, Is.False, "환경 변수가 없으면 모델 없이 기본 대사만 낸다");
            service.Dispose();
        }

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentException>(() => NpcDialogueModel.LmStudio("  ", _personas, _actions, _forbidden));
            Assert.Throws<ArgumentNullException>(() => NpcDialogueModel.FromBackend(null, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(1), "x"));
            Assert.Throws<ArgumentNullException>(() => NpcDialogueModel.FromBackend(_backend, _personas, _actions, null,
                TimeSpan.FromSeconds(1), "x"));
            Assert.Throws<ArgumentNullException>(() => new NpcDialogueModel(null, TimeSpan.FromSeconds(1), "x"));
            Assert.Throws<ArgumentOutOfRangeException>(() => NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.Zero, "x"));
        }

        /// <summary>모델 런타임 대역. 답을 붙잡아 두거나 올리기를 실패시킬 수 있다.</summary>
        private sealed class FakeBackend : INpcModelBackend
        {
            private int _calls;
            private int _unloads;
            private volatile bool _loaded;

            public Exception LoadFailure;
            public string Reply = "{\"action\":\"greet\",\"target\":\"player\",\"line\":\"히힛, 왔구나!\"}";

            /// <summary>정해 두면 이것이 끝날 때까지 답하지 않는다. 요청이 취소되면 함께 취소된다.</summary>
            public TaskCompletionSource<string> Gate;

            public readonly List<string> Prepared = new List<string>();

            public int Calls => Volatile.Read(ref _calls);
            public int Unloads => Volatile.Read(ref _unloads);
            public bool IsLoaded => _loaded;

            public Task LoadAsync(CancellationToken ct)
            {
                if (LoadFailure != null) return Task.FromException(LoadFailure);
                _loaded = true;
                return Task.CompletedTask;
            }

            public void Unload()
            {
                Interlocked.Increment(ref _unloads);
                _loaded = false;
            }

            public Task<string> CompleteAsync(NpcPrompt prompt, CancellationToken ct)
            {
                Interlocked.Increment(ref _calls);
                TaskCompletionSource<string> gate = Gate;
                if (gate == null) return Task.FromResult(Reply);
                ct.Register(() => gate.TrySetCanceled());
                return gate.Task;
            }

            /// <summary>정해 두면 미리 읽기가 이것이 끝날 때까지 끝나지 않는다. 취소되면 함께 취소된다.</summary>
            public TaskCompletionSource<bool> PrepareGate;

            public Task PrepareAsync(string system, CancellationToken ct)
            {
                lock (Prepared) Prepared.Add(system);
                TaskCompletionSource<bool> gate = PrepareGate;
                if (gate == null) return Task.CompletedTask;
                ct.Register(() => gate.TrySetCanceled());
                return gate.Task;
            }
        }

        /// <summary>LM Studio 서버의 응답을 흉내 내는 HTTP 처리기. 실제로 보내지 않고 받은 요청을 적어 둔다.</summary>
        private sealed class FakeLmStudio : HttpMessageHandler
        {
            private readonly string _modelId;

            public readonly List<string> Requests = new List<string>();
            public readonly List<string> Bodies = new List<string>();
            public string Line = "{\"action\":\"greet\",\"target\":\"player\",\"line\":\"히힛, 왔구나!\"}";
            public Exception Failure;

            public FakeLmStudio(string modelId)
            {
                _modelId = modelId;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string body = request.Content != null ? await request.Content.ReadAsStringAsync().ConfigureAwait(false) : null;
                lock (Requests)
                {
                    Requests.Add(request.Method + " " + request.RequestUri);
                    if (body != null) Bodies.Add(body);
                }
                if (Failure != null) throw Failure;

                string json = request.RequestUri.AbsolutePath == "/v1/models"
                    ? "{\"data\":[{\"id\":\"" + _modelId + "\"}]}"
                    : "{\"choices\":[{\"message\":{\"content\":\"" + Line.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}}]," +
                      "\"usage\":{\"prompt_tokens\":10,\"completion_tokens\":5}}";
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            }
        }
    }
}
