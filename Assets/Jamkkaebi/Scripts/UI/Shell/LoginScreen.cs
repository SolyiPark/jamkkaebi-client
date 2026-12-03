using System;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로그인 화면. 로딩 화면과 같은 바탕 위에 구글·카카오 버튼과 안내 글을 보이고, 로그인이 끝나면 셸로 넘어간다.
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
    /// 주소가 있으면 그것으로 교환을 이어 가는데, 도중의 값을 기기에 남기는 구현이 들어오기 전에는 앱이 꺼지면 값도 사라져 다시 로그인하라는 안내가 뜬다.
    /// </item>
    /// <item>새로 가입한 계정의 닉네임 단계는 아직 없다. 서버가 붙인 닉네임 그대로 셸로 들어간다.</item>
    /// <item>토큰, 인계 코드, 돌아온 주소를 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class LoginScreen : MonoBehaviour
    {
        private static readonly Color GoogleBack = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color GoogleText = new Color(0.15f, 0.15f, 0.15f);
        private static readonly Color KakaoBack = new Color(0.996f, 0.898f, 0f, 1f);
        private static readonly Color KakaoText = new Color(0.1f, 0.1f, 0.1f);

        [Tooltip("전시관 배경 그림 1~10번. 뒤에서 앞 순서다. 로딩 화면과 같은 자산이다.")]
        [SerializeField] private Sprite[] _backgroundLayers;

        [Tooltip("제목과 안내 문구의 글꼴.")]
        [SerializeField] private Font _font;

        private Text _message;
        private Button _google;
        private Button _kakao;
        private DeepLinkListener _links;
        private bool _entering;

        /// <summary>검증용. 시스템 브라우저 대신 이것으로 주소를 연다.</summary>
        internal static Action<string> BrowserOverride { get; set; }

        /// <summary>검증용. 셸 씬을 읽는 대신 이것을 부른다.</summary>
        internal static Action EnterShellOverride { get; set; }

        /// <summary>이 화면의 로그인 왕복. 서버 세션에 클라이언트가 없거나 이미 로그인돼 있으면 null.</summary>
        public LoginFlow Flow { get; private set; }

        /// <summary>돌아온 주소를 듣는 것. <see cref="Flow"/>가 없으면 null.</summary>
        public DeepLinkListener Links => _links;

        /// <summary>지금 보이는 안내 글.</summary>
        public string Message => _message ? _message.text : null;

        /// <summary>구글·카카오 버튼을 누를 수 있는지.</summary>
        public bool ProvidersEnabled => _google && _google.interactable;

        /// <summary>셸로 넘어가기로 했는지.</summary>
        public bool Entering => _entering;

        /// <summary>화면에 올린 배경 그림 수. 검증용.</summary>
        public int BackgroundLayerCount { get; private set; }

        private void Awake() => Build();

        private void Start()
        {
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
            StartCoroutine(Flow.Begin(provider));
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
                    Show(LoginMessages.Prompt, true);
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
                    // 닉네임 단계는 아직 없다. 서버가 붙인 닉네임으로 그대로 들어간다.
                    Flow.CompleteNickname();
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

            // 다 읽을 때까지 이 화면이 그대로 보인다.
            if (SceneManager.LoadSceneAsync(LoadingScreen.ShellScenePath, LoadSceneMode.Single) == null)
                Debug.LogError($"로그인 화면이 셸 씬을 읽지 못했습니다. 빌드 씬 목록에 {LoadingScreen.ShellScenePath}가 있는지 확인합니다.", this);
        }

        private void Show(string message, bool providersEnabled)
        {
            if (_message) _message.text = message;
            if (_google) _google.interactable = providersEnabled;
            if (_kakao) _kakao.interactable = providersEnabled;
        }

        private void Build()
        {
            Transform root = LoadingBackdrop.Build(transform, "Login Canvas", _backgroundLayers, _font, out int layerCount);
            BackgroundLayerCount = layerCount;
            root.gameObject.AddComponent<GraphicRaycaster>();
            if (!FindFirstObjectByType<EventSystem>())
                new GameObject("Login EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);

            _message = LoadingBackdrop.Label("Message", root, _font, LoginMessages.Prompt, 40, new Vector2(0.5f, 0.42f), new Vector2(940, 160));
            _message.lineSpacing = 1.2f;
            _google = AddButton("Google", root, LoginMessages.Google, GoogleBack, GoogleText, new Vector2(0.5f, 0.29f), PressGoogle);
            _kakao = AddButton("Kakao", root, LoginMessages.Kakao, KakaoBack, KakaoText, new Vector2(0.5f, 0.21f), PressKakao);
            Show(LoginMessages.Prompt, false);
        }

        private Button AddButton(string name, Transform parent, string caption, Color back, Color text, Vector2 anchor,
            UnityEngine.Events.UnityAction clicked)
        {
            Image image = LoadingBackdrop.Box(name, parent, back, anchor, new Vector2(720, 110));
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(clicked);
            Text label = LoadingBackdrop.Label("Caption", image.transform, _font, caption, 38, new Vector2(0.5f, 0.5f), new Vector2(700, 100));
            label.color = text;
            // 밝은 버튼 위의 어두운 글에는 그림자를 두지 않는다.
            Destroy(label.GetComponent<Shadow>());
            return button;
        }
    }
}
