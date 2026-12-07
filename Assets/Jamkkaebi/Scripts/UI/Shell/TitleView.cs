using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 타이틀 화면의 그림: 홈의 첫 바탕, 도깨비 모양 구멍이 뚫린 검은 덮개, 로고, 진행 막대와 안내 글.
    /// 자리는 시안(Design/Jamkkaebi/UI/Title.psd, 1080×2400)의 좌표를 그대로 쓴다.
    /// 진행 막대는 작업대·홈의 친밀도 게이지와 같은 그림·채움·값 글자다(<see cref="WorkbenchDetailView.BuildGaugeFrame"/>).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 캔버스는 셸과 같은 배율(<see cref="DesignUI.FitDesign"/>)이고, 시안 영역은 노치를 뺀 안전 영역의 가운데에 둔다.
    /// 셸 위에 그려지도록 정렬 순서를 공용 로딩 화면(1000)보다 높게 둔다.
    /// </item>
    /// <item>
    /// 바탕은 셸이 뜨기 전까지만 보인다. 홈 등장 연출이 처음부터 보이는 그림(흰 바탕·하늘·달)과 같아서,
    /// 셸이 뜬 뒤 걷어 내면 그 자리에서 홈 등장 연출이 이어지는 것처럼 보인다.
    /// </item>
    /// <item>덮개는 구멍 가운데를 중심으로 키운다. 시안 밖(넓거나 긴 화면)은 같은 검은 판으로 채워, 키워도 빈 곳이 생기지 않는다.</item>
    /// <item>화면 전체를 덮는 투명한 판이 누르기를 받아, 타이틀이 떠 있는 동안 그 아래 셸로 입력이 가지 않는다.
    /// 로딩이 끝나면 그 판을 누른 것(<see cref="Tapped"/>)으로 덮개를 걷는다.</item>
    /// </list>
    /// </remarks>
    public sealed class TitleView
    {
        /// <summary>타이틀 캔버스의 정렬 순서. 셸(0)과 공용 로딩 화면(1000) 위다.</summary>
        public const int SortingOrder = 2000;

        /// <summary>덮개의 불투명도. 시안의 "레이어 23"(60%).</summary>
        public const float CoverOpacity = .6f;

        /// <summary>시안에서 도깨비 모양 구멍의 자리(왼쪽 위 x, y, 너비, 높이). 시안의 "레이어 22".</summary>
        public static readonly Rect HoleRect = new Rect(187, 982, 707, 757);

        /// <summary>시안에서 로고의 자리. 로그인 화면도 같은 자리에 둔다.</summary>
        public static readonly Rect LogoRect = new Rect(177, 286, 720, 426);
        /// <summary>
        /// 진행 막대(친밀도 게이지와 같은 것)의 테두리 자리. 높이는 게이지 그대로이고 너비만 시안을 따른다.
        /// 로딩이 끝나면 이 가운데에 "화면을 터치하세요"를 띄운다.
        /// </summary>
        public static readonly Rect BarRect = new Rect(113, 2200, 855, WorkbenchDetailView.IntimacyFrameHeight);

        // 덮개를 시안 밖으로 이어 붙이는 검은 판의 크기. 시안 크기의 몇 배여도 모자라지 않게 넉넉히 잡는다.
        private const float Extension = 20000;

        private readonly Canvas _canvas;
        private readonly CanvasGroup _base;
        private readonly RectTransform _cover;
        private readonly CanvasGroup _coverGroup;
        private readonly CanvasGroup _chrome;
        private readonly RectTransform _hole;
        private readonly Image _blocker;
        private readonly Image _fill;
        private readonly TMP_Text _percent;
        private readonly GameObject _bar;
        // 게이지 테두리를 늘이려고 다시 자른 그림. 화면을 지울 때 함께 지운다(Dispose).
        private readonly Sprite _barFrame;

        /// <summary>캔버스의 Transform. 물음 창과 "다시 시도" 버튼이 이 아래에 붙는다.</summary>
        public Transform Root => _canvas.transform;

        /// <summary>시안 영역(1080×2400). 안전 영역 가운데에 놓인다.</summary>
        public RectTransform Design { get; }

        /// <summary>진행 막대 위의 안내 글.</summary>
        public TMP_Text Message { get; }

        /// <summary>바탕으로 깐 그림 수.</summary>
        public int BaseLayerCount { get; }

        /// <summary>진행 막대가 보이는지.</summary>
        public bool BarVisible
        {
            get => _bar.activeSelf;
            set => _bar.SetActive(value);
        }

        /// <summary>바탕이 아직 보이는지.</summary>
        public bool BaseVisible => _base.gameObject.activeSelf;

        /// <summary>화면 전체를 덮어 아래의 셸로 입력이 가지 않게 막는지.</summary>
        public bool BlocksInput
        {
            get => _blocker.raycastTarget;
            set => _blocker.raycastTarget = value;
        }

        /// <summary>로딩이 끝난 뒤 진행 막대 자리에 띄우는 안내 글.</summary>
        public const string TouchPromptText = WorkbenchText.TapHint;

        // "화면을 터치하세요"의 모양: 작업대 결과의 건너뛰기 안내·미니게임 족자 연출(PhaseIntroPanel)과 같다.
        // Pretendard Medium 36pt 흰색, 0.2초 동안 나타난 뒤 1.2초 주기로 투명도 0.4~1을 오간다.
        private const float TouchPromptSize = 36;
        private const float TouchPromptAppear = .2f;
        private const float TouchPromptPeriod = 1.2f;
        private const float TouchPromptMinAlpha = .4f;
        private float _touchPromptTime;

        /// <summary>
        /// "화면을 터치하세요"를 띄운 지 elapsed초 뒤의 투명도. 처음 0.2초 동안 나타난 뒤 또렷한 상태에서 흐려지기 시작해 0.4~1을 오간다.
        /// </summary>
        public static float TouchPromptAlpha(float elapsed)
        {
            float appear = Mathf.Clamp01(elapsed / TouchPromptAppear);
            // 코사인은 1에서 시작하므로 또렷한 상태에서 흐려지기 시작한다
            float pulse = Mathf.Lerp(TouchPromptMinAlpha, 1, .5f + .5f * Mathf.Cos(elapsed * Mathf.PI * 2 / TouchPromptPeriod));
            return appear * pulse;
        }

        /// <summary>진행 막대와 안내 글 대신 "화면을 터치하세요"를 보이는지(<see cref="ShowTouchPrompt"/>).</summary>
        public bool TouchPromptVisible => TouchPrompt.gameObject.activeSelf;

        /// <summary>"화면을 터치하세요" 글.</summary>
        public TMP_Text TouchPrompt { get; }

        /// <summary>화면을 눌렀다(입력을 막는 투명한 판). 덮개 위의 물음 창·버튼을 누른 것은 오지 않는다.</summary>
        public event System.Action Tapped;

        /// <summary>지금 진행 막대에 보이는 값(0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>화면을 짓는다.</summary>
        /// <param name="parent">캔버스를 붙일 곳.</param>
        /// <param name="baseLayers">셸이 뜨기 전 바탕으로 깔 그림. 뒤에서 앞 순서다. 빈 칸은 건너뛴다.</param>
        /// <param name="gaugeArt">친밀도 게이지의 그림과 글꼴(작업대 화면 그림 자산). 없으면 색 판으로 대신 그린다.</param>
        public TitleView(Transform parent, Sprite[] baseLayers, Sprite cover, Sprite logo, WorkbenchHomeArt gaugeArt,
            TMP_FontAsset messageFont)
        {
            var canvasObject = new GameObject("Title Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortingOrder;
            DesignUI.FitDesign(canvasObject.GetComponent<CanvasScaler>());
            Transform root = canvasObject.transform;

            // 바탕: 홈 등장 연출의 첫 모습과 같은 그림. 홈 카메라처럼 화면 비율이 그림과 달라도 화면을 덮는다.
            _base = UIFactory.Rect("Base", root, Vector2.zero, Vector2.one).gameObject.AddComponent<CanvasGroup>();
            _base.blocksRaycasts = false;
            if (baseLayers != null)
            {
                for (int i = 0; i < baseLayers.Length; i++)
                {
                    Sprite sprite = baseLayers[i];
                    if (!sprite) continue;
                    Image layer = UIFactory.Image("Base " + (i + 1).ToString("00"), _base.transform, Color.white, Vector2.zero, Vector2.one);
                    layer.sprite = sprite;
                    var fitter = layer.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                    BaseLayerCount++;
                }
            }

            // 화면 전체를 덮어 셸로 가는 입력을 막는 투명한 판. 덮개·로고는 누르기를 받지 않고, 버튼과 물음 창은 이보다 앞에 그린다.
            _blocker = UIFactory.Image("Input Blocker", root, Color.clear, Vector2.zero, Vector2.one);
            _blocker.raycastTarget = true;
            // 누른 것을 알린다. 판은 투명하므로 누를 때 색이 바뀌는 효과는 끈다.
            var tap = _blocker.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.navigation = new Navigation { mode = Navigation.Mode.None };
            tap.onClick.AddListener(() => Tapped?.Invoke());
            ButtonSound.Attach(tap);

            // 시안 영역: 노치를 뺀 안전 영역의 가운데.
            RectTransform safe = UIFactory.Rect("Safe Area", root, Vector2.zero, Vector2.one);
            safe.gameObject.AddComponent<SafeArea>();
            Design = UIFactory.Rect("Design", safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            Design.pivot = new Vector2(.5f, .5f);
            Design.sizeDelta = new Vector2(DesignUI.Width, DesignUI.Height);

            // 덮개: 구멍 가운데에 둔 점을 중심으로 키운다. 그림은 그 점에서 시안 원점만큼 떨어진 자리에 놓는다.
            Vector2 holeCenter = HoleRect.center;
            _cover = DesignUI.Rect("Cover", Design, holeCenter.x, holeCenter.y, 0, 0);
            _coverGroup = _cover.gameObject.AddComponent<CanvasGroup>();
            _coverGroup.alpha = CoverOpacity;
            _coverGroup.blocksRaycasts = false;
            CoverPiece("Cover Art", cover, Color.black, -holeCenter.x, -holeCenter.y, DesignUI.Width, DesignUI.Height);
            // 시안 밖을 메우는 검은 판: 왼쪽·오른쪽(위아래 끝까지), 위·아래(시안 너비만).
            float left = -holeCenter.x, top = -holeCenter.y, right = left + DesignUI.Width, bottom = top + DesignUI.Height;
            CoverPiece("Cover Left", null, Color.black, left - Extension, top - Extension, Extension, DesignUI.Height + 2 * Extension);
            CoverPiece("Cover Right", null, Color.black, right, top - Extension, Extension, DesignUI.Height + 2 * Extension);
            CoverPiece("Cover Top", null, Color.black, left, top - Extension, DesignUI.Width, Extension);
            CoverPiece("Cover Bottom", null, Color.black, left, bottom, DesignUI.Width, Extension);

            // 구멍 자리. 그리지 않고, 카메라를 맞출 때 화면에서의 자리를 잰다.
            _hole = DesignUI.Rect("Hole", Design, HoleRect.x, HoleRect.y, HoleRect.width, HoleRect.height);

            // 로고·진행 막대·안내 글. 덮개를 걷을 때 함께 사라진다.
            _chrome = DesignUI.Rect("Chrome", Design, 0, 0, DesignUI.Width, DesignUI.Height).gameObject.AddComponent<CanvasGroup>();
            _chrome.blocksRaycasts = false;
            var chrome = (RectTransform)_chrome.transform;
            Image logoImage = DesignUI.Fill("Logo", chrome, logo, Color.clear, LogoRect.x, LogoRect.y, LogoRect.width, LogoRect.height);
            logoImage.preserveAspect = true;

            // 진행 막대: 친밀도 게이지의 테두리·채움·오른쪽 값 글자를 시안 너비로 그린다. 왼쪽 단계 글자와 위의 제목 글자는 없다.
            RectTransform bar = DesignUI.Rect("Progress", chrome, 0, 0, DesignUI.Width, DesignUI.Height);
            _bar = bar.gameObject;
            _barFrame = WorkbenchDetailView.StretchableGaugeFrame(gaugeArt ? gaugeArt.intimacyFrame : null);
            WorkbenchDetailView.BuildGaugeFrame(bar, gaugeArt, BarRect, 1, _barFrame);
            _fill = WorkbenchDetailView.BuildGaugeFill(bar, gaugeArt, BarRect, 0);
            _percent = WorkbenchDetailView.BuildGaugeCount(bar, gaugeArt, BarRect, "0%");
            _percent.name = "Percent";
            Message = DesignUI.Text("Message", chrome, messageFont, "", 33.33f, Color.white, 527f, 2175.8f, 1000);
            // "화면을 터치하세요": 진행 막대 자리의 가운데. 다른 화면의 터치 안내와 같은 Pretendard Medium으로 깜빡인다.
            TouchPrompt = DesignUI.Text("Touch Prompt", chrome, gaugeArt ? gaugeArt.bodyFont : null, TouchPromptText, TouchPromptSize,
                Color.white, BarRect.center.x, BarRect.center.y + 13, 1000);
            TouchPrompt.gameObject.SetActive(false);

            SetProgress(0);
        }

        /// <summary>로딩을 마쳤다. 진행 막대와 안내 글을 숨기고 그 자리에 "화면을 터치하세요"를 띄운다.</summary>
        public void ShowTouchPrompt()
        {
            _bar.SetActive(false);
            Message.gameObject.SetActive(false);
            TouchPrompt.gameObject.SetActive(true);
            _touchPromptTime = 0;
            SetTouchPromptAlpha(TouchPromptAlpha(0));
        }

        /// <summary>"화면을 터치하세요"를 깜빡인다. 떠 있는 동안 매 프레임 부른다.</summary>
        public void AdvanceTouchPrompt(float deltaTime)
        {
            if (!TouchPromptVisible) return;
            _touchPromptTime += deltaTime;
            SetTouchPromptAlpha(TouchPromptAlpha(_touchPromptTime));
        }

        private void SetTouchPromptAlpha(float alpha)
        {
            Color color = TouchPrompt.color;
            color.a = alpha;
            TouchPrompt.color = color;
        }

        /// <summary>진행 막대와 퍼센트 글을 value(0~1)로 맞춘다. 0이면 채움 막대를 숨긴다(친밀도 게이지와 같다).</summary>
        public void SetProgress(float value)
        {
            Progress = Mathf.Clamp01(value);
            WorkbenchDetailView.ResizeGaugeFill(_fill, WorkbenchDetailView.GaugeFillWidth(BarRect, Progress));
            _percent.text = Mathf.FloorToInt(Progress * 100 + .0001f) + "%";
        }

        /// <summary>바탕의 불투명도(0~1). 0이 되면 끈다.</summary>
        public void SetBaseOpacity(float alpha)
        {
            _base.alpha = Mathf.Clamp01(alpha);
            if (_base.alpha <= 0) _base.gameObject.SetActive(false);
        }

        /// <summary>
        /// 덮개를 걷는 정도(0~1). 0은 시안 그대로이고, 1이면 구멍이 화면을 넘어설 만큼 커지고 덮개와 로고·막대가 다 사라진다.
        /// </summary>
        /// <param name="t">걷은 정도. 부르는 쪽이 시간에 맞춰 올린다.</param>
        /// <param name="maximumScale">t가 1일 때 덮개의 배율.</param>
        public void SetReveal(float t, float maximumScale)
        {
            t = Mathf.Clamp01(t);
            // 처음에는 천천히, 나중에 빠르게 커진다. 구멍이 화면을 넘으면 그 뒤는 보이지 않는다.
            float grow = t * t;
            _cover.localScale = Vector3.one * Mathf.Lerp(1, maximumScale, grow);
            _coverGroup.alpha = CoverOpacity * (1 - Mathf.SmoothStep(0, 1, t));
            _chrome.alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 2));
        }

        /// <summary>
        /// 구멍이 화면 어디에 있는지를 target 사각형(화면에 그려진 탭 화면) 안의 비율로 잰다. 왼쪽 아래가 (0,0)이다.
        /// </summary>
        /// <param name="target">구멍을 잴 기준 사각형. Overlay 캔버스 안의 것이어야 한다.</param>
        /// <param name="centerX">구멍 가운데의 가로 비율.</param>
        /// <param name="bottom">구멍 아래 끝의 세로 비율.</param>
        /// <param name="height">구멍 높이의 비율.</param>
        /// <returns>잴 수 있으면 true.</returns>
        public bool MeasureHole(RectTransform target, out float centerX, out float bottom, out float height)
        {
            centerX = bottom = height = 0;
            if (!target) return false;
            Canvas.ForceUpdateCanvases();
            var hole = new Vector3[4];
            var area = new Vector3[4];
            _hole.GetWorldCorners(hole);
            target.GetWorldCorners(area);
            float width = area[2].x - area[0].x;
            float areaHeight = area[2].y - area[0].y;
            if (width <= 0 || areaHeight <= 0) return false;
            centerX = ((hole[0].x + hole[2].x) / 2 - area[0].x) / width;
            bottom = (hole[0].y - area[0].y) / areaHeight;
            height = (hole[2].y - hole[0].y) / areaHeight;
            return true;
        }

        /// <summary>구멍이 화면 밖까지 커지는 덮개 배율. 구멍의 가로·세로 가운데 짧은 쪽이 화면의 긴 쪽을 두 번 넘게 덮을 만큼이다.</summary>
        public float FullRevealScale()
        {
            var corners = new Vector3[4];
            ((RectTransform)Root).GetWorldCorners(corners);
            float screen = Mathf.Max(corners[2].x - corners[0].x, corners[2].y - corners[0].y);
            _hole.GetWorldCorners(corners);
            float hole = Mathf.Min(corners[2].x - corners[0].x, corners[2].y - corners[0].y);
            return hole > 0 ? Mathf.Max(2, 2.2f * screen / hole) : 12;
        }

        /// <summary>화면이 만든 그림(늘인 게이지 테두리)을 지운다. 캔버스는 씬과 함께 사라진다.</summary>
        public void Dispose()
        {
            if (!_barFrame) return;
            if (Application.isPlaying) Object.Destroy(_barFrame);
            else Object.DestroyImmediate(_barFrame);
        }

        private void CoverPiece(string name, Sprite sprite, Color fallback, float x, float y, float width, float height)
        {
            Image piece = DesignUI.Fill(name, _cover, sprite, fallback, x, y, width, height);
            // 덮개 그림의 검정은 그림 색 그대로, 이어 붙인 판은 같은 검정이다.
            if (sprite) piece.color = Color.white;
        }
    }
}
