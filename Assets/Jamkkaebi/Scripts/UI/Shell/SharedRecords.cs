using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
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

        [Tooltip("서버 기본 주소. 비우면 환경 변수 JAMKKAEBI_SERVER_URL을 쓰고, 그것도 없으면 모의 모드다. 토큰은 Inspector에 넣지 않는다. " +
                 "로딩 씬(LoadingScreen)의 서버 기본 주소에도 같은 값을 넣는다. 로딩 화면이 그 주소로 로그인 화면을 거칠지 정한다.")]
        [SerializeField] private string _serverBaseUrl = "";

        [Tooltip("기기 안의 대사 모델(SLM)을 쓴다. 꺼 두면 도깨비는 기본 대사로만 말한다. " +
                 "켜도 Android 기기에서 메모리 기준을 채우고 모델 파일이 이미 기기에 있을 때만 모델을 올린다. 모델을 내려받지는 않는다.")]
        [SerializeField] private bool _deviceSlmEnabled;

        [Tooltip("프로필 바의 값을 내는 곳. 서버 모드에서 지금 계정의 닉네임과 프로필 그림을 넣는다. 비우면 넣지 않는다.")]
        [SerializeField] private ProfileDataSource _profile;

        [Tooltip("프로필 그림 뒤에 까는 봉인 매개체 타일을 찾는 목록(SealMediumCatalog.asset). 비우면 프로필 바의 기본 바탕을 둔다.")]
        [SerializeField] private SealMediumCatalog _sealMediums;

        [Tooltip("개발용. 모의 모드에서 데모 상태(도깨비 넷·건물) 대신 아무것도 없는 새 계정으로 시작한다. 튜토리얼처럼 첫 접속 흐름을 볼 때 켠다. " +
                 "서버 모드에는 영향이 없다. 켠 채로 씬을 커밋하지 않는다.")]
        [SerializeField] private bool _mockStartsEmpty;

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

        /// <summary>
        /// 가진 정령을 대사 쪽에 다 알렸는지(<see cref="DialogueExpectations"/>). 미리 만들지 않는 구성이거나 작업대 조회가 실패했어도
        /// 더 알릴 것이 없으므로 true다. 로딩 화면은 이것이 true가 된 뒤에 미리 만든 대사를 센다(그 전에 세면 셀 것이 없다).
        /// </summary>
        public bool SpiritsExpected { get; private set; }

        public IWorkbenchBackend Workbench { get; private set; }

        /// <summary>상자를 여는 하나의 창구. 상자 상태와 결과를 받지 못한 열기 요청을 탭 화면보다 오래 기억한다.</summary>
        public BoxDesk Boxes { get; private set; }

        /// <summary>이 빌드가 기기 안의 대사 모델을 쓰도록 켜 두었는지(씬의 스위치). 설정창이 모델 받기·지우기를 보일지 정하는 데 쓴다.</summary>
        public bool DeviceSlmSwitch => _deviceSlmEnabled;

        /// <summary>봉인 매개체 목록. 계정 창이 도깨비 그림 뒤에 깔 매개체 타일을 찾는 데 쓴다. 씬에 잇지 않았으면 null.</summary>
        public SealMediumCatalog SealMediums => _sealMediums;

        /// <summary>
        /// 도깨비 번호로 동그랗게 구운 프로필 그림을 찾는 길. 셸(TabHost)이 넣는다. 넣으면 프로필 바를 바로 다시 그린다.
        /// 없거나 그림을 못 찾으면 프로필 바는 도감 그림과 매개체 타일로 대신 그린다(<see cref="AccountProfile.Create"/>).
        /// </summary>
        public Func<int?, Sprite> AvatarCircles
        {
            get => _avatarCircles;
            set
            {
                _avatarCircles = value;
                if (Current == this && isActiveAndEnabled) ShowAccount();
            }
        }
        private Func<int?, Sprite> _avatarCircles;

        /// <summary>
        /// 새로 받은 건물을 알릴 차례. 같은 건물을 두 번 알리지 않게 한다. 씬보다 오래 사는 하나라, 알림을 보기 전에
        /// 로그인이 풀려 셸이 다시 떠도 남는다.
        /// </summary>
        public BuildingAwardNotices BuildingNotices => BuildingAwardNotices.Shared;

        /// <summary>도깨비를 친구에게 숨기거나 다시 보이는 창구. 도감이 쓴다. 숨김 여부는 실행 중 메모리에만 있다.</summary>
        public SpiritVisibilityDesk Visibility { get; private set; }

        // 숨김 창구가 아는 값의 주인(친구 코드). 다른 계정으로 바뀌거나 로그아웃하면 창구를 비운다.
        private string _visibilityAccount;

        // 상자 창구가 기억하는 값의 주인(친구 코드). 다른 계정으로 바뀌면 창구를 비운다.
        private string _boxAccount;

        /// <summary>
        /// 공용 서버 API 클라이언트. 모의 모드면 null. 서버 세션(<see cref="ServerSession"/>)의 것과 같은 객체라
        /// 셸 씬을 다시 불러와도 바뀌지 않는다.
        /// </summary>
        public JamkkaebiApiClient Api { get; private set; }

        public bool UsesServer => Api != null;

        /// <summary>
        /// 모의 모드를 데모 상태 대신 아무것도 없는 새 계정으로 시작했는지(개발용 설정). 서버 모드면 늘 false다.
        /// 홈은 이때 데모 도깨비를 세워 두지 않는다(튜토리얼이 직접 세우게 안내한다).
        /// </summary>
        public bool StartsEmpty => !UsesServer && MockStartsEmpty;

        /// <summary>모의 모드를 빈 새 계정으로 시작할지. 검증용 덮어쓰기가 있으면 그것을, 없으면 씬의 설정을 따른다.</summary>
        private bool MockStartsEmpty => MockStartsEmptyOverride ?? _mockStartsEmpty;
        public CollectionProgress Collection { get; private set; }
        public CollectionRecorder Recorder { get; private set; }

        // 도감 상세를 열어 신규 표시가 풀리면 서버에 알린다. 모의 모드에는 없다.
        private CollectionViewedReporter _viewedReporter;

        // 씬에 넣어 둔 프로필 바의 값. 계정이 주지 않는 칸(모르는 연속 일수, 기본 그림)을 여기서 채운다.
        private ProfileData _profileDefaults;
        // 모의 모드에서만. 모의 정성이 바뀌면 프로필 바에 그린다.
        private MockWorkbenchBackend _mockWorkbench;

        // 프로필을 마지막으로 물은 게임 일자. 연속 기록은 날이 바뀌면 달라지므로 날이 바뀌면 한 번 다시 묻는다.
        private DateTime _profileDay;

        /// <summary>검증용. 기기 시계(UTC) 대신 이것을 쓴다. 셸이 뜨기 전에 넣는다.</summary>
        internal static Func<DateTime> ClockOverride { get; set; }

        /// <summary>검증용. 씬의 설정 대신 모의 모드를 빈 새 계정으로 시작할지 정한다. null이면 씬의 설정을 따른다. 셸이 뜨기 전에 넣는다.</summary>
        internal static bool? MockStartsEmptyOverride { get; set; }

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

            Clock = ClockOverride ?? (() => DateTime.UtcNow);
            GameClock = new GameClock(Clock, () => TimeSpan.FromSeconds(Time.realtimeSinceStartupAsDouble));
            // 세션에 클라이언트가 있으면(앞서 불러온 셸이 만들었거나 테스트가 넣음) 그것을 쓴다. 없을 때만 만들어 세션에 넣는다.
            // 토큰이 클라이언트의 메모리에만 있어, 씬마다 새로 만들면 씬을 다시 불러올 때 로그인이 사라진다.
            Api = ServerSession.Api;
            if (Api == null)
            {
                Api = ServerConnection.Create(_serverBaseUrl);
                if (Api != null) ServerSession.Open(Api);
            }
            // 응답의 서버 시각이 언제 것인지 가리도록, 요청을 실제로 내보낼 때마다 게임 시계의 표시를 붙인다.
            if (Api != null) Api.MarkSend = GameClock.MarkRequest;
            Workbench = Api != null ? CreateServerWorkbench()
                : MockStartsEmpty ? WorkbenchDemo.CreateEmptyBackend(Clock) : WorkbenchDemo.CreateBackend(Clock);
            Boxes = new BoxDesk(Workbench, routine => StartCoroutine(routine));
            // 건물 알림의 기억은 앞 셸에서 넘어온다. 모의 모드는 백엔드가 새로 만들어져 앞의 것이 뜻이 없으니 비운다.
            // 서버 모드는 같은 계정이면 그대로 잇는다(보지 못한 알림도, 가진 건물의 기준도). 로그인해 들어왔으면 계정을 이미 알고 있어,
            // 작업대 조회가 오기 전에 여기서 다른 계정의 기억을 버린다. 계정을 아직 모르면(토큰만 있음) 프로필이 올 때까지 알림을 보류한다.
            if (Api == null) BuildingNotices.Reset();
            else if (ServerSession.Account != null) BuildingNotices.ClaimFor(ServerSession.Account.FriendCode);
            else BuildingNotices.AwaitOwner();
            _boxAccount = ServerSession.Account?.FriendCode;
            Visibility = new SpiritVisibilityDesk(Api, routine => StartCoroutine(routine));
            _visibilityAccount = ServerSession.Account?.FriendCode;
            Collection = new CollectionProgress(_collectionCatalog);
            Recorder = new CollectionRecorder(Collection, WorkbenchRelicSeed.Instance);
            if (Api != null) _viewedReporter = new CollectionViewedReporter(Collection, WorkbenchRelicSeed.Instance, Api, this);
            // 에디터에서 셸 씬을 직접 열면 로딩 화면을 거치지 않는다. 그때도 디버그 기록을 여기서 시작한다.
            DevMode.Begin();
            DevLog.Write(DevLog.Loading, Api != null ? "셸 시작(서버 모드)" : "셸 시작(모의 모드)");
            Dialogue = CreateDialogue();
            var npcDialogue = Dialogue as NpcSpiritDialogueSource;
            DevMode.Status = npcDialogue != null ? npcDialogue.ReportProgress : (Func<string>)(() => "대사 자료를 읽지 못함");
            if (_profile != null) _profileDefaults = _profile.Current;
            // 모의 모드에는 서버 계정이 없어 프로필이 정성을 모른다. 모의 백엔드의 잔액을 대신 그린다.
            if (Api == null && Workbench is MockWorkbenchBackend mock)
            {
                _mockWorkbench = mock;
                _mockWorkbench.JeongseongChanged += ShowMockJeongseong;
                ShowMockJeongseong(mock.Jeongseong);
            }

            Current = this;
        }

        private IWorkbenchBackend CreateServerWorkbench()
        {
            return new ServerWorkbenchBackend(Api, this)
            {
                // 자정을 사이에 둔 정산 응답의 연속 기록은 어제 기준일 수 있다. 요청을 보낸 날과 받은 날이 다른지 게임 시계로 가린다.
                SettledOnAnotherDay = result => result.Sent.HasValue && GameClock.SentOnAnotherDay(result.Sent.Value)
            };
        }

        private void OnEnable()
        {
            // Awake에서 쓰지 않기로 한 컴포넌트(중복, 카탈로그 없음)는 듣지 않는다.
            if (Current != this) return;
            ServerSession.AccountChanged += ShowAccount;
            ServerSession.ProfileStale += ReloadProfile;
            // 씬을 다시 불러온 셸은 세션이 이미 아는 계정을 바로 그린다.
            ShowAccount();
        }

        private void OnDisable()
        {
            ServerSession.AccountChanged -= ShowAccount;
            ServerSession.ProfileStale -= ReloadProfile;
        }

        /// <summary>
        /// 정성이 바뀌는 응답(정화 정산, 상자 열기, 방문 보상)을 받은 뒤 프로필을 다시 묻는다. 잔액은 프로필 응답에서만 온다.
        /// 실패하면 앞의 값이 남고 다시 보내지 않는다. 응답을 받은 화면이 꺼져도 셸이 코루틴을 들고 있어 끝까지 간다.
        /// </summary>
        private void ReloadProfile()
        {
            if (Current != this || !UsesServer || !isActiveAndEnabled) return;
            StartCoroutine(ServerSession.LoadProfile(ReportProfile));
        }

        /// <summary>
        /// 서버 세션의 지금 계정을 게임 시계의 닉네임과 프로필 바에 넣는다. 모의 모드는 프로필 바의 더미 값을 그대로 둔다.
        /// </summary>
        private void ShowAccount()
        {
            if (!UsesServer) return;
            AccountIdentity account = ServerSession.Account;
            // 상자 상태와 결과를 받지 못한 요청은 계정의 것이다. 다른 계정으로 바뀌었으면 비운다(로그아웃의 null은 그대로 둔다).
            if (account != null && Boxes != null && !string.Equals(_boxAccount, account.FriendCode, StringComparison.Ordinal))
            {
                if (_boxAccount != null) Boxes.Reset();
                _boxAccount = account.FriendCode;
            }
            // 숨김 여부도 계정의 것이다. 로그아웃하거나 다른 계정이 되면 버리고, 그 계정에서 나간 요청의 답도 받지 않는다.
            // 토큰만 있다가 계정이 확인된 것(null → 코드)은 같은 계정이라 그대로 둔다.
            string visibilityOwner = account?.FriendCode;
            if (!string.Equals(_visibilityAccount, visibilityOwner, StringComparison.Ordinal))
            {
                if (_visibilityAccount != null) Visibility?.Reset();
                _visibilityAccount = visibilityOwner;
            }
            // 건물 알림의 기억도 계정의 것이다. 앞 셸에서 다른 계정이 남긴 것이면 버린다.
            // 로그아웃되면 기억은 그대로 두되 다음 계정이 확인될 때까지 보류한다. 그사이 온 응답을 앞 계정의 기준에 견주지 않는다.
            if (account != null) BuildingNotices.ClaimFor(account.FriendCode);
            else BuildingNotices.AwaitOwner();
            // 대사가 부르는 이름도 세션의 닉네임을 본다. 로그아웃되면 비운다.
            GameClock.SetNickname(account?.Nickname);
            if (_profile == null) return;
            // 계정이 없어지면(로그아웃, 토큰 폐기) 앞 계정의 닉네임과 그림을 남기지 않고 씬의 값으로 되돌린다.
            _profile.SetProfile(account == null
                ? _profileDefaults
                : AccountProfile.Create(account, _profileDefaults, _collectionCatalog, WorkbenchRelicSeed.Instance, _sealMediums,
                    _avatarCircles));
        }

        /// <summary>
        /// 프로필 그림으로 고를 수 있는 도깨비(최초 정화를 마친 정령)를 작업대 조회로 읽는다. 읽기 요청이라 부를 때마다 다시 묻는다.
        /// 실패해도 모의 값으로 바꾸지 않는다.
        /// </summary>
        /// <param name="loaded">도깨비 목록. 기본 그림은 들어 있지 않다.</param>
        /// <param name="failed">조회 실패 사유.</param>
        /// <exception cref="ArgumentNullException">loaded나 failed가 null인 경우.</exception>
        public IEnumerator LoadAvatarChoices(Action<IReadOnlyList<AvatarChoice>> loaded, Action<string> failed)
        {
            if (loaded == null) throw new ArgumentNullException(nameof(loaded));
            if (failed == null) throw new ArgumentNullException(nameof(failed));
            return Workbench.GetWorkbench(
                snapshot =>
                {
                    var choices = new List<AvatarChoice>();
                    foreach (WorkbenchSpirit spirit in snapshot.Spirits)
                        choices.Add(new AvatarChoice(spirit.RelicId, spirit.SpiritName,
                            AccountProfile.FindAvatar(spirit.RelicId, _collectionCatalog, WorkbenchRelicSeed.Instance)));
                    loaded(choices);
                },
                failed);
        }

        /// <summary>시작할 때 이미 최초 정화를 마친 정령을 도감에 확인한 상태로 채운다(작업대 홈 조회가 먼저 왔으면 그쪽이 이미 채웠다).</summary>
        private IEnumerator Start()
        {
            // 프로필 바에 넣을 닉네임과 프로필 그림, 연속 기록. 작업대 조회와 함께 내보낸다. 실패해도 모의 값으로 바꾸거나 다시 보내지 않는다.
            if (UsesServer)
            {
                _profileDay = GameClock.Today;
                StartCoroutine(ServerSession.LoadProfile(ReportProfile));
            }
            yield return Workbench.GetWorkbench(
                snapshot =>
                {
                    Recorder.SyncSpirits(snapshot.Spirits);
                    // 가진 정령을 대사 쪽에 알린다. 대사를 미리 만드는 구현(기기 안의 모델)만 일을 한다.
                    // 마지막 정화 시각은 이 조회에 없어, 정령마다 상세를 조회해 채운 뒤에 알린다(DialogueExpectations).
                    // 코루틴은 이 셸이 들고 있어 셸이 내려가면(로그아웃, 로그인 만료) 함께 멈춘다.
                    if (!Dialogue.MakesLinesAhead)
                    {
                        DevLog.Write(DevLog.Prefetch, "작업대 조회 응답: 대사를 미리 만들지 않는 구성이라 알리지 않음");
                        SpiritsExpected = true;
                        return;
                    }
                    DevLog.Write(DevLog.Prefetch, $"작업대 조회 응답: 도깨비 {snapshot.Spirits.Count}마리의 대사를 미리 만들어 달라고 함");
                    if (isActiveAndEnabled) StartCoroutine(ExpectSpirits(snapshot.Spirits));
                    else SpiritsExpected = true;
                },
                error =>
                {
                    Debug.LogWarning($"작업대를 조회하지 못했습니다. {error}", this);
                    DevLog.Write(DevLog.Prefetch, $"작업대 조회 실패: 이번 실행에서는 대사를 미리 만들지 않음. {error}");
                    SpiritsExpected = true;
                });
        }

        // 가진 정령을 대사 쪽에 다 알린 뒤 알렸다고 표시한다. 셸이 내려가 멈추면 표시하지 않는다(로딩 화면도 함께 다시 돈다).
        private IEnumerator ExpectSpirits(IEnumerable<WorkbenchSpirit> spirits)
        {
            yield return DialogueExpectations.Run(Workbench, Dialogue, spirits);
            SpiritsExpected = true;
        }

        /// <summary>
        /// 게임 일자가 바뀌면 프로필을 한 번 다시 묻는다. 연속 기록의 "오늘 성공함"과 끊김은 서버가 그날 기준으로 정해 주는 값이다.
        /// </summary>
        /// <remarks>
        /// 연속 기록을 받은 계정이 있을 때만 묻는다(그 값을 주지 않는 서버에는 다시 물을 것이 없다). 실패해도 그날에는 다시 묻지 않는다.
        /// 기록을 아직 모르면 날짜를 넘기지 않고 둔다. 첫 응답이 날이 바뀐 뒤에 늦게 와도 그때 다시 묻는다.
        /// 서버 시각으로 게임 시계를 처음 맞출 때 기기 날짜와 다르면 그때도 한 번 묻는다.
        /// </remarks>
        private void Update()
        {
            if (Current != this || !UsesServer || _profileDay == default) return;
            DateTime today = GameClock.Today;
            if (today == _profileDay) return;
            if (!Api.Authenticated || ServerSession.Account?.SuccessStreak == null) return;
            _profileDay = today;
            StartCoroutine(ServerSession.LoadProfile(ReportProfile));
        }

        private void ReportProfile(ServerApiResult result)
        {
            if (result == null || result.Success) return;
            Debug.LogWarning($"프로필을 조회하지 못했습니다. {result.Code}", this);
        }

        /// <summary>모의 모드: 씬 기본 프로필에 모의 정성 잔액만 얹어 프로필 바에 넣는다.</summary>
        private void ShowMockJeongseong(int amount)
        {
            if (_profile == null) return;
            _profile.SetProfile(AccountProfile.WithJeongseong(_profileDefaults, amount));
        }

        /// <summary>
        /// 이번 셸에서 기기 안 대사 모델을 올릴지. 앞 셸의 모델이 아직 다 내려가지 않았으면(로그아웃 때 기다리는 시간을 넘김) 올리지 않고
        /// 기본 대사로 답한다. 패키지의 내려가기 기다림은 백엔드마다 따로라, 새 모델은 앞 모델을 기다리지 않고 올라가 두 모델이 메모리에 함께 남는다.
        /// </summary>
        /// <param name="wanted">스위치와 설정(AI 대화)이 모두 켜져 있는지.</param>
        /// <param name="previousGone">앞 모델이 없거나 다 내려갔는지(<see cref="NpcModelHost.Idle"/>).</param>
        internal static bool UsesDeviceModel(bool wanted, bool previousGone) => wanted && previousGone;

        /// <summary>
        /// 진행 중인 대사 요청을 버리고 붙어 있는 모델을 내린다. 셸을 내리기 전에(로그아웃·로그인 만료로 로딩 씬을 다시 부를 때) 부른다.
        /// 모델은 하던 생성이 끝난 뒤 지워진다(<see cref="NpcModelHost"/>). 두 번 불러도 되고, 셸이 내려갈 때 다시 불린다.
        /// </summary>
        public void ReleaseDialogue() => (Dialogue as IDisposable)?.Dispose();

        private void OnDestroy()
        {
            if (_mockWorkbench != null) _mockWorkbench.JeongseongChanged -= ShowMockJeongseong;
            if (Current == this)
            {
                Current = null;
                DevMode.Status = null;
            }
            _viewedReporter?.Dispose();
            // 진행 중인 대사 요청을 버리고, 붙어 있는 모델이 있으면 내린다.
            ReleaseDialogue();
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
                // 기기 안 모델 오브젝트는 씬이 바뀌어도 남는 앱 공용 오브젝트(NpcModelHost)에 붙는다. 이 셸 오브젝트에 붙이면
                // 로그아웃으로 셸이 내려갈 때 대사를 만드는 중에 함께 지워져 앱이 꺼질 수 있다. 모델을 쓰지 않으면 셸에 둔다.
                // 설정에서 AI 대화를 껐으면 스위치가 꺼진 것과 같다(다음에 앱을 켤 때부터 적용된다).
                string linesPath = DialogueLinesPath();
                // 개발용. 설정에서 비우기를 눌러 두었으면 대사 생성기가 파일을 읽기 전에 지운다.
                // 폴더는 대사 파일이 있는 곳을 쓴다. 검증용 경로로 바꿨으면 실제 저장 폴더의 요청 표시와 자료를 건드리지 않는다.
                if (DevMode.Available && Application.isPlaying && linesPath != null
                    && PrefetchedLinesReset.Apply(Path.GetDirectoryName(linesPath), linesPath))
                    DevLog.Write(DevLog.Prefetch, "미리 만든 대사와 모델의 기억을 비움(설정에서 요청)");
                bool wanted = _deviceSlmEnabled && GameSettings.Current.AiDialogue;
                bool deviceModel = UsesDeviceModel(wanted, !Application.isPlaying || NpcModelHost.Idle);
                if (wanted && !deviceModel)
                {
                    Debug.LogWarning("[SharedRecords] 앞 대사 모델이 아직 내려가는 중이라 이번에는 기기 모델을 올리지 않고 기본 대사로 답합니다.");
                    DevLog.Write(DevLog.Model, "앞 모델이 남아 있어 이번 셸은 기본 대사로 답함");
                }
                GameObject modelHost = deviceModel && Application.isPlaying ? NpcModelHost.Ensure() : gameObject;
                var device = new NpcDeviceSetup(modelHost, deviceModel, linesPath);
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