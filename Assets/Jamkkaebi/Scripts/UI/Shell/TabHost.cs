using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    public class TabHost : MonoBehaviour
    {
        public TabCatalog catalog;
        public RectTransform viewport;
        public RawImage mirror;
        public MirrorInput input;
        public GameObject profileBar;
        [Tooltip("설정창의 그림·글꼴·크레딧(Configuration/SettingsPanelArt). Jamkkaebi/UI/Setup Settings Panel 메뉴가 넣습니다. 비우면 단색 상자로 그립니다.")]
        public SettingsPanelArt settingsArt;
        public RectTransform toolbar;
        public Text status;
        [Tooltip("하단 탭 아래에 까는 그라데이션. 탭마다 TabDefinition.toolbarGradient로 켜고 끕니다.")]
        public Image toolbarShade;
        [Tooltip("상단 바의 높이. 바가 겹치지 않는 탭은 이만큼 위를 비우고, 겹치는 탭에는 이만큼 덮는다고 알립니다.")]
        public float headerHeight = 250;
        [Tooltip("하단 탭 줄의 높이. headerHeight와 같은 방식으로 씁니다.")]
        public float toolbarHeight = 264;
        [Tooltip("탭 아이콘 그림을 원본 크기의 몇 배로 그릴지.")]
        [UnityEngine.Range(0.3f, 1.5f)] public float iconScale = 0.85f;
        public int ActiveIndex { get; private set; } = -1;
        public bool IsReady { get; private set; }
        private bool _loading;
        private TabTransition _transition;
        public bool IsBusy { get => _loading; private set => _loading = value; }
        public TabTransition Transition => _transition;
        public MirrorSceneRoot ActiveRoot => ActiveIndex >= 0 ? roots[ActiveIndex] : null;
        /// <summary>
        /// 활성 탭 화면이 실제로 그려지는 영역입니다. 바가 겹치는 탭(<see cref="TabDefinition.overlayBars"/>)은 뷰포트 전체이고,
        /// 아닌 탭은 프로필 바와 하단 탭 줄이 차지한 만큼 짧습니다.
        /// </summary>
        public RectTransform DisplayRect => mirror.rectTransform;
        private MirrorSceneRoot[] roots;
        private RenderTexture[] textures;
        private bool[] visited;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Text> labels = new List<Text>();
        private readonly List<Image> markers = new List<Image>();
        private readonly List<Image> icons = new List<Image>();
        // 하단 탭 아이콘의 가로 중심은 화면 양 끝에서 이 비율만큼 들어온 두 점 사이를 고르게 나눈다(1080 기준 160).
        private const float TabEdge = 160f / 1080f;
        // 하단 탭 아이콘 아래 여백.
        private const float IconBottom = 40;
        // 고르지 않은 탭 아이콘의 크기와 밝기. 고른 탭은 원래 크기·색으로 그린다.
        private const float UnselectedScale = 0.92f;
        private const float UnselectedTint = 0.78f;
        private Vector2Int[] textureSizes;
        private int pendingTab = -1;
        private bool _navigationLocked;
        // 잠금 해제가 화면에 반영되기를 기다리는 탭 전환. 보통 한 프레임이면 반영됩니다.
        private const int UnlockWaitFrames = 30;
        private Coroutine _unlockedSelect;
        private bool _shellCovered;
        // 활성 탭이 프로필 바를 숨겨 달라고 했는지(MirrorSceneRoot.HideShellBars, 촬영 모드).
        private bool _barsHidden;
        // 타이틀 화면이 셸을 덮고 있어 두 바를 숨겼는지(HoldBars). 탭 화면에 알리는 여백은 바꾸지 않는다.
        private bool _barsHeld;
        // 셸 장면의 카메라. 콘텐츠가 화면 전체를 직접 그리는 동안(CoverShell) 끈다.
        private Camera _shellCamera;
        // 셸 Overlay 캔버스(배경·미러·바를 담음). 미러를 끈 뒤에는 부모 캔버스를 찾지 못하므로 시작할 때 기억한다.
        private Canvas _shellCanvas;
        // 활성 탭이 셸의 바를 어둡게 해 달라고 했는지(화면에 반영된 값). 이때는 잠겨도 탭 줄을 숨기지 않는다.
        private bool _shellDimmed;
        // 바에 건 어둡기와, 어둡게 하기 전 바 그래픽의 색. 그 사이 다른 코드가 색을 바꾸면(RefreshStyles) 그 색을 원래 색으로 삼는다.
        private float _barDim;
        private readonly Dictionary<Graphic, BarTint> _barTints = new Dictionary<Graphic, BarTint>();
        private readonly List<Graphic> _barGraphics = new List<Graphic>();
        private readonly List<Graphic> _barScratch = new List<Graphic>();
        // 하단 탭 뒤 흐림 층(TabDefinition.toolbarBlur). 켠 탭이 있고 카탈로그에 재질이 있을 때만 시작할 때 짓는다.
        private RawImage _toolbarBlur;
        private Material _toolbarBlurMaterial;
        private static readonly int UVRectId = Shader.PropertyToID("_UVRect");
        private readonly Vector3[] _blurCorners = new Vector3[4];
        private readonly Vector3[] _mirrorCorners = new Vector3[4];

        // TMP 글자의 외곽선·밑그림·빛 색은 글자 색(정점 색)을 곱하지 않고 재질 값을 그대로 쓴다. 그래서 어둡게 하는 동안만
        // 재질을 글자마다 복사해 그 색들도 같은 배율로 어둡게 하고, 다 거두면 원래 재질로 되돌린 뒤 복사본을 지운다.
        // ShaderUtilities의 속성 번호는 정적 필드에 담지 않는다. 처음 읽을 때 Shader.Find를 불러 MonoBehaviour 생성 중에는 쓸 수 없다.
        private readonly Dictionary<TMP_Text, OutlineTint> _outlineTints = new Dictionary<TMP_Text, OutlineTint>();

        private struct BarTint
        {
            public Color Original;
            public Color Applied;
        }

        private struct OutlineTint
        {
            public Material Original;   // 글자에 원래 걸려 있던 공유 재질(자산). 고치지 않는다.
            public Material Dimmed;     // 어둡게 하는 동안 대신 거는 복사본
            public float Scale;         // 복사본에 지금 남겨 둔 밝기(UnderDim의 keep)
        }

        /// <summary>
        /// 탭 씬을 배경 실행 정책에 따라 로드하고 동기 렌더링으로 초기 미리보기를 캡처한 뒤 시작 탭을 표시합니다.
        /// </summary>
        /// <summary>
        /// 지금 설정창(로그아웃 포함)과 계정 창을 열 수 없는지. 탭 전환 중, 활성 탭이 잠겼거나 명령 응답을 기다리는 중,
        /// 그리고 셸의 상자 창구가 열기 응답을 기다리는 중이면 true다. 상자 요청은 가챠 창을 닫아도 나가 있고,
        /// 그때 로그아웃하면 요청 번호가 셸과 함께 사라져 결과를 같은 번호로 확인할 수 없다.
        /// </summary>
        public bool AccountBlocked =>
            IsBusy || (ActiveRoot && (ActiveRoot.NavigationLocked || ActiveRoot.CommandPending))
            || (SharedRecords.Current && SharedRecords.Current.Boxes != null && SharedRecords.Current.Boxes.Opening);

        /// <summary>
        /// 셸 캔버스를 시안(1080×2400) 전체가 화면 안에 들어오는 배율로 맞춘다. 씬에 저장된 배율 설정보다 이것이 앞선다.
        /// 20:9보다 길쭉한 화면은 지금처럼 너비에 맞고, 짧거나 넓은 화면은 높이에 맞아 바가 화면 높이에서 차지하는 비율이 시안과 같다.
        /// 바 배경은 가로로 늘어나고, 하단 탭 칸은 가운데 시안 너비 안에 그대로 둔다(<see cref="BuildToolbar"/>).
        /// </summary>
        private void Awake()
        {
            Canvas canvas = mirror && mirror.canvas ? mirror.canvas.rootCanvas : GetComponentInParent<Canvas>();
            if (!canvas || !canvas.TryGetComponent(out CanvasScaler scaler)) return;
            DesignUI.FitDesign(scaler);
            ReleaseParentSafeArea();
            // 다음 프레임을 기다리지 않고 지금 배율을 다시 계산해, Start의 첫 배치와 렌더 텍스처 크기가 새 배율을 쓰게 한다.
            if (scaler.enabled) { scaler.enabled = false; scaler.enabled = true; }
        }

        private IEnumerator Start()
        {
            // 목표 프레임(절전 모드)과 전체 음량은 설정을 따른다.
            GameSettings.Current.Apply();
            if (!ValidateCatalog(out var error)) { status.text = error; Debug.LogError(error); yield break; }
            roots = new MirrorSceneRoot[catalog.tabs.Count];
            textures = new RenderTexture[roots.Length];
            visited = new bool[roots.Length];
            textureSizes = new Vector2Int[roots.Length];
            _shellCamera = FindShellCamera();
            _shellCanvas = mirror.canvas ? mirror.canvas.rootCanvas : null;
            // 탭 씬 팝업이 키보드를 피할 때 텍스처 픽셀을 화면 픽셀로 바꿀 수 있게, 텍스처가 보이는 화면 자리를 알려 준다.
            _screenRectOf = MirrorScreenRect;
            TextureDisplay.ScreenRectOf = _screenRectOf;
            _transition = gameObject.AddComponent<TabTransition>();
            _transition.Initialize(this);
            input.ConfigureHost(this);
            // 뒤로 가기를 누르면 게임을 끝낼지 묻는다. 미니게임처럼 셸 캔버스를 끈 화면에서도 뜨도록 창이 자기 캔버스를 가진다.
            QuitPrompt.Ensure(settingsArt ? settingsArt.Popup : null);
            // 프로필 바의 설정 버튼을 누르면 설정창이, 프로필 그림을 누르면 계정 창이 뜬다. 창은 씬에 두지 않고 처음 열 때 짓는다.
            SettingsPanel settings = null;
            if (profileBar.TryGetComponent(out ProfileBar bar))
            {
                settings = gameObject.AddComponent<SettingsPanel>();
                settings.Initialize(bar, settingsArt, () => AccountBlocked, input.Cancel);
                AccountPanel account = gameObject.AddComponent<AccountPanel>();
                // 계정 창도 설정창과 같은 공용 팝업 그림으로 짓는다.
                account.PopupArt = settingsArt ? settingsArt.Popup : null;
                // 프로필 그림은 도깨비 portrait를 동그랗게 잘라 그 도깨비 봉인 매개체의 깨어난 배경 위에 그린다. 기본 그림은 기본 도깨비 실루엣이다.
                account.DefaultAvatar = settingsArt ? settingsArt.DefaultAvatar : null;
                WorkbenchHomeArt portraits = settingsArt ? settingsArt.Portraits : null;
                account.AvatarLooks = spiritId => AccountProfile.FindLook(spiritId, portraits, WorkbenchRelicSeed.Instance,
                    SharedRecords.Current ? SharedRecords.Current.SealMediums : null);
                // 미리 동그랗게 구운 그림이 있으면 계정 창과 프로필 바 모두 그 그림을 마스크 없이 그린다(가장자리가 부드럽다).
                Func<int?, Sprite> circles = settingsArt ? new Func<int?, Sprite>(settingsArt.AvatarCircle) : null;
                account.AvatarCircles = circles;
                if (SharedRecords.Current) SharedRecords.Current.AvatarCircles = circles;
                account.Initialize(bar, () => AccountBlocked, input.Cancel);
                // 프로필 그림으로 고를 도깨비는 셸의 작업대 조회에서 읽는다. 셸의 공유 기록이 없으면 고르기를 감춘다.
                account.AvatarChoices = (loaded, failed) =>
                    SharedRecords.Current ? SharedRecords.Current.LoadAvatarChoices(loaded, failed) : null;
            }
            // 서버가 토큰을 거절해 로그인이 풀리면 로딩 씬을 다시 불러 로그인 화면으로 돌려보낸다. 설정창의 로그아웃은 그 창이 부른다.
            gameObject.AddComponent<SessionExpiryWatcher>().Initialize(() => settings && settings.SigningOut);
            // 빈 새 계정이면 첫 도깨비를 홈에 세우기까지 튜토리얼이 이끈다. 말풍선은 세종학당체, 넘어가기 안내는 팝업 본문 글꼴이다.
            gameObject.AddComponent<TutorialGuide>().Initialize(this,
                settingsArt && settingsArt.Portraits ? settingsArt.Portraits.bubbleFont : null,
                settingsArt && settingsArt.Popup ? settingsArt.Popup.BodyFont : null,
                settingsArt && settingsArt.Popup ? settingsArt.Popup.JeongseongIcon : null);
            BuildToolbar();
            BuildToolbarBlur();
            IsBusy = true;
            int first = Mathf.Clamp(catalog.initialTab, 0, roots.Length - 1);
            Layout(first);
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < roots.Length; i++) textureSizes[i] = MeasureTexture(i);
            for (int i = 0; i < roots.Length; i++)
            {
                yield return Load(i);
                if (!roots[i]) { IsBusy = false; yield break; }
            }
            // Render synchronously: paused roots never remain active across a simulation frame.
            foreach (var root in roots)
            {
                bool paused = root.IsPaused;
                try
                {
                    root.SetPaused(false);
                    root.ApplyCanvasScales();
                    Canvas.ForceUpdateCanvases();
                    RenderPipeline.SubmitRenderRequest(root.sceneCamera,
                        new RenderPipeline.StandardRequest { destination = root.sceneCamera.targetTexture });
                }
                finally { root.SetPaused(paused); }
            }
            IsReady = true; IsBusy = false;
            status.gameObject.SetActive(false);
            Show(first);
        }
        /// <summary>
        /// 탭 개수·ID·씬 경로의 유효성과 중복 및 빌드 포함 여부를 검사하고 실패 시 표시할 오류를 반환합니다.
        /// </summary>
        private bool ValidateCatalog(out string error)
        {
            error = null;
            if (!catalog || catalog.tabs.Count == 0 || catalog.tabs.Count > 24)
                error = "탭 설정을 확인하세요. 탭은 1~24개를 지원합니다.";
            else
            {
                var paths = new HashSet<string>();
                var ids = new HashSet<string>();
                foreach (var tab in catalog.tabs)
                    if (string.IsNullOrWhiteSpace(tab.id) || !ids.Add(tab.id) ||
                        !paths.Add(tab.scenePath ?? "") || !Application.CanStreamedLevelBeLoaded(tab.scenePath))
                    { error = "탭 ID·Scene 경로·빌드 씬 목록을 확인하세요. 각 탭에 서로 다른 Scene이 필요합니다."; break; }
            }
            return error == null;
        }
        /// <summary>
        /// 독립된 2D 물리 공간으로 탭을 추가 로드하고 카메라·렌더 레이어·텍스처를 연결합니다. 비활성 루트는 ContinueRunning 정책일 때만 실행합니다.
        /// </summary>
        private IEnumerator Load(int index)
        {
            var definition = catalog.tabs[index];
            yield return SceneManager.LoadSceneAsync(definition.scenePath,
                new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            var scene = SceneManager.GetSceneByPath(definition.scenePath);
            foreach (var obj in scene.GetRootGameObjects())
                if (obj.TryGetComponent<MirrorSceneRoot>(out var root)) { roots[index] = root; root.SetShellBarsHeld(_barsHeld); break; }
            if (!roots[index] || !roots[index].sceneCamera)
            {
                status.gameObject.SetActive(true);
                status.text = "Scene에 MirrorSceneRoot와 카메라를 연결하세요.";
                Debug.LogError(status.text + " " + definition.scenePath);
                yield break;
            }
            textures[index] = NewTexture(index);
            roots[index].Configure(8 + index, textures[index]);
            PublishInsets(index);
            roots[index].SetPaused(index != ActiveIndex && definition.backgroundPolicy != BackgroundPolicy.ContinueRunning);
        }
        /// <summary>
        /// 해당 탭의 표시 영역에 맞춰 측정한 크기로 탭 전용 렌더 텍스처를 생성합니다. 수명 종료 시 호스트가 해제합니다.
        /// </summary>
        private RenderTexture NewTexture(int index)
        {
            var size = textureSizes[index];
            // 가장자리는 반복하지 않는다(Clamp). 텍스처가 화면과 몇 px 달라 늘여 그릴 때, 반복이면 화면 가장자리 픽셀이
            // 반대쪽 끝(밝은 바탕색 등)과 섞여 가장자리에 옅은 줄이 생길 수 있다.
            var texture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32)
            { name = "Mirror_" + catalog.tabs[index].id, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.Create();
            return texture;
        }
        /// <summary>
        /// 탭의 프로필·하단 탭 줄·그라데이션 표시 여부를 적용합니다.
        /// 뷰포트는 화면 전체로 고정하고, 바가 차지할 여백은 탭마다 표시 이미지에만 줍니다.
        /// 탭을 바꿀 때 뷰포트 크기가 바뀌면 모든 렌더 텍스처를 다시 만들어야 해서 화면이 끊기기 때문입니다.
        /// 바는 뷰포트 위에 겹쳐 그리며, 바의 바탕이 누르기를 받아 그 아래 탭 화면으로 입력이 가지 않습니다.
        /// </summary>
        private void Layout(int index)
        {
            profileBar.SetActive(catalog.tabs[index].showProfile && !_shellCovered && !_barsHidden && !_barsHeld);
            bool locked = ActiveRoot && ActiveRoot.NavigationLocked;
            // 콘텐츠가 바까지 어둡게 덮는 동안(상자 연출)은 잠겨도 탭 줄을 어둡게 보인다.
            bool showToolbar = (!locked || _shellDimmed) && !_shellCovered && !_barsHeld;
            toolbar.gameObject.SetActive(showToolbar);
            // Tabs의 부모가 바탕·그라데이션을 포함한 하단 바입니다.
            toolbar.parent.gameObject.SetActive(showToolbar);
            if (toolbarShade)
            {
                toolbarShade.gameObject.SetActive(catalog.tabs[index].toolbarGradient);
                toolbarShade.color = Color.white;
            }
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            MeasureSafeArea();
            PlaceBarsInSafeArea();
            FitDisplay(mirror, index);
            if (roots != null) for (int i = 0; i < roots.Length; i++) PublishInsets(i);
        }
        /// <summary>
        /// 탭 화면 이미지를 뷰포트에 채우되, 바가 겹치지 않는 탭이면 프로필 바와 하단 탭 줄이 차지한 만큼 비웁니다. 수평 위치는 0으로 되돌립니다.
        /// </summary>
        public void FitDisplay(RawImage image, int index)
        {
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, ReservedBottom(index));
            rect.offsetMax = new Vector2(0, -ReservedTop(index));
        }
        /// <summary>바가 겹치지 않는 탭이 화면 위쪽에서 비워 둘 높이입니다.</summary>
        // 노치·홈 표시줄이 덮는 높이(셸 캔버스 단위). 바를 이만큼 안쪽으로 옮기고 탭 화면에 알리는 여백에 더한다.
        private float _safeTop;
        private float _safeBottom;
        // 바를 옮기기 전 하단 탭 그라데이션의 높이.
        private float _shadeHeight = -1;

        /// <summary>
        /// 화면의 안전 영역(<see cref="Screen.safeArea"/>) 대신 쓸 사각형(화면 px). 노치가 없는 에디터·배치 실행에서 노치 화면을 흉내 내는 테스트용이다.
        /// null이면 실제 안전 영역을 쓴다.
        /// </summary>
        public static Rect? SafeAreaOverride { get; set; }

        /// <summary>타이틀 화면이 두 바를 숨겨 두었는지(<see cref="HoldBars"/>).</summary>
        public bool BarsHeld => _barsHeld;

        /// <summary>
        /// 프로필 바와 하단 탭 줄을 숨기거나 되돌린다. 앱을 켤 때 타이틀 화면이 셸을 덮는 동안 쓴다.
        /// 탭 화면에 알리는 여백(바가 덮는 높이)과 렌더 텍스처 크기는 그대로 두어, 바가 돌아와도 홈의 배치가 움직이지 않는다.
        /// </summary>
        public void HoldBars(bool held)
        {
            if (_barsHeld == held) return;
            _barsHeld = held;
            if (roots == null) return;
            foreach (var root in roots)
                if (root) root.SetShellBarsHeld(held);
            if (ActiveIndex < 0) return;
            Layout(ActiveIndex);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>노치가 덮는 위쪽 높이(셸 캔버스 단위).</summary>
        public float SafeTop => _safeTop;
        /// <summary>홈 표시줄이 덮는 아래쪽 높이(셸 캔버스 단위).</summary>
        public float SafeBottom => _safeBottom;

        /// <summary>화면 px의 안전 영역을 셸 캔버스 단위의 위·아래 여백으로 바꾼다. 가로 여백은 세로 화면이라 쓰지 않는다.</summary>
        public static Vector2 SafeInsets(Rect safeArea, int screenHeight, float canvasScale)
        {
            if (canvasScale <= 0 || screenHeight <= 0) return Vector2.zero;
            float top = Mathf.Clamp(screenHeight - safeArea.yMax, 0, screenHeight / 2f);
            float bottom = Mathf.Clamp(safeArea.yMin, 0, screenHeight / 2f);
            return new Vector2(top, bottom) / canvasScale;
        }

        /// <summary>
        /// 바와 탭 화면을 감싼 씬의 <see cref="SafeArea"/>를 끄고 전체 화면으로 펼친다. 안전 영역은 TabHost가 바에만 적용하고
        /// 탭 화면은 노치 밑까지 그린다. 둘 다 켜 두면 실제 노치 기기에서 바가 여백의 두 배만큼 들어간다.
        /// </summary>
        private void ReleaseParentSafeArea()
        {
            Transform start = profileBar ? profileBar.transform : transform;
            foreach (SafeArea area in start.GetComponentsInParent<SafeArea>(true))
            {
                area.enabled = false;
                var rect = (RectTransform)area.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
        }

        /// <summary>안전 영역을 다시 읽는다. 여백이 바뀌었으면 true.</summary>
        private bool MeasureSafeArea()
        {
            Canvas canvas = _shellCanvas ? _shellCanvas : (mirror ? mirror.canvas : null);
            float scale = canvas ? canvas.scaleFactor : 1;
            Vector2 insets = SafeInsets(SafeAreaOverride ?? Screen.safeArea, Screen.height, scale);
            if (Mathf.Approximately(insets.x, _safeTop) && Mathf.Approximately(insets.y, _safeBottom)) return false;
            _safeTop = insets.x;
            _safeBottom = insets.y;
            return true;
        }

        /// <summary>상단 바를 노치 아래로, 하단 탭 줄을 홈 표시줄 위로 옮긴다. 탭 줄의 그라데이션은 화면 아래 끝까지 늘인다.</summary>
        private void PlaceBarsInSafeArea()
        {
            if (profileBar) ((RectTransform)profileBar.transform).anchoredPosition = new Vector2(0, -_safeTop);
            if (toolbar && toolbar.parent is RectTransform bar) bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, _safeBottom);
            if (toolbarShade && toolbar && toolbarShade.transform.parent == toolbar.parent)
            {
                RectTransform shade = toolbarShade.rectTransform;
                if (_shadeHeight < 0) _shadeHeight = shade.sizeDelta.y;
                shade.anchoredPosition = new Vector2(shade.anchoredPosition.x, -_safeBottom);
                shade.sizeDelta = new Vector2(shade.sizeDelta.x, _shadeHeight + _safeBottom);
            }
        }

        private float ReservedTop(int index) => catalog.tabs[index].overlayBars ? 0 : ProfileHeight(index);
        /// <summary>바가 겹치지 않는 탭이 화면 아래쪽에서 비워 둘 높이입니다.</summary>
        private float ReservedBottom(int index) => catalog.tabs[index].overlayBars ? 0 : ToolbarHeight(index);
        /// <summary>그 탭을 보일 때 위쪽에서 바와 노치가 덮는 높이. 프로필을 보이지 않는 탭은 노치 높이뿐입니다.</summary>
        private float ProfileHeight(int index) => (catalog.tabs[index].showProfile ? headerHeight : 0) + _safeTop;
        /// <summary>
        /// 그 탭을 보일 때 아래쪽에서 탭 줄과 홈 표시줄이 덮는 높이. 활성 탭이 탭 이동을 잠가 탭 줄을 숨기면 홈 표시줄 높이뿐입니다
        /// (바를 어둡게 하는 동안은 숨기지 않습니다).
        /// </summary>
        private float ToolbarHeight(int index) =>
            (index == ActiveIndex && ActiveRoot && ActiveRoot.NavigationLocked && ActiveRoot.ShellDim <= 0 ? 0 : toolbarHeight) + _safeBottom;
        /// <summary>
        /// 바가 겹치는 탭의 콘텐츠에 바가 덮는 높이를 탭 화면 높이에 대한 비율로 알립니다. 바가 겹치지 않는 탭은 0입니다.
        /// 콘텐츠의 캔버스 배율과 상관없이 쓸 수 있도록 비율로 줍니다.
        /// </summary>
        private void PublishInsets(int index)
        {
            var root = roots != null ? roots[index] : null;
            if (!root) return;
            float height = DisplayHeight(index);
            bool overlay = catalog.tabs[index].overlayBars;
            root.SetShellInsets(overlay ? ProfileHeight(index) / height : 0, overlay ? ToolbarHeight(index) / height : 0);
        }
        /// <summary>탭 화면 이미지의 높이(셸 캔버스 단위)입니다.</summary>
        private float DisplayHeight(int index) =>
            Mathf.Max(1, viewport.rect.height - ReservedTop(index) - ReservedBottom(index));
        /// <summary>
        /// 캔버스 배율과 해당 탭의 표시 영역 비율로 렌더 텍스처 크기를 계산하되 최소 크기와 최대 해상도를 제한합니다.
        /// </summary>
        private Vector2Int MeasureTexture(int index)
        {
            var rect = viewport.rect;
            float displayHeight = DisplayHeight(index);
            float aspect = Mathf.Max(0.01f, rect.width / Mathf.Max(1, displayHeight));
            float screenWidth = rect.width * viewport.GetComponentInParent<Canvas>().scaleFactor;
            int width = Mathf.Clamp(Mathf.RoundToInt(screenWidth), 256, catalog.maximumTextureWidth);
            int height = Mathf.Clamp(Mathf.RoundToInt(width / aspect), 256, 4096);
            return new Vector2Int(width, height);
        }
        /// <summary>
        /// 전환·로딩 중이 아닐 때 해상도와 배경 실행 정책을 갱신합니다. 화면 크기나 탭 잠금으로 표시 영역이 바뀐 탭만
        /// 텍스처를 교체하며, 이때 숨김 탭의 기존 화면을 복사합니다. 탭 전환만으로는 텍스처를 다시 만들지 않습니다.
        /// </summary>
        private void LateUpdate()
        {
            if (!IsReady || IsBusy) return;
            // 안전 영역이 바뀌면(화면 크기 변경 등) 바 자리와 탭 화면 영역을 다시 잡는다. 텍스처 크기는 아래에서 다시 잰다.
            if (MeasureSafeArea())
            {
                Layout(ActiveIndex);
                Canvas.ForceUpdateCanvases();
            }
            bool locked = ActiveRoot && ActiveRoot.NavigationLocked;
            float dim = ActiveRoot ? ActiveRoot.ShellDim : 0;
            bool barsHidden = ActiveRoot && ActiveRoot.HideShellBars;
            if (_navigationLocked != locked || _shellDimmed != dim > 0 || _barsHidden != barsHidden)
            {
                if (locked && !_navigationLocked) pendingTab = -1;
                _navigationLocked = locked;
                _shellDimmed = dim > 0;
                _barsHidden = barsHidden;
                Layout(ActiveIndex);
                Canvas.ForceUpdateCanvases();
            }
            bool covered = ActiveRoot && ActiveRoot.CoverShell;
            if (_shellCovered != covered)
            {
                _shellCovered = covered;
                if (covered) input.Cancel();
                ApplyShellCover();
            }
            bool resized = false;
            for (int i = 0; i < roots.Length; i++)
            {
                var size = MeasureTexture(i);
                if (!roots[i] || size == textureSizes[i]) continue;
                if (!resized) { input.Cancel(); resized = true; }
                textureSizes[i] = size;
                roots[i].sceneCamera.targetTexture = null;
                var previous = textures[i];
                textures[i] = NewTexture(i);
                // 숨김 탭은 게임을 진행하지 않고 기존 화면을 복사해 미리보기로 유지합니다.
                Graphics.Blit(previous, textures[i]);
                previous.Release(); Destroy(previous);
                roots[i].sceneCamera.targetTexture = textures[i];
            }
            if (resized) mirror.texture = textures[ActiveIndex];
            for (int i = 0; i < roots.Length; i++)
            {
                if (!roots[i]) continue;
                roots[i].SetPaused(i != ActiveIndex && catalog.tabs[i].backgroundPolicy != BackgroundPolicy.ContinueRunning);
                // 화면 크기가 바뀌면 같은 높이라도 비율이 달라진다. 값이 같으면 알리지 않는다.
                PublishInsets(i);
            }
            RefreshStyles();
            UpdateToolbarBlur();
            // 탭 모양을 고친 뒤에 어둡게 한다. RefreshStyles가 매 프레임 색을 다시 쓰기 때문이다.
            ApplyBarDim(_shellCovered ? 0 : dim);
        }
        /// <summary>
        /// 상단 바와 하단 바의 그래픽 색을 그 위에 알파 dim의 검은 막을 덮은 색으로 바꿉니다(<see cref="UnderDim"/>). 탭 화면을 덮은 막과 밝기가 같습니다.
        /// 알파는 그대로라 반투명한 곳도 그 아래 화면이 어두워진 만큼만 어둡습니다.
        /// 어둡게 하는 동안 바는 누르기를 받지 않아, 그 자리를 눌러도 탭 화면(연출)이 받습니다. 0이 되면 원래 색과 누르기를 되돌립니다.
        /// </summary>
        private void ApplyBarDim(float dim)
        {
            if (dim <= 0 && _barDim <= 0) return;
            _barDim = dim;
            float k = 1 - dim;
            _barGraphics.Clear();
            profileBar.GetComponentsInChildren(true, _barScratch);
            _barGraphics.AddRange(_barScratch);
            toolbar.parent.GetComponentsInChildren(true, _barScratch);
            _barGraphics.AddRange(_barScratch);
            foreach (Graphic graphic in _barGraphics)
            {
                if (!_barTints.TryGetValue(graphic, out BarTint tint) || graphic.color != tint.Applied) tint.Original = graphic.color;
                Color original = tint.Original;
                tint.Applied = dim > 0 ? UnderDim(original, k) : original;
                graphic.color = tint.Applied;
                _barTints[graphic] = tint;
                if (dim > 0 && graphic is TMP_Text text) DimOutline(text, k);
            }
            if (dim <= 0)
            {
                _barTints.Clear();
                RestoreOutlines();
            }
            // 프로필 바의 CanvasGroup은 탭 전환 연출과 함께 쓴다. 탭이 잠긴 동안에만 어둡게 하므로 전환과 겹치지 않는다.
            BarGroup(profileBar).blocksRaycasts = dim <= 0;
            BarGroup(toolbar.parent.gameObject).blocksRaycasts = dim <= 0;
        }
        /// <summary>
        /// 외곽선·밑그림·빛이 있는 TMP 글자의 그 색들을 밝기 k만 남게 어둡게 한다(<see cref="UnderDim"/>). 원래 재질(자산)은 고치지 않고 복사본을 건다.
        /// 그 사이 다른 코드가 재질을 바꿨으면 그 재질을 새 원래 재질로 삼는다.
        /// </summary>
        private void DimOutline(TMP_Text text, float k)
        {
            Material shared = text.fontSharedMaterial;
            _outlineTints.TryGetValue(text, out OutlineTint tint);
            if (shared != tint.Dimmed)
            {
                DestroyMaterial(tint.Dimmed);
                tint = new OutlineTint { Original = shared };
            }
            if (!HasDistanceEffects(tint.Original))
            {
                _outlineTints.Remove(text);
                return;
            }
            if (!tint.Dimmed)
            {
                tint.Dimmed = new Material(tint.Original)
                {
                    name = tint.Original.name + " (Shell Dim)", hideFlags = HideFlags.DontSave
                };
                tint.Scale = -1;
                text.fontSharedMaterial = tint.Dimmed;
            }
            if (!Mathf.Approximately(tint.Scale, k))
            {
                DimColor(tint, ShaderUtilities.ID_OutlineColor, k);
                DimColor(tint, ShaderUtilities.ID_UnderlayColor, k);
                DimColor(tint, ShaderUtilities.ID_GlowColor, k);
                tint.Scale = k;
                text.SetMaterialDirty();
            }
            _outlineTints[text] = tint;
        }

        private static void DimColor(OutlineTint tint, int id, float k)
        {
            if (!tint.Original.HasProperty(id)) return;
            Color color = tint.Original.GetColor(id);
            tint.Dimmed.SetColor(id, UnderDim(color, k));
        }

        /// <summary>
        /// 색 위에 알파 (1 - keep)의 검은 막을 덮은 색. 알파는 그대로다. Linear 색 공간에서는 막이 선형 값으로 섞이므로 선형 값에 keep을 곱한다.
        /// 감마(sRGB) 값에 그대로 곱하면 막을 덮은 탭 화면보다 훨씬 어둡다(알파 0.7이면 흰색이 0.3배, 막 아래는 약 0.58배).
        /// </summary>
        /// <param name="keep">남길 밝기(0~1). 1이면 그대로다.</param>
        public static Color UnderDim(Color color, float keep)
        {
            if (keep >= 1) return color;
            if (QualitySettings.activeColorSpace != ColorSpace.Linear)
                return new Color(color.r * keep, color.g * keep, color.b * keep, color.a);
            Color linear = color.linear;
            return new Color(linear.r * keep, linear.g * keep, linear.b * keep, color.a).gamma;
        }

        /// <summary>어둡게 하려고 건 재질 복사본을 떼고 원래 재질로 되돌린다. 그 사이 다른 재질로 바뀐 글자는 그대로 둔다.</summary>
        private void RestoreOutlines()
        {
            foreach (KeyValuePair<TMP_Text, OutlineTint> pair in _outlineTints)
            {
                if (pair.Key && pair.Key.fontSharedMaterial == pair.Value.Dimmed) pair.Key.fontSharedMaterial = pair.Value.Original;
                DestroyMaterial(pair.Value.Dimmed);
            }
            _outlineTints.Clear();
        }

        // 외곽선 두께가 있거나 밑그림·빛을 켠 거리장(SDF) 재질인지. 아니면 글자 색만으로 충분히 어두워진다.
        private static bool HasDistanceEffects(Material material) =>
            material && material.HasProperty(ShaderUtilities.ID_OutlineColor)
            && (material.HasProperty(ShaderUtilities.ID_OutlineWidth) && material.GetFloat(ShaderUtilities.ID_OutlineWidth) > 0
                || material.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay)
                || material.IsKeywordEnabled(ShaderUtilities.Keyword_Glow));

        private static void DestroyMaterial(Material material)
        {
            if (!material) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }

        private static CanvasGroup BarGroup(GameObject bar) =>
            bar.TryGetComponent(out CanvasGroup group) ? group : bar.AddComponent<CanvasGroup>();
        /// <summary>바에 지금 걸린 어둡기(0~1). 테스트가 씁니다.</summary>
        public float BarDim => _barDim;
        /// <summary>
        /// 활성 탭이 화면 전체를 직접 그리는 동안(추가 로드한 미니게임 등) 미러 화면·프로필 바·하단 바와 셸 카메라, 셸 Overlay 캔버스(배경 포함)를 숨깁니다.
        /// 뷰포트 크기는 그대로 두어 렌더 텍스처를 다시 만들지 않습니다. 미러 화면을 끄면 미러 입력도 함께 멈춥니다.
        /// </summary>
        private void ApplyShellCover()
        {
            mirror.gameObject.SetActive(!_shellCovered);
            profileBar.SetActive(!_shellCovered && !_barsHidden && !_barsHeld && catalog.tabs[ActiveIndex].showProfile);
            bool showToolbar = !_shellCovered && !_barsHeld && (!_navigationLocked || _shellDimmed);
            toolbar.gameObject.SetActive(showToolbar);
            toolbar.parent.gameObject.SetActive(showToolbar);
            if (_shellCamera) _shellCamera.enabled = !_shellCovered;
            // 셸 Overlay 캔버스는 모든 카메라 위에 그려진다. 배경 이미지가 콘텐츠 카메라 화면을 덮지 않도록 캔버스째 끈다.
            if (_shellCanvas) _shellCanvas.enabled = !_shellCovered;
            Canvas.ForceUpdateCanvases();
        }
        /// <summary>셸 장면(탭 씬이 아닌 이 오브젝트의 씬)에 있는 카메라를 찾습니다. 없으면 null입니다.</summary>
        private Camera FindShellCamera()
        {
            foreach (var obj in gameObject.scene.GetRootGameObjects())
            {
                var found = obj.GetComponentInChildren<Camera>(true);
                if (found) return found;
            }
            return null;
        }
        /// <summary>
        /// 로드된 루트에 고정 시간 간격의 물리 시뮬레이션을 요청합니다. 일시정지 여부는 각 루트가 검사합니다.
        /// </summary>
        private void FixedUpdate()
        {
            if (roots == null) return;
            foreach (var root in roots) if (root) root.Simulate(Time.fixedDeltaTime);
        }
        /// <summary>
        /// 유효한 탭 선택을 공통 전환 경로로 처리합니다. 작업 중에는 마지막 요청을 보관하고 이미 활성인 탭은 무시합니다.
        /// </summary>
        public void SelectTab(int index)
        {
            if (!IsReady || index < 0 || index >= roots.Length) return;
            if (ActiveRoot && ActiveRoot.NavigationLocked) return;
            if (IsBusy) { pendingTab = index; return; }
            if (index == ActiveIndex) return;
            input.Cancel();
            _transition.Play(index);
        }
        /// <summary>탭 설정에서 ID가 같은 탭의 순번입니다. 없으면 -1입니다.</summary>
        public int IndexOf(string tabId)
        {
            if (!catalog) return -1;
            for (int i = 0; i < catalog.tabs.Count; i++)
                if (catalog.tabs[i].id == tabId) return i;
            return -1;
        }
        /// <summary>
        /// 콘텐츠가 탭 잠금을 방금 풀고 다른 탭으로 넘어갈 때 씁니다. 잠금 해제는 다음 LateUpdate에서 화면에 반영되므로
        /// (하단 탭 줄 복귀, 렌더 텍스처 크기), 그 전에 전환을 시작하면 탭 줄이 숨겨진 채 전환이 재생됩니다.
        /// 반영될 때까지 기다린 뒤 <see cref="SelectTab"/>을 부릅니다. 기다리는 사이 다시 잠기면 전환하지 않습니다.
        /// </summary>
        public void SelectTabWhenUnlocked(int index)
        {
            if (!IsReady || index < 0 || index >= roots.Length) return;
            if (_unlockedSelect != null) StopCoroutine(_unlockedSelect);
            _unlockedSelect = StartCoroutine(SelectAfterUnlock(index));
        }
        private IEnumerator SelectAfterUnlock(int index)
        {
            // _navigationLocked는 화면에 반영된 잠금 상태입니다. LateUpdate가 풀 때까지 기다리되 끝없이 기다리지는 않습니다.
            for (int frame = 0; frame < UnlockWaitFrames && _navigationLocked; frame++)
            {
                if (ActiveRoot && ActiveRoot.NavigationLocked) { _unlockedSelect = null; yield break; }
                yield return null;
            }
            _unlockedSelect = null;
            SelectTab(index);
        }
        /// <summary>
        /// 전환 결과 탭을 표시하거나 재방문 재시작 정책에 따라 씬을 다시 로드하고 대기 중 선택 요청을 처리합니다.
        /// 숨김 동안 멈춰 있던 탭은 공용 로딩 화면으로 지금 탭을 덮고 깨워, 그 탭의 로딩이 다 끝난 뒤에 넘어갑니다.
        /// </summary>
        public void CompleteTransition(int index)
        {
            if (index != ActiveIndex && visited[index] && catalog.tabs[index].backgroundPolicy == BackgroundPolicy.RestartOnReturn)
                StartCoroutine(Restart(index, true));
            else if (NeedsWake(index)) StartCoroutine(ShowAfterLoading(index));
            else { Show(index); ProcessPending(); }
        }
        /// <summary>숨김 동안 멈춰 있어, 보이기 전에 깨워 읽을 것을 읽게 해야 하는 탭인지 여부입니다.</summary>
        private bool NeedsWake(int index) => index != ActiveIndex && roots[index] && roots[index].IsPaused;
        /// <summary>
        /// 멈춘 탭을 로딩 화면 뒤에서 깨우고, 로딩이 끝나면 그 탭을 보입니다. 그동안 들어온 탭 선택은 보관했다가 이어서 처리합니다.
        /// </summary>
        private IEnumerator ShowAfterLoading(int index)
        {
            IsBusy = true;
            yield return WakeBehindLoading(index);
            IsBusy = false;
            if (roots[index]) Show(index);
            ProcessPending();
        }
        /// <summary>
        /// 지금 탭을 공용 로딩 화면으로 덮은 채 대상 탭을 숨긴 상태로 깨우고, 그 탭이 깨어나며 시작한 로딩까지 모두 끝나 로딩 화면이
        /// 다음 화면으로 넘길 차례가 될 때까지 기다립니다. 빨리 끝나면 로딩 화면은 보이지 않습니다.
        /// 넘어가기 전 화면에는 대상 탭의 그리기 전 빈 화면이 보이지 않습니다(카메라는 <see cref="Show"/>가 켭니다).
        /// </summary>
        private IEnumerator WakeBehindLoading(int index)
        {
            var root = roots[index];
            if (!NeedsWake(index)) yield break;
            LoadingTicket loading = LoadingOverlay.Begin(this);
            root.SetPaused(false);
            // 깨어난 탭이 다음 프레임에 시작하는 로딩도 있다. 그 로딩이 이 표보다 늦게 시작해 먼저 넘어가 버리지 않게 한 프레임 기다린다.
            yield return null;
            bool ready = false;
            loading.Complete(() => ready = true);
            // 다음 화면 열기는 모든 로딩이 끝나고 도깨비가 다 찬 뒤에 돈다. 로딩 화면이 그 전에 사라지면(취소) 더 기다리지 않는다.
            while (!ready && root && LoadingOverlay.CurrentStage != LoadingOverlayStage.Hidden) yield return null;
        }
        /// <summary>
        /// 보관한 마지막 탭 요청을 먼저 비운 뒤 다시 선택해 완료된 요청이 중복 실행되지 않도록 합니다.
        /// </summary>
        private void ProcessPending()
        {
            if (pendingTab < 0) return;
            int next = pendingTab; pendingTab = -1; SelectTab(next);
        }
        /// <summary>
        /// 활성 탭과 숨김 탭의 실행 정책·카메라·입력·프로필을 갱신하고 홈 전시관에 표시 사실을 알립니다.
        /// </summary>
        private void Show(int index)
        {
            input.Bind(null);
            for (int i = 0; i < roots.Length; i++)
            {
                bool active = i == index;
                roots[i].SetPaused(!active && catalog.tabs[i].backgroundPolicy != BackgroundPolicy.ContinueRunning);
                roots[i].sceneCamera.enabled = active;
            }
            ActiveIndex = index; visited[index] = true;
            Layout(index);
            mirror.texture = textures[index];
            input.Bind(roots[index]);
            var exhibition = roots[index].GetComponent<ExhibitionView>();
            if (exhibition) exhibition.NotifyVisible();
            // 도감은 숨어 있어도 꺼지지 않아 OnEnable이 다시 불리지 않는다. 다시 보일 때 읽을 것은 여기서 알린다.
            var collection = roots[index].GetComponent<Jamkkaebi.Scripts.UI.Collection.CollectionPresenter>();
            if (collection) collection.NotifyVisible();
            // 숨은 탭은 켜진 채 남거나 미리 읽혀 있어 SceneMusic이 켜질 때 틀지 않는다. 보일 때 그 탭의 배경음을 튼다.
            var music = roots[index].GetComponentInChildren<Jamkkaebi.Scripts.UI.Common.Audio.SceneMusic>();
            if (music) music.Play();
            RefreshStyles();
        }
        /// <summary>
        /// 플레이 중이며 준비가 끝나고 다른 작업이 없을 때 현재 탭을 다시 로드합니다.
        /// </summary>
        [ContextMenu("Restart Current Scene Now")]
        public void RestartCurrent()
        { if (Application.isPlaying && IsReady && !IsBusy) StartCoroutine(Restart(ActiveIndex, true)); }
        /// <summary>
        /// 입력을 해제하고 대상 씬과 텍스처를 교체합니다. 재로드 성공 시 선택 여부를 적용한 뒤 보관한 탭 요청을 처리합니다.
        /// </summary>
        private IEnumerator Restart(int index, bool selectAfter)
        {
            IsBusy = true;
            input.Bind(null);
            var root = roots[index];
            root.SetPaused(true);
            yield return SceneManager.UnloadSceneAsync(root.gameObject.scene);
            textures[index].Release(); Destroy(textures[index]); roots[index] = null;
            yield return Load(index);
            if (!roots[index]) { IsReady = false; IsBusy = false; yield break; }
            if (selectAfter)
            {
                yield return WakeBehindLoading(index);
                if (roots[index]) Show(index);
            }
            IsBusy = false;
            if (pendingTab >= 0) { int next = pendingTab; pendingTab = -1; SelectTab(next); }
        }
        /// <summary>
        /// 기존 하단 항목을 제거하고 카탈로그 순서대로 선택 버튼·마커·아이콘·제목을 생성해 탭 선택에 연결합니다.
        /// 아이콘 그림에는 탭 이름이 그려져 있어, 제목 글자는 아이콘이 없는 탭에만 보입니다.
        /// </summary>
        private void BuildToolbar()
        {
            // 하단 바의 바탕이 누르기를 받아야 바 아래의 탭 화면으로 입력이 가지 않는다.
            if (toolbar.parent.TryGetComponent(out Graphic bar)) bar.raycastTarget = true;
            for (int i = toolbar.childCount - 1; i >= 0; i--) Destroy(toolbar.GetChild(i).gameObject);
            // 탭 칸은 시안 너비(1080)의 가운데 띠에 둔다. 넓은 화면에서 바 배경만 늘어나고 탭 사이는 시안과 같다.
            toolbar.anchorMin = new Vector2(.5f, 0);
            toolbar.anchorMax = new Vector2(.5f, 1);
            toolbar.pivot = new Vector2(.5f, .5f);
            toolbar.anchoredPosition = Vector2.zero;
            toolbar.sizeDelta = new Vector2(DesignUI.Width, 0);
            int count = catalog.tabs.Count;
            float half = TabSlotWidth(count) / 2;
            for (int i = 0; i < count; i++)
            {
                var tab = catalog.tabs[i]; int index = i;
                float center = TabCenter(i, count);
                var min = new Vector2(center - half, 0);
                var max = new Vector2(center + half, 1);
                var background = UIFactory.Image("Tab_" + tab.id, toolbar, Color.clear, min, max);
                background.raycastTarget = true;
                var button = background.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => SelectTab(index));
                ButtonSound.Attach(button);
                buttons.Add(button);
                markers.Add(UIFactory.Image("Selection", background.transform, tab.markerColor,
                    new Vector2(0,1), Vector2.one, new Vector2(0,-8), Vector2.zero));
                var icon = UIFactory.Image("Icon", background.transform, Color.white, new Vector2(0.5f, 0), new Vector2(0.5f, 0));
                // 아래 가운데를 기준으로 크기를 바꿔, 고르지 않은 탭이 작아져도 바닥선이 맞는다.
                icon.rectTransform.pivot = new Vector2(0.5f, 0);
                icon.rectTransform.anchoredPosition = new Vector2(0, IconBottom);
                icon.preserveAspect = true; icons.Add(icon);
                labels.Add(UIFactory.Label("Label", background.transform, catalog.font, tab.title, 34, tab.normalColor,
                    Vector2.zero, Vector2.one, new Vector2(8,8), new Vector2(-8,-8)));
            }
            RefreshStyles();
        }
        /// <summary>
        /// 하단 탭 뒤 흐림 층을 그라데이션(<see cref="toolbarShade"/>) 바로 뒤에 짓는다. 흐림을 켠 탭이 없거나 재질이 없으면 짓지 않는다.
        /// 바의 자식이라 팝업 때 바를 어둡게 하면(<see cref="ApplyBarDim"/>) 이 층의 색도 같이 어두워진다. 누르기는 받지 않는다.
        /// </summary>
        private void BuildToolbarBlur()
        {
            if (!catalog.toolbarBlur || !toolbarShade || !toolbar) return;
            if (!catalog.tabs.Exists(tab => tab.toolbarBlur)) return;
            _toolbarBlurMaterial = new Material(catalog.toolbarBlur) { name = catalog.toolbarBlur.name + " (Shell)", hideFlags = HideFlags.DontSave };
            _toolbarBlur = new GameObject("Toolbar Blur", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _toolbarBlur.transform.SetParent(toolbarShade.transform.parent, false);
            _toolbarBlur.transform.SetSiblingIndex(toolbarShade.transform.GetSiblingIndex());
            _toolbarBlur.material = _toolbarBlurMaterial;
            _toolbarBlur.raycastTarget = false;
            _toolbarBlur.gameObject.SetActive(false);
        }

        /// <summary>
        /// 흐림 층을 그라데이션 자리에 맞추고, 그 자리에 해당하는 탭 화면 텍스처 조각(uvRect)을 넣는다. 흐림을 켠 탭이 활성일 때만 보인다.
        /// </summary>
        private void UpdateToolbarBlur()
        {
            if (!_toolbarBlur) return;
            bool show = ActiveIndex >= 0 && catalog.tabs[ActiveIndex].toolbarBlur && !_shellCovered
                        && toolbar.gameObject.activeInHierarchy && mirror && mirror.texture;
            if (_toolbarBlur.gameObject.activeSelf != show) _toolbarBlur.gameObject.SetActive(show);
            if (!show) return;
            RectTransform shade = toolbarShade.rectTransform, blur = _toolbarBlur.rectTransform;
            blur.anchorMin = shade.anchorMin; blur.anchorMax = shade.anchorMax; blur.pivot = shade.pivot;
            blur.anchoredPosition = shade.anchoredPosition; blur.sizeDelta = shade.sizeDelta;
            _toolbarBlur.texture = mirror.texture;
            // 흐림 층이 탭 화면 이미지의 어디를 덮는지(0~1)를 구해 텍스처 좌표로 바꾼다.
            blur.GetWorldCorners(_blurCorners);
            mirror.rectTransform.GetWorldCorners(_mirrorCorners);
            Vector3 min = _mirrorCorners[0], size = _mirrorCorners[2] - _mirrorCorners[0];
            if (size.x <= 0 || size.y <= 0) return;
            float x0 = (_blurCorners[0].x - min.x) / size.x, y0 = (_blurCorners[0].y - min.y) / size.y;
            float x1 = (_blurCorners[2].x - min.x) / size.x, y1 = (_blurCorners[2].y - min.y) / size.y;
            Rect source = mirror.uvRect;
            var uv = new Rect(source.x + x0 * source.width, source.y + y0 * source.height,
                (x1 - x0) * source.width, (y1 - y0) * source.height);
            _toolbarBlur.uvRect = uv;
            _toolbarBlurMaterial.SetVector(UVRectId, new Vector4(uv.x, uv.y, uv.width, uv.height));
        }

        /// <summary>i번째 탭 칸의 가로 중심(탭 줄, 곧 시안 너비 1080에 대한 비율). 탭이 하나면 가운데입니다.</summary>
        public static float TabCenter(int index, int count) =>
            count <= 1 ? 0.5f : TabEdge + index * (1 - 2 * TabEdge) / (count - 1);
        /// <summary>
        /// 탭 칸 하나의 너비(하단 바 너비에 대한 비율). 이웃 칸과 겹치지 않고, 양 끝 칸도 바 밖으로 나가지 않습니다.
        /// 양 끝 칸의 가운데가 바 가장자리에서 TabEdge만큼 떨어져 있으므로 너비는 그 두 배를 넘지 않습니다.
        /// </summary>
        public static float TabSlotWidth(int count) =>
            count <= 1 ? 1 : Mathf.Min(2 * TabEdge, (1 - 2 * TabEdge) / (count - 1));
        /// <summary>
        /// 준비 상태와 활성 탭에 맞춰 버튼의 입력 가능 여부·배경·마커·아이콘·글자 스타일을 갱신합니다.
        /// </summary>
        private void RefreshStyles()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var tab = catalog.tabs[i]; bool selected = i == ActiveIndex;
                buttons[i].interactable = IsReady;
                var image = (Image)buttons[i].targetGraphic;
                image.sprite = selected && tab.selectedBackground ? tab.selectedBackground : tab.background;
                // 아이콘 탭은 바탕 없이 아이콘만 그린다. 투명해도 누르기는 받는다.
                image.color = image.sprite ? Color.white : tab.icon ? Color.clear : catalog.surface;
                markers[i].sprite = tab.selectionMarker; markers[i].color = tab.markerColor;
                markers[i].gameObject.SetActive(selected && (!tab.icon || tab.selectionMarker));
                labels[i].text = tab.title;
                labels[i].color = selected ? tab.selectedColor : tab.normalColor;
                labels[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
                labels[i].gameObject.SetActive(!tab.icon);
                icons[i].sprite = tab.icon; icons[i].gameObject.SetActive(tab.icon);
                if (!tab.icon) continue;
                icons[i].rectTransform.sizeDelta = tab.icon.rect.size * iconScale;
                icons[i].rectTransform.localScale = Vector3.one * (selected ? 1 : UnselectedScale);
                icons[i].color = selected ? Color.white : new Color(UnselectedTint, UnselectedTint, UnselectedTint, 1);
            }
        }
        /// <summary>
        /// 로드된 탭 루트를 반환하며 초기화 전이거나 인덱스가 범위를 벗어나면 null을 반환합니다.
        /// </summary>
        public MirrorSceneRoot GetRoot(int index) => roots != null && index >= 0 && index < roots.Length ? roots[index] : null;
        private static readonly Vector3[] MirrorCorners = new Vector3[4];
        // TextureDisplay에 등록한 함수. 내려갈 때 내 것일 때만 지운다.
        private Func<RenderTexture, Rect?> _screenRectOf;

        /// <summary>
        /// 텍스처가 지금 탭 화면 이미지에 보이면 그 이미지의 화면 사각형(화면 픽셀)입니다. 아니면 null입니다.
        /// </summary>
        private Rect? MirrorScreenRect(RenderTexture texture)
        {
            if (!mirror || !texture || mirror.texture != texture || !mirror.isActiveAndEnabled) return null;
            Canvas canvas = _shellCanvas ? _shellCanvas : mirror.canvas;
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            mirror.rectTransform.GetWorldCorners(MirrorCorners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, MirrorCorners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, MirrorCorners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        /// <summary>
        /// 호스트가 소유한 렌더 텍스처의 GPU 자원과 Unity 객체를 해제합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (_screenRectOf != null && TextureDisplay.ScreenRectOf == _screenRectOf) TextureDisplay.ScreenRectOf = null;
            RestoreOutlines();
            DestroyMaterial(_toolbarBlurMaterial);
            if (textures == null) return;
            // 셸이 탭 씬보다 먼저 내려갈 수 있다(로그아웃으로 로딩 씬을 다시 부를 때). 카메라에 걸린 채로 해제하면 오류가 나므로 먼저 뗀다.
            for (int i = 0; i < textures.Length; i++)
            {
                Camera camera = roots != null && roots[i] ? roots[i].sceneCamera : null;
                if (camera && textures[i] && camera.targetTexture == textures[i]) camera.targetTexture = null;
            }
            foreach (var texture in textures) if (texture) { texture.Release(); Destroy(texture); }
        }
    }
}
