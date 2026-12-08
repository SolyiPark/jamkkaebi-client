using System;
using System.Collections;
using System.IO;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 앱을 켜면 처음 뜨는 타이틀 화면. 셸을 뒤에서 읽어 그 위를 덮고, 도깨비 모양 구멍으로 플레이어의 전시관을 보여 준 뒤
    /// 구멍을 키우며 게임을 시작한다.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>
    /// 켜지면 홈 등장 연출의 첫 모습(흰 바탕·하늘·달) 위에 검은 덮개·로고·진행 막대를 그린다(<see cref="TitleView"/>).
    /// 다음 씬을 정하고(<see cref="DecideNextScene"/>), 로그인이 필요하면 로그인 씬으로 간다. 그 화면은 덮개 없이 따로 그린다.
    /// </item>
    /// <item>
    /// 셸을 <b>더해서</b>(Additive) 읽는다. 이 씬은 남아 셸 위를 계속 덮는다. 셸을 켜기 직전에 이 씬의 카메라와 입력 장치를 끄고,
    /// 켠 뒤에는 셸을 활성 씬으로 둔다. 셸의 두 바는 덮는 동안 숨긴다(<see cref="TabHost.HoldBars"/>).
    /// </item>
    /// <item>셸이 준비되면 바탕을 걷는다. 그 자리에서 홈 등장 연출이 재생되어(셸이 시작 탭을 보이며 부름) 구멍 너머로 보인다.</item>
    /// <item>
    /// 등장 연출이 끝나고 서버 배치를 다 읽으면(또는 실패·시간 초과) 진행 막대가 다 찬다. 돌아다니는 도깨비 하나를, 없으면 유물·건물 하나를
    /// 골라(<see cref="TitleFocus"/>) 구멍 안에 서도록 천천히 다가간다. 아무것도 없으면 다가가지 않는다.
    /// </item>
    /// <item>
    /// 셸이 대사를 미리 만드는 모델(기기 안의 모델)을 쓰면, 가진 도깨비를 다 알린 뒤 상황마다 미리 만든 대사가 1개씩 찰 때까지
    /// (한도 <see cref="LinesWaitTimeout"/>, 모델을 올리는 시간 포함) 찬 비율만큼 막대를 움직이며 안내 글을 띄운 채 머문다(<see cref="WaitForLines"/>).
    /// 미리 만들지 않는 모델(에디터의 LM Studio)이면 모델이 다 올라올 때까지(한도 <see cref="DialogueWaitTimeout"/>) 막대를 끝 바로 앞에 세우고 머문다.
    /// 모델을 쓰지 않는 기기에서는 거치지 않는다.
    /// </item>
    /// <item>다가가기를 마치면 진행 막대 대신 "화면을 터치하세요"를 띄운다. 플레이어가 화면을 누르면 구멍을 키우고 덮개를 걷으며 카메라를 기본 시점으로 되돌린다. 바를 되돌리고 이 씬을 내린다.</item>
    /// </list>
    /// <list type="bullet">
    /// <item>최소 표시 시간은 없다. 연출에 걸리는 만큼 보인다.</item>
    /// <item>
    /// 입력은 덮는 동안 화면 전체의 투명한 판이 받아 셸로 가지 않는다. 대사 모델을 받을지 물을 때(<see cref="ModelDownloadOffer"/>)와,
    /// 기기에 남긴 로그인으로 잇다가 서버에 닿지 못해 "다시 시도"를 보일 때만 버튼이 있다. 물음에 답하기 전에는 덮개를 걷지 않는다.
    /// </item>
    /// <item>
    /// 빌드의 첫 씬(Loading)에만 있다. 로그아웃·로그인 만료로 이 씬을 다시 부르면 셸이 내려가고 처음부터 다시 돈다.
    /// 에디터에서 셸 씬을 직접 열어 Play하거나 테스트가 셸을 직접 띄우면 이 화면을 거치지 않는다.
    /// </item>
    /// </list>
    /// </remarks>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>이 화면 다음에 읽을 셸 씬.</summary>
        public const string ShellScenePath = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";

        /// <summary>서버 주소는 있는데 로그인돼 있지 않을 때 셸 대신 읽을 로그인 씬.</summary>
        public const string LoginScenePath = "Assets/Jamkkaebi/Scenes/Login.unity";

        /// <summary>셸이 준비된 뒤 서버 배치를 기다리는 가장 긴 시간(초). 넘으면 있는 그대로 시작한다.</summary>
        public const float HomeDataTimeout = 10f;

        /// <summary>셸이 준비되기를 기다리는 가장 긴 시간(초). 넘으면 오류를 남기고 덮개를 걷어 셸의 안내가 보이게 한다.</summary>
        public const float ShellReadyTimeout = 60f;

        /// <summary>
        /// 홈이 준비된 뒤 대사 모델이 올라오기를 기다리는 가장 긴 시간(초). 넘으면 그대로 들여보내고, 모델은 뒤에서 마저 올라온다.
        /// </summary>
        public const float DialogueWaitTimeout = 60f;

        /// <summary>
        /// 대사를 미리 만드는 모델일 때, 홈이 준비된 뒤 미리 만든 대사가 상황마다 1개씩 차기를 기다리는 가장 긴 시간(초).
        /// 가진 도깨비를 알리는 시간과 모델을 올리는 시간도 이 안에 든다. 넘으면 그대로 들여보내고, 남은 상황은 뒤에서 계속 만든다.
        /// NPC 패키지의 기본값(npc-v0.6.0 <c>PrefetchWaitLimit</c>)과 같다.
        /// </summary>
        public const float LinesWaitTimeout = 30f;

        /// <summary>바탕을 걷는 시간(초).</summary>
        public const float BaseFadeSeconds = .35f;

        /// <summary>비출 대상에게 다가가는 시간(초).</summary>
        public const float FocusSeconds = 1.1f;

        /// <summary>덮개를 걷는 시간(초). 카메라도 같은 시간에 기본 시점으로 돌아간다.</summary>
        public const float RevealSeconds = .9f;

        // 진행 막대의 몫: 셸 씬 읽기는 여기까지, 셸이 준비되면 그다음까지, 홈이 준비되면 끝까지.
        // 홈은 준비됐는데 대사 모델을 기다리는 동안에는 끝 바로 앞에 머문다.
        private const float SceneShare = .6f;
        private const float ShellReadyShare = .85f;
        private const float DialogueWaitShare = .95f;
        // 막대가 목표 값을 따라가는 빠르기(초당).
        private const float ProgressSpeed = 1.6f;
        // Unity는 씬을 다 읽고 켜기 직전에 진행률을 0.9에서 멈춘다.
        private const float LoadedProgress = 0.9f;


        [Tooltip("셸이 뜨기 전에 깔 바탕. 홈 등장 연출이 처음부터 보이는 그림(흰 바탕 0번, 하늘 1번, 달 3번)을 뒤에서 앞 순서로 넣는다.")]
        [SerializeField] private Sprite[] _backgroundLayers;

        [Tooltip("도깨비 모양 구멍이 뚫린 검은 덮개. 시안의 \"레이어 23\".")]
        [SerializeField] private Sprite _cover;

        [Tooltip("로고(청자·제목·도깨비). 시안의 \"그룹 1\".")]
        [SerializeField] private Sprite _logo;

        [Tooltip("작업대 화면 그림 자산. 진행 막대를 친밀도 게이지와 같은 테두리·채움·값 글자로 그린다.")]
        [SerializeField] private WorkbenchHomeArt _gaugeArt;

        [Tooltip("진행 막대 위 안내 글의 글꼴(KingSejongInstitute-Regular SDF).")]
        [SerializeField] private TMP_FontAsset _messageFont;

        [Tooltip("공용 팝업의 틀·제목 띠·X·버튼 그림과 글꼴(Configuration/CommonPopupArt). 추가 파일을 받을지 묻는 창과 \"다시 시도\" 버튼에 쓴다.")]
        [SerializeField] private CommonPopupArt _popupArt;

        [Tooltip("조건을 채운 기기에서 대사 모델(약 1.5GB)을 받을지 묻는다. 꺼 두면 묻지도 받지도 않는다. " +
                 "셸(SharedRecords)의 기기 안의 대사 모델 스위치와 함께 켜고 끈다.")]
        [SerializeField] private bool _offerModelDownload;

        [Tooltip("서버 기본 주소. 셸(SharedRecords)의 서버 기본 주소와 같은 값을 넣는다. 다르면 로딩 화면과 셸이 서로 다른 서버를 본다. " +
                 "비우면 환경 변수 JAMKKAEBI_SERVER_URL, 그다음 빌드에 넣은 주소를 쓴다. 토큰은 Inspector에 넣지 않는다.")]
        [SerializeField] private string _serverBaseUrl = "";

        private TitleView _view;
        private CommonPopup _askPopup;
        private Button _retry;
        private bool _retryPressed;
        private float _targetProgress;
        private EventSystem _ownEventSystem;

        /// <summary>불러오는 동안의 안내 글.</summary>
        public const string LoadingMessage = "불러오는 중…";

        /// <summary>홈은 준비됐고 대사 모델이 올라오기를 기다리는 동안의 안내 글.</summary>
        public const string DialogueMessage = "도깨비들이 말할 준비를 하는 중…";

        /// <summary>남긴 로그인으로 잇다가 서버에 닿지 못했을 때의 안내 글.</summary>
        public const string UnreachableMessage = "서버에 연결하지 못했어요.";

        /// <summary>
        /// 대사 모델을 받기 시작했을 때의 안내 글. 타이틀은 받기를 기다리지 않고, 셸은 켜질 때 모델을 정하므로 받은 모델은 다음 실행부터 쓴다.
        /// </summary>
        public const string DownloadingMessage = "추가 파일은 뒤에서 받고, 다음 실행부터 적용돼요.";

        /// <summary>기기에 남긴 로그인으로 이어 본 마지막 결과. 이어 보지 않았으면 <see cref="SessionResume.NotNeeded"/>.</summary>
        public SessionResume Resumed { get; private set; }

        /// <summary>"다시 시도" 버튼이 보이는지.</summary>
        public bool RetryVisible => _retry && _retry.gameObject.activeSelf;

        /// <summary>지금 보이는 안내 글. 검증용.</summary>
        public string Message => _view != null ? _view.Message.text : null;

        /// <summary>검증용. 기기에서 읽는 대신 이 상황으로 판정한다.</summary>
        internal static Func<ModelDownloadSituation> SituationOverride { get; set; }

        /// <summary>검증용. 실제 네트워크 대신 이 길로 받는다.</summary>
        internal static IModelDownloadTransport TransportOverride { get; set; }

        /// <summary>검증용. 모델을 놓을 자리를 바꾼다.</summary>
        internal static string ModelPathOverride { get; set; }

        /// <summary>검증용. 모델 파일의 기대 크기를 바꾼다. 테스트가 1.5GB를 쓰지 않게 한다.</summary>
        internal static long? ModelSizeOverride { get; set; }

        /// <summary>검증용. 셸의 대사 쪽에 묻는 대신 이것으로 대사 모델을 올리는 중인지 정한다.</summary>
        internal static Func<bool> DialogueLoadingOverride { get; set; }

        /// <summary>
        /// 검증용. 셸 대신 이것이 돌려준 대사 쪽의 미리 만든 대사를 기다린다(null을 돌려주면 기다리지 않는다).
        /// 정하면 가진 도깨비는 이미 다 알린 것으로 본다.
        /// </summary>
        internal static Func<ISpiritDialogueSource> LinesSourceOverride { get; set; }

        /// <summary>검증용. 셸 대신 이것으로 가진 도깨비를 다 알렸는지 정한다. 비우면 <see cref="LinesSourceOverride"/>를 쓸 때 다 알린 것으로 본다.</summary>
        internal static Func<bool> SpiritsExpectedOverride { get; set; }

        /// <summary>검증용. 비출 대상을 고르는 수(0 이상 개수 미만). 비우면 무작위다.</summary>
        internal static Func<int, int> FocusPickOverride { get; set; }

        /// <summary>대사 모델에 대해 이 화면이 정한 일. 검증용.</summary>
        public ModelDownloadStep ModelStep { get; private set; }

        /// <summary>받을지 묻는 창이 떠 있는지.</summary>
        public bool Asking => _askPopup != null && _askPopup.Root;

        /// <summary>진행 막대가 찬 정도(0~1). 검증용.</summary>
        public float ShownProgress => _view != null ? _view.Progress : 0;

        /// <summary>셸이 뜨기 전 바탕으로 깐 그림 수. 검증용.</summary>
        public int BackgroundLayerCount => _view != null ? _view.BaseLayerCount : 0;

        /// <summary>이 화면이 넘어가기로 한 씬. 검증용.</summary>
        public string NextScenePath { get; private set; }

        /// <summary>지금 어느 단계인지. 검증용.</summary>
        public TitleStage Stage { get; private set; }

        /// <summary>구멍으로 비춘 대상. 비추지 않았으면 null. 검증용.</summary>
        public Transform FocusTarget { get; private set; }

        /// <summary>타이틀이 그리는 화면. 검증용.</summary>
        internal TitleView View => _view;

        /// <summary>
        /// 이 화면 다음에 읽을 씬을 정한다. 서버 세션에 클라이언트가 없으면 여기서 만들어 넣는다(셸은 세션의 것을 그대로 쓴다).
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>서버 주소가 없으면 모의 모드로 셸.</item>
        /// <item>서버 주소가 있고 토큰이 있으면(환경 변수, 개발용 세션 파일, 방금 로그인, 기기에 남긴 로그인으로 이음) 셸.</item>
        /// <item>서버 주소가 있는데 토큰이 없으면 로그인 씬. 로그아웃해 이 씬을 다시 불렀을 때도 이 길이다. 모의 모드로 떨어뜨리지 않는다.</item>
        /// <item>
        /// 셸의 Inspector에만 주소를 넣고 이 화면에는 넣지 않으면 이 화면은 서버를 모르고 셸로 넘어가, 셸이 토큰 없는 클라이언트를 만든다.
        /// 그래서 두 씬의 값이 같은지를 테스트가 본다.
        /// </item>
        /// </list>
        /// </remarks>
        /// <param name="inspectorBaseUrl">
        /// Inspector에 넣은 서버 주소. 셸(<see cref="SharedRecords"/>)의 것과 같은 값이어야 하고, 셸과 같은 순서로 찾는다
        /// (Inspector, 환경 변수, 빌드에 넣은 주소). 비우면 환경 변수부터 본다.
        /// </param>
        public static string DecideNextScene(string inspectorBaseUrl = null)
        {
            JamkkaebiApiClient api = ServerSession.Api;
            if (api == null)
            {
                api = ServerConnection.Create(inspectorBaseUrl);
                if (api != null) ServerSession.Open(api);
            }
            return api != null && !api.Authenticated ? LoginScenePath : ShellScenePath;
        }

        /// <summary>
        /// 진행 막대가 향할 값. 셸 씬 읽기, 셸 준비, 홈 준비(등장 연출과 서버 배치)를 차례로 채운다.
        /// </summary>
        /// <param name="sceneLoad">씬 읽기 진행률. Unity는 다 읽으면 0.9를 준다.</param>
        /// <param name="shellReady">셸이 모든 탭을 읽고 시작 탭을 보였는지.</param>
        /// <param name="homeReady">홈 등장 연출이 끝나고 서버 배치를 다 읽었는지(또는 실패·시간 초과).</param>
        /// <param name="dialogueReady">대사 모델을 더 기다릴 것이 없는지(<see cref="DialogueReady"/>). 홈이 준비된 뒤에만 본다.</param>
        public static float Progress(float sceneLoad, bool shellReady, bool homeReady, bool dialogueReady = true)
        {
            if (homeReady) return dialogueReady ? 1 : DialogueWaitShare;
            if (shellReady) return ShellReadyShare;
            return Mathf.Clamp01(sceneLoad / LoadedProgress) * SceneShare;
        }

        /// <summary>
        /// 홈을 비출 준비가 됐는지. 등장 연출이 끝나야 도깨비·유물이 보인다. 서버 배치는 다 읽었거나, 실패했거나,
        /// 모의 모드라 읽을 것이 없거나, 기다린 시간이 <see cref="HomeDataTimeout"/>을 넘었으면 된 것으로 본다.
        /// </summary>
        public static bool HomeReady(bool introComplete, bool hasServerSync, bool loaded, bool failed, float waited) =>
            introComplete && (!hasServerSync || loaded || failed || waited >= HomeDataTimeout);

        /// <summary>
        /// 대사 모델을 더 기다릴 것이 없는지. 올리는 중이 아니거나(모델을 쓰지 않는 기기, 다 올림, 올리지 못함),
        /// 기다린 시간이 <see cref="DialogueWaitTimeout"/>을 넘었으면 된 것으로 본다. 미리 만든 대사가 찼는지는 보지 않는다.
        /// </summary>
        /// <param name="modelLoading">대사 모델을 올리는 중인지(<see cref="ISpiritDialogueSource.ModelLoading"/>).</param>
        /// <param name="waited">홈이 준비된 뒤 모델을 기다린 시간(초).</param>
        public static bool DialogueReady(bool modelLoading, float waited) => !modelLoading || waited >= DialogueWaitTimeout;

        /// <summary>미리 만든 대사를 기다리는 동안의 막대 값. 찬 비율(0~1)을 끝 바로 앞(대사 기다리기 몫)부터 끝까지에 옮긴다.</summary>
        public static float LinesProgress(float fraction) => Mathf.Lerp(DialogueWaitShare, 1, Mathf.Clamp01(fraction));

        /// <summary>지금 셸의 대사 쪽이 모델을 올리는 중인지. 셸이 없으면(내려감, 아직 안 뜸) 올리는 중이 아니다.</summary>
        private static bool DialogueLoading()
        {
            if (DialogueLoadingOverride != null) return DialogueLoadingOverride();
            SharedRecords records = SharedRecords.Current;
            return records && records.Dialogue != null && records.Dialogue.ModelLoading;
        }

        /// <summary>
        /// 미리 만든 대사를 기다릴 대사 쪽. 셸에 대사를 미리 만드는 모델이 붙어 있을 때만 있고, 아니면 null이다.
        /// 검증이 모델 올리기만 정했으면(<see cref="DialogueLoadingOverride"/>) 그쪽 길을 보도록 null이다.
        /// </summary>
        private static ISpiritDialogueSource LinesSource()
        {
            if (LinesSourceOverride != null) return LinesSourceOverride();
            if (DialogueLoadingOverride != null) return null;
            SharedRecords records = SharedRecords.Current;
            return records && records.Dialogue != null && records.Dialogue.MakesLinesAhead ? records.Dialogue : null;
        }

        /// <summary>셸이 가진 도깨비를 대사 쪽에 다 알렸는지. 셸이 없으면 더 알릴 것이 없으니 true다.</summary>
        private static bool SpiritsExpected()
        {
            if (SpiritsExpectedOverride != null) return SpiritsExpectedOverride();
            if (LinesSourceOverride != null) return true;
            SharedRecords records = SharedRecords.Current;
            return !records || records.SpiritsExpected;
        }

        private void Awake()
        {
            // 개발 빌드에서는 가장 먼저 디버그 기록을 시작해 로딩의 처음부터 남긴다.
            DevMode.Begin();
            Build();
        }

        // 디버그 기록에 로딩의 한 단계를 남긴다. 기록이 꺼져 있으면 아무 일도 하지 않는다.
        private static void Trace(string message) => DevLog.Write(DevLog.Loading, message);

        private IEnumerator Start()
        {
            Trace("로딩 화면 시작");
            // 대표곡은 타이틀에서 틀어 로그인·홈까지 끊지 않고 잇는다(같은 곡을 다시 부르면 처음부터 틀지 않는다).
            // 그래서 여기서는 StopMusic을 부르지 않는다.
            SoundManager.PlayMusic(MusicTrack.MainTheme);
            // 타이틀·로딩 중에도 뒤로 가기를 누르면 게임을 끝낼지 묻는다.
            QuitPrompt.Ensure(_popupArt);
            Stage = TitleStage.Deciding;
            NextScenePath = DecideNextScene(_serverBaseUrl);
            if (NextScenePath == LoginScenePath)
            {
                // 토큰이 없다. 기기에 남긴 로그인이 있으면 그것으로 이어 보고, 그 결과로 다시 정한다.
                yield return ResumeSession();
                Trace($"남긴 로그인으로 이어 봄: {Resumed}");
                NextScenePath = DecideNextScene(_serverBaseUrl);
            }
            Trace(NextScenePath == LoginScenePath ? "다음 씬: 로그인" : "다음 씬: 셸");

            // 추가 파일은 셸로 들어갈 때만 다룬다. 로그인으로 넘기면 로그인 뒤 이 씬이 다시 떠서 그때 한 번 묻는다
            // (여기서도 물으면 "나중에"를 골라도 한 실행에서 두 번 묻게 된다).
            // 개발용 로그 창이 있으면 어느 씬이든 읽기 전에 먼저 한 번 그리게 한다(DevLogOverlay.WarmUp 참고). 없으면 기다리지 않는다.
            if (NextScenePath == LoginScenePath)
            {
                yield return DevLogOverlay.WarmUp();
                yield return GoToLogin();
            }
            else
            {
                // 모델 파일 판정과 물음은 예전처럼 이 프레임에 한다. 그 뒤에 로그 창을 기다린다.
                HandleModel();
                yield return DevLogOverlay.WarmUp();
                yield return EnterShell();
            }
        }

        private void Update()
        {
            if (_view == null) return;
            _view.AdvanceTouchPrompt(Time.unscaledDeltaTime);
            // 근사 비교로 멈추면 0.99999988 같은 값에 머물러 "막대가 다 찼다"(정확히 1)를 기다리는 쪽이 끝나지 않는다.
            // MoveTowards는 목표에 정확히 닿으므로 같아질 때까지 움직인다.
            if (_view.Progress != _targetProgress)
                _view.SetProgress(Mathf.MoveTowards(_view.Progress, _targetProgress, ProgressSpeed * Time.unscaledDeltaTime));
        }

        /// <summary>로그인 씬으로 간다. 추가 파일은 묻지 않는다(로그인 뒤 다시 뜨는 타이틀에서 묻는다).</summary>
        private IEnumerator GoToLogin()
        {
            Stage = TitleStage.LoadingShell;
            AsyncOperation load = SceneManager.LoadSceneAsync(LoginScenePath, LoadSceneMode.Single);
            if (load == null)
            {
                Debug.LogError($"로딩 화면이 다음 씬을 읽지 못했습니다. 빌드 씬 목록에 {LoginScenePath}가 있는지 확인합니다.", this);
                yield break;
            }
            load.allowSceneActivation = false;
            while (load.progress < LoadedProgress)
            {
                _targetProgress = Progress(load.progress, false, false);
                yield return null;
            }
            load.allowSceneActivation = true;
        }

        /// <summary>셸을 더해 읽고, 홈을 비춘 뒤 덮개를 걷는다.</summary>
        private IEnumerator EnterShell()
        {
            Stage = TitleStage.LoadingShell;
            Trace("셸 씬 읽기 시작");
            AsyncOperation load = SceneManager.LoadSceneAsync(ShellScenePath, LoadSceneMode.Additive);
            if (load == null)
            {
                // 빌드 씬 목록에 다음 씬이 없다. 설정 오류이므로 머무르며 알린다.
                Debug.LogError($"로딩 화면이 다음 씬을 읽지 못했습니다. 빌드 씬 목록에 {ShellScenePath}가 있는지 확인합니다.", this);
                yield break;
            }
            load.allowSceneActivation = false;
            while (load.progress < LoadedProgress)
            {
                _targetProgress = Progress(load.progress, false, false);
                yield return null;
            }

            // 셸이 켜지면 셸의 AudioListener·EventSystem·카메라가 생긴다. 겹치지 않게 이 씬의 것을 먼저 끈다.
            HandOverDevices();
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            Scene shell = SceneManager.GetSceneByPath(ShellScenePath);
            if (shell.IsValid()) SceneManager.SetActiveScene(shell);
            _targetProgress = Progress(1, false, false);
            Trace("셸 씬 켜짐. 탭 준비를 기다림");

            TabHost host = FindHost(shell);
            if (host) host.HoldBars(true);
            Stage = TitleStage.WaitingForShell;
            float waited = 0;
            while (host && !host.IsReady && waited < ShellReadyTimeout)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!host || !host.IsReady)
            {
                Debug.LogError("타이틀 화면이 셸의 준비를 기다리지 못했습니다. 덮개를 걷어 셸의 안내를 보입니다.", this);
                Trace($"탭 준비를 기다리지 못함({waited:0.0}초). 덮개를 걷음");
                // 걷으면 이 씬과 함께 물음 창도 사라진다. 떠 있으면 답을 받은 뒤에 걷는다.
                if (Asking)
                {
                    EnsureInput();
                    while (Asking) yield return null;
                }
                yield return Reveal(null, host);
                yield break;
            }
            _targetProgress = Progress(1, true, false);
            Trace($"탭 준비됨({waited:0.0}초 기다림). 홈 등장 연출과 서버 배치를 기다림");

            // 셸이 시작 탭을 보이며 홈 등장 연출이 시작됐다. 바탕을 걷어 그 연출이 구멍 너머로 보이게 한다.
            Stage = TitleStage.ShowingHome;
            yield return FadeBase();

            ExhibitionHousing housing = host.ActiveRoot ? host.ActiveRoot.GetComponent<ExhibitionHousing>() : null;
            ExhibitionIntro intro = housing ? housing.GetComponent<ExhibitionIntro>() : null;
            float homeWait = 0;
            while (housing && !HomeReady(!intro || intro.IsComplete, housing.ServerSync != null, SyncLoaded(housing), SyncFailed(housing),
                       homeWait))
            {
                homeWait += Time.unscaledDeltaTime;
                yield return null;
            }
            // 대사 모델을 올리는 중이거나 미리 만든 대사를 기다릴 것이면 막대를 끝 바로 앞에 세워 두고, 다가가기를 마친 뒤에 마저 기다린다.
            _targetProgress = Progress(1, true, true, !DialogueLoading() && LinesSource() == null);
            Trace(HomeSummary(housing, intro, homeWait));
            // 배치를 막 읽었으면 도깨비가 이 프레임에 놓인다. 한 프레임 기다려 놓인 뒤에 고른다.
            yield return null;

            Stage = TitleStage.Focusing;
            ExhibitionCameraController camera = housing ? housing.CameraController : null;
            if (camera && Focus(host, housing, camera))
            {
                float until = Time.unscaledTime + FocusSeconds;
                while (Time.unscaledTime < until) yield return null;
            }
            yield return WaitForDialogue();
            _targetProgress = 1;
            // 막대가 끝까지 찬 것이 보이고 물음에 답한 뒤, "화면을 터치하세요"를 띄워 플레이어가 누를 때 걷는다.
            // 카메라가 저절로 계속 움직이면 어지러워, 걷는 때는 플레이어가 정한다.
            while (_view.Progress < 1 || Asking) yield return null;
            _tapped = false;
            _view.ShowTouchPrompt();
            Stage = TitleStage.WaitingForTouch;
            // 여기까지가 게임에 들어갈 수 있게 되기까지의 시간이다. 미리 만든 대사는 한도 안에서만 기다렸다.
            Trace($"\"화면을 터치하세요\" 표시. 이때의 대사 상태: {DevMode.Status?.Invoke() ?? "모름"}");
            while (!_tapped) yield return null;
            Trace($"화면을 누름. 이때의 대사 상태: {DevMode.Status?.Invoke() ?? "모름"}");

            yield return Reveal(camera, host);
        }

        /// <summary>
        /// 대사를 미리 만드는 모델이면 미리 만든 대사를 기다리고(<see cref="WaitForLines"/>), 아니면 대사 모델을 올리는 중일 때
        /// 다 올라올 때까지(한도 <see cref="DialogueWaitTimeout"/>) 머문다. 그동안 구멍 너머로 홈이 보이고
        /// 막대 위에는 <see cref="DialogueMessage"/>를 띄운다. 기다릴 것이 없으면 바로 지나간다.
        /// </summary>
        /// <remarks>
        /// 모델이 올라오기 전에 들어가면 그동안의 대사가 모두 기본 대사이고, 대사를 미리 만드는 일도 시작되지 않는다.
        /// 기다리는 사이 셸이 내려가면(로그인 만료) 이 씬도 함께 다시 읽혀 이 코루틴은 사라진다.
        /// </remarks>
        private IEnumerator WaitForDialogue()
        {
            ISpiritDialogueSource lines = LinesSource();
            if (lines != null)
            {
                yield return WaitForLines(lines);
                yield break;
            }
            if (!DialogueLoading()) yield break;
            Stage = TitleStage.WaitingForDialogue;
            _view.Message.text = DialogueMessage;
            Trace("대사 모델이 올라오기를 기다림");
            float waited = 0;
            while (!DialogueReady(DialogueLoading(), waited))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Trace(DialogueLoading()
                ? $"대사 모델을 기다리다 시간 초과({waited:0.0}초). 그대로 들여보냄"
                : $"대사 모델을 기다림({waited:0.0}초)");
        }

        /// <summary>
        /// 셸이 가진 도깨비를 대사 쪽에 다 알리기를 기다린 뒤, 상황마다 미리 만든 대사가 1개씩 찰 때까지 머문다.
        /// 둘을 합쳐 <see cref="LinesWaitTimeout"/>을 넘기지 않는다. 찬 비율만큼 막대를 움직이고, 결과는 로그에 남는다(대사 쪽이 남김).
        /// </summary>
        /// <remarks>
        /// 기기에서는 대사 하나에 10~20초가 걸려 한도 안에 다 차지 않는 것이 보통이다(npc-v0.6.0 문서의 첫 실행).
        /// 다 차지 않아도 들여보내고, 빈 상황은 그동안 기본 대사로 답하며 뒤에서 계속 만든다. 두 번째 실행부터는 파일에 남긴 대사로 빨리 찬다.
        /// </remarks>
        private IEnumerator WaitForLines(ISpiritDialogueSource dialogue)
        {
            Stage = TitleStage.WaitingForDialogue;
            _view.Message.text = DialogueMessage;
            float started = Time.unscaledTime;
            Trace("미리 만든 대사가 상황마다 하나씩 차기를 기다림");
            // 다 알리기 전에 세면 셀 것이 없어 바로 끝난다. 알리기(도깨비마다 상세 조회)를 먼저 기다린다.
            // 그사이 모델을 올리지 못했으면(MakesLinesAhead가 꺼짐) 만들 대사가 없으니 더 기다리지 않는다.
            while (!SpiritsExpected() && dialogue.MakesLinesAhead && Time.unscaledTime - started < LinesWaitTimeout)
                yield return null;
            if (!dialogue.MakesLinesAhead)
            {
                Trace($"대사를 미리 만들 수 없게 됨(모델을 올리지 못함). {Time.unscaledTime - started:0.0}초 만에 들여보냄");
                yield break;
            }
            float left = Mathf.Max(0, LinesWaitTimeout - (Time.unscaledTime - started));
            string result = null;
            yield return dialogue.WaitForLines(TimeSpan.FromSeconds(left), fraction => _targetProgress = LinesProgress(fraction),
                summary => result = summary);
            Trace($"미리 만든 대사 기다리기 끝({Time.unscaledTime - started:0.0}초): {result ?? "결과 없음"}");
        }

        // 홈이 준비됐다고 본 까닭을 디버그 기록용 한 줄로 만든다.
        private static string HomeSummary(ExhibitionHousing housing, ExhibitionIntro intro, float waited)
        {
            if (!housing) return "홈 화면을 찾지 못해 기다리지 않음";
            string sync = housing.ServerSync == null ? "서버 배치 없음(모의 모드)"
                : SyncLoaded(housing) ? "서버 배치 읽음"
                : SyncFailed(housing) ? "서버 배치 읽기 실패"
                : "서버 배치를 기다리다 시간 초과";
            return $"홈 준비됨({waited:0.0}초 기다림): 등장 연출 {(intro ? "끝남" : "없음")}, {sync}";
        }

        private static bool SyncLoaded(ExhibitionHousing housing) => housing.ServerSync && housing.ServerSync.Loaded;

        private static bool SyncFailed(ExhibitionHousing housing) =>
            housing.ServerSync && !string.IsNullOrEmpty(housing.ServerSync.LastError);

        /// <summary>셸 씬에서 셸의 탭 관리자를 찾는다.</summary>
        private static TabHost FindHost(Scene shell)
        {
            if (!shell.IsValid()) return null;
            foreach (GameObject root in shell.GetRootGameObjects())
            {
                TabHost host = root.GetComponentInChildren<TabHost>(true);
                if (host) return host;
            }
            return null;
        }

        /// <summary>이 씬의 카메라(AudioListener 포함)와, 물음·"다시 시도" 때문에 만든 입력 장치를 끈다. 이 뒤로는 셸의 것을 함께 쓴다.</summary>
        private void HandOverDevices()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (Camera own in root.GetComponentsInChildren<Camera>(true))
                own.gameObject.SetActive(false);
            if (_ownEventSystem) Destroy(_ownEventSystem.gameObject);
            _ownEventSystem = null;
        }

        private IEnumerator FadeBase()
        {
            float started = Time.unscaledTime;
            while (_view.BaseVisible)
            {
                _view.SetBaseOpacity(1 - (Time.unscaledTime - started) / BaseFadeSeconds);
                yield return null;
            }
        }

        /// <summary>비출 대상을 골라 구멍 안에 서도록 카메라를 천천히 옮긴다. 고를 것이 없거나 구멍을 잴 수 없으면 false.</summary>
        private bool Focus(TabHost host, ExhibitionHousing housing, ExhibitionCameraController camera)
        {
            TitleFocus.Target target = TitleFocus.Choose(housing, FocusPickOverride);
            if (!target.IsValid || !camera.SceneCamera) return false;
            if (!_view.MeasureHole(host.DisplayRect, out float centerX, out float bottom, out float height)) return false;
            TitleFocus.Frame(target, camera.SceneCamera.aspect, centerX, bottom, height, out float zoom, out Vector2 anchor);
            camera.SetFocus(target.Transform, zoom, anchor, FocusSeconds, insideArtwork: true);
            FocusTarget = target.Transform;
            return true;
        }

        /// <summary>구멍을 키우며 덮개를 걷고, 카메라를 기본 시점으로 되돌린다. 끝나면 바를 되돌리고 이 씬을 내린다.</summary>
        private IEnumerator Reveal(ExhibitionCameraController camera, TabHost host)
        {
            Stage = TitleStage.Revealing;
            _view.SetBaseOpacity(0);
            // 바는 걷기 시작할 때 되돌려, 옅어지는 덮개 아래에서 함께 드러나게 한다.
            if (host) host.HoldBars(false);
            if (camera && FocusTarget) camera.ClearFocus(RevealSeconds);
            float scale = _view.FullRevealScale();
            float started = Time.unscaledTime;
            float t = 0;
            while (t < 1)
            {
                t = Mathf.Clamp01((Time.unscaledTime - started) / RevealSeconds);
                _view.SetReveal(t, scale);
                yield return null;
            }
            _view.BlocksInput = false;
            Stage = TitleStage.Done;
            Trace("덮개를 걷음. 게임 시작");
            // 이 씬을 내리면 이 화면도 함께 사라진다. 셸은 활성 씬으로 남는다.
            if (gameObject.scene.isLoaded && SceneManager.sceneCount > 1) SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        /// <summary>
        /// 기기에 남긴 로그인으로 이어 본다(<see cref="ServerSession.Resume"/>). 서버에 닿지 못하면 안내와 "다시 시도" 버튼을 보이고
        /// 누를 때까지 머문다. 스스로 되풀이하지 않고, 모의 모드나 로그인 화면으로 넘기지도 않는다(남긴 로그인은 아직 쓸 수 있을지 모른다).
        /// </summary>
        private IEnumerator ResumeSession()
        {
            while (true)
            {
                SessionResume outcome = SessionResume.NeedsLogin;
                yield return ServerSession.Resume(value => outcome = value);
                Resumed = outcome;
                if (outcome != SessionResume.Unreachable) yield break;

                ShowRetry();
                _retryPressed = false;
                while (!_retryPressed) yield return null;
                _retry.gameObject.SetActive(false);
                _view.BarVisible = true;
                _view.Message.text = LoadingMessage;
            }
        }

        private void ShowRetry()
        {
            EnsureInput();
            _view.Message.text = UnreachableMessage;
            // 버튼은 진행 막대 자리에 뜬다.
            _view.BarVisible = false;
            // 공용 버튼(325×114)을 진행 막대의 가운데에 맞춘다. 위는 막대 윗변과 같아 안내 글 바로 아래에 온다.
            if (!_retry)
                _retry = CommonPopup.AddButton(_view.Design, _popupArt, RetryButtonName, RetryCaption,
                    CommonPopup.ConfirmInk, TitleView.BarRect.center.x - CommonPopup.ButtonWidth / 2, TitleView.BarRect.y, PressRetry);
            _retry.gameObject.SetActive(true);
        }

        /// <summary>"다시 시도" 버튼의 오브젝트 이름과 글.</summary>
        public const string RetryButtonName = "Retry";
        public const string RetryCaption = "다시 시도";

        /// <summary>서버에 닿지 못했다는 안내에서 다시 시도한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void PressRetry()
        {
            if (RetryVisible) _retryPressed = true;
        }

        // 이 화면에서 누를 것은 물음과 "다시 시도"뿐이다. 셸이 뜨기 전에 누를 것이 생기면 입력 장치를 만든다. 셸이 뜨면 셸의 것을 쓴다.
        private void EnsureInput()
        {
            if (!FindFirstObjectByType<EventSystem>())
            {
                var system = new GameObject("Loading EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                system.transform.SetParent(transform, false);
                _ownEventSystem = system.GetComponent<EventSystem>();
            }
        }

        /// <summary>
        /// 대사 모델을 받을지 정한다. 대상 기기가 아니면 아무 일도 하지 않고, 대상이면 묻거나(처음) 이어 받는다(앞서 받기로 함).
        /// 물음의 답을 기다리는 동안에도 셸은 뒤에서 읽는다.
        /// </summary>
        private void HandleModel() => HandleModel(CurrentSituation());

        private ModelDownloadSituation CurrentSituation() => SituationOverride != null ? SituationOverride() : ReadSituation();

        private void HandleModel(ModelDownloadSituation situation)
        {
            ModelStep = ModelDownloadOffer.Decide(situation);
            Trace($"대사 모델 파일: 기기 판정 {situation.Verdict}, 할 일 {ModelStep}");
            switch (ModelStep)
            {
                case ModelDownloadStep.Ask:
                    ShowQuestion(situation.MobileData);
                    break;
                case ModelDownloadStep.Resume:
                    BeginDownload();
                    break;
                case ModelDownloadStep.WaitForWifi:
                    // 받기로 한 플레이어에게만 알린다. 아직 묻지 않은 플레이어에게는 Wi-Fi에 닿았을 때 묻는다.
                    if (situation.Choice == ModelDownloadChoice.Accepted)
                        _view.Message.text = "Wi-Fi에 연결되면 추가 파일을 이어 받아요.";
                    break;
                case ModelDownloadStep.NoSpace:
                    // 받기로 한 플레이어에게만 알린다. 아직 묻지 않은 플레이어에게는 공간이 생긴 뒤에 묻는다.
                    if (situation.Choice == ModelDownloadChoice.Accepted)
                        _view.Message.text = "저장 공간이 모자라 추가 파일을 받지 못했어요.";
                    break;
            }
        }

        private ModelDownloadSituation ReadSituation()
        {
            string modelPath = ModelPath();
            NetworkReachability reach = Application.internetReachability;
            return new ModelDownloadSituation
            {
                // 설정에서 AI 대화를 껐으면 스위치가 꺼진 것과 같다. 묻지도 받지도 않는다.
                Verdict = NpcDeviceSlm.Decide(NpcDeviceSlm.Read(_offerModelDownload && GameSettings.Current.AiDialogue)),
                Choice = ModelDownloadOffer.LoadChoice(),
                FreeBytes = DeviceStorage.FreeBytes(Path.GetDirectoryName(modelPath)),
                PartBytes = ModelDownloadJob.PartBytesOf(modelPath),
                Online = reach != NetworkReachability.NotReachable,
                MobileData = reach == NetworkReachability.ReachableViaCarrierDataNetwork,
                WifiOnly = GameSettings.Current.ModelWifiOnly
            };
        }

        private static string ModelPath() =>
            string.IsNullOrEmpty(ModelPathOverride) ? NpcDeviceSlm.ModelFilePath() : ModelPathOverride;

        /// <summary>뒤에서 받기 시작한다. 셸로 넘어간 뒤에도 이어진다. 받은 모델은 다음에 앱을 켤 때부터 쓴다.</summary>
        private void BeginDownload()
        {
            var job = new ModelDownloadJob(NpcDeviceSlm.ModelUrl, ModelPath(), ModelSizeOverride ?? NpcDeviceSlm.ModelSizeBytes,
                TransportOverride ?? UnityWebRequestModelTransport.FollowingSettings());
            ModelDownloader.Begin(job);
            _view.Message.text = DownloadingMessage;
        }

        private void Answer(ModelDownloadChoice choice)
        {
            if (!Asking) return;
            // "나중에"는 남기지 않는다. 다음에 앱을 켤 때 다시 묻는다.
            if (choice != ModelDownloadChoice.Undecided) ModelDownloadOffer.SaveChoice(choice);
            _askPopup.Destroy();
            _askPopup = null;
            if (choice != ModelDownloadChoice.Accepted) return;
            // 묻는 동안 연결이 바뀌었을 수 있다(Wi-Fi → 모바일 데이터). 받기 직전에 다시 판정해, 막히면 선택만 남기고 받지 않는다.
            ModelDownloadSituation now = CurrentSituation();
            now.Choice = ModelDownloadChoice.Accepted;
            HandleModel(now);
        }

        /// <summary>물음에 "받기"로 답한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void AcceptDownload() => Answer(ModelDownloadChoice.Accepted);

        /// <summary>물음에 "나중에"로 답한다. 다음에 앱을 켤 때 다시 묻는다.</summary>
        public void PostponeDownload() => Answer(ModelDownloadChoice.Undecided);

        /// <summary>물음에 "다시 묻지 않기"로 답한다. 그 뒤로 묻지도 받지도 않는다.</summary>
        public void DeclineDownloadForGood() => Answer(ModelDownloadChoice.NeverAsk);

        /// <summary>추가 파일을 받을지 묻는 공용 팝업의 이름(테스트가 찾는다).</summary>
        public const string AskPopupName = "Ask Popup";

        /// <summary>추가 파일을 받을지 묻는 팝업의 제목.</summary>
        public const string AskPopupTitle = "추가 파일 다운로드";

        // 묻는 팝업의 배치(틀 왼쪽 위 기준, 시안 px). 묻는 글(Pretendard SemiBold 40, #706969)을 가운데 맞춤으로 줄마다 58씩 내려 쓰고,
        // 그 아래에 공용 버튼 둘(나중에·받기, 340×114 간격 40)을 나란히, 맨 아래에 "다시 묻지 않기" 글 버튼을 둔다.
        // 글은 공용 팝업의 문장형 본문(CommonPopup.AddMessage)을 쓰지 않고 이 창의 모양을 지킨다(2026-12-07 사용자 결정).
        // "다시 묻지 않기"는 공용 버튼(340px, 56pt)에 들어가지 않아 밑줄 친 글로 둔다.
        private const float AskLineTop = 250;
        private const float AskLineGap = 58;
        private const float AskLineSize = 40;
        private const float AskButtonsBelowText = 60;
        private const float AskNeverBelowButtons = 80;
        private const float AskNeverSize = 30;
        private const float AskBottomMargin = 60;

        /// <summary>
        /// 추가 파일(대사 모델)을 받을지 묻는다. 공용 팝업(<see cref="CommonPopup"/>)에 묻는 글, "나중에"·"받기" 공용 버튼,
        /// "다시 묻지 않기" 글 버튼을 놓는다. X는 없고 바깥을 눌러서도 닫히지 않는다(셋 중 하나로만 답하게).
        /// </summary>
        private void ShowQuestion(bool mobileData)
        {
            EnsureInput();

            string[] lines = ModelDownloadOffer.Question(mobileData).Split('\n');
            float lastBaseline = AskLineTop + (lines.Length - 1) * AskLineGap;
            float buttonsTop = lastBaseline + AskButtonsBelowText;
            float neverBaseline = buttonsTop + CommonPopup.ButtonHeight + AskNeverBelowButtons;
            float height = neverBaseline + AskBottomMargin;

            _askPopup = CommonPopup.Open((RectTransform)_view.Root, _popupArt, AskPopupName, AskPopupTitle, height, PostponeDownload,
                closeOnDim: false);
            // 답을 셋 중에서 고르게 X는 두지 않는다. 닫기 콜백은 공용 팝업이 요구해서 넘길 뿐 쓰이지 않는다.
            _askPopup.CloseButton.gameObject.SetActive(false);
            RectTransform panel = _askPopup.Panel;
            TMP_FontAsset body = _popupArt ? _popupArt.BodyFont : null;
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                TMP_Text line = DesignUI.Text("Line_" + i, panel, body, lines[i], AskLineSize, CommonPopup.HintInk, CommonPopup.Width / 2,
                    AskLineTop + i * AskLineGap, CommonPopup.Width - 2 * CommonPopup.SideMargin);
                line.fontWeight = FontWeight.SemiBold;
            }

            float left = CommonPopup.ButtonRowLeft(2);
            CommonPopup.AddButton(panel, _popupArt, "Later", "나중에", CommonPopup.HintInk, left, buttonsTop, PostponeDownload);
            CommonPopup.AddButton(panel, _popupArt, "Accept", "받기", CommonPopup.ConfirmInk,
                left + CommonPopup.ButtonWidth + CommonPopup.ButtonGap, buttonsTop, AcceptDownload);

            // "다시 묻지 않기": 밑줄 친 글. 누르는 자리는 글보다 넉넉히 잡는다.
            const float neverWidth = 400, neverHeight = 80;
            Image hit = DesignUI.Fill("Never", panel, null, Color.clear, (CommonPopup.Width - neverWidth) / 2,
                neverBaseline - neverHeight / 2 - 10, neverWidth, neverHeight);
            Button never = DesignUI.Button(hit, DeclineDownloadForGood);
            never.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text neverLabel = DesignUI.Text("Caption", hit.rectTransform, body, "다시 묻지 않기", AskNeverSize, CommonPopup.HintInk,
                neverWidth / 2, neverHeight / 2 + 10, neverWidth);
            neverLabel.fontStyle = FontStyles.Underline;
        }

        // "화면을 터치하세요"를 띄운 뒤에 화면을 눌렀는지. 띄우기 전에 누른 것은 세지 않는다.
        private bool _tapped;

        private void OnTapped()
        {
            if (Stage == TitleStage.WaitingForTouch) _tapped = true;
        }

        private void Build()
        {
            _view = new TitleView(transform, _backgroundLayers, _cover, _logo, _gaugeArt, _messageFont);
            _view.Tapped += OnTapped;
            _view.Message.text = LoadingMessage;
        }

        private void OnDestroy() => _view?.Dispose();
    }
}
