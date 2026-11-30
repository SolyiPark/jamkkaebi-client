using System;
using System.Threading;
using System.Threading.Tasks;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Memory;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// NPC 대사 생성기(<c>Jamkkaebi.Npc</c> 패키지)를 게임 상태와 잇는다. 셸이 하나를 만들어 앱이 켜져 있는 동안 쓴다.
    /// 대사 자료, 이야기 순서, 요청 관리자, 대화 기억을 갖고, 요청 하나를 만들고(Begin) 보내고(RequestAsync) 마무리한다(Finish).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>지금은 모델 없이 규칙 기반 기본 대사만 낸다. 이야기는 검수한 고정 대사를 차례로 꺼낸다.</item>
    /// <item>날짜·시각·닉네임은 <see cref="GameClock"/>에서, 대화 기억은 기억 저장소에서 채운다. 화면은 선명도·마지막 정화 시각·관리 횟수만 넘긴다.</item>
    /// <item>이야기 순서와 대화 기억은 앱이 켜져 있는 동안만 남는다.</item>
    /// </list>
    /// </remarks>
    public sealed class NpcDialogueService
    {
        private const string PersonasPath = "Npc/personas";
        private const string DefaultLinesPath = "Npc/default_lines";
        private const string ActionsPath = "Npc/actions";

        private readonly PersonaCatalog _personas;
        private readonly DefaultLineCatalog _lines;
        private readonly ActionCatalog _actions;
        private readonly GameClock _clock;
        private readonly NpcContextBuilder _builder;
        private readonly NpcRequestManager _manager;

        /// <summary>정령별 대화 기억.</summary>
        public NpcMemoryStore Memory { get; }

        /// <summary>패키지에 들어 있는 대사 자료로 만든다.</summary>
        /// <exception cref="ArgumentNullException">clock이 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">패키지의 대사 자료를 읽지 못한 경우.</exception>
        public static NpcDialogueService Create(GameClock clock)
        {
            return new NpcDialogueService(Load<PersonaCatalog>(PersonasPath), Load<DefaultLineCatalog>(DefaultLinesPath),
                Load<ActionCatalog>(ActionsPath), clock);
        }

        /// <param name="memory">대화 기억 저장소. 생략하면 빈 저장소로 시작한다.</param>
        /// <exception cref="ArgumentNullException">memory를 뺀 인자가 null인 경우.</exception>
        /// <exception cref="ArgumentException">기본 대사 자료에 공용 대사(fallback)가 없는 경우.</exception>
        public NpcDialogueService(PersonaCatalog personas, DefaultLineCatalog lines, ActionCatalog actions, GameClock clock,
            NpcMemoryStore memory = null)
        {
            _personas = personas ?? throw new ArgumentNullException(nameof(personas));
            _lines = lines ?? throw new ArgumentNullException(nameof(lines));
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (lines.fallback == null) throw new ArgumentException("기본 대사 자료에 공용 대사가 없습니다.", nameof(lines));
            Memory = memory ?? new NpcMemoryStore();

            // 구성기와 규칙 기반 생성기가 같은 이야기 순서를 봐야 고른 이야기와 나오는 대사가 맞는다.
            var stories = new StoryRotation();
            _builder = new NpcContextBuilder(personas, stories);
            _manager = new NpcRequestManager(null, new RuleBasedReactionGenerator(lines, new Random(), stories));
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
        public NpcDialogueTurn Begin(int relicId, SpiritDialogueInput input, SpiritDialogueState state)
        {
            NpcContextInput contextInput = InputFor(relicId, input, state);
            return new NpcDialogueTurn(relicId, contextInput.Today, _builder.Build(contextInput));
        }

        /// <summary>패키지의 컨텍스트 구성기에 넘길 입력. 날짜·시각은 한국 시간으로 채운다.</summary>
        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작은 경우.</exception>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public NpcContextInput InputFor(int relicId, SpiritDialogueInput input, SpiritDialogueState state)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (state == null) throw new ArgumentNullException(nameof(state));

            DateTime now = _clock.Now;
            DateTime today = _clock.Today;
            return new NpcContextInput
            {
                RelicId = relicId,
                Mode = InteractionMode.Owner,
                Input = InputName(input),
                // 비우면 마지막 관리가 "0일 전"으로 계산돼 엉뚱한 안부가 나온다. 시계가 늘 값을 준다.
                Today = today,
                Now = now,
                Clarity = state.Clarity.HasValue ? ClarityName(state.Clarity.Value) : null,
                // 패키지는 한국 달력 날짜끼리 뺀다. UTC 그대로 넘기면 한국 시간 0~9시의 정화가 하루 앞선 날로 세어진다.
                LastPurifiedAt = state.LastPurifiedAt.HasValue ? GameClock.ToKorea(state.LastPurifiedAt.Value) : (DateTime?)null,
                CareCount = state.CareCount,
                Nickname = _clock.Nickname,
                Memory = Memory.For(relicId, today)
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
        /// <returns>대화 기억이 바뀌었으면 true.</returns>
        /// <exception cref="ArgumentNullException">turn이 null인 경우.</exception>
        public bool Finish(NpcDialogueTurn turn, NpcResponse shown)
        {
            if (turn == null) throw new ArgumentNullException(nameof(turn));
            if (!turn.TryFinish()) return false;
            return NpcMemoryRecorder.Record(Memory, turn.RelicId, turn.Context, shown, turn.Today);
        }

        /// <summary>그 정령의 진행 중 요청을 요청 관리자에서 취소한다.</summary>
        public void Cancel(int relicId) => _manager.Cancel(relicId);

        /// <summary>응답을 화면이 띄울 반응으로 바꾼다. 띄울 것이 없는 응답이면 대사 없는 반응이다.</summary>
        public SpiritDialogueLine LineOf(NpcResponse response)
        {
            if (response == null || !response.ShouldShow || response.Reaction == null) return new SpiritDialogueLine(null);
            return new SpiritDialogueLine(response.Reaction.Line, ActionOf(response.Reaction.ActionId));
        }

        /// <summary>
        /// 생성기의 행동 ID를 몸짓으로 바꾼다. 대응은 패키지의 actions.json을 따른다.
        /// 걷기(Walking)는 손님 관람의 몸짓이라 상세 화면에서는 나오지 않고, 나오면 서 있는 것으로 다룬다.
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
