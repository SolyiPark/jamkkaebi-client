using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로그인 화면. 홈 배경과 타이틀 로고 위에 어둡게 덮는 층 없이 구글·카카오 버튼과 안내 글을 보이고,
    /// 로그인이 끝나면 타이틀 화면(로딩 씬)으로 돌아가 거기서 셸을 읽는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>임시 화면이다.</b> 버튼 모양과 문구는 초안이다. 두 회사의 규정 그림은 버튼의 바탕(<c>Image</c>)에 갈아 끼운다.</item>
    /// <item>
    /// 로딩 씬이 "서버 주소는 있는데 토큰이 없다"고 판단했을 때만 온다(<see cref="LoadingScreen.DecideNextScene"/>).
    /// 모의 모드와 이미 로그인된 실행은 이 씬을 거치지 않는다.
    /// </item>
    /// <item>
    /// 왕복의 상태는 <see cref="LoginFlow"/>가 갖고, 이 화면은 그 상태를 그리고 버튼과 돌아온 주소를 넘긴다.
    /// 실패하면 사유별 안내를 보이고 버튼을 다시 누르면 처음부터 다시 한다. 스스로 되풀이하지 않고 모의 모드로 가지도 않는다.
    /// </item>
    /// <item>
    /// 켜질 때 로그인에서 돌아온 주소가 없으면 앞 실행이 남긴 로그인 도중의 값을 지운다.
    /// 주소가 있으면 그것으로 교환을 이어 간다. 도중의 값은 서버 세션의 보관소에 있어, Android 기기에서는 브라우저에 가 있는 동안 앱이 꺼져도 남는다.
    /// 에디터처럼 메모리에만 두는 곳에서는 앱이 꺼지면 값도 사라져 다시 로그인하라는 안내가 뜬다.
    /// </item>
    /// <item>
    /// 새로 가입한 계정은 타이틀 화면으로 가기 전에 닉네임을 정한다. 제공자 버튼 자리에 입력 칸과 확인 버튼이 뜨고, 서버가 붙여 준 이름이 먼저 들어 있다.
    /// 그대로 시작하면 서버에 보내지 않는다. 거절되면(길이, 글자, 금칙어) 사유를 보이고 고쳐서 다시 누르게 한다.
    /// 이 단계는 가입한 그 로그인에서만 뜬다. 정하기 전에 앱을 끄면 다음 로그인에서는 서버가 붙인 이름으로 들어간다.
    /// </item>
    /// <item>토큰, 인계 코드, 돌아온 주소를 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class LoginScreen : MonoBehaviour
    {
        // 제공자 버튼은 각 회사의 로그인 버튼 가이드를 따른다.
        // 카카오: 공식 표준 버튼 그림(완성형 "카카오 로그인")을 그대로 쓴다. 심볼·글자·색·비율을 고치지 않는다.
        // 구글: 흰 바탕, #1F1F1F 글자, 색을 바꾸지 않은 G 로고. 크기·모서리·배치는 카카오 버튼에 맞춘다.
        // 테두리는 두지 않는다(2026-12-07 사용자 결정. 구글 가이드의 라이트 테마는 #747775 1px 테두리를 둔다).
        private static readonly Color GoogleBack = Color.white;
        private static readonly Color GoogleText = new Color32(0x1F, 0x1F, 0x1F, 255);
        // 그림이 없을 때(테스트에서 맨 컴포넌트로 띄울 때)만 쓰는 대신 색. 실제 씬은 공식 그림을 쓴다.
        private static readonly Color KakaoBack = new Color32(0xFE, 0xE5, 0x00, 255);
        private static readonly Color KakaoText = new Color(0f, 0f, 0f, 0.85f);
        private static readonly Color InputBack = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color InputText = new Color(0.15f, 0.15f, 0.15f);
        private static readonly Color InputHint = new Color(0.15f, 0.15f, 0.15f, 0.45f);
        private static readonly Color ConfirmBack = new Color(1f, 0.93f, 0.72f, 1f);
        private static readonly Color ConfirmText = new Color(0.15f, 0.13f, 0.1f);

        [Tooltip("홈 배경 그림. 칸 번호가 그림 번호다(0 흰 바탕, 1~10). 홈과 같은 자산이다.")]
        [SerializeField] private Sprite[] _backgroundLayers;

        [Tooltip("타이틀 로고. 타이틀 화면과 같은 그림·자리다.")]
        [SerializeField] private Sprite _logo;

        [Tooltip("안내 문구와 이름 입력 칸의 글꼴.")]
        [SerializeField] private Font _font;

        [Tooltip("구글·시작하기 버튼 글자의 글꼴(Pretendard).")]
        [SerializeField] private TMP_FontAsset _buttonFont;

        [Tooltip("구글 버튼의 G 로고. 구글 공식 로그인 버튼 자료에서 잘라 낸 그림이다. 색과 모양을 바꾸지 않는다.")]
        [SerializeField] private Sprite _googleLogo;

        [Tooltip("카카오 표준 로그인 버튼(kakao_login_kr_large). 카카오 디자인 가이드에 따라 그림을 고치거나 늘이지 않고 비율대로 쓴다.")]
        [SerializeField] private Sprite _kakaoButton;

        private Text _message;
        private Button _google;
        private Button _kakao;
        private InputField _nickname;
        private Button _confirm;
        private bool _nicknameFilled;
        private DeepLinkListener _links;
        private bool _entering;
        // 이 화면에 들어올 때 받은 안내. 로그인을 시작하면 치운다.
        private string _notice;

        /// <summary>
        /// 다음에 뜨는 로그인 화면이 "로그인하고 시작해요" 대신 한 번 보일 안내. 셸이 로그인이 풀려 돌려보낼 때 넣는다
        /// (<see cref="SessionExpiryWatcher"/>). 화면이 뜨면서 가져가고 비운다.
        /// </summary>
        public static string EntryNotice { get; set; }

        /// <summary>검증용. 시스템 브라우저 대신 이것으로 주소를 연다.</summary>
        internal static Action<string> BrowserOverride { get; set; }

        /// <summary>검증용. 타이틀 화면(로딩 씬)을 다시 읽는 대신 이것을 부른다.</summary>
        internal static Action EnterShellOverride { get; set; }

        /// <summary>이 화면의 로그인 왕복. 서버 세션에 클라이언트가 없거나 이미 로그인돼 있으면 null.</summary>
        public LoginFlow Flow { get; private set; }

        /// <summary>돌아온 주소를 듣는 것. <see cref="Flow"/>가 없으면 null.</summary>
        public DeepLinkListener Links => _links;

        /// <summary>지금 보이는 안내 글.</summary>
        public string Message => _message ? _message.text : null;

        /// <summary>구글·카카오 버튼을 누를 수 있는지.</summary>
        public bool ProvidersEnabled => _google && _google.gameObject.activeSelf && _google.interactable;

        /// <summary>닉네임 단계(입력 칸과 확인 버튼)가 보이는지.</summary>
        public bool NicknameVisible => _nickname && _nickname.gameObject.activeSelf;

        /// <summary>닉네임 입력 칸의 글. 테스트가 입력을 흉내 낼 때 넣는다.</summary>
        public string NicknameText
        {
            get => _nickname ? _nickname.text : null;
            set { if (_nickname) _nickname.text = value; }
        }

        /// <summary>닉네임 확인 버튼을 누를 수 있는지.</summary>
        public bool ConfirmEnabled => NicknameVisible && _confirm && _confirm.interactable;

        /// <summary>로그인을 마치고 타이틀 화면으로 넘어가기로 했는지.</summary>
        public bool Entering => _entering;

        /// <summary>화면에 올린 배경 그림 수. 검증용.</summary>
        public int BackgroundLayerCount { get; private set; }

        private void Awake() => Build();

        private void Start()
        {
            _notice = EntryNotice;
            EntryNotice = null;
            JamkkaebiApiClient api = ServerSession.Api;
            if (api == null)
            {
                // 이 씬만 따로 열었거나 설정이 잘못됐다. 로그인할 곳이 없다.
                Show(LoginMessages.NoServer, false);
                return;
            }

            if (api.Authenticated)
            {
                EnterShell();
                return;
            }

            Flow = new LoginFlow(api, ServerSession.Secrets, BrowserOverride ?? Application.OpenURL);
            Flow.StateChanged += Render;
            _links = gameObject.AddComponent<DeepLinkListener>();
            _links.Received += OnLink;
            // 로그인에서 돌아온 주소로 켜졌으면 이어 가고, 아니면 앞 실행이 남긴 로그인 도중의 값을 치운다.
            if (!_links.DeliverLaunchUrl()) Flow.Reset();
            Render();
        }

        /// <summary>Play에 들어갈 때 앞 실행이 남긴 안내를 버린다(도메인을 다시 올리지 않는 에디터 설정 대비).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => EntryNotice = null;

        private void OnDestroy()
        {
            if (Flow != null) Flow.StateChanged -= Render;
            if (_links) _links.Received -= OnLink;
        }

        /// <summary>구글로 로그인을 시작한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void PressGoogle() => Begin("GOOGLE");

        /// <summary>카카오로 로그인을 시작한다.</summary>
        public void PressKakao() => Begin("KAKAO");

        private void Begin(string provider)
        {
            if (Flow == null || _entering || !ProvidersEnabled) return;
            _notice = null;
            StartCoroutine(Flow.Begin(provider));
        }

        /// <summary>입력한 닉네임으로 시작한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void PressConfirmNickname()
        {
            if (Flow == null || _entering || !ConfirmEnabled) return;
            StartCoroutine(Flow.SubmitNickname(_nickname.text));
        }

        private void OnLink(string url)
        {
            if (Flow == null || _entering) return;
            StartCoroutine(Flow.HandleDeepLink(url));
        }

        private void Render()
        {
            if (_entering) return;
            switch (Flow.State)
            {
                case LoginState.Idle:
                    Show(string.IsNullOrEmpty(_notice) ? LoginMessages.Prompt : _notice, true);
                    break;
                case LoginState.Starting:
                    Show(LoginMessages.Starting, false);
                    break;
                case LoginState.AwaitingReturn:
                    // 브라우저에서 그냥 돌아왔을 수 있다. 버튼을 다시 누르면 처음부터 다시 시작한다.
                    Show(LoginMessages.AwaitingReturn, true);
                    break;
                case LoginState.Exchanging:
                    Show(LoginMessages.Exchanging, false);
                    break;
                case LoginState.Failed:
                    Show(LoginMessages.For(Flow.Failure, Flow.FailureMessage), true);
                    break;
                case LoginState.NicknameRequired:
                    ShowNickname();
                    break;
                case LoginState.Completed:
                    EnterShell();
                    break;
            }
        }

        private void EnterShell()
        {
            if (_entering) return;
            _entering = true;
            Show(LoginMessages.Entering, false);
            if (EnterShellOverride != null)
            {
                EnterShellOverride();
                return;
            }

            // 타이틀 화면으로 돌아가 거기서 셸을 읽고 전시관을 보이며 시작한다. 토큰이 있으므로 이 화면으로 다시 오지 않는다.
            if (SceneManager.LoadSceneAsync(SettingsPanel.LoadingScenePath, LoadSceneMode.Single) == null)
                Debug.LogError($"로그인 화면이 타이틀 씬을 읽지 못했습니다. 빌드 씬 목록에 {SettingsPanel.LoadingScenePath}가 있는지 확인합니다.", this);
        }

        private void Show(string message, bool providersEnabled)
        {
            if (_message) _message.text = message;
            if (_google) _google.interactable = providersEnabled;
            if (_kakao) _kakao.interactable = providersEnabled;
            // 닉네임 단계가 아니면 제공자 버튼을 보인다. 셸로 넘어가는 중에는 보이던 것을 그대로 두고 누르지 못하게만 한다.
            if (_entering)
            {
                if (_nickname) _nickname.interactable = false;
                if (_confirm) _confirm.interactable = false;
                return;
            }
            SetStep(false);
        }

        // 닉네임 단계: 제공자 버튼 자리에 입력 칸과 확인 버튼을 보인다.
        private void ShowNickname()
        {
            if (!_nicknameFilled)
            {
                // 서버가 붙여 준 이름(소셜 이름이거나 기본값)을 먼저 넣어 둔다. 그대로 두고 시작해도 된다.
                _nicknameFilled = true;
                _nickname.text = Flow.Nickname ?? "";
            }

            SetStep(true);
            bool busy = Flow.NicknameBusy;
            _nickname.interactable = !busy;
            _confirm.interactable = !busy;
            _message.text = busy ? LoginMessages.NicknameSaving : LoginMessages.ForNickname(Flow.NicknameFailure, Flow.NicknameFailureMessage);
        }

        private void SetStep(bool nickname)
        {
            if (_google) _google.gameObject.SetActive(!nickname);
            if (_kakao) _kakao.gameObject.SetActive(!nickname);
            if (_nickname) _nickname.gameObject.SetActive(nickname);
            if (_confirm) _confirm.gameObject.SetActive(nickname);
            // 다시 로그인하게 되면(닉네임을 정하는 사이 로그인이 풀림) 다음 계정의 이름으로 다시 채운다.
            if (!nickname) _nicknameFilled = false;
        }

        private void Build()
        {
            Transform root = LoadingBackdrop.Build(transform, "Login Canvas", _backgroundLayers, _logo, out int layerCount);
            BackgroundLayerCount = layerCount;
            root.gameObject.AddComponent<GraphicRaycaster>();
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject("Login EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

            _message = LoadingBackdrop.Label("Message", root, _font, LoginMessages.Prompt, 40, new Vector2(0.5f, 0.42f), new Vector2(940, 160));
            _message.lineSpacing = 1.2f;
            _google = AddButton("Google", root, LoginMessages.Google, GoogleBack, GoogleText, new Vector2(0.5f, 0.21f), PressGoogle,
                _googleLogo);
            StackAbove(_google);
            _kakao = _kakaoButton
                ? AddImageButton("Kakao", root, _kakaoButton, new Vector2(0.5f, 0.21f), PressKakao)
                : AddButton("Kakao", root, LoginMessages.Kakao, KakaoBack, KakaoText, new Vector2(0.5f, 0.21f), PressKakao);
            _nickname = AddInput("Nickname", root, new Vector2(0.5f, 0.21f));
            StackAbove(_nickname);
            _confirm = AddButton("Confirm Nickname", root, LoginMessages.NicknameConfirm, ConfirmBack, ConfirmText, new Vector2(0.5f, 0.21f),
                PressConfirmNickname);
            Show(LoginMessages.Prompt, false);
        }

        private InputField AddInput(string name, Transform parent, Vector2 anchor)
        {
            Image image = LoadingBackdrop.Box(name, parent, InputBack, anchor, new Vector2(ButtonWidth, ButtonHeight));
            Round(image, ButtonRadius);
            image.raycastTarget = true;
            var input = image.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            input.textComponent = InputLabel("Text", image.transform, "", InputText);
            input.placeholder = InputLabel("Placeholder", image.transform, LoginMessages.NicknamePlaceholder, InputHint);
            input.lineType = InputField.LineType.SingleLine;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이는 NicknameRule이 코드포인트로 센다.
            input.characterLimit = NicknameRule.MaxLength * 2;
            return input;
        }

        private Text InputLabel(string name, Transform parent, string text, Color color)
        {
            Text label = LoadingBackdrop.Label(name, parent, _font, text, 40, new Vector2(0.5f, 0.5f), new Vector2(660, 100));
            label.color = color;
            // 입력한 글의 꺾쇠가 서식으로 읽히지 않게 한다.
            label.supportRichText = false;
            Destroy(label.GetComponent<Shadow>());
            return label;
        }

        // 버튼 크기는 카카오 표준 버튼(kakao_login_kr_large, 336×46)의 비율과 모서리(반지름 8/46)를 따른다.
        // 다른 버튼도 같은 크기·모서리로 맞춰 어느 한쪽이 더 두드러지지 않게 한다.
        private const float ButtonWidth = 760;
        private const float ButtonHeight = ButtonWidth * 46 / 336;
        private const float ButtonRadius = ButtonHeight * 8 / 46;
        private const float ButtonStroke = 2;
        // 글자·로고 크기와 사이 간격도 카카오 표준 버튼 안의 비율(글자 약 15/46, 심볼과 글자 사이 약 7.5/46)에 맞춘다.
        private const float ButtonTextSize = ButtonHeight * 15 / 46;
        private const float LogoSize = ButtonHeight * 13 / 46;
        private const float LogoGap = ButtonHeight * 7.5f / 46;

        /// <summary>
        /// 둥근 버튼을 놓는다. 로고가 있으면 로고와 글자를 한 묶음으로 가운데에 둔다(카카오 표준 버튼과 같은 배치).
        /// 테두리 색을 주면 그 색의 판을 테두리 두께만큼 크게 깔고 바탕을 안에 얹는다.
        /// </summary>
        private Button AddButton(string name, Transform parent, string caption, Color back, Color text, Vector2 anchor,
            UnityEngine.Events.UnityAction clicked, Sprite logo = null, Color? stroke = null)
        {
            var size = new Vector2(ButtonWidth, ButtonHeight);
            float edge = stroke.HasValue ? ButtonStroke : 0;
            Image outer = LoadingBackdrop.Box(name, parent, stroke ?? back, anchor, size + Vector2.one * (edge * 2));
            Round(outer, ButtonRadius + edge);
            outer.raycastTarget = true;
            Image fill = outer;
            if (stroke.HasValue)
            {
                fill = LoadingBackdrop.Box("Fill", outer.transform, back, new Vector2(0.5f, 0.5f), size);
                Round(fill, ButtonRadius);
            }

            var button = outer.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.onClick.AddListener(clicked);

            var label = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(fill.transform, false);
            if (_buttonFont) label.font = _buttonFont;
            label.text = caption;
            label.fontSize = ButtonTextSize;
            label.color = text;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            float textWidth = label.GetPreferredValues(caption).x;
            label.rectTransform.sizeDelta = new Vector2(textWidth, ButtonHeight);

            if (logo)
            {
                // 로고 + 간격 + 글자 묶음의 가운데를 버튼 가운데에 맞춘다.
                float group = LogoSize + LogoGap + textWidth;
                Image mark = LoadingBackdrop.Box("Logo", fill.transform, Color.white, new Vector2(0.5f, 0.5f), Vector2.one * LogoSize);
                mark.sprite = logo;
                mark.preserveAspect = true;
                mark.rectTransform.anchoredPosition = new Vector2(-group / 2 + LogoSize / 2, 0);
                label.rectTransform.anchoredPosition = new Vector2(group / 2 - textWidth / 2, 0);
            }
            return button;
        }

        /// <summary>공식 버튼 그림을 고치지 않고 그대로 버튼으로 쓴다. 누를 때도 색을 입히지 않고 살짝 어둡게만 한다.</summary>
        private static Button AddImageButton(string name, Transform parent, Sprite sprite, Vector2 anchor,
            UnityEngine.Events.UnityAction clicked)
        {
            Image image = LoadingBackdrop.Box(name, parent, Color.white, anchor, new Vector2(ButtonWidth, ButtonHeight));
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(clicked);
            return button;
        }

        /// <summary>위 버튼(구글·이름 칸)을 아래 버튼(카카오·시작하기) 바로 위에 간격만 두고 올린다.</summary>
        private const float ButtonGap = 24;

        private static void StackAbove(Component upper) =>
            ((RectTransform)upper.transform).anchoredPosition = new Vector2(0, ButtonHeight + ButtonGap);

        // 9-slice 알약 그림(모서리 반지름 31)의 배율을 바꿔 원하는 반지름으로 깎는다.
        private static void Round(Image image, float radius)
        {
            image.sprite = WorkbenchUI.PillSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / radius;
        }
    }
}
