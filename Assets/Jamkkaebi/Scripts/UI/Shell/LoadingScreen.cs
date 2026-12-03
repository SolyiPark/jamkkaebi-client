using System;
using System.Collections;
using System.IO;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 앱을 켜면 처음 뜨는 로딩 화면. 전시관 배경 위에 제목과 진행 막대를 보이며 셸 씬을 뒤에서 읽고, 다 읽으면 넘어간다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>임시 화면이다.</b> 화면 기획이 나오기 전에 자리를 잡아 두려고 만들었다. 그림·문구·표시 시간은 기획이 정해지면 바꾼다.</item>
    /// <item>
    /// 모든 기기에서 늘 잠깐 보여 준다. 셸을 다 읽었어도 <see cref="MinimumSeconds"/>가 지나기 전에는 넘어가지 않는다.
    /// 게임의 첫 화면이 기기마다 달라지지 않게 하려는 결정이다.
    /// </item>
    /// <item>
    /// 빌드의 첫 씬(Loading)에만 있다. 에디터에서 셸 씬을 직접 열어 Play하거나 테스트가 셸을 직접 띄우면 이 화면을 거치지 않는다.
    /// 셸은 이 화면이 있었는지 알지 못한다.
    /// </item>
    /// <item>
    /// 보통은 입력을 받지 않는다. 대사 모델을 받을지 물을 때(<see cref="ModelDownloadOffer"/>)와, 기기에 남긴 로그인으로 잇다가
    /// 서버에 닿지 못해 "다시 시도"를 보일 때만 버튼과 EventSystem을 만든다.
    /// 물음은 조건을 채운 기기에서 스위치를 켠 빌드에만 뜬다.
    /// </item>
    /// </list>
    /// </remarks>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>이 화면 다음에 읽을 셸 씬.</summary>
        public const string ShellScenePath = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";

        /// <summary>서버 주소는 있는데 로그인돼 있지 않을 때 셸 대신 읽을 로그인 씬.</summary>
        public const string LoginScenePath = "Assets/Jamkkaebi/Scenes/Login.unity";

        /// <summary>화면을 보여 주는 가장 짧은 시간(초). 셸을 더 빨리 읽어도 이만큼은 머문다.</summary>
        public const float MinimumSeconds = 1.5f;

        // Unity는 씬을 다 읽고 켜기 직전에 진행률을 0.9에서 멈춘다.
        private const float LoadedProgress = 0.9f;

        private static readonly Color BarBack = new Color(1f, 1f, 1f, 0.25f);
        private static readonly Color BarFill = new Color(1f, 0.93f, 0.72f, 1f);

        [Tooltip("전시관 배경 그림 1~10번. 뒤에서 앞 순서다. 홈이 쓰는 것과 같은 자산이다.")]
        [SerializeField] private Sprite[] _backgroundLayers;

        [Tooltip("제목과 안내 문구의 글꼴.")]
        [SerializeField] private Font _font;

        [Tooltip("조건을 채운 기기에서 대사 모델(약 1.5GB)을 받을지 묻는다. 꺼 두면 묻지도 받지도 않는다. " +
                 "셸(SharedRecords)의 기기 안의 대사 모델 스위치와 함께 켜고 끈다.")]
        [SerializeField] private bool _offerModelDownload;

        [Tooltip("서버 기본 주소. 셸(SharedRecords)의 서버 기본 주소와 같은 값을 넣는다. 다르면 로딩 화면과 셸이 서로 다른 서버를 본다. " +
                 "비우면 환경 변수 JAMKKAEBI_SERVER_URL, 그다음 빌드에 넣은 주소를 쓴다. 토큰은 Inspector에 넣지 않는다.")]
        [SerializeField] private string _serverBaseUrl = "";

        private Image _fill;
        private Text _message;
        private Transform _canvasRoot;
        private GameObject _askPanel;
        private Button _retry;
        private bool _retryPressed;

        /// <summary>불러오는 동안의 안내 글.</summary>
        public const string LoadingMessage = "불러오는 중…";

        /// <summary>남긴 로그인으로 잇다가 서버에 닿지 못했을 때의 안내 글.</summary>
        public const string UnreachableMessage = "서버에 연결하지 못했어요.";

        /// <summary>기기에 남긴 로그인으로 이어 본 마지막 결과. 이어 보지 않았으면 <see cref="SessionResume.NotNeeded"/>.</summary>
        public SessionResume Resumed { get; private set; }

        /// <summary>"다시 시도" 버튼이 보이는지.</summary>
        public bool RetryVisible => _retry && _retry.gameObject.activeSelf;

        /// <summary>지금 보이는 안내 글. 검증용.</summary>
        public string Message => _message ? _message.text : null;

        /// <summary>검증용. 기기에서 읽는 대신 이 상황으로 판정한다.</summary>
        internal static Func<ModelDownloadSituation> SituationOverride { get; set; }

        /// <summary>검증용. 실제 네트워크 대신 이 길로 받는다.</summary>
        internal static IModelDownloadTransport TransportOverride { get; set; }

        /// <summary>검증용. 모델을 놓을 자리를 바꾼다.</summary>
        internal static string ModelPathOverride { get; set; }

        /// <summary>검증용. 모델 파일의 기대 크기를 바꾼다. 테스트가 1.5GB를 쓰지 않게 한다.</summary>
        internal static long? ModelSizeOverride { get; set; }

        /// <summary>대사 모델에 대해 이 화면이 정한 일. 검증용.</summary>
        public ModelDownloadStep ModelStep { get; private set; }

        /// <summary>받을지 묻는 창이 떠 있는지.</summary>
        public bool Asking => _askPanel && _askPanel.activeSelf;

        /// <summary>진행 막대가 찬 정도(0~1). 검증용.</summary>
        public float ShownProgress { get; private set; }

        /// <summary>화면에 올린 배경 그림 수. 검증용.</summary>
        public int BackgroundLayerCount { get; private set; }

        /// <summary>
        /// 홈이 배경 그림에 주는 불투명도. 9번과 10번은 화면 앞을 덮는 옅은 층이라 홈에서도 거의 투명하다.
        /// 값은 <c>ExhibitionArtworkSetup</c>과 같게 둔다.
        /// </summary>
        /// <param name="number">배경 그림 번호. 1부터.</param>
        public static float LayerOpacity(int number) => LoadingBackdrop.LayerOpacity(number);

        /// <summary>이 화면이 넘어가기로 한 씬. 검증용.</summary>
        public string NextScenePath { get; private set; }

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
        /// 진행 막대에 보일 값. 씬 읽기와 가장 짧은 표시 시간 가운데 <b>더 느린 쪽</b>을 따른다.
        /// 그래서 막대가 다 차는 때가 곧 넘어가는 때다.
        /// </summary>
        /// <param name="loadProgress">씬 읽기 진행률. Unity는 다 읽으면 0.9를 준다.</param>
        /// <param name="elapsed">화면을 띄운 뒤 지난 시간(초).</param>
        /// <param name="minimumSeconds">가장 짧은 표시 시간(초). 0 이하면 시간은 보지 않는다.</param>
        public static float Progress(float loadProgress, float elapsed, float minimumSeconds)
        {
            float loaded = Mathf.Clamp01(loadProgress / LoadedProgress);
            float waited = minimumSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / minimumSeconds);
            return Mathf.Min(loaded, waited);
        }

        private void Awake() => Build();

        private IEnumerator Start()
        {
            float started = Time.realtimeSinceStartup;
            NextScenePath = DecideNextScene(_serverBaseUrl);
            if (NextScenePath == LoginScenePath)
            {
                // 토큰이 없다. 기기에 남긴 로그인이 있으면 그것으로 이어 보고, 그 결과로 다시 정한다.
                yield return ResumeSession();
                NextScenePath = DecideNextScene(_serverBaseUrl);
            }

            AsyncOperation load = SceneManager.LoadSceneAsync(NextScenePath, LoadSceneMode.Single);
            if (load == null)
            {
                // 빌드 씬 목록에 다음 씬이 없다. 설정 오류이므로 머무르며 알린다.
                Debug.LogError($"로딩 화면이 다음 씬을 읽지 못했습니다. 빌드 씬 목록에 {NextScenePath}가 있는지 확인합니다.", this);
                yield break;
            }

            // 다 읽어도 바로 켜지 않는다. 가장 짧은 표시 시간이 지나고, 물음이 있으면 답을 받은 뒤에 넘어간다.
            load.allowSceneActivation = false;
            HandleModel();
            while (true)
            {
                ShownProgress = Progress(load.progress, Time.realtimeSinceStartup - started, MinimumSeconds);
                if (_fill) _fill.fillAmount = ShownProgress;
                if (ShownProgress >= 1f && !Asking) break;
                yield return null;
            }
            load.allowSceneActivation = true;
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
                if (_message) _message.text = LoadingMessage;
            }
        }

        private void ShowRetry()
        {
            EnsureInput();
            if (_message) _message.text = UnreachableMessage;
            if (!_retry)
            {
                Image image = Box("Retry", _canvasRoot, BarFill, new Vector2(0.5f, 0.09f), new Vector2(480, 96));
                image.raycastTarget = true;
                _retry = image.gameObject.AddComponent<Button>();
                _retry.targetGraphic = image;
                _retry.onClick.AddListener(PressRetry);
                Text label = Label("Caption", image.transform, "다시 시도", 36, new Vector2(0.5f, 0.5f), new Vector2(460, 90));
                label.color = new Color(0.15f, 0.13f, 0.1f);
            }
            _retry.gameObject.SetActive(true);
        }

        /// <summary>서버에 닿지 못했다는 안내에서 다시 시도한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void PressRetry()
        {
            if (RetryVisible) _retryPressed = true;
        }

        // 이 화면에서 입력을 받는 것은 물음과 "다시 시도"뿐이다. 필요할 때만 입력 장치를 만든다. 다음 씬으로 넘어가면 씬과 함께 사라진다.
        private void EnsureInput()
        {
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject("Loading EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);
            if (!_canvasRoot.GetComponent<GraphicRaycaster>()) _canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
        }

        /// <summary>
        /// 대사 모델을 받을지 정한다. 대상 기기가 아니면 아무 일도 하지 않고, 대상이면 묻거나(처음) 이어 받는다(앞서 받기로 함).
        /// 물음의 답을 기다리는 동안에도 셸은 뒤에서 읽는다.
        /// </summary>
        private void HandleModel()
        {
            ModelDownloadSituation situation = SituationOverride != null ? SituationOverride() : ReadSituation();
            ModelStep = ModelDownloadOffer.Decide(situation);
            switch (ModelStep)
            {
                case ModelDownloadStep.Ask:
                    ShowQuestion(situation.MobileData);
                    break;
                case ModelDownloadStep.Resume:
                    BeginDownload();
                    break;
                case ModelDownloadStep.NoSpace:
                    // 받기로 한 플레이어에게만 알린다. 아직 묻지 않은 플레이어에게는 공간이 생긴 뒤에 묻는다.
                    if (situation.Choice == ModelDownloadChoice.Accepted && _message)
                        _message.text = "저장 공간이 모자라 추가 파일을 받지 못했어요.";
                    break;
            }
        }

        private ModelDownloadSituation ReadSituation()
        {
            string modelPath = ModelPath();
            NetworkReachability reach = Application.internetReachability;
            return new ModelDownloadSituation
            {
                Verdict = NpcDeviceSlm.Decide(NpcDeviceSlm.Read(_offerModelDownload)),
                Choice = ModelDownloadOffer.LoadChoice(),
                FreeBytes = DeviceStorage.FreeBytes(Path.GetDirectoryName(modelPath)),
                PartBytes = ModelDownloadJob.PartBytesOf(modelPath),
                Online = reach != NetworkReachability.NotReachable,
                MobileData = reach == NetworkReachability.ReachableViaCarrierDataNetwork
            };
        }

        private static string ModelPath() =>
            string.IsNullOrEmpty(ModelPathOverride) ? NpcDeviceSlm.ModelFilePath() : ModelPathOverride;

        /// <summary>뒤에서 받기 시작한다. 셸로 넘어간 뒤에도 이어진다. 받은 모델은 다음에 앱을 켤 때부터 쓴다.</summary>
        private void BeginDownload()
        {
            var job = new ModelDownloadJob(NpcDeviceSlm.ModelUrl, ModelPath(), ModelSizeOverride ?? NpcDeviceSlm.ModelSizeBytes,
                TransportOverride ?? new UnityWebRequestModelTransport());
            ModelDownloader.Begin(job);
            if (_message) _message.text = "추가 파일을 받는 중이에요. 게임은 바로 시작해요.";
        }

        private void Answer(ModelDownloadChoice choice)
        {
            if (!Asking) return;
            // "나중에"는 남기지 않는다. 다음에 앱을 켤 때 다시 묻는다.
            if (choice != ModelDownloadChoice.Undecided) ModelDownloadOffer.SaveChoice(choice);
            _askPanel.SetActive(false);
            if (choice == ModelDownloadChoice.Accepted) BeginDownload();
        }

        /// <summary>물음에 "받기"로 답한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void AcceptDownload() => Answer(ModelDownloadChoice.Accepted);

        /// <summary>물음에 "나중에"로 답한다. 다음에 앱을 켤 때 다시 묻는다.</summary>
        public void PostponeDownload() => Answer(ModelDownloadChoice.Undecided);

        /// <summary>물음에 "다시 묻지 않기"로 답한다. 그 뒤로 묻지도 받지도 않는다.</summary>
        public void DeclineDownloadForGood() => Answer(ModelDownloadChoice.NeverAsk);

        private void ShowQuestion(bool mobileData)
        {
            EnsureInput();

            Image shade = Fill("Ask Shade", _canvasRoot, new Color(0f, 0f, 0f, 0.55f));
            shade.raycastTarget = true;
            _askPanel = shade.gameObject;
            Image sheet = Box("Ask Sheet", shade.transform, new Color(0.13f, 0.15f, 0.22f, 0.96f), new Vector2(0.5f, 0.5f), new Vector2(900, 760));
            Text question = Label("Question", sheet.transform, ModelDownloadOffer.Question(mobileData), 40, new Vector2(0.5f, 0.68f),
                new Vector2(800, 360));
            question.lineSpacing = 1.2f;
            AddButton("Accept", sheet.transform, "받기", BarFill, new Color(0.15f, 0.13f, 0.1f), new Vector2(0.5f, 0.36f), AcceptDownload);
            AddButton("Later", sheet.transform, "나중에", new Color(1f, 1f, 1f, 0.2f), Color.white, new Vector2(0.5f, 0.23f), PostponeDownload);
            AddButton("Never", sheet.transform, "다시 묻지 않기", new Color(1f, 1f, 1f, 0.08f), new Color(1f, 1f, 1f, 0.8f), new Vector2(0.5f, 0.1f),
                DeclineDownloadForGood);
        }

        private void AddButton(string name, Transform parent, string caption, Color back, Color text, Vector2 anchor,
            UnityEngine.Events.UnityAction clicked)
        {
            Image image = Box(name, parent, back, anchor, new Vector2(640, 84));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(clicked);
            Text label = Label("Caption", image.transform, caption, 36, new Vector2(0.5f, 0.5f), new Vector2(620, 80));
            label.color = text;
        }

        private void Build()
        {
            Transform root = LoadingBackdrop.Build(transform, "Loading Canvas", _backgroundLayers, _font, out int layerCount);
            _canvasRoot = root;
            BackgroundLayerCount = layerCount;

            _message = Label("Message", root, LoadingMessage, 40, new Vector2(0.5f, 0.2f), new Vector2(900, 70));

            Image back = Box("Progress Back", root, BarBack, new Vector2(0.5f, 0.15f), new Vector2(640, 14));
            _fill = Fill("Progress Fill", back.transform, BarFill);
            // 채우기(Filled)는 그림이 있는 Image에서만 듣는다. 그림이 없으면 값과 상관없이 막대가 가득 찬 채로 그려진다.
            _fill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f));
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _fill.fillAmount = 0f;
        }

        private static Image Fill(string name, Transform parent, Color color) => LoadingBackdrop.Fill(name, parent, color);

        private static Image Box(string name, Transform parent, Color color, Vector2 anchor, Vector2 size) =>
            LoadingBackdrop.Box(name, parent, color, anchor, size);

        private Text Label(string name, Transform parent, string text, int size, Vector2 anchor, Vector2 box) =>
            LoadingBackdrop.Label(name, parent, _font, text, size, anchor, box);
    }
}
