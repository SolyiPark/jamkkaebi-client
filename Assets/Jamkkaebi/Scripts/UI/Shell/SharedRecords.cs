using System;
using System.Collections;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 셸 수명의 공유 기록. 서버 API 클라이언트·작업대 백엔드·도감 기록·게임 시계를 하나씩 갖고, 탭 씬이 Current로 가져다 쓴다.
    /// 작업대는 숨기면 꺼지는 탭이라 공유 기록을 그 안에 두지 않는다.
    /// </summary>
    /// <remarks>
    /// 서버 주소가 있으면 ServerWorkbenchBackend, 없으면 MockWorkbenchBackend를 쓴다. 서버 실패 시 모의로 바꾸지 않는다.
    /// API 클라이언트는 여기 하나만 두고 친구 탭도 함께 쓴다. 탭마다 만들면 회전하는 refresh 토큰을 서로 소비해
    /// 재발급이 실패(A005)하기 때문이다. 작업대 HTTP 코루틴도 꺼지지 않는 이 오브젝트에서 돈다.
    /// </remarks>
    public sealed class SharedRecords : MonoBehaviour
    {
        [Tooltip("도감 씬과 같은 CollectionCatalog.asset. 다른 인스턴스면 도감이 기록을 거부한다.")]
        [SerializeField] private CollectionCatalog _collectionCatalog;

        [Tooltip("서버 기본 주소. 비우면 환경 변수 JAMKKAEBI_SERVER_URL을 쓰고, 그것도 없으면 모의 모드다. 토큰은 Inspector에 넣지 않는다.")]
        [SerializeField] private string _serverBaseUrl = "";

        [Tooltip("기기 안의 대사 모델(SLM)을 쓴다. 꺼 두면 도깨비는 기본 대사로만 말한다. " +
                 "켜도 Android 기기에서 메모리 기준을 채우고 모델 파일이 이미 기기에 있을 때만 모델을 올린다. 모델을 내려받지는 않는다.")]
        [SerializeField] private bool _deviceSlmEnabled;

        /// <summary>
        /// 모의 모드에서 도깨비 대화 기억과 이야기 순서를 남기는 파일 이름. Application.persistentDataPath 아래에 둔다.
        /// 서버 모드는 계정마다 다른 파일을 쓴다(<see cref="DialogueMemoryFileNameFor"/>).
        /// </summary>
        public const string DialogueMemoryFileName = "npc_memory.json";

        /// <summary>검증용. 대화 기억 파일을 이 경로로 바꾼다. 테스트가 실제 플레이 기록을 읽거나 덮어쓰지 않게 한다.</summary>
        internal static string DialogueMemoryPathOverride { get; set; }

        /// <summary>
        /// 검증용. 대화 기억 파일을 두는 폴더만 바꾼다. 파일 이름은 실제와 같이 모드와 계정으로 정해져(<see cref="DialogueMemoryFileNameFor"/>),
        /// 계정마다 파일이 갈리는지를 실제 플레이 기록을 건드리지 않고 볼 수 있다. <see cref="DialogueMemoryPathOverride"/>가 있으면 그쪽이 먼저다.
        /// </summary>
        internal static string DialogueMemoryDirectoryOverride { get; set; }

        /// <summary>
        /// 검증용. 서버 주소와 토큰을 찾는 대신 이 클라이언트를 쓴다. 전송을 바꿔 끼운 클라이언트로 서버 모드의 셸을 서버 없이 띄운다.
        /// </summary>
        internal static JamkkaebiApiClient ApiOverride { get; set; }

        /// <summary>셸에 있는 공유 기록. 탭 씬만 단독으로 열었으면 null이다.</summary>
        public static SharedRecords Current { get; private set; }

        public Func<DateTime> Clock { get; private set; }

        /// <summary>
        /// 게임의 날짜·시각(한국 시간)과 내 닉네임. 홈이 전시관 응답을 받을 때마다 서버 값으로 맞춘다.
        /// 모의 모드와 서버 값을 받기 전에는 기기 시계의 한국 시간이다.
        /// </summary>
        public GameClock GameClock { get; private set; }

        /// <summary>
        /// 도깨비 대사 요청 경계. NPC 대사 생성기의 규칙 기반 기본 대사를 낸다.
        /// 대사 자료를 읽지 못했으면 대사 없는 빈 구현이다.
        /// </summary>
        public ISpiritDialogueSource Dialogue { get; private set; }

        public IWorkbenchBackend Workbench { get; private set; }

        /// <summary>공용 서버 API 클라이언트. 모의 모드면 null.</summary>
        public JamkkaebiApiClient Api { get; private set; }

        public bool UsesServer => Api != null;
        public CollectionProgress Collection { get; private set; }
        public CollectionRecorder Recorder { get; private set; }

        private void Awake()
        {
            if (Current != null)
            {
                Debug.LogWarning("SharedRecords가 이미 있어 이 컴포넌트는 쓰지 않습니다.", this);
                Destroy(this);
                return;
            }

            if (_collectionCatalog == null)
            {
                Debug.LogError("collectionCatalog가 비어 있습니다.", this);
                Destroy(this);
                return;
            }

            Clock = () => DateTime.UtcNow;
            GameClock = new GameClock(Clock, () => TimeSpan.FromSeconds(Time.realtimeSinceStartupAsDouble));
            Api = ApiOverride ?? ServerConnection.Create(_serverBaseUrl);
            // 응답의 서버 시각이 언제 것인지 가리도록, 요청을 실제로 내보낼 때마다 게임 시계의 표시를 붙인다.
            if (Api != null) Api.MarkSend = GameClock.MarkRequest;
            Workbench = Api != null ? new ServerWorkbenchBackend(Api, this) : (IWorkbenchBackend)WorkbenchDemo.CreateBackend(Clock);
            Collection = new CollectionProgress(_collectionCatalog);
            Recorder = new CollectionRecorder(Collection, WorkbenchRelicSeed.Instance);
            Dialogue = CreateDialogue();

            Current = this;
        }

        /// <summary>시작할 때 이미 최초 정화를 마친 정령을 도감에 확인한 상태로 채운다(작업대 홈 조회가 먼저 왔으면 그쪽이 이미 채웠다).</summary>
        private IEnumerator Start()
        {
            yield return Workbench.GetWorkbench(
                snapshot =>
                {
                    Recorder.SyncCompleted(snapshot.Spirits.Select(spirit => spirit.RelicId));
                    // 가진 정령을 대사 쪽에 알린다. 대사를 미리 만드는 구현(기기 안의 모델)만 일을 한다.
                    // 마지막 정화 시각은 이 조회에 없어 모르는 값으로 둔다.
                    foreach (WorkbenchSpirit spirit in snapshot.Spirits)
                        Dialogue.Expect(spirit.RelicId, new SpiritDialogueState(spirit.Clarity, null, spirit.CareCount));
                },
                error => { Debug.LogWarning($"작업대를 조회하지 못했습니다. {error}", this); });
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            // 진행 중인 대사 요청을 버리고, 붙어 있는 모델이 있으면 내린다.
            (Dialogue as IDisposable)?.Dispose();
        }

        /// <summary>
        /// 앱이 뒤로 내려갈 때 아직 남기지 못한 대화 기억을 남긴다. 모바일에서는 이 뒤에 앱이 그대로 꺼질 수 있다.
        /// 게임 시계에는 내려갈 때와 돌아올 때를 알려, 뒤에 있던 동안 실행 시간이 세지 못한 시간을 메우게 한다.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                GameClock?.Suspend();
                SaveDialogue();
            }
            else
            {
                GameClock?.Resume();
            }
        }

        private void OnApplicationQuit() => SaveDialogue();

        private void SaveDialogue() => (Dialogue as NpcSpiritDialogueSource)?.Save();

        private ISpiritDialogueSource CreateDialogue()
        {
            try
            {
                // 모델 오브젝트는 앱이 켜져 있는 동안 남는 이 셸 오브젝트에 붙는다.
                var device = new NpcDeviceSetup(gameObject, _deviceSlmEnabled, DialogueLinesPath());
                return SpiritDialogueSources.CreateNpc(GameClock, DialogueMemoryPath(Api), device);
            }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException)
            {
                // 대사가 없어도 게임은 진행한다. 말풍선과 이야기 듣기만 나오지 않는다.
                Debug.LogError($"NPC 대사 자료를 읽지 못해 도깨비가 말하지 않습니다. {error.Message}", this);
                return new SilentSpiritDialogueSource();
            }
        }
        
        /// <summary>
        /// 대화 기억 파일의 이름. 계정이 다르면 파일도 달라, 앞 계정의 이름·감사·이야기 순서가 다음 계정에 넘어가지 않는다.
        /// </summary>
        /// <param name="api">공용 서버 API 클라이언트. 모의 모드면 null.</param>
        /// <returns>
        /// 모의 모드는 <see cref="DialogueMemoryFileName"/>, 서버 모드는 토큰의 계정으로 이름 붙인 파일.
        /// 서버 모드인데 계정을 알 수 없으면(토큰이 없거나 읽을 수 없음) null이고, 그때는 파일에 남기지 않는다.
        /// </returns>
        internal static string DialogueMemoryFileNameFor(JamkkaebiApiClient api)
        {
            if (api == null) return DialogueMemoryFileName;
            string key = ServerAccount.FileKey(api.AccountSubject);
            return key == null ? null : $"npc_memory_{key}.json";
        }

        /// <summary>
        /// 대화 기억 파일의 경로. 셸이 뜰 때의 계정으로 한 번 정한다. 편집 모드(에디터 테스트)에서는 파일을 쓰지 않는다.
        /// 계정을 알 수 없으면 null이라 앱이 켜져 있는 동안만 기억한다. 누구 것인지 모르는 기억을 다른 계정이 읽을 파일에 두지 않는다.
        /// </summary>
        private static string DialogueMemoryPath(JamkkaebiApiClient api)
        {
            if (!string.IsNullOrEmpty(DialogueMemoryPathOverride)) return DialogueMemoryPathOverride;
            if (!Application.isPlaying) return null;
            string fileName = DialogueMemoryFileNameFor(api);
            if (fileName == null)
            {
                Debug.LogWarning("서버 계정을 알 수 없어 도깨비 대화 기억을 파일에 남기지 않습니다. 앱이 켜져 있는 동안만 기억합니다.");
                return null;
            }
            return Path.Combine(DialogueDirectory(), fileName);
        }

        private static string DialogueDirectory() =>
            string.IsNullOrEmpty(DialogueMemoryDirectoryOverride) ? Application.persistentDataPath : DialogueMemoryDirectoryOverride;

        /// <summary>
        /// 미리 만든 대사 파일의 경로. 기기 안의 모델을 쓸 때만 읽고 쓴다. 대화 기억 파일을 테스트용 경로로 바꿨으면 그 옆에 두고,
        /// 편집 모드에서는 파일을 쓰지 않는다.
        /// </summary>
        private static string DialogueLinesPath()
        {
            if (!string.IsNullOrEmpty(DialogueMemoryPathOverride))
                return Path.Combine(Path.GetDirectoryName(DialogueMemoryPathOverride) ?? "", NpcDeviceSlm.LinesFileName);
            return Application.isPlaying ? Path.Combine(DialogueDirectory(), NpcDeviceSlm.LinesFileName) : null;
        }

        [ContextMenu("Dev/도감 기록 출력")]
        private void LogCollection()
        {
            if (Collection == null) return; // Awake에서 쓰지 않게 됐거나 Play 중이 아닐 때
            Debug.Log($"도감 등록 {Collection.RestoredCount}/{Collection.TotalCount}", this);
        }
    }
}