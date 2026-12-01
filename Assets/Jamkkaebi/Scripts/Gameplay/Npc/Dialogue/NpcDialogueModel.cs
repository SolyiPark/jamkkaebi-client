using System;
using System.Net.Http;
using Jamkkaebi.Npc;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 대사를 만들 모델 하나. 대사 서비스에 넘기면 인사·안부·감사를 규칙 기반 기본 대사 대신 모델로 만들어 보고,
    /// 안 되면(준비 안 됨, 시간 초과, 검사 실패) 기본 대사로 답한다. 넘기지 않으면 기본 대사만 낸다.
    /// </summary>
    /// <remarks>
    /// 지금 있는 것은 PC의 LM Studio 서버에 붙는 개발용 모델뿐이고, 에디터에서 환경 변수가 있을 때만 쓴다
    /// (<see cref="LmStudioModelVariable"/>). 기기 안에서 도는 모델은 뒤의 변경에서 더한다.
    /// </remarks>
    public sealed class NpcDialogueModel : IDisposable
    {
        /// <summary>
        /// 에디터에서 LM Studio를 켜는 환경 변수. 값은 LM Studio 모델 목록의 이름 그대로다(예: google/gemma-4-e2b).
        /// 비어 있으면 모델 없이 기본 대사만 낸다. 자산이나 PlayerPrefs에 남기지 않는다.
        /// </summary>
        public const string LmStudioModelVariable = "JAMKKAEBI_NPC_LMSTUDIO_MODEL";

        /// <summary>
        /// LM Studio 서버 주소. 같은 PC의 기본 포트다. localhost로 적으면 Windows가 IPv6부터 붙어 보느라 요청마다 2초쯤 늦는다.
        /// </summary>
        public const string LmStudioUrl = "http://127.0.0.1:1234";

        /// <summary>에디터에서 모델의 답을 기다리는 한도. PC가 느려도 답을 보도록 넉넉히 둔다. 넘으면 기본 대사로 답한다.</summary>
        public static readonly TimeSpan LmStudioTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// 기기 안에서 모델을 돌리는 LLMUnity 연결부(대사 패키지의 <c>LlmUnityRuntime</c>)를 이 빌드에서 쓸 수 있는지.
        /// LLMUnity 패키지(<c>ai.undream.llm</c>)가 3.0.3 이상 4.0.0 미만으로 설치돼 있을 때만 true다.
        /// 버전이 이 범위를 벗어나면 연결부가 컴파일 오류 없이 통째로 빠지므로, 쓰기 전에 이것으로 가린다.
        /// 지금은 이 값을 보는 코드가 없고, 기기 안의 모델은 뒤의 변경에서 더한다.
        /// </summary>
        public static bool LlmUnityAvailable =>
#if JAMKKAEBI_LLMUNITY
            true;
#else
            false;
#endif

        private readonly IDisposable _resource;

        /// <summary>모델로 대사를 만드는 생성기.</summary>
        public INpcReactionGenerator Generator { get; }

        /// <summary>요청 하나가 모델의 답을 기다리는 한도.</summary>
        public TimeSpan Timeout { get; }

        /// <summary>콘솔에 남길 때 쓰는 모델 설명. 주소와 모델 이름처럼 비밀이 아닌 것만 담는다.</summary>
        public string Description { get; }

        /// <param name="resource">모델을 다 쓴 뒤 정리할 것(연결 등). 없으면 null.</param>
        /// <exception cref="ArgumentNullException">generator가 null인 경우.</exception>
        /// <exception cref="ArgumentOutOfRangeException">timeout이 0 이하인 경우.</exception>
        public NpcDialogueModel(INpcReactionGenerator generator, TimeSpan timeout, string description, IDisposable resource = null)
        {
            Generator = generator ?? throw new ArgumentNullException(nameof(generator));
            if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout), "기다리는 한도는 0보다 커야 합니다.");
            Timeout = timeout;
            Description = string.IsNullOrEmpty(description) ? "이름 없는 모델" : description;
            _resource = resource;
        }

        /// <summary>모델 런타임 하나를 프롬프트 조립기·출력 검사기와 묶어 대사 모델로 만든다.</summary>
        /// <param name="backend">모델 런타임. IDisposable이면 <see cref="Dispose"/>에서 함께 정리한다.</param>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public static NpcDialogueModel FromBackend(INpcModelBackend backend, PersonaCatalog personas, ActionCatalog actions,
            ForbiddenCatalog forbidden, TimeSpan timeout, string description)
        {
            if (backend == null) throw new ArgumentNullException(nameof(backend));
            if (personas == null) throw new ArgumentNullException(nameof(personas));
            if (actions == null) throw new ArgumentNullException(nameof(actions));
            if (forbidden == null) throw new ArgumentNullException(nameof(forbidden));

            // 페르소나를 넘겨야 출력 검사기가 자기 이름 부르기와 존댓말·반말 섞기를 거른다.
            var generator = new SlmReactionGenerator(backend, new PromptAssembler(personas, actions),
                new NpcOutputValidator(new NpcLineFilter(forbidden), personas));
            return new NpcDialogueModel(generator, timeout, description, backend as IDisposable);
        }

        /// <summary>같은 PC의 LM Studio 서버에 붙는 개발용 모델.</summary>
        /// <param name="modelName">LM Studio 모델 목록의 이름.</param>
        /// <param name="handler">HTTP를 보낼 처리기. 생략하면 실제로 보낸다. 테스트가 서버 없이 응답을 정할 때 넣는다.</param>
        /// <exception cref="ArgumentException">modelName이 비어 있는 경우.</exception>
        /// <exception cref="ArgumentNullException">자료가 null인 경우.</exception>
        public static NpcDialogueModel LmStudio(string modelName, PersonaCatalog personas, ActionCatalog actions,
            ForbiddenCatalog forbidden, HttpMessageHandler handler = null)
        {
            if (string.IsNullOrWhiteSpace(modelName)) throw new ArgumentException("모델 이름이 비어 있습니다.", nameof(modelName));

            string name = modelName.Trim();
            var options = new LmStudioOptions
            {
                BaseUrl = LmStudioUrl,
                Model = name,
                UseJsonSchema = UsesJsonSchema(name)
            };
            var backend = handler != null ? new LmStudioModelBackend(options, handler) : new LmStudioModelBackend(options);
            return FromBackend(backend, personas, actions, forbidden, LmStudioTimeout, $"LM Studio {LmStudioUrl} {name}");
        }

        /// <summary>
        /// 그 모델에 JSON 스키마를 형식 제약으로 넘길지. Kanana는 기기에서 스키마 없이 돌므로, 같은 조건으로 보려고 끈다.
        /// </summary>
        public static bool UsesJsonSchema(string modelName) =>
            modelName == null || modelName.IndexOf("kanana", StringComparison.OrdinalIgnoreCase) < 0;

        /// <summary>모델을 내리고 연결을 정리한다.</summary>
        public void Dispose()
        {
            Generator.Unload();
            _resource?.Dispose();
        }
    }
}
