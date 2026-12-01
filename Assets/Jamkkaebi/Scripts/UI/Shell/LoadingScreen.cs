using System.Collections;
using UnityEngine;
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
    /// <item>입력을 받지 않는다. 버튼도 EventSystem도 없다. 물음(모델 내려받기 등)은 뒤의 변경에서 더한다.</item>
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

        private Image _fill;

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

            // 다 읽어도 바로 켜지 않는다. 가장 짧은 표시 시간이 지난 뒤에 넘어간다.
            load.allowSceneActivation = false;
            while (true)
            {
                ShownProgress = Progress(load.progress, Time.realtimeSinceStartup - started, MinimumSeconds);
                if (_fill) _fill.fillAmount = ShownProgress;
                if (ShownProgress >= 1f) break;
                yield return null;
            }
            load.allowSceneActivation = true;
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
            Label("Message", root, "불러오는 중…", 40, new Vector2(0.5f, 0.2f), new Vector2(900, 70));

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

        private void Label(string name, Transform parent, string text, int size, Vector2 anchor, Vector2 box)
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
        }
    }
}
