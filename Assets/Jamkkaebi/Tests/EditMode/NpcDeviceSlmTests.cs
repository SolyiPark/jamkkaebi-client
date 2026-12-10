using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>
    /// 기기 안의 대사 모델(SLM)을 붙이는 길을 확인한다: 이 기기에서 쓸지의 판정, 모델 설정, 대사를 미리 만들어 두는 것과 그 파일.
    /// 실제 모델과 LLMUnity는 돌리지 않는다. 모델 런타임과 파일은 테스트가 정하는 대역이다.
    /// 기기에서 모델이 올라오는지, 미리 만든 대사가 얼마나 맞는지는 여기서 알 수 없다.
    /// </summary>
    public class NpcDeviceSlmTests
    {
        private const int PersonaRelic = 9;
        private const int PlainRelic = 99; // 패키지 자료에 없는 번호(npc-v0.4.0부터 1~9 모두 자료가 있다)
        private const int WaitMs = 20000;
        // 일어나지 않아야 하는 일을 지켜보는 시간. 미리 만들기는 보통 20ms 안에 시작해 이 정도면 충분하다.
        private const int QuietMs = 300;

        private GameClock _clock;
        private PersonaCatalog _personas;
        private DefaultLineCatalog _lines;
        private ActionCatalog _actions;
        private ForbiddenCatalog _forbidden;
        private FakeBackend _backend;
        private TextStore _file;
        private NpcDialogueService _service;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _clock = new GameClock(() => new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), () => TimeSpan.Zero);
            _personas = NpcContentLoader.FromResources<PersonaCatalog>("Npc/personas");
            _lines = NpcContentLoader.FromResources<DefaultLineCatalog>("Npc/default_lines");
            _actions = NpcContentLoader.FromResources<ActionCatalog>("Npc/actions");
            _forbidden = NpcContentLoader.FromResources<ForbiddenCatalog>("Npc/forbidden");
            Assume.That(_personas.Find(PersonaRelic), Is.Not.Null);
            Assume.That(_personas.Find(PlainRelic), Is.Null);
            _backend = new FakeBackend();
            _file = new TextStore();
        }

        [TearDown]
        public void TearDown()
        {
            _service?.Dispose();
            if (_host) Object.DestroyImmediate(_host);
        }

        private static NpcDeviceSlmState ReadyState() => new NpcDeviceSlmState
        {
            Enabled = true,
            RuntimeAvailable = true,
            OnDevice = true,
            MemoryMb = 7400,
            ModelFileBytes = NpcDeviceSlm.ModelSizeBytes
        };

        private void Start(bool prefetches, INpcLineStore store)
        {
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", prefetches);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, store);
            Assert.That(_service.ModelLoad.Wait(WaitMs), Is.True);
        }

        private static SpiritDialogueState ClearState() => new SpiritDialogueState(Clarity.Clear, null, 0);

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

        // ---------- 이 기기에서 쓸지 ----------

        [Test]
        public void EveryConditionMustHoldAndTheFirstFailureIsReported()
        {
            Assert.That(NpcDeviceSlm.Decide(ReadyState()), Is.EqualTo(NpcDeviceSlmVerdict.Ready));

            NpcDeviceSlmState state = ReadyState();
            state.ModelFileBytes = null;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.ModelMissing), "모델 파일이 없으면 올리지 않는다");
            state.ModelFileBytes = NpcDeviceSlm.ModelSizeBytes - 1;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.ModelMissing), "받다 만 파일은 없는 것과 같다");

            state.MemoryMb = NpcDeviceSlm.MinMemoryMb - 1;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.LowMemory));
            state.OnDevice = false;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.UnsupportedPlatform));
            state.RuntimeAvailable = false;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.NoRuntime));
            state.Enabled = false;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.SwitchedOff));

            Assert.Throws<ArgumentNullException>(() => NpcDeviceSlm.Decide(null));
        }

        [Test]
        public void MemoryThresholdAcceptsEightGigabyteDevicesAndRejectsSixGigabyteOnes()
        {
            NpcDeviceSlmState state = ReadyState();

            // 8GB 기기는 7.2~7.7GB쯤으로, 6GB 기기는 5.5GB쯤으로 알린다.
            state.MemoryMb = 7300;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.Ready));
            state.MemoryMb = 5600;
            Assert.That(NpcDeviceSlm.Decide(state), Is.EqualTo(NpcDeviceSlmVerdict.LowMemory));
        }

        [Test]
        public void EditorIsNeverADeviceEvenWithTheSwitchOn()
        {
            NpcDeviceSlmState off = NpcDeviceSlm.Read(false);
            NpcDeviceSlmState on = NpcDeviceSlm.Read(true);

            Assert.That(NpcDeviceSlm.Decide(off), Is.EqualTo(NpcDeviceSlmVerdict.SwitchedOff));
            Assert.That(on.RuntimeAvailable, Is.True, "LLMUnity 패키지가 설치돼 있다");
            Assert.That(on.OnDevice, Is.False);
            Assert.That(on.ModelFileBytes, Is.Null, "기기가 아니면 파일을 찾아보지 않는다");
            Assert.That(NpcDeviceSlm.Decide(on), Is.EqualTo(NpcDeviceSlmVerdict.UnsupportedPlatform),
                "에디터에서는 스위치를 켜도 기기 안의 모델을 올리지 않는다");
        }

        // ---------- 모델 설정 ----------

        [Test]
        public void ModelAddressIsPinnedToACommitOfTheTeamRepository()
        {
            Assert.That(NpcDeviceSlm.ModelUrl, Does.StartWith("https://huggingface.co/jamkkaebi-team/"));
            Assert.That(NpcDeviceSlm.ModelUrl, Does.EndWith("/" + NpcDeviceSlm.ModelFileName));
            Assert.That(NpcDeviceSlm.ModelUrl, Does.Match("/resolve/[0-9a-f]{40}/"), "브랜치 이름이 아니라 커밋에 고정한다");
            Assert.That(NpcDeviceSlm.ModelUrl, Does.Not.Contain("/resolve/main/"));
        }

        [Test]
        public void ModelListEntryCarriesTheFileNameAndAddressWithoutALocalFile()
        {
            Entry entry = JsonUtility.FromJson<Entry>(NpcDeviceSlm.ModelEntryJson());

            Assert.That(entry.filename, Is.EqualTo(NpcDeviceSlm.ModelFileName));
            Assert.That(entry.path, Is.EqualTo(NpcDeviceSlm.ModelFileName), "PC의 파일 경로를 담지 않는다");
            Assert.That(entry.url, Is.EqualTo(NpcDeviceSlm.ModelUrl));
            Assert.That(entry.includeInBuild, Is.True, "빌드의 모델 목록에 들어가야 기기에서 찾는다");
            Assert.That(entry.lora, Is.False);
            Assert.That(entry.contextLength, Is.EqualTo(NpcDeviceSlm.ModelContextLength));
            Assert.That(entry.contextLength, Is.GreaterThanOrEqualTo(2048),
                "LLMUnity는 컨텍스트 크기를 이 값 아래로 맞춘다. 0 이하이거나 쓰는 크기(2048)보다 작으면 모델이 올라오지 않는다");
        }

        [Test]
        public void DeviceModelIsBuiltWithoutLoadingAnything()
        {
            _host = new GameObject("Device SLM Test Host");

            using (NpcDialogueModel model = NpcDialogueModel.Device(_host, _personas, _actions, _forbidden))
            {
                Assert.That(model.Prefetches, Is.True);
                Assert.That(model.Timeout, Is.EqualTo(NpcDeviceSlm.Timeout));
                Assert.That(model.Description, Does.Contain(NpcDeviceSlm.ModelFileName));
                Assert.That(model.Generator.IsReady, Is.False, "만드는 것만으로는 모델을 올리지 않는다");
                Assert.That(_host.transform.childCount, Is.EqualTo(0), "LLMUnity 오브젝트도 아직 만들지 않는다");
            }
            Assert.Throws<ArgumentNullException>(() => NpcDialogueModel.Device(null, _personas, _actions, _forbidden));
        }

        // ---------- 미리 만들기와 대사 파일 ----------

        [Test]
        public void ExpectedSpiritGetsLinesMadeAheadInTheBackground()
        {
            Start(prefetches: true, store: _file);

            _service.Expect(PersonaRelic, ClearState(), null, null);

            Assert.That(WaitFor(() => _backend.Calls > 0), Is.True, "화면을 열기 전에 뒤에서 대사를 만들기 시작한다");
        }

        /// <summary>구성기가 기억이 바뀐 뒤의 안부를 넣을 관리자(패키지의 <c>NpcContextBuilder.PrefetchTo</c>).</summary>
        private NpcRequestManager PrefetchTo()
        {
            FieldInfo field = typeof(NpcDialogueService).GetField("_builder", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "서비스의 구성기 필드를 찾지 못했다");
            return ((NpcContextBuilder)field.GetValue(_service)).PrefetchTo;
        }

        [Test]
        public void MemoryChangesQueueTheNextAskOnlyWhileLinesAreMadeAhead()
        {
            Start(prefetches: true, store: _file);
            Assert.That(PrefetchTo(), Is.Not.Null, "미리 만드는 모델이면 이야기를 들은 뒤의 안부를 줄에 넣게 한다");
            _service.Dispose();
            Assert.That(PrefetchTo(), Is.Null, "정리한 뒤에는 넣지 않는다");

            Start(prefetches: false, store: null);
            Assert.That(PrefetchTo(), Is.Null, "그 자리에서 만드는 모델은 미리 만들지 않는다");
            _service.Dispose();

            _service = new NpcDialogueService(_personas, _lines, _actions, _clock);
            Assert.That(PrefetchTo(), Is.Null, "모델이 없으면 넣지 않는다");
        }

        [Test]
        public void SpiritWithoutPersonaIsNotMadeAhead()
        {
            Start(prefetches: true, store: _file);

            _service.Expect(PlainRelic, ClearState(), null, null);

            Assert.That(WaitFor(() => _backend.Calls > 0, QuietMs), Is.False, "페르소나가 없는 정령은 모델을 쓰지 않는다");
        }

        [Test]
        public void ModelThatDoesNotPrefetchIgnoresTheHint()
        {
            Start(prefetches: false, store: _file);

            _service.Expect(PersonaRelic, ClearState(), null, null);

            Assert.That(WaitFor(() => _backend.Calls > 0, QuietMs), Is.False, "LM Studio 같은 그 자리 생성 모델은 미리 만들지 않는다");
            Assert.That(_file.Reads, Is.EqualTo(0), "대사 파일도 읽지 않는다");
            Assert.That(_service.SaveLines(), Is.False);
            Assert.That(_file.Text, Is.Null);
        }

        [Test]
        public void LinesFileIsReadAtStartAndWrittenOnDemandAndOnDispose()
        {
            Start(prefetches: true, store: _file);
            Assert.That(_file.Reads, Is.EqualTo(1), "만들 때 한 번 읽어 되살린다");

            Assert.That(_service.SaveLines(), Is.True);
            Assert.That(_file.Text, Does.StartWith(NpcLineStoreFormat.Header));

            _file.Text = null;
            _service.Dispose();
            Assert.That(_file.Text, Does.StartWith(NpcLineStoreFormat.Header), "정리할 때 마지막으로 한 번 쓴다");
            Assert.That(_service.SaveLines(), Is.False, "정리한 뒤에는 쓰지 않는다");
        }

        [Test]
        public void WithoutALinesFileThePrefetchingModelStillRuns()
        {
            Start(prefetches: true, store: null);

            Assert.That(_service.SaveLines(), Is.False);
            _service.Expect(PersonaRelic, ClearState(), null, null);
            Assert.That(WaitFor(() => _backend.Calls > 0), Is.True);
        }

        [Test]
        public void DisposeStopsMakingAheadEvenWithoutALinesFile()
        {
            Start(prefetches: true, store: null);
            _service.Expect(PersonaRelic, ClearState(), null, null);
            Assume.That(WaitFor(() => _backend.Calls > 0), Is.True);

            _service.Dispose();
            int callsAtDispose = _backend.Calls;

            Assert.That(WaitFor(() => _backend.Calls > callsAtDispose, QuietMs), Is.False, "정리한 뒤에는 뒤에서 더 만들지 않는다");
        }

        [Test]
        public void ServiceWithoutAModelIgnoresTheHintAndRejectsBadArguments()
        {
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock);

            _service.Expect(PersonaRelic, ClearState(), null, null);
            Assert.That(_service.SaveLines(), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => _service.Expect(0, ClearState(), null, null));
            Assert.Throws<ArgumentNullException>(() => _service.Expect(PersonaRelic, null, null, null));

            // 홈에 놓인 도깨비 알림은 모델이 없어도 받는다(패키지의 관리자에 넘길 뿐이다). 빈 목록은 놓인 것이 없다는 뜻이다.
            _service.SetPlacedSpirits(new[] { PersonaRelic });
            _service.SetPlacedSpirits(new int[0]);
            Assert.Throws<ArgumentNullException>(() => _service.SetPlacedSpirits(null));

            var silent = new SilentSpiritDialogueSource();
            silent.Expect(PersonaRelic, ClearState(), null, null);
            Assert.Throws<ArgumentNullException>(() => silent.Expect(PersonaRelic, null, null, null));
            silent.SetPlacedSpirits(new[] { PersonaRelic });
            Assert.Throws<ArgumentNullException>(() => silent.SetPlacedSpirits(null));

            _service.Dispose();
            Assert.DoesNotThrow(() => _service.SetPlacedSpirits(new[] { PersonaRelic }), "정리한 뒤에는 아무 일도 하지 않는다");
        }

        // ---------- 타이틀 화면과 셸이 묻는 준비 상태 ----------

        [Test]
        public void ModelLoadingIsTrueOnlyWhileTheModelIsBeingLoaded()
        {
            _backend.LoadGate = new TaskCompletionSource<bool>();
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", true);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, null);
            var source = new NpcSpiritDialogueSource(_service);

            Assert.That(source.ModelLoading, Is.True, "올리는 동안 타이틀 화면이 기다린다");
            Assert.That(source.MakesLinesAhead, Is.True, "모델이 올라오기 전에도 미리 만들 것을 받아 둔다");

            _backend.LoadGate.SetResult(true);
            Assert.That(_service.ModelLoad.Wait(WaitMs), Is.True);
            Assert.That(source.ModelLoading, Is.False, "다 올리면 더 기다리지 않는다");
            Assert.That(source.MakesLinesAhead, Is.True);

            source.Dispose();
            Assert.That(source.MakesLinesAhead, Is.False, "정리한 뒤에는 미리 만들지 않는다");
            Assert.That(source.ModelLoading, Is.False);
        }

        [Test]
        public void SourcesWhoseModelFailedToLoadNoLongerMakeLinesAhead()
        {
            _backend.LoadGate = new TaskCompletionSource<bool>();
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", true);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, null);
            Assume.That(_service.MakesLinesAhead, Is.True);
            Assume.That(PrefetchTo(), Is.Not.Null);

            LogAssert.Expect(LogType.Warning, new Regex("NPC 대사 모델을 준비하지 못해"));
            _backend.LoadGate.SetException(new InvalidOperationException("모델 파일을 읽지 못함"));
            Assert.That(_service.ModelLoad.Wait(WaitMs), Is.True, "올리기 실패는 예외로 새지 않는다");
            Assert.That(PrefetchTo(), Is.Null, "올리지 못한 모델로 만들 수 없는 다음 안부를 줄에 넣지 않는다");

            Assert.That(_service.ModelLoading, Is.False);
            Assert.That(_service.MakesLinesAhead, Is.False, "올리지 못한 모델로는 미리 만들 수 없다. 로딩 화면도 더 머물지 않는다");
            Assert.That(_service.WaitForLinesAsync(TimeSpan.FromSeconds(30)).IsCompleted, Is.True, "실패한 뒤에 부르면 바로 끝난다");
        }

        [Test]
        public void DisposingWhileTheModelLoadsStopsTheWait()
        {
            _backend.LoadGate = new TaskCompletionSource<bool>();
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", true);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, null);
            Assume.That(_service.ModelLoading, Is.True);

            _service.Dispose();

            Assert.That(_service.ModelLoading, Is.False, "셸이 내려가면 올리는 중이라고 답하지 않는다");
            _backend.LoadGate.TrySetResult(true);
        }

        [Test]
        public void SourcesWithoutAPrefetchingModelNeverAskForLinesAhead()
        {
            Start(prefetches: false, store: null);
            Assert.That(_service.ModelLoading, Is.False, "다 올린 모델은 기다릴 것이 없다");
            Assert.That(_service.MakesLinesAhead, Is.False, "그 자리 생성 모델은 미리 만들지 않는다");

            using (var plain = new NpcDialogueService(_personas, _lines, _actions, _clock))
            {
                Assert.That(plain.ModelLoading, Is.False, "모델이 없으면 기다릴 것이 없다");
                Assert.That(plain.MakesLinesAhead, Is.False);
            }

            var silent = new SilentSpiritDialogueSource();
            Assert.That(silent.ModelLoading, Is.False);
            Assert.That(silent.MakesLinesAhead, Is.False);
        }

        // ---------- 로딩 화면이 미리 만든 대사를 기다리기 ----------

        [Test]
        public void WaitingForLinesCountsTheExpectedSituationsAndEndsWithinTheLimit()
        {
            Start(prefetches: true, store: null);
            _service.Expect(PersonaRelic, ClearState(), null, null);
            Assert.That(_service.LinesWaitLimit, Is.EqualTo(TimeSpan.FromSeconds(30)), "패키지의 기본 한도");

            Task<NpcPrefetchProgress> waiting = _service.WaitForLinesAsync(TimeSpan.FromSeconds(2));

            Assert.That(waiting.Wait(WaitMs), Is.True, "한도 안에 끝난다");
            NpcPrefetchProgress result = waiting.Result;
            Assert.That(result.Total, Is.GreaterThan(0), "알린 정령의 상황을 센다");
            Assert.That(new[] { NpcPrefetchStop.AllReady, NpcPrefetchStop.TimedOut, NpcPrefetchStop.NothingQueued }, Does.Contain(result.Stop),
                "모델이 올라와 있으니 끝난 까닭은 다 찼거나 한도를 넘겼거나 더 만들 것이 없는 것이다");
        }

        [Test]
        public void WaitingForLinesWithNothingExpectedOrNoPrefetchingModelEndsAtOnce()
        {
            Start(prefetches: true, store: null);
            Task<NpcPrefetchProgress> nothing = _service.WaitForLinesAsync(TimeSpan.FromSeconds(30));
            Assert.That(nothing.Wait(WaitMs), Is.True);
            Assert.That(nothing.Result.Total, Is.EqualTo(0), "알린 정령이 없으면 셀 것이 없다");
            Assert.That(nothing.Result.Stop, Is.EqualTo(NpcPrefetchStop.AllReady));

            _service.Dispose();
            _service = null;
            Start(prefetches: false, store: null);
            _service.Expect(PersonaRelic, ClearState(), null, null);
            Task<NpcPrefetchProgress> live = _service.WaitForLinesAsync(TimeSpan.FromSeconds(30));
            Assert.That(live.IsCompleted, Is.True, "그 자리 생성 모델은 기다리지 않는다");
            Assert.That(live.Result.AllReady, Is.True);
        }

        [Test]
        public void WaitingForLinesStopsWhenTheModelFailsToLoad()
        {
            _backend.LoadGate = new TaskCompletionSource<bool>();
            NpcDialogueModel model = NpcDialogueModel.FromBackend(_backend, _personas, _actions, _forbidden,
                TimeSpan.FromSeconds(30), "테스트 모델", true);
            _service = new NpcDialogueService(_personas, _lines, _actions, _clock, null, model, _forbidden, null);
            _service.Expect(PersonaRelic, ClearState(), null, null);
            Task<NpcPrefetchProgress> waiting = _service.WaitForLinesAsync(TimeSpan.FromSeconds(30));
            Assert.That(waiting.Wait(QuietMs), Is.False, "모델을 올리는 동안 기다린다");

            LogAssert.Expect(LogType.Warning, new Regex("NPC 대사 모델을 준비하지 못해"));
            _backend.LoadGate.SetException(new InvalidOperationException("모델 파일이 깨졌다"));

            Assert.That(waiting.Wait(WaitMs / 4), Is.True, "올리지 못하면 한도까지 기다리지 않는다");
            Assert.That(waiting.Result.Stop, Is.EqualTo(NpcPrefetchStop.Cancelled));
        }

        [Test]
        public void SourceWaitsForLinesAsACoroutineAndReportsTheResult()
        {
            Start(prefetches: true, store: null);
            var source = new NpcSpiritDialogueSource(_service);
            source.Expect(PersonaRelic, ClearState(), null, null);
            var fractions = new List<float>();
            string summary = null;

            LogAssert.Expect(LogType.Log, new Regex(@"^\[NPC\] 미리 만든 상황 \d+/\d+"));
            System.Collections.IEnumerator waiting = source.WaitForLines(TimeSpan.FromSeconds(2), fractions.Add, s => summary = s);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMs);
            while (waiting.MoveNext())
            {
                Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "한도 안에 끝난다");
                Thread.Sleep(10);
            }

            Assert.That(summary, Does.StartWith("미리 만든 상황 "));
            Assert.That(fractions, Is.Not.Empty, "막대에 쓸 비율을 알린다");
            Assert.That(fractions, Has.All.InRange(0f, 1f));

            string skipped = null;
            System.Collections.IEnumerator silent = new SilentSpiritDialogueSource().WaitForLines(TimeSpan.FromSeconds(30), null, s => skipped = s);
            Assert.That(silent.MoveNext(), Is.False, "미리 만들지 않는 구현은 바로 끝난다");
            Assert.That(skipped, Is.EqualTo(SilentSpiritDialogueSource.NoLinesAhead));
        }

        /// <summary>
        /// 마지막 정화 시각을 채워 미리 만든 안부는 상세 화면이 청하는 안부와 같은 상황이어야 쓰인다.
        /// 시각 없이 만들면 최근에 정화한 도깨비의 안부와 상황이 달라 쓰이지 못한다(셸이 상세를 조회해 시각을 채우는 까닭).
        /// </summary>
        [Test]
        public void StatusLinesMadeAheadMatchTheScreenOnlyWhenTheLastCareTimeIsKnown()
        {
            Start(prefetches: true, store: null);
            // 시계는 한국 시간 12월 1일 정오다. 같은 날 한국 시간 10시에 정화했다.
            var caredToday = new SpiritDialogueState(Clarity.Clear, new DateTime(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc), 3);
            var timeUnknown = new SpiritDialogueState(Clarity.Clear, null, 3);

            NpcDialogueTurn turn = _service.Begin(PersonaRelic, SpiritDialogueInput.AskStatus, caredToday);
            string asked = NpcLineCache.TemplateKeyOf(turn.Context.Request);
            _service.Finish(turn, null);

            Assert.That(TemplateKeys(caredToday), Does.Contain(asked), "상세의 시각으로 만든 견본은 화면의 안부와 같은 상황이다");
            Assert.That(TemplateKeys(timeUnknown), Does.Not.Contain(asked), "시각 없이 만든 견본은 최근에 정화한 도깨비의 안부에 쓰이지 못한다");
        }

        private List<string> TemplateKeys(SpiritDialogueState state)
        {
            var keys = new List<string>();
            var builder = new NpcContextBuilder(_personas);
            foreach (ReactionRequest template in builder.PrefetchTemplates(_service.InputFor(PersonaRelic, SpiritDialogueInput.Tap, state)))
                keys.Add(NpcLineCache.TemplateKeyOf(template));
            return keys;
        }

        /// <summary>LLMUnity의 모델 목록 항목 가운데 이 테스트가 보는 필드.</summary>
        [Serializable]
        private sealed class Entry
        {
            public string filename;
            public string path;
            public string url;
            public bool includeInBuild;
            public bool lora;
            public int contextLength;
        }

        /// <summary>파일 대신 글을 들고 있는 대역.</summary>
        private sealed class TextStore : INpcLineStore
        {
            private int _reads;

            public string Text { get; set; }
            public int Reads => Volatile.Read(ref _reads);

            public string Read()
            {
                Interlocked.Increment(ref _reads);
                return Text;
            }

            public void Write(string text) => Text = text;
        }

        /// <summary>늘 같은 답을 바로 돌려주는 모델 런타임 대역.</summary>
        private sealed class FakeBackend : INpcModelBackend
        {
            private int _calls;
            private volatile bool _loaded;

            public int Calls => Volatile.Read(ref _calls);
            public bool IsLoaded => _loaded;

            /// <summary>넣어 두면 이것이 끝날 때까지 모델 올리기가 끝나지 않는다.</summary>
            public TaskCompletionSource<bool> LoadGate { get; set; }

            public async Task LoadAsync(CancellationToken ct)
            {
                if (LoadGate != null) await LoadGate.Task.ConfigureAwait(false);
                _loaded = true;
            }

            public void Unload() => _loaded = false;

            public Task<string> CompleteAsync(NpcPrompt prompt, CancellationToken ct)
            {
                Interlocked.Increment(ref _calls);
                return Task.FromResult("{\"action\":\"greet\",\"target\":\"player\",\"line\":\"히힛, 왔구나!\"}");
            }

            public Task PrepareAsync(string system, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
