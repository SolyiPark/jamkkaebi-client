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
    /// 보통은 입력을 받지 않는다. 대사 모델을 받을지 물을 때만 버튼과 EventSystem을 만든다(<see cref="ModelDownloadOffer"/>).
    /// 물음은 조건을 채운 기기에서 스위치를 켠 빌드에만 뜬다.
    /// </item>
    /// </list>
    /// </remarks>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>이 화면 다음에 읽을 셸 씬.</summary>
        public const string ShellScenePath = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";

        /// <summary>화면을 보여 주는 가장 짧은 시간(초). 셸을 더 빨리 읽어도 이만큼은 머문다.</summary>
        public const float MinimumSeconds = 1.5f;

        // Unity는 씬을 다 읽고 켜기 직전에 진행률을 0.9에서 멈춘다.
        private const float LoadedProgress = 0.9f;

        private static readonly Color Dim = new Color(0.05f, 0.07f, 0.12f, 0.45f);
        private static readonly Color BarBack = new Color(1f, 1f, 1f, 0.25f);
        private static readonly Color BarFill = new Color(1f, 0.93f, 0.72f, 1f);

        [Tooltip("전시관 배경 그림 1~10번. 뒤에서 앞 순서다. 홈이 쓰는 것과 같은 자산이다.")]
        [SerializeField] private Sprite[] _backgroundLayers;

        [Tooltip("제목과 안내 문구의 글꼴.")]
        [SerializeField] private Font _font;

        [Tooltip("조건을 채운 기기에서 대사 모델(약 1.5GB)을 받을지 묻는다. 꺼 두면 묻지도 받지도 않는다. " +
                 "셸(SharedRecords)의 기기 안의 대사 모델 스위치와 함께 켜고 끈다.")]
        [SerializeField] private bool _offerModelDownload;

        private Image _fill;
        private Text _message;
        private Transform _canvasRoot;
        private GameObject _askPanel;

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
        public static float LayerOpacity(int number)
        {
            switch (number)
            {
                case 10: return 0.075f;
                case 9: return 0.22f;
                default: return 1f;
            }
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
            AsyncOperation load = SceneManager.LoadSceneAsync(ShellScenePath, LoadSceneMode.Single);
            if (load == null)
            {
                // 빌드 씬 목록에 셸이 없다. 설정 오류이므로 머무르며 알린다.
                Debug.LogError($"로딩 화면이 셸 씬을 읽지 못했습니다. 빌드 씬 목록에 {ShellScenePath}가 있는지 확인합니다.", this);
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
            // 이 화면에서 입력을 받는 것은 이 물음뿐이다. 필요할 때만 입력 장치를 만든다. 셸로 넘어가면 씬과 함께 사라진다.
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject("Loading EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);
            if (!_canvasRoot.GetComponent<GraphicRaycaster>()) _canvasRoot.gameObject.AddComponent<GraphicRaycaster>();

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
            var canvasObject = new GameObject("Loading Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasObject.transform;
            _canvasRoot = root;

            // 배경: 전시관의 그림을 뒤에서 앞 순서로 겹친다. 화면 비율이 그림과 달라도 빈 곳이 없게 화면을 덮는다.
            BackgroundLayerCount = 0;
            if (_backgroundLayers != null)
            {
                for (int i = 0; i < _backgroundLayers.Length; i++)
                {
                    Sprite sprite = _backgroundLayers[i];
                    if (!sprite) continue;
                    Image layer = Fill("Background " + (i + 1).ToString("00"), root, new Color(1f, 1f, 1f, LayerOpacity(i + 1)));
                    layer.sprite = sprite;
                    layer.preserveAspect = false;
                    var fitter = layer.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                    BackgroundLayerCount++;
                }
            }

            // 글자가 배경에 묻히지 않게 전체를 살짝 어둡게 한다.
            Fill("Dim", root, Dim);

            Label("Title", root, "잠깨비", 120, new Vector2(0.5f, 0.62f), new Vector2(900, 180));
            _message = Label("Message", root, "불러오는 중…", 40, new Vector2(0.5f, 0.2f), new Vector2(900, 70));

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

        private static Image Fill(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Box(string name, Transform parent, Color color, Vector2 anchor, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            var rect = image.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(string name, Transform parent, string text, int size, Vector2 anchor, Vector2 box)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            var rect = label.rectTransform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = box;
            label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            // 글자 둘레에 옅은 그림자를 둬 밝은 배경 위에서도 읽히게 한다.
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return label;
        }
    }
}
