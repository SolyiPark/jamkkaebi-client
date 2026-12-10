using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Jamkkaebi.Scripts.Gameplay.Npc.Memory;
using UnityEngine;
using Random = System.Random;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// NPC 대사 생성기(<c>Jamkkaebi.Npc</c> 패키지)를 게임 상태와 잇는다. 셸이 하나를 만들어 앱이 켜져 있는 동안 쓴다.
    /// 대사 자료, 이야기 순서, 요청 관리자, 대화 기억을 갖고, 요청 하나를 만들고(Begin) 보내고(RequestAsync) 마무리한다(Finish).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>모델(<see cref="NpcDialogueModel"/>)을 받지 않으면 규칙 기반 기본 대사만 낸다. 받으면 인사·안부·감사를 모델로 만들어 보고,
    /// 안 되면 기본 대사로 답한다. 이야기와 처음 깨어남은 어느 쪽이든 검수한 고정 대사다.</item>
    /// <item>모델은 에디터에서 환경 변수가 있을 때만 붙는다(LM Studio). 그 밖에는 모델이 없다.</item>
    /// <item>날짜·시각·닉네임은 <see cref="GameClock"/>에서, 대화 기억은 기억 저장소에서 채운다. 화면은 선명도·마지막 정화 시각·관리 횟수만 넘긴다.</item>
    /// <item>이야기 순서와 대화 기억은 받은 경로의 기기 파일에 남겨, 앱을 다시 켜도 이어진다. 어느 파일을 쓸지는 셸이 정한다
    /// (모의 모드는 하나, 서버 모드는 계정마다 하나). 기기를 바꾸거나 다시 설치하면 처음부터다.</item>
    /// </list>
    /// </remarks>
    public sealed class NpcDialogueService : IDisposable
    {
        private const string PersonasPath = "Npc/personas";
        private const string DefaultLinesPath = "Npc/default_lines";
        private const string ActionsPath = "Npc/actions";
        private const string ForbiddenPath = "Npc/forbidden";

        private readonly PersonaCatalog _personas;
        private readonly DefaultLineCatalog _lines;
        private readonly ActionCatalog _actions;
        private readonly GameClock _clock;
        private readonly NpcContextBuilder _builder;
        private readonly NpcRequestManager _manager;
        private readonly StoryRotation _stories;
        private readonly NpcMemoryArchive _archive;
        // 정령마다 실제로 띄운 이야기의 번호(오래된 것부터). 파일에는 이것을 남긴다.
        // 이야기 순서(_stories)의 기록에는 요청을 만들며 예약만 해 둔, 아직 띄우지 않은 이야기도 들어 있다.
        // 그것을 남기면 다른 정령의 저장에 딸려 들어가, 그 요청이 취소된 뒤 앱을 다시 켰을 때 듣지 않은 이야기를 건너뛴다.
        private readonly Dictionary<int, List<int>> _toldStories = new Dictionary<int, List<int>>();
        // 정령마다 아직 전하지 못한 관리 감사. 감사 대사를 띄우면 지운다.
        private readonly Dictionary<int, NpcCareThanks> _careThanks = new Dictionary<int, NpcCareThanks>();
        // 처음 깨어남의 감사를 아직 전하지 못한 정령. 그 대사를 띄우면 뺀다. 관리 감사와 함께 남을 수 있고, 그때는 이것을 먼저 전한다.
        private readonly HashSet<int> _awakenThanks = new HashSet<int>();
        // 정령마다 아직 보이지 못한 이름 짓기 반응. 그 대사를 띄우면 지운다.
        private readonly Dictionary<int, NpcNamingReaction> _namings = new Dictionary<int, NpcNamingReaction>();
        private bool _unsaved;
        private readonly NpcDialogueModel _model;
        private readonly Task _modelLoad;
        // 정리될 때 취소한다. 모델 올리기와 미리 읽기가 여기에 묶여 있다.
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private bool _disposed;
        // 미리 만든 대사 파일을 요청 관리자에 붙였는지.
        private bool _linesAttached;
        // 미리 만들어 달라고 한 견본. 로딩 화면이 이것들의 상황이 찼는지 센다(WaitForLinesAsync). 화면 스레드에서만 고친다.
        private readonly List<ReactionRequest> _expectedTemplates = new List<ReactionRequest>();
        // 디버그 기록용. 앞서 알린 보관 대사 수·그때의 시각(아직 알린 적이 없으면 -1).
        private int _reportedLines = -1;
        private double _reportedAt;
        // 정리할 때 뒤에서 만들던 대사가 멈추기를 기다리는 한도. 셸이 내려가는 화면 스레드에서 기다리므로 짧게 둔다.
        private static readonly TimeSpan LinesCloseWait = TimeSpan.FromMilliseconds(500);

        /// <summary>대화 기억을 남겨 두는 날 수. 이보다 오래된 기억은 저장할 때 버린다. 패키지가 꺼내 쓰는 7일보다 넉넉하다.</summary>
        public const int MemoryKeepDays = 30;

        /// <summary>정령별 대화 기억.</summary>
        public NpcMemoryStore Memory { get; }

        /// <summary>패키지에 들어 있는 대사 자료로 만든다.</summary>
        /// <param name="memoryFilePath">
        /// 대화 기억과 이야기 순서를 남길 파일. Application.persistentDataPath 아래 경로를 준다.
        /// 생략하면 남기지 않고 앱이 켜져 있는 동안만 기억한다.
        /// </param>
        /// <exception cref="ArgumentNullException">clock이 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">패키지의 대사 자료를 읽지 못한 경우.</exception>
        /// <param name="device">
        /// 기기 안의 모델 설정. 주면 스위치와 기기 조건을 보고(<see cref="NpcDeviceSlm.Decide"/>) 조건을 채웠을 때만 모델을 붙인다.
        /// 생략하면 기기 안의 모델을 쓰지 않는다. 에디터에서 LM Studio 환경 변수가 있으면 그쪽이 먼저다.
        /// </param>
        public static NpcDialogueService Create(GameClock clock, string memoryFilePath = null, NpcDeviceSetup device = null)
        {
            NpcMemoryArchive archive = string.IsNullOrEmpty(memoryFilePath)
                ? null
                : new NpcMemoryArchive(new NpcLineFileStore(memoryFilePath));
            var personas = Load<PersonaCatalog>(PersonasPath);
            var actions = Load<ActionCatalog>(ActionsPath);
            var forbidden = Load<ForbiddenCatalog>(ForbiddenPath);
            NpcDialogueModel model = EditorModel(personas, actions, forbidden) ?? DeviceModel(device, personas, actions, forbidden);
            INpcLineStore lineStore = model != null && model.Prefetches && !string.IsNullOrEmpty(device?.LinesFilePath)
                ? new NpcLineFileStore(device.LinesFilePath)
                : null;
            return new NpcDialogueService(personas, Load<DefaultLineCatalog>(DefaultLinesPath), actions, clock, archive,
                model, forbidden, lineStore);
        }

        /// <param name="archive">
        /// 대화 기억과 이야기 순서를 남길 곳. 주면 만들 때 읽어 되살리고, 반응을 띄울 때마다 남긴다.
        /// 생략하면 빈 상태로 시작하고 앱이 켜져 있는 동안만 기억한다.
        /// </param>
        /// <param name="model">
        /// 대사를 만들 모델. 주면 바로 뒤에서 올리기 시작하고, 올라오기 전의 요청은 기본 대사로 답한다.
        /// 생략하면 기본 대사만 낸다. 이 서비스가 정리(<see cref="Dispose"/>)될 때 함께 정리한다.
        /// </param>
        /// <param name="forbidden">
        /// 공통 금칙어. 주면 이름 짓기 반응에서 지어 준 이름을 대사에 넣어도 되는지 이것으로 본다(해로운 말 묶음).
        /// 서버가 같은 묶음으로 이름을 거절하므로 보통은 걸리지 않고, 목록이 어긋났을 때의 방어다. 생략하면 글자만 본다.
        /// </param>
        /// <param name="lineStore">
        /// 미리 만든 대사와 최근 띄운 대사를 남길 곳. 미리 만드는 모델(<see cref="NpcDialogueModel.Prefetches"/>)일 때만 쓴다.
        /// 주면 만들 때 읽어 되살리고, 대사를 만들거나 쓸 때마다 요청 관리자가 뒤에서 고쳐 쓴다. 생략하면 앱이 켜져 있는 동안만 둔다.
        /// </param>
        /// <exception cref="ArgumentNullException">archive, model, forbidden, lineStore를 뺀 인자가 null인 경우.</exception>
        /// <exception cref="ArgumentException">기본 대사 자료에 공용 대사(fallback)가 없는 경우.</exception>
        public NpcDialogueService(PersonaCatalog personas, DefaultLineCatalog lines, ActionCatalog actions, GameClock clock,
            NpcMemoryArchive archive = null, NpcDialogueModel model = null, ForbiddenCatalog forbidden = null,
            INpcLineStore lineStore = null)
        {
            _personas = personas ?? throw new ArgumentNullException(nameof(personas));
            _lines = lines ?? throw new ArgumentNullException(nameof(lines));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (lines.fallback == null) throw new ArgumentException("기본 대사 자료에 공용 대사가 없습니다.", nameof(lines));
            _archive = archive;

            // 구성기와 규칙 기반 생성기가 같은 이야기 순서를 봐야 고른 이야기와 나오는 대사가 맞는다.
            _stories = new StoryRotation();
            Memory = Restore();
            _builder = new NpcContextBuilder(personas, _stories);
            if (forbidden != null) _builder.NameFilter = new NpcLineFilter(forbidden);
            _model = model;
            _manager = new NpcRequestManager(model?.Generator, new RuleBasedReactionGenerator(lines, new Random(), _stories));
            if (model != null)
            {
                _manager.SlmTimeout = model.Timeout;
                if (model.Prefetches)
                {
                    AttachLineStore(lineStore, forbidden);
                    // 대화 기억이 바뀌면(이야기를 들려줌, 지난 대화를 꺼냄) 구성기가 그 정령의 다음 안부 견본을 이 관리자의 줄에 넣는다(npc-v0.10.0).
                    // 로딩 때 넣은 안부 견본은 그때의 기억으로 만든 것이라, 이야기를 들은 뒤의 안부는 이것이 없으면 아무도 미리 만들지 않는다.
                    _builder.PrefetchTo = _manager;
                }
                _modelLoad = LoadModelAsync();
            }
        }

        /// <summary>
        /// 남겨 둔 대화 기억과 이야기 순서를 되살린다. 남긴 것이 없으면 빈 상태다.
        /// 읽지 못하면(깨진 파일, 읽기 오류) 빈 상태로 시작하고 콘솔에 남긴다. 게임 진행을 막지 않는다.
        /// </summary>
        private NpcMemoryStore Restore()
        {
            if (_archive == null) return new NpcMemoryStore();
            try
            {
                if (_archive.TryLoad(out NpcMemoryStore store, out IReadOnlyDictionary<int, IReadOnlyList<int>> told,
                        out IReadOnlyDictionary<int, NpcCareThanks> thanks, out IReadOnlyCollection<int> awakenings,
                        out IReadOnlyDictionary<int, NpcNamingReaction> namings))
                {
                    foreach (KeyValuePair<int, IReadOnlyList<int>> pair in told)
                    {
                        _stories.Restore(pair.Key, pair.Value);
                        // 되살리며 음수와 겹친 번호가 걸러진다. 걸러진 결과를 띄운 기록으로 삼는다(이때는 예약이 없다).
                        _toldStories[pair.Key] = _stories.History(pair.Key);
                    }
                    foreach (KeyValuePair<int, NpcCareThanks> pair in thanks) _careThanks[pair.Key] = pair.Value;
                    _awakenThanks.UnionWith(awakenings);
                    foreach (KeyValuePair<int, NpcNamingReaction> pair in namings) _namings[pair.Key] = pair.Value;
                    return store;
                }
                Debug.LogWarning("도깨비 대화 기억 파일이 깨져 읽지 못했습니다. 빈 기억으로 시작합니다.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"도깨비 대화 기억 파일을 읽지 못했습니다. 빈 기억으로 시작합니다. {error.Message}");
            }
            return new NpcMemoryStore();
        }

        /// <summary>
        /// 남길 것이 바뀌었으면 대화 기억과 이야기 순서를 남긴다. 반응을 띄운 뒤와 앱이 일시정지될 때 부른다.
        /// 서버 날짜를 받은 뒤라면 남기기 전에 <see cref="MemoryKeepDays"/>일이 지난 기억을 버린다. 들려준 이야기 번호는 버리지 않는다.
        /// 서버 날짜를 받은 적이 없으면(모의 모드, 조회 전) 기억을 버리지 않고 그대로 남긴다.
        /// 그동안 남긴 기억은 기기 시계의 날짜로 적히고, 서버 날짜를 받은 뒤 그 차이만큼 고쳐 적는다.
        /// 쓰지 못하면 콘솔에 남기고 다음 차례에 다시 남긴다.
        /// </summary>
        /// <returns>파일에 남겼으면 true. 남길 곳이 없거나 바뀐 것이 없거나 쓰지 못했으면 false.</returns>
        public bool Save()
        {
            if (_archive == null) return false;
            // 기기 날짜로 남긴 기억부터 고쳐 적는다. 시계가 뒤처져 있던 동안의 기억이 오래된 것으로 지워지지 않게 한다.
            // 바뀐 것이 있는지 보기 전에 한다. 이야기를 남긴 직후에 서버 날짜를 받고 다른 대화 없이 앱을 내리면 남길 것이 이것뿐이다.
            // 여기서 놓치면 파일에 기기 날짜가 남고, 다음에 켜기 전에 기기 시계를 바로잡으면 차이를 알 수 없어 고치지 못한다.
            RedateDeviceMemories();
            if (!_unsaved) return false;

            // 오래된 기억은 서버 날짜를 받은 뒤에만 버린다. 그 전의 오늘은 기기 시계라, 시계가 한 달 넘게 앞서 있으면
            // 며칠 전의 기억까지 지워지고 나중에 서버 날짜로 바로잡혀도 되돌릴 수 없다. 저장 자체는 미루지 않는다.
            if (_clock.Synced) Memory.RemoveOlderThan(_clock.Today, MemoryKeepDays);
            var told = new Dictionary<int, IReadOnlyList<int>>();
            foreach (KeyValuePair<int, List<int>> pair in _toldStories) told[pair.Key] = pair.Value;
            try
            {
                _archive.Save(Memory, told, _careThanks, _awakenThanks, _namings);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"도깨비 대화 기억을 남기지 못했습니다. {error.Message}");
                return false;
            }
            _unsaved = false;
            return true;
        }

        /// <summary>
        /// 서버 날짜를 받았으면, 기기 시계의 날짜로 남겨 둔 기억을 서버 날짜 기준으로 고쳐 적는다. 받기 전이면 아무 일도 하지 않는다.
        /// 고쳐 적은 것이 있으면 다음 저장 때 파일에도 남는다.
        /// </summary>
        private void RedateDeviceMemories()
        {
            if (!_clock.Synced) return;
            if (Memory.Redate(_clock.DeviceOffsetDays, _clock.Today) > 0) _unsaved = true;
        }

        /// <summary>
        /// 그 정령에게 들려줄 이야기가 자료에 있는지. 자료가 추가되면 코드 수정 없이 true가 된다.
        /// </summary>
        /// <remarks>
        /// 페르소나의 이야기(무엇을 들려줄지 고르는 쪽)와 기본 대사의 이야기 대사(실제로 띄우는 쪽)가 둘 다 있어야 한다.
        /// 구성기는 페르소나의 이야기로만 순서를 예약하고, 띄우지 못하면 그 예약을 되돌린다. 이야기 대사만 있으면
        /// 규칙 기반 생성기가 되돌릴 수 없게 순서를 넘겨, 화면이 버린 이야기를 건너뛴다. 그런 정령에게는 이야기 듣기를 내놓지 않는다.
        /// </remarks>
        public bool HasStories(int relicId)
        {
            Persona persona = _personas.Find(relicId);
            int picked = persona?.stories?.Count ?? 0;
            if (picked == 0) return false;
            // 페르소나가 없는 정령에게 Find는 공용 대사를 돌려주고, 거기에는 이야기 대사가 없다.
            SpiritLines lines = _lines.Find(relicId);
            // 고른 번호마다 이야기 대사가 있어야 한다. 모자라면 그 번호에서 생성기가 스스로 순서를 넘긴다.
            return lines?.stories != null && lines.stories.Count >= picked;
        }

        /// <summary>요청 하나를 만든다. 만든 요청은 띄웠든 버렸든 <see cref="Finish"/>로 꼭 한 번 마무리한다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        /// <exception cref="ArgumentException">input이 손님 관람인 경우. 그것은 <see cref="BeginVisit"/>으로 만든다.</exception>
        public NpcDialogueTurn Begin(int relicId, SpiritDialogueInput input, SpiritDialogueState state)
        {
            NpcContextInput contextInput = InputFor(relicId, input, state);
            // InputFor가 방금 읽은 것과 같은 이름 바꾸기를 요청에 묶어 둔다(사이에 다른 일이 끼지 않는다).
            NpcNamingReaction naming = null;
            if (input == SpiritDialogueInput.Name) _namings.TryGetValue(relicId, out naming);
            // 서버 날짜를 받기 전이면 오늘은 기기 시계의 날짜다. 이 요청으로 남기는 기억에 그 사실을 함께 적는다.
            return new NpcDialogueTurn(relicId, input, contextInput.Today, _builder.Build(contextInput), naming, !_clock.Synced);
        }

        /// <summary>
        /// 친구 전시관의 도깨비에게 손님으로서 청하는 인사 요청 하나를 만든다. <see cref="Finish"/>로 꼭 한 번 마무리하는 것은 같다.
        /// 손님 관람은 대화 기억을 꺼내지도 남기지도 않으므로, 마무리해도 내 도깨비와의 기억은 바뀌지 않는다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">visitor가 null인 경우.</exception>
        public NpcDialogueTurn BeginVisit(int relicId, SpiritVisitor visitor)
        {
            NpcContextInput contextInput = VisitInputFor(relicId, visitor);
            return new NpcDialogueTurn(relicId, SpiritDialogueInput.Visit, contextInput.Today, _builder.Build(contextInput),
                null, !_clock.Synced);
        }

        /// <summary>패키지의 컨텍스트 구성기에 넘길 주인 장면의 입력. 날짜·시각은 한국 시간으로 채운다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        /// <exception cref="ArgumentException">input이 손님 관람인 경우. 그것은 <see cref="VisitInputFor"/>로 만든다.</exception>
        public NpcContextInput InputFor(int relicId, SpiritDialogueInput input, SpiritDialogueState state)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (input == SpiritDialogueInput.Visit)
                throw new ArgumentException("손님 관람은 주인 장면의 입력이 아닙니다. VisitInputFor로 만듭니다.", nameof(input));

            // 며칠 전의 기억인지는 서버 날짜로 센다. 기기 날짜로 남겨 둔 기억이 있으면 세기 전에 고쳐 적는다.
            RedateDeviceMemories();
            DateTime now = _clock.Now;
            DateTime today = _clock.Today;
            // 감사는 관리 전의 값과 관리 뒤의 값으로 말한다. 화면이 아는 지금 값은 관리 뒤의 것이라, 작업대가 남겨 둔 값을 쓴다.
            // 남겨 둔 감사가 없는데 감사를 청하면 화면의 값으로 대신하고, 관리 뒤는 비워 둔다(생성기가 선명으로 본다).
            // npc-v0.11.0부터 패키지의 구성기는 관리 요청을 받을 때(Build) 이 값으로 그 정령의 관리 뒤 상태(선명도, 마지막 관리)를 적어 둔다.
            // 예전에는 마무리(Finish)할 때 적었다. 그래서 감사는 서버가 관리를 마친 뒤에만 청한다(OwesThanks가 참일 때, 작업대가 정산 뒤 남긴 값으로).
            NpcCareThanks thanks = null;
            if (input == SpiritDialogueInput.Care) _careThanks.TryGetValue(relicId, out thanks);
            NpcNamingReaction naming = null;
            if (input == SpiritDialogueInput.Name) _namings.TryGetValue(relicId, out naming);
            Clarity? clarity = thanks != null ? thanks.ClarityBefore ?? state.Clarity : state.Clarity;
            DateTime? lastPurifiedAt = thanks != null ? thanks.LastPurifiedAtBefore : state.LastPurifiedAt;
            return new NpcContextInput
            {
                RelicId = relicId,
                Mode = InteractionMode.Owner,
                Input = InputName(input),
                // 비우면 마지막 관리가 "0일 전"으로 계산돼 엉뚱한 안부가 나온다. 시계가 늘 값을 준다.
                Today = today,
                Now = now,
                Clarity = clarity.HasValue ? ClarityName(clarity.Value) : null,
                // 패키지는 한국 달력 날짜끼리 뺀다. UTC 그대로 넘기면 한국 시간 0~9시의 정화가 하루 앞선 날로 세어진다.
                LastPurifiedAt = lastPurifiedAt.HasValue ? GameClock.ToKorea(lastPurifiedAt.Value) : (DateTime?)null,
                ClarityAfterCare = thanks != null && thanks.ClarityAfter.HasValue ? ClarityName(thanks.ClarityAfter.Value) : null,
                CareCount = state.CareCount,
                Nickname = _clock.Nickname,
                Memory = Memory.For(relicId, today),
                // 이름 짓기 반응은 작업대가 남겨 둔 이름으로 말한다. 남겨 둔 것이 없으면 비워 두고, 생성기는 바뀐 것이 없다고 보아 아무것도 띄우지 않는다.
                SpiritName = naming?.Name,
                PreviousSpiritName = naming?.PreviousName,
                DefaultSpiritName = naming?.DefaultName,
                SpiritNameReset = naming != null && naming.Reset
            };
        }

        /// <summary>
        /// 패키지의 컨텍스트 구성기에 넘길 손님 장면(손님 관람)의 입력. 날짜·시각은 한국 시간으로 채운다.
        /// 친구의 도깨비이므로 선명도·관리 기록·대화 기억은 넘기지 않고, 손님의 닉네임과 방문 기록만 넘긴다.
        /// </summary>
        /// <remarks>
        /// 닉네임을 모르면 게임 시계의 닉네임(나)으로 채운다. 손님이 곧 나이기 때문이다.
        /// 방문한 날들을 모르면 방문한 날 수를 넘기고, 둘 다 모르면 생성기는 처음 온 친구로 본다.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">visitor가 null인 경우.</exception>
        public NpcContextInput VisitInputFor(int relicId, SpiritVisitor visitor)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (visitor == null) throw new ArgumentNullException(nameof(visitor));
            return new NpcContextInput
            {
                RelicId = relicId,
                Mode = InteractionMode.Visitor,
                Input = NpcInputs.Visit,
                // 방문 기록의 "N일 전"은 서버가 준 한국 달력 날짜와 오늘의 차이로 센다.
                Today = _clock.Today,
                Now = _clock.Now,
                Nickname = visitor.Nickname ?? _clock.Nickname,
                VisitDates = visitor.VisitDates != null ? new List<DateTime>(visitor.VisitDates) : null,
                RecentVisitDays = visitor.RecentVisitDays
            };
        }

        /// <summary>요청을 보낸다. 예외를 던지지 않고 늘 응답을 돌려준다.</summary>
        /// <param name="thinking">모델을 기다리게 될 때 그동안 띄울 글을 한 번 받는다. 다른 스레드에서 불릴 수 있다.</param>
        /// <exception cref="ArgumentNullException">turn이 null인 경우.</exception>
        public Task<NpcResponse> RequestAsync(NpcDialogueTurn turn, CancellationToken cancellation, IProgress<string> thinking)
        {
            if (turn == null) throw new ArgumentNullException(nameof(turn));
            return _manager.RequestAsync(turn.Context.Request, cancellation, thinking);
        }

        /// <summary>
        /// 요청을 마무리한다. 띄웠으면 들려준 이야기와 꺼낸 기억을 대화 기억에 남기고,
        /// 띄우지 못했으면 고른 이야기를 "안 들려줌"으로 되돌린다. 같은 요청에 두 번째부터는 아무 일도 하지 않는다.
        /// </summary>
        /// <param name="shown">화면이 실제로 띄운 응답. 버려졌거나 취소됐으면 null.</param>
        /// <returns>대화 기억이 바뀌었으면 true. 감사(관리, 처음 깨어남)를 전한 것만으로는 true가 아니다.</returns>
        /// <exception cref="ArgumentNullException">turn이 null인 경우.</exception>
        public bool Finish(NpcDialogueTurn turn, NpcResponse shown)
        {
            if (turn == null) throw new ArgumentNullException(nameof(turn));
            if (!turn.TryFinish()) return false;
            bool changed = NpcMemoryRecorder.Record(Memory, turn.RelicId, turn.Context, shown, turn.Today, turn.DeviceDated);
            // 감사 대사를 실제로 띄웠으면 전한 것이다. 버려졌으면 남겨 두어 다음에 화면을 열 때 다시 전한다.
            // 처음 깨어남의 감사도 같다. 둘은 따로 지운다: 깨어남을 전해도 함께 남아 있던 관리 감사는 다음에 열 때 전한다.
            bool displayed = shown != null && shown.ShouldShow;
            bool thanked = displayed && (turn.Input == SpiritDialogueInput.Care && _careThanks.Remove(turn.RelicId) ||
                                         turn.Input == SpiritDialogueInput.Awaken && _awakenThanks.Remove(turn.RelicId) ||
                                         turn.Input == SpiritDialogueInput.Name && ForgetNaming(turn));
            // 이야기를 띄웠으면 기억도 함께 남으므로, 기억이 바뀐 때가 곧 이야기 순서가 바뀐 때다. 버려진 요청은 남기지 않는다.
            if (changed || thanked)
            {
                if (changed && turn.Context.StoryIndex >= 0) MarkStoryTold(turn.RelicId, turn.Context.StoryIndex);
                _unsaved = true;
                Save();
            }
            return changed;
        }

        /// <summary>
        /// 관리 플레이가 성공했음을 적어 둔다. 그 정령의 상세 화면을 다음에 열 때 인사 대신 감사를 전한다.
        /// 감사를 전하기 전에 다시 관리했으면 한 번의 감사로 묶는다: 관리 전 값은 처음 것을 두고 관리 뒤 값만 바꾼다.
        /// 앱을 다시 켜도 남도록 바로 저장한다.
        /// </summary>
        /// <param name="before">정화를 시작할 때 작업대가 알고 있던 정령의 상태(관리 전).</param>
        /// <param name="clarityAfter">정산 결과의 선명도(관리 뒤). 모르면 null.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">before가 null인 경우.</exception>
        public void RememberCare(int relicId, SpiritDialogueState before, Clarity? clarityAfter)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (before == null) throw new ArgumentNullException(nameof(before));
            _careThanks[relicId] = _careThanks.TryGetValue(relicId, out NpcCareThanks owed)
                ? owed.CaredAgain(clarityAfter)
                : new NpcCareThanks(before.Clarity, before.LastPurifiedAt, clarityAfter);
            _unsaved = true;
            Save();
        }

        /// <summary>그 정령이 아직 전하지 못한 관리 감사가 있는지.</summary>
        public bool OwesThanks(int relicId) => _careThanks.ContainsKey(relicId);

        /// <summary>
        /// 최초 정화를 마쳐 그 정령이 처음 깨어났음을 적어 둔다. 상세 화면을 처음 열 때 인사 대신 깨워 준 감사를 전한다.
        /// 이미 적혀 있으면 그대로 둔다. 앱을 다시 켜도 남도록 바로 저장한다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        public void RememberAwakening(int relicId)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (!_awakenThanks.Add(relicId)) return;
            _unsaved = true;
            Save();
        }

        /// <summary>그 정령이 아직 전하지 못한 처음 깨어남의 감사가 있는지.</summary>
        public bool OwesAwakening(int relicId) => _awakenThanks.Contains(relicId);

        /// <summary>
        /// 그 정령의 이름을 저장했음을 적어 둔다. 상세 화면을 다음에 열 때 인사 대신 이름을 반긴다.
        /// 반응을 보이기 전에 다시 바꿨으면 한 번의 반응으로 묶는다: 바꾸기 전 이름은 처음 것을 두고 지금 이름만 바꾼다.
        /// 그 결과 바뀐 것이 없으면(같은 이름을 다시 저장, 바꿨다가 처음 이름으로 돌아옴) 보일 것이 없어 남기지 않는다.
        /// 앱을 다시 켜도 남도록 바로 저장한다.
        /// </summary>
        /// <param name="previousName">바꾸기 전에 보이던 이름. 모르면 null.</param>
        /// <param name="name">저장된 이름. 기본 이름으로 되돌렸으면 기본 이름.</param>
        /// <param name="defaultName">기본 이름. 모르면 null이고, 페르소나의 이름을 기본 이름으로 본다.</param>
        /// <param name="reset">이름을 비워 보내 기본 이름으로 되돌렸는지.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        public void RememberNaming(int relicId, string previousName, string name, string defaultName, bool reset)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            bool owed = _namings.TryGetValue(relicId, out NpcNamingReaction before);
            NpcNamingReaction naming = owed
                ? before.RenamedAgain(name, defaultName, reset)
                : new NpcNamingReaction(previousName, name, defaultName, reset);
            // 같은 이름을 다시 저장해 달라진 것이 없으면 남겨 둔 것을 그대로 둔다. 새것으로 바꾸면 그 반응의 대사를 만들던 요청이
            // 자기 것이 아니라고 보아, 띄운 뒤에도 지우지 못하고 다음에 같은 반응을 또 보인다.
            if (owed && naming.SameAs(before)) return;
            if (Changes(relicId, naming)) _namings[relicId] = naming;
            else if (!owed) return;
            else _namings.Remove(relicId);
            _unsaved = true;
            Save();
        }

        /// <summary>
        /// 그 정령이 아직 보이지 못한 이름 짓기 반응이 있는지. 남겨 둔 것이 있어도 생성기가 바뀐 것이 없다고 볼 값이면 없다고 답한다
        /// (그런 값으로 청하면 아무것도 띄우지 못해 끝내 지워지지 않는다).
        /// </summary>
        public bool OwesNaming(int relicId) =>
            _namings.TryGetValue(relicId, out NpcNamingReaction naming) && Changes(relicId, naming);

        /// <summary>
        /// 띄운 이름 짓기 반응을 지운다. 그 요청이 말한 이름 바꾸기가 지금 남아 있는 것과 같을 때만 지운다.
        /// 대사를 만드는 사이 이름을 또 저장했으면(작업대의 이름 저장은 탭을 떠나도 끝까지 간다) 남아 있는 것은 새것이라 그대로 둔다.
        /// </summary>
        private bool ForgetNaming(NpcDialogueTurn turn)
        {
            if (turn.Naming == null || !_namings.TryGetValue(turn.RelicId, out NpcNamingReaction owed)) return false;
            return ReferenceEquals(owed, turn.Naming) && _namings.Remove(turn.RelicId);
        }

        /// <summary>대사 생성기가 이 이름 바꾸기에 반응하는지. 생성기의 컨텍스트 구성기와 같은 판정을 쓴다.</summary>
        private bool Changes(int relicId, NpcNamingReaction naming)
        {
            string defaultName = naming.DefaultName ?? _personas.Find(relicId)?.name;
            string applied = naming.Name ?? (naming.Reset ? defaultName : null);
            return NpcNaming.Change(applied, naming.PreviousName, defaultName, naming.Reset) != null;
        }

        /// <summary>띄운 이야기를 기록의 맨 뒤에 둔다. 다 들려준 뒤 다시 들려준 이야기는 앞의 자리에서 빼 뒤로 옮긴다.</summary>
        private void MarkStoryTold(int relicId, int index)
        {
            if (!_toldStories.TryGetValue(relicId, out List<int> told))
            {
                told = new List<int>();
                _toldStories.Add(relicId, told);
            }
            told.Remove(index);
            told.Add(index);
        }

        /// <summary>
        /// 모델을 올리는 일. 모델이 없으면 이미 끝난 일이다. 올리지 못해도 실패하지 않고 끝난다(콘솔에 남기고 기본 대사로 답한다).
        /// </summary>
        public Task ModelLoad => _modelLoad ?? Task.CompletedTask;

        /// <summary>
        /// 미리 만드는 모델의 준비: 쓴 만큼 뒤에서 다시 만들게 하고, 남겨 둔 대사 파일이 있으면 읽어 되살린다.
        /// 파일의 버전에는 대사 자료 넷의 버전과 모델을 넣는다. 하나라도 바뀌면 미리 만든 대사는 버리고 새로 만든다.
        /// </summary>
        private void AttachLineStore(INpcLineStore lineStore, ForbiddenCatalog forbidden)
        {
            _manager.RefillAfterUse = true;
            if (lineStore == null) return;
            string version = NpcLineStoreFormat.VersionOf(_personas.contentVersion, _actions.contentVersion, _lines.contentVersion,
                forbidden?.contentVersion, _model.Description);
            try
            {
                _manager.LoadStore(lineStore, version);
                _linesAttached = true;
                DevLog.Write(DevLog.Prefetch, $"남겨 둔 대사 파일을 읽음: {_manager.Cache.TotalCount}개");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"미리 만든 도깨비 대사 파일을 읽지 못했습니다. 이번 실행에서는 파일 없이 돕니다. {error.Message}");
            }
        }

        /// <summary>미리 만든 대사 파일을 지금 내용으로 쓴다. 앱이 일시정지될 때 부른다. 파일을 붙이지 않았으면 아무 일도 하지 않는다.</summary>
        /// <returns>썼으면 true.</returns>
        public bool SaveLines() => _linesAttached && !_disposed && _manager.SaveStore();

        /// <summary>
        /// 그 정령과 앞으로 이야기할 수 있음을 알린다. 미리 만드는 모델이면 그 정령의 인사·안부·감사 대사를 뒤에서 만들어 둔다.
        /// 기다리지 않는다. 모델이 아직 올라오지 않았으면 올라온 뒤에 만든다. 미리 만들지 않는 모델, 페르소나가 없는 정령이면 아무 일도 하지 않는다.
        /// 이미 만들어 둔 것은 다시 만들지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>
        /// 상황마다 패키지가 정한 채울 수(npc-v0.10.0부터 안부 8, 탭 인사 5, 손님 관람 4, 관리 감사 2, 이름 짓기 2)까지 채운다.
        /// 패키지가 모든 상황에 1개씩 먼저 만든 뒤 2개, 3개로 넘어가므로 로딩이 짧아도 빈 상황이 고르게 준다.
        /// 로딩 화면은 <see cref="WaitForLinesAsync"/>로 상황마다 1개씩 차기를 기다린다.
        /// </item>
        /// <item>
        /// npc-v0.10.0부터 견본에 그 정령의 이름 짓기 반응과 손님 관람도 든다. 이름 짓기 견본은 넘긴 이름으로 처음 지어 줌인지 바꿈·되돌림인지가
        /// 갈리므로, 이름을 고치는 화면과 같은 규칙(<see cref="NamingTemplates"/>)으로 이름을 넣는다.
        /// </item>
        /// </list>
        /// </remarks>
        /// <param name="currentName">지금 보이는 이름. 지어 준 이름이 없으면 기본 이름이다. 모르면 null이고, 그때 패키지는 처음 지어 줌으로 본다.</param>
        /// <param name="defaultName">기본 이름. 모르면 null이고, 페르소나의 이름을 기본 이름으로 본다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public void Expect(int relicId, SpiritDialogueState state, string currentName, string defaultName)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!MakesLinesAhead || _personas.Find(relicId) == null) return;

            foreach (ReactionRequest template in ExpectedTemplates(relicId, state, currentName, defaultName))
            {
                // 개수를 넣지 않아야 패키지가 정한 채울 수까지 채운다. 개수를 넣으면 그 수까지만 만든다.
                _manager.PrefetchTemplate(template);
                _expectedTemplates.Add(template);
                // 실제 요청의 상황 문장과 견줄 수 있게 견본의 상황 문장을 남긴다. 둘이 다르면 만들어 둔 대사를 쓰지 못한다.
                DevLog.Write(DevLog.Prefetch, $"도깨비 {relicId} {template.Input} 견본 | 상황: {template.Situation}");
            }
        }

        /// <summary>
        /// 그 정령의 이름을 곧 지어 줄 수 있음을 알린다. 미리 만드는 모델이면 이름 짓기 반응의 대사를 뒤에서 만들어 둔다.
        /// 기다리지 않는다. 미리 만들지 않는 모델, 페르소나가 없는 정령이면 아무 일도 하지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>
        /// 먼저 그 정령의 말투를 모델에 읽힌다(<see cref="Prepare"/>). 모델이 다른 정령을 읽어 둔 채면 패키지가 정령을 바꾸는
        /// 미리 만들기를 한동안 미루기 때문이다. 이름을 고치는 화면은 도깨비 상세와 달리 미리 읽히지 않는다.
        /// 그 자리 생성이 느린 기기에서는 패키지가 이 읽기를 건너뛰고 미룸도 없으므로, 이 줄은 그 자리 생성이 되는 기기에서만 일을 한다.
        /// </item>
        /// <item>
        /// npc-v0.10.0부터는 로딩 때 <see cref="Expect"/>가 같은 견본을 이미 넣는다. 이것은 그 뒤 이름이 바뀌었거나 로딩 때 다 만들지 못했을 때를 위해
        /// 화면을 열 때 다시 넣는 것이고, 대사가 하나도 없는 상황만 1개 만든다. 이미 있으면 패키지가 만들지 않는다.
        /// 처음 지어 줌은 한 번뿐이라, 반응을 보이면 패키지가 그 정령의 처음 지어 줌 대사와 작업을 지운다.
        /// </item>
        /// <item>이것으로 넣은 견본은 로딩 화면이 기다리는 상황(<see cref="WaitForLinesAsync"/>)에 넣지 않는다.</item>
        /// </list>
        /// </remarks>
        /// <param name="state">알고 있는 정령의 상태.</param>
        /// <param name="currentName">지금 화면에 보이는 이름. 모르면 null.</param>
        /// <param name="defaultName">기본 이름. 모르면 null이고, 페르소나의 이름을 기본 이름으로 본다.</param>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public void ExpectNaming(int relicId, SpiritDialogueState state, string currentName, string defaultName)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!MakesLinesAhead || _personas.Find(relicId) == null) return;

            Prepare(relicId);
            foreach (ReactionRequest template in NamingTemplates(relicId, state, currentName, defaultName))
            {
                _manager.PrefetchTemplate(template, 1);
                // 실제 요청의 상황 문장과 견줄 수 있게 견본의 상황 문장을 남긴다. 둘이 다르면 만들어 둔 대사를 쓰지 못한다.
                DevLog.Write(DevLog.Prefetch, $"도깨비 {relicId} {template.Input} 견본 | 상황: {template.Situation}");
            }
        }

        /// <summary>
        /// 홈에 놓인 정령을 패키지의 요청 관리자에 알린다(<see cref="NpcRequestManager.SetDisplayedRelics"/>, npc-v0.10.0).
        /// 관리자는 모든 상황에 1개씩 채운 다음부터 놓인 정령의 상황을 먼저 채우고, 놓이지 않은 정령의 손님 관람은 모델이 놀 때만 만들며 로딩 화면도 기다리지 않는다.
        /// 놓이지 않던 정령이 새로 놓이면 그 정령의 손님 관람 대사를 하나 먼저 만든다. 한 번도 알리지 않으면 모두 놓인 것으로 본다.
        /// 정리된 뒤에는 아무 일도 하지 않는다.
        /// </summary>
        /// <exception cref="ArgumentNullException">relicIds가 null인 경우.</exception>
        public void SetPlacedSpirits(IEnumerable<int> relicIds)
        {
            if (relicIds == null) throw new ArgumentNullException(nameof(relicIds));
            if (_disposed) return;
            var placed = new List<int>(relicIds);
            _manager.SetDisplayedRelics(placed);
            DevLog.Write(DevLog.Prefetch, $"홈에 놓인 도깨비: {(placed.Count == 0 ? "없음" : string.Join(", ", placed))}");
        }

        /// <summary>
        /// 이름 짓기 반응을 미리 만들 견본. 패키지의 구성기가 견본 이름으로 만든다(<see cref="NpcContextBuilder.PrefetchNamingTemplates"/>).
        /// 페르소나가 없는 정령이면 비어 있다.
        /// </summary>
        /// <remarks>
        /// 아직 보이지 못한 이름 짓기 반응이 남아 있으면 그 반응의 처음 이름을 바꾸기 전 이름으로 쓴다. 보이기 전에 다시 바꾼 이름은
        /// 한 번의 반응으로 묶이고(<see cref="RememberNaming"/>), 그 반응이 처음 지어 줌인지 바꿈인지는 처음 이름으로 갈리기 때문이다.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public List<ReactionRequest> NamingTemplates(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            _builder.PrefetchNamingTemplates(InputWithNames(relicId, state, currentName, defaultName));

        /// <summary>
        /// 그 정령을 알릴 때(<see cref="Expect"/>) 미리 만들 견본. 패키지의 구성기가 주인 장면의 탭 인사·안부·감사와
        /// 이름 짓기·손님 관람 견본을 함께 만든다(<see cref="NpcContextBuilder.PrefetchTemplates"/>). 이름은 <see cref="NamingTemplates"/>와 같은 규칙으로 넣는다.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public List<ReactionRequest> ExpectedTemplates(int relicId, SpiritDialogueState state, string currentName, string defaultName) =>
            // 견본의 시간대·닉네임은 패키지가 채우고, 만든 대사에서는 칸으로 남는다. 선명도처럼 어떤 말을 할지 정하는 값은 지금 값을 쓴다.
            _builder.PrefetchTemplates(InputWithNames(relicId, state, currentName, defaultName));

        // 이름 짓기 견본을 만들 주인 장면의 입력. 아직 보이지 못한 이름 짓기 반응이 남아 있으면 그 반응의 처음 이름을 바꾸기 전 이름으로 쓴다.
        private NpcContextInput InputWithNames(int relicId, SpiritDialogueState state, string currentName, string defaultName)
        {
            NpcContextInput input = InputFor(relicId, SpiritDialogueInput.Tap, state);
            bool owed = _namings.TryGetValue(relicId, out NpcNamingReaction naming);
            input.PreviousSpiritName = owed ? naming.PreviousName : currentName;
            // 기본 이름은 새로 받은 값이 먼저다. 저장할 때 반응이 고르는 순서(NpcNamingReaction.RenamedAgain)와 같아야 견본이 실제 요청과 맞는다.
            input.DefaultSpiritName = !string.IsNullOrWhiteSpace(defaultName) ? defaultName.Trim() : owed ? naming.DefaultName : null;
            return input;
        }

        /// <summary>
        /// 모델과 미리 만든 대사의 지금 상태를 한 줄로 돌려주고, 앞서 물었을 때와 달라진 것을 디버그 기록에 남긴다.
        /// 디버그 화면이 주기적으로 부른다. 보관한 대사 수가 바뀐 사이의 시간이 곧 대사 하나를 만드는 데 걸린 시간이다.
        /// </summary>
        public string ReportProgress()
        {
            if (_model == null) return "모델 없음(기본 대사만)";
            bool ready = ModelReady;
            // 올리기가 끝났는데 준비되지 않았으면 올리지 못한 것이다. 올리는 중과 가른다.
            string modelStatus = ready ? "모델 준비됨" : ModelLoad.IsCompleted ? "모델을 올리지 못함(기본 대사만)" : "모델 올리는 중";
            if (!_model.Prefetches) return ready ? modelStatus + " · 미리 만들지 않는 모델" : modelStatus;

            int stored = _disposed ? 0 : _manager.Cache.TotalCount;
            if (stored != _reportedLines)
            {
                double now = DevLog.Seconds;
                string gap = _reportedLines < 0 ? "처음 셈" : $"앞선 변화로부터 {now - _reportedAt:0.0}초";
                DevLog.Write(DevLog.Prefetch,
                    $"보관한 대사 {Math.Max(_reportedLines, 0)} → {stored}개 ({gap}, 요청한 상황 {_expectedTemplates.Count}개)");
                _reportedLines = stored;
                _reportedAt = now;
            }
            string slow = _manager.LiveTooSlow ? " · 느린 기기(그 자리 생성 안 함)" : "";
            return modelStatus + $" · 보관한 대사 {stored}개 · 요청한 상황 {_expectedTemplates.Count}개" + slow;
        }

        /// <summary>로딩 화면이 미리 만든 대사를 기다리는 기본 한도. 패키지의 기본값(<see cref="NpcRequestManager.PrefetchWaitLimit"/>, 30초)이다.</summary>
        public TimeSpan LinesWaitLimit => _manager.PrefetchWaitLimit;

        /// <summary>
        /// 지금까지 알린(<see cref="Expect"/>) 정령의 상황마다 미리 만든 대사가 1개씩 찰 때까지, 많아야 max만큼 기다린다. 로딩 화면이 부른다.
        /// 예외를 던지지 않고, 끝난 까닭은 결과의 <see cref="NpcPrefetchProgress.Stop"/>에 있다. 다 차지 않아도 남은 상황은 뒤에서 계속 만든다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>부른 때까지 알린 견본만 센다. 셸이 가진 정령을 다 알린 뒤에 부른다. 알린 것이 없으면 바로 끝난다(AllReady, 0/0).</item>
        /// <item>모델을 올리는 시간도 max 안에 든다. 모델을 올리지 못하면 더 기다려도 차지 않으므로 바로 멈춘다(Cancelled).</item>
        /// <item>미리 만들지 않는 모델이거나 정리된 뒤에는 바로 끝난다.</item>
        /// <item>progress는 찬 상황 수가 바뀔 때마다(처음 한 번 포함) 패키지가 쓰는 스레드에서 불린다. 화면 값을 바로 고치지 말고 옮겨 담는다.</item>
        /// </list>
        /// </remarks>
        public Task<NpcPrefetchProgress> WaitForLinesAsync(TimeSpan max, IProgress<NpcPrefetchProgress> progress = null)
        {
            if (!MakesLinesAhead) return Task.FromResult(_manager.PrefetchProgressOf(null));
            // 패키지가 기다리는 동안 셀 목록이 바뀌지 않게 지금 것을 옮겨 넘긴다.
            return WaitForLinesAsync(new List<ReactionRequest>(_expectedTemplates), max, progress);
        }

        private async Task<NpcPrefetchProgress> WaitForLinesAsync(List<ReactionRequest> templates, TimeSpan max,
            IProgress<NpcPrefetchProgress> progress)
        {
            var stop = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
            // 모델을 올리지 못했으면(실패, 정리) 더 기다려도 대사가 차지 않는다. 그때 기다리기를 멈춘다.
            _ = ModelLoad.ContinueWith(_ =>
            {
                if (ModelReady) return;
                try { stop.Cancel(); }
                catch (ObjectDisposedException) { /* 기다리기가 먼저 끝났다 */ }
            }, TaskScheduler.Default);
            try
            {
                return await _manager.WaitForPrefetchAsync(templates, max, stop.Token, progress).ConfigureAwait(false);
            }
            finally
            {
                stop.Dispose();
            }
        }

        /// <summary>모델이 올라와 대사를 만들 수 있는지. 모델이 없으면 false.</summary>
        public bool ModelReady => _model != null && _model.Generator.IsReady;

        /// <summary>
        /// 대사를 미리 만들어 두는지. 미리 만드는 모델이 붙어 있고 정리되지 않았을 때만 true다.
        /// 모델을 올리지 못했으면(올리기가 끝났는데 준비되지 않음) 만들 수 없으므로 false다. 올리는 중에는 true다.
        /// 로딩 화면은 이 값이 꺼지면 대사를 더 기다리지 않는다.
        /// </summary>
        public bool MakesLinesAhead => _model != null && _model.Prefetches && !_disposed && !ModelLoadFailed;

        // 올리기를 시작했고 끝났는데 모델이 준비되지 않았는지.
        private bool ModelLoadFailed => _modelLoad != null && _modelLoad.IsCompleted && !ModelReady;

        /// <summary>
        /// 모델을 올리는 중인지. 모델이 없거나, 올리기가 끝났거나(성공이든 실패든), 정리된 뒤에는 false다.
        /// </summary>
        public bool ModelLoading => _model != null && !_disposed && !ModelLoad.IsCompleted;

        /// <summary>
        /// 그 정령의 시스템 프롬프트를 모델에 미리 읽혀 둔다. 도깨비 상세 화면을 열 때 부르고 기다리지 않는다.
        /// 이어지는 인사와 선택지의 대사가 그만큼 빨리 나온다. 모델이 없거나 준비되지 않았거나 페르소나가 없는 정령이면 아무 일도 하지 않는다.
        /// 화면을 닫을 때의 <see cref="Cancel"/>이 함께 멈춘다.
        /// </summary>
        public void Prepare(int relicId)
        {
            if (_model == null || _disposed) return;
            // 요청 관리자의 미리 읽기는 예외를 던지지 않는다. 결과를 기다리지 않는다.
            _ = _manager.PrepareAsync(relicId, _shutdown.Token);
        }

        private async Task LoadModelAsync()
        {
            double started = DevLog.Seconds;
            DevLog.Write(DevLog.Model, $"올리기 시작: {_model.Description}");
            try
            {
                await _model.Generator.LoadAsync(_shutdown.Token).ConfigureAwait(false);
                Debug.Log($"NPC 대사 모델을 준비했습니다. {_model.Description}");
                DevLog.Write(DevLog.Model, $"올리기 끝: {DevLog.Seconds - started:0.0}초 걸림");
            }
            catch (OperationCanceledException)
            {
                // 올리는 중에 정리됐다.
                DevLog.Write(DevLog.Model, $"올리기 취소됨: {DevLog.Seconds - started:0.0}초 만에");
            }
            catch (Exception error)
            {
                // LM Studio가 꺼져 있거나 그 이름의 모델이 없는 경우다. 화면은 달라지지 않고 기본 대사가 나온다.
                Debug.LogWarning($"NPC 대사 모델을 준비하지 못해 기본 대사로 답합니다. {_model.Description}: {error.Message}");
                // 만들 수 없는 다음 안부를 줄에 쌓지 않는다.
                _builder.PrefetchTo = null;
                DevLog.Write(DevLog.Model, $"올리기 실패: {DevLog.Seconds - started:0.0}초 만에. {error.Message}");
            }
        }

        /// <summary>진행 중인 요청과 미리 읽기를 모두 버리고 모델을 내린다. 셸이 내려갈 때 부른다. 두 번 불러도 된다.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            // 늦게 끝난 대화의 마무리가 멈춘 관리자에 다음 안부를 넣지 않게 한다.
            _builder.PrefetchTo = null;
            // 앞서 쓰지 못한 기억이 있으면 마지막으로 남긴다.
            Save();
            _shutdown.Cancel();
            // 뒤에서 만들던 것을 멈추고 지금 내용을 한 번 쓴 뒤 파일을 뗀다. 늦게 끝난 저장이 다음 실행의 파일을 덮지 않게 한다.
            // 파일을 붙이지 않았어도 미리 만드는 모델이면 부른다. 뒤에서 만들던 일꾼을 여기서 멈추지 않으면 모델을 내린 뒤에도 남는다.
            if (_model != null && _model.Prefetches) _manager.CloseStore(_linesAttached, LinesCloseWait);
            _manager.CancelAll();
            _model?.Dispose();
        }

        /// <summary>
        /// 에디터에서 환경 변수(<see cref="NpcDialogueModel.LmStudioModelVariable"/>)에 모델 이름이 있으면 LM Studio 모델을, 없으면 null을 돌려준다.
        /// 빌드에서는 늘 null이다. 프로젝트가 암호화 없는 HTTP를 막고 있고, 개발 빌드를 가르는 관례도 없다.
        /// </summary>
        /// <summary>
        /// 스위치가 켜져 있고 이 기기가 조건을 채웠으면 기기 안의 모델을, 아니면 null을 돌려준다.
        /// 스위치를 켰는데 쓰지 못하면 이유를 콘솔에 한 번 남긴다. 꺼져 있으면(기본값) 아무것도 남기지 않는다.
        /// </summary>
        private static NpcDialogueModel DeviceModel(NpcDeviceSetup device, PersonaCatalog personas, ActionCatalog actions,
            ForbiddenCatalog forbidden)
        {
            if (device == null) return null;
            NpcDeviceSlmVerdict verdict = NpcDeviceSlm.Decide(NpcDeviceSlm.Read(device.Enabled));
            if (verdict == NpcDeviceSlmVerdict.Ready) return NpcDialogueModel.Device(device.Host, personas, actions, forbidden);
            if (verdict != NpcDeviceSlmVerdict.SwitchedOff)
                Debug.Log($"기기 안의 NPC 대사 모델을 쓰지 않고 기본 대사로 답합니다. 이유: {verdict}");
            DevLog.Write(DevLog.Model, $"기기 안의 모델을 쓰지 않음: {verdict}");
            return null;
        }

        private static NpcDialogueModel EditorModel(PersonaCatalog personas, ActionCatalog actions, ForbiddenCatalog forbidden)
        {
#if UNITY_EDITOR
            string modelName = Environment.GetEnvironmentVariable(NpcDialogueModel.LmStudioModelVariable);
            if (!string.IsNullOrWhiteSpace(modelName))
                return NpcDialogueModel.LmStudio(modelName, personas, actions, forbidden);
#endif
            return null;
        }

        /// <summary>그 정령의 진행 중 요청을 요청 관리자에서 취소한다.</summary>
        public void Cancel(int relicId) => _manager.Cancel(relicId);

        /// <summary>응답을 화면이 띄울 반응으로 바꾼다. 띄울 것이 없는 응답이면 대사 없는 반응이다.</summary>
        /// <remarks>
        /// 관리(정화)를 부탁하는 대사인지는 패키지가 응답에 실어 준 값(<see cref="ReactionResult.AsksCare"/>, npc-v0.5.0)을 그대로 쓴다.
        /// 패키지는 그 값을 요청에 넘긴 선명도와 고른 행동으로 정하므로(안부 답하기 + 흐려짐·재봉인), 여기서 같은 규칙을 다시 세우지 않는다.
        /// 까먹은 말인지도 패키지가 응답 메모 끝에 남기는 표시(<see cref="NpcRequestManager.ForgotNote"/>, npc-v0.7.0)로 가린다.
        /// </remarks>
        public SpiritDialogueLine LineOf(NpcResponse response)
        {
            if (response == null || !response.ShouldShow || response.Reaction == null) return new SpiritDialogueLine(null);
            ReactionResult reaction = response.Reaction;
            return new SpiritDialogueLine(reaction.Line, ActionOf(reaction.ActionId), reaction.AsksCare, IsForgotResponse(response));
        }

        /// <summary>
        /// 모델이 대사를 만들지 못해(시간 초과·출력 검사 실패·오류) 패키지가 기본 대사 대신 까먹은 말을 띄운 응답인지.
        /// 패키지는 그때 메모 끝을 "→ 까먹은 말"(<see cref="NpcRequestManager.ForgotNote"/>)로 남긴다.
        /// </summary>
        private static bool IsForgotResponse(NpcResponse response) =>
            response != null && response.UsedFallback && response.Note != null
            && response.Note.EndsWith(NpcRequestManager.ForgotNote, StringComparison.Ordinal);

        /// <summary>
        /// 생성기의 행동 ID를 몸짓으로 바꾼다. 대응은 패키지의 actions.json을 따른다.
        /// 걷기(Walking)는 손님 관람(돌아다니며 인사, 알아보기)의 몸짓이다. 친구 도깨비의 상세 화면은 도깨비를 붙잡아 두고
        /// 보여 주므로 걷게 하지 않고 서 있는 것으로 다룬다.
        /// </summary>
        public SpiritDialogueAction ActionOf(string actionId)
        {
            ActionDefinition definition = _actions.Find(actionId);
            switch (definition?.animation)
            {
                case "Positive": return SpiritDialogueAction.Positive;
                case "Struggle": return SpiritDialogueAction.Struggle;
                default: return SpiritDialogueAction.Idle;
            }
        }

        /// <summary>화면 입력을 생성기 입력 이름으로 바꾼다.</summary>
        /// <exception cref="ArgumentException">input이 정의되지 않은 값인 경우.</exception>
        public static string InputName(SpiritDialogueInput input)
        {
            switch (input)
            {
                case SpiritDialogueInput.Tap: return NpcInputs.Tap;
                case SpiritDialogueInput.AskStatus: return NpcInputs.AskStatus;
                case SpiritDialogueInput.Care: return NpcInputs.Care;
                case SpiritDialogueInput.ListenStory: return NpcInputs.ListenStory;
                case SpiritDialogueInput.Awaken: return NpcInputs.Awaken;
                case SpiritDialogueInput.Name: return NpcInputs.Name;
                case SpiritDialogueInput.Visit: return NpcInputs.Visit;
                default: throw new ArgumentException($"입력 {input}은(는) 정의되지 않았습니다.", nameof(input));
            }
        }

        /// <summary>선명도를 생성기가 받는 서버 표기로 바꾼다.</summary>
        /// <exception cref="ArgumentException">clarity가 정의되지 않은 값인 경우.</exception>
        public static string ClarityName(Clarity clarity)
        {
            switch (clarity)
            {
                case Clarity.Clear: return "CLEAR";
                case Clarity.Faded: return "FADED";
                case Clarity.Resealed: return "RESEALED";
                default: throw new ArgumentException($"선명도 {clarity}은(는) 정의되지 않았습니다.", nameof(clarity));
            }
        }

        private static T Load<T>(string path) where T : class
        {
            return NpcContentLoader.FromResources<T>(path)
                ?? throw new InvalidOperationException($"NPC 대사 자료 {path}을(를) 읽지 못했습니다.");
        }
    }
}
