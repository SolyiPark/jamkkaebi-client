using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 로그인 화면이 로그인 왕복의 상태를 그리고, 버튼과 돌아온 주소를 넘기고, 끝나면 셸로 넘어가는지 확인한다.
    /// 로딩 씬이 토큰이 없을 때 로그인 씬으로 보내는지도 본다.
    /// </summary>
    /// <remarks>
    /// 서버도 브라우저도 없다. 전송을 바꿔 끼운 클라이언트가 답하고, 브라우저 열기와 돌아온 주소는 테스트가 흉내 낸다.
    /// 토큰과 인계 코드는 테스트가 지어낸 것이다. 실제 구글·카카오 로그인, 실제 딥링크, 기기는 확인하지 않는다.
    /// </remarks>
    public sealed class LoginScreenTests
    {
        private const string Account = "AAAA1111";
        private const string AuthorizeUrl = "https://accounts.example.invalid/authorize";
        private const string ReturnLink = "jamkkaebi://auth?code=handoff-1";
        private const string CancelLink = "jamkkaebi://auth?error=login_failed";
        private const float Timeout = 30f;

        private readonly List<string> _sent = new List<string>();
        private readonly List<string> _opened = new List<string>();
        private GameObject _object;
        private int _entered;
        private bool _unreachable;
        private bool _newUser;
        private string _nicknameRejection;
        private string _lastNickname;
        private bool _nicknameRevoked;
        private string _givenName;
        private bool _reissueRejected;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();
            DeepLinkListener.ResetStatics();
            _sent.Clear();
            _opened.Clear();
            _entered = 0;
            _unreachable = false;
            _newUser = false;
            _nicknameRejection = null;
            _lastNickname = null;
            _nicknameRevoked = false;
            _givenName = "달토끼";
            _reissueRejected = false;
            LoginScreen.BrowserOverride = _opened.Add;
            LoginScreen.EnterShellOverride = () => _entered++;
            LoginScreen.EntryNotice = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_object) Object.Destroy(_object);
            LoginScreen.BrowserOverride = null;
            LoginScreen.EnterShellOverride = null;
            DeepLinkListener.ResetStatics();
            ServerSession.Close();
            ServerSession.Secrets = new MemorySecretStore();

            // 씬을 실제로 읽은 테스트가 남긴 것을 내린다.
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var loaded = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != empty) loaded.Add(SceneManager.GetSceneAt(i));
            foreach (Scene scene in loaded)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private JamkkaebiApiClient SignedOutClient()
        {
            var client = new JamkkaebiApiClient("https://example.invalid", null, Transport);
            ServerSession.Open(client);
            return client;
        }

        private LoginScreen Screen()
        {
            if (_object) Object.Destroy(_object);
            _object = new GameObject("Login Screen (test)");
            return _object.AddComponent<LoginScreen>();
        }

        [UnityTest]
        public IEnumerator LoginScene_ShowsRoundedProviderButtonsWithTheirLogos()
        {
            SignedOutClient();
            yield return SceneManager.LoadSceneAsync(LoadingScreen.LoginScenePath, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoginScreen>();
            yield return null;

            Assert.That(screen.ProvidersEnabled, Is.True);
            // 구글: 둥근 흰 버튼에 G 로고와 Pretendard 글자.
            Transform google = FindDeep(screen.transform, "Google");
            Assert.That(google.GetComponent<Image>().type, Is.EqualTo(Image.Type.Sliced), "구글 버튼은 꼭짓점이 둥글다");
            Assert.That(FindDeep(google, "Logo").GetComponent<Image>().sprite, Is.Not.Null, "G 로고");
            Assert.That(google.GetComponentInChildren<TMP_Text>().font.name, Does.StartWith("Pretendard"));
            // 카카오: 공식 표준 버튼 그림을 고치지 않고 비율대로 쓴다.
            Transform kakao = FindDeep(screen.transform, "Kakao");
            Image kakaoImage = kakao.GetComponent<Image>();
            Assert.That(kakaoImage.sprite.name, Is.EqualTo("KakaoLoginButton"), "카카오 공식 버튼 그림");
            Assert.That(kakaoImage.preserveAspect, Is.True, "비율을 바꾸지 않는다");
            Assert.That(kakaoImage.color, Is.EqualTo(Color.white), "색을 입히지 않는다");
            Assert.That(kakao.GetComponentInChildren<TMP_Text>(), Is.Null, "글자를 덧씌우지 않는다");
            Assert.That(((RectTransform)google).rect.size, Is.EqualTo(((RectTransform)kakao).rect.size), "구글 버튼은 카카오 버튼과 같은 크기");
            Assert.That(FindDeep(google, "Fill"), Is.Null, "구글 버튼에 테두리를 두지 않는다");
            float gap = ((RectTransform)google).anchoredPosition.y - ((RectTransform)kakao).anchoredPosition.y - ((RectTransform)kakao).rect.height;
            Assert.That(gap, Is.EqualTo(24).Within(.01f), "두 버튼 사이는 24");
            Assert.That(screen.Message, Is.Empty, "평소에는 안내 글이 없다");
            Assert.That(FindDeep(screen.transform, "Guest"), Is.Null, "게스트 로그인은 없다");
            yield return null;
            RenderCanvas(screen.GetComponentInChildren<Canvas>(), "login-buttons");
        }

        [UnityTest]
        public IEnumerator EntryNotice_IsShownOnceInsteadOfThePrompt_UntilALoginStarts()
        {
            SignedOutClient();
            LoginScreen.EntryNotice = LoginMessages.SignedOutByServer;
            LoginScreen screen = Screen();
            yield return null;

            Assert.That(screen.Message, Is.EqualTo(LoginMessages.SignedOutByServer), "셸에서 돌려보낸 까닭을 보인다");
            Assert.That(screen.ProvidersEnabled, Is.True, "바로 다시 로그인할 수 있다");
            Assert.That(LoginScreen.EntryNotice, Is.Null, "화면이 가져가면 비운다");

            // 로그인을 시작하면 안내를 치운다.
            screen.PressGoogle();
            yield return WaitFor(() => _opened.Count == 1, "브라우저 열기");
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.AwaitingReturn));

            // 다음에 뜨는 화면은 평소의 안내다.
            LoginScreen next = Screen();
            yield return null;
            Assert.That(next.Message, Is.EqualTo(LoginMessages.Prompt));
        }

        [UnityTest]
        public IEnumerator PressingAProvider_OpensTheBrowser_AndTheReturnLinkEntersTheShell()
        {
            JamkkaebiApiClient client = SignedOutClient();
            LoginScreen screen = Screen();
            yield return null;

            Assert.That(screen.Message, Is.EqualTo(LoginMessages.Prompt));
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(screen.GetComponentInChildren<GraphicRaycaster>(), Is.Not.Null, "버튼을 누를 수 있어야 한다");
            Assert.That(screen.transform.Find("Login Canvas/Dim"), Is.Null, "홈 배경 위에 어둡게 덮는 층 없이 버튼을 올린다");
            Assert.That(screen.GetComponentInChildren<CanvasScaler>().referenceResolution, Is.EqualTo(new Vector2(1080, 2400)),
                "셸과 같은 배율(시안 1080×2400)로 그린다");

            screen.PressGoogle();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");

            Assert.That(_opened, Is.EqualTo(new[] { AuthorizeUrl }));
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.AwaitingReturn));
            Assert.That(screen.ProvidersEnabled, Is.True, "브라우저에서 그냥 돌아왔으면 다시 누를 수 있다");
            Assert.That(_entered, Is.Zero);

            screen.Links.OnActivated(ReturnLink);
            yield return WaitFor(() => screen.Entering, "셸로 넘어가기");

            Assert.That(client.Authenticated, Is.True);
            Assert.That(ServerSession.Account?.FriendCode, Is.EqualTo(Account));
            Assert.That(_entered, Is.EqualTo(1));
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.Entering));
            Assert.That(screen.ProvidersEnabled, Is.False);
            Assert.That(_sent, Is.EqualTo(new[] { "/api/auth/login/start", "/api/auth/exchange" }));
        }

        [UnityTest]
        public IEnumerator ServerUnreachable_ShowsGuidance_AndPressingAgainRetries()
        {
            SignedOutClient();
            LoginScreen screen = Screen();
            yield return null;
            _unreachable = true;

            screen.PressKakao();
            yield return WaitFor(() => screen.Flow.State == LoginState.Failed, "실패 안내");

            Assert.That(screen.Message, Is.EqualTo(LoginMessages.For(LoginFailure.Unreachable, null)));
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(_opened, Is.Empty);
            Assert.That(_entered, Is.Zero, "모의 모드로 들어가지 않는다");
            Assert.That(_sent, Has.Count.EqualTo(1), "스스로 다시 보내지 않는다");

            _unreachable = false;
            screen.PressKakao();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "다시 시도");

            Assert.That(_opened, Has.Count.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CancelledInTheBrowser_ShowsGuidanceEachTime()
        {
            SignedOutClient();
            LoginScreen screen = Screen();
            yield return null;

            for (int round = 0; round < 2; round++)
            {
                screen.PressGoogle();
                yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");
                // 취소하고 돌아온 주소는 매번 같다. 두 번째도 받아야 한다.
                screen.Links.OnActivated(CancelLink);
                yield return WaitFor(() => screen.Flow.State == LoginState.Failed, "취소 안내 " + round);
                Assert.That(screen.Message, Is.EqualTo(LoginMessages.For(LoginFailure.ProviderFailed, null)));
                Assert.That(screen.ProvidersEnabled, Is.True);
            }

            Assert.That(_entered, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LaunchedByTheReturnLink_ContinuesWithTheStoredValue_AndDoesNotReuseTheLinkAfterSignOut()
        {
            JamkkaebiApiClient client = SignedOutClient();
            ServerSession.Secrets.Save(LoginFlow.VerifierKey, JamkkaebiApiClient.CreateVerifier());
            DeepLinkListener.LaunchUrlOverride = () => ReturnLink;

            LoginScreen screen = Screen();
            yield return WaitFor(() => screen.Entering, "켜질 때의 주소로 로그인");

            Assert.That(client.Authenticated, Is.True);
            Assert.That(_sent, Is.EqualTo(new[] { "/api/auth/exchange" }));
            Assert.That(ServerSession.Secrets.Load(LoginFlow.VerifierKey), Is.Null, "한 번 쓴 값은 지운다");

            // 로그아웃하고 로그인 화면으로 돌아온다. 켜질 때의 주소는 그대로 남아 있지만 다시 쓰지 않는다.
            client.SetTokens(null, null);
            _sent.Clear();
            screen = Screen();
            yield return null;
            yield return null;

            Assert.That(_sent, Is.Empty);
            Assert.That(screen.Flow.State, Is.EqualTo(LoginState.Idle));
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.Prompt));
            Assert.That(screen.ProvidersEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator LaunchedByTheReturnLink_WithoutTheStoredValue_AsksToSignInAgain()
        {
            SignedOutClient();
            DeepLinkListener.LaunchUrlOverride = () => ReturnLink;

            LoginScreen screen = Screen();
            yield return null;
            yield return null;

            Assert.That(screen.Flow.State, Is.EqualTo(LoginState.Failed));
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.For(LoginFailure.PendingLost, null)));
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(_sent, Is.Empty, "값이 없으면 교환을 보내지 않는다");
        }

        [UnityTest]
        public IEnumerator LaunchedWithoutALink_ClearsWhatAnEarlierRunLeft()
        {
            SignedOutClient();
            ServerSession.Secrets.Save(LoginFlow.VerifierKey, JamkkaebiApiClient.CreateVerifier());
            DeepLinkListener.LaunchUrlOverride = () => "";

            LoginScreen screen = Screen();
            yield return null;

            Assert.That(ServerSession.Secrets.Load(LoginFlow.VerifierKey), Is.Null);
            Assert.That(screen.Flow.State, Is.EqualTo(LoginState.Idle));
        }

        [UnityTest]
        public IEnumerator NewAccount_ChoosesANicknameBeforeEnteringTheShell()
        {
            SignedOutClient();
            _newUser = true;
            LoginScreen screen = Screen();
            yield return null;
            Assert.That(screen.NicknameVisible, Is.False, "로그인 전에는 닉네임 칸이 없다");

            yield return ArriveAtNickname(screen);

            Assert.That(screen.ProvidersEnabled, Is.False, "제공자 버튼은 내려간다");
            Assert.That(screen.NicknameText, Is.EqualTo("달토끼"), "서버가 붙여 준 이름이 먼저 들어 있다");
            Assert.That(screen.NicknameMessage, Is.EqualTo(LoginMessages.NicknamePrompt), "안내는 이름 정하기 팝업에 보인다");
            Assert.That(screen.Message, Is.Empty, "팝업 뒤의 안내 글은 비운다");
            Assert.That(_entered, Is.Zero, "이름을 정하기 전에는 들어가지 않는다");

            // 규칙에 걸리면 보내지 않고 사유를 보인다.
            int sent = _sent.Count;
            screen.NicknameText = "가";
            screen.PressConfirmNickname();
            yield return null;
            Assert.That(screen.NicknameMessage, Is.EqualTo(LoginMessages.ForNickname(NicknameFailure.TooShort, null)));
            Assert.That(_sent.Count, Is.EqualTo(sent));

            // 서버가 거절하면 서버가 적은 사유를 보이고, 고쳐서 다시 누를 수 있다.
            _nicknameRejection = "사용할 수 없는 단어가 들어 있습니다.";
            screen.NicknameText = "나쁜말";
            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.NicknameMessage == _nicknameRejection, "거절 사유");
            Assert.That(screen.ConfirmEnabled, Is.True);
            Assert.That(screen.NicknameText, Is.EqualTo("나쁜말"), "입력한 글은 그대로 둔다");
            Assert.That(_entered, Is.Zero);

            _nicknameRejection = null;
            screen.NicknameText = " 별토끼 ";
            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.Entering, "셸로 넘어가기");

            Assert.That(_lastNickname, Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(screen.Flow.State, Is.EqualTo(LoginState.Completed));
            Assert.That(screen.ConfirmEnabled, Is.False);
            Assert.That(_entered, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewAccount_KeepingTheGivenNameEntersWithoutARequest()
        {
            SignedOutClient();
            _newUser = true;
            LoginScreen screen = Screen();
            yield return null;
            yield return ArriveAtNickname(screen);
            int sent = _sent.Count;

            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.Entering, "셸로 넘어가기");

            Assert.That(_sent.Count, Is.EqualTo(sent));
            Assert.That(_entered, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewAccount_WhenTheServerGoesDownAtTheNicknameStep_StaysAndCanRetry()
        {
            SignedOutClient();
            _newUser = true;
            LoginScreen screen = Screen();
            yield return null;
            yield return ArriveAtNickname(screen);

            _unreachable = true;
            screen.NicknameText = "별토끼";
            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.NicknameMessage == LoginMessages.ForNickname(NicknameFailure.Unreachable, null), "연결 실패 안내");
            Assert.That(screen.NicknameVisible, Is.True);
            Assert.That(_entered, Is.Zero, "모의 모드로 들어가지 않는다");

            _unreachable = false;
            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.Entering, "셸로 넘어가기");
            Assert.That(_entered, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewAccount_WhenTheLoginIsLostAtTheNicknameStep_ReturnsToTheProviderButtons()
        {
            SignedOutClient();
            _newUser = true;
            LoginScreen screen = Screen();
            yield return null;
            yield return ArriveAtNickname(screen);

            _nicknameRevoked = true;
            screen.NicknameText = "별토끼";
            screen.PressConfirmNickname();
            yield return WaitFor(() => screen.Flow.State == LoginState.Failed, "로그인이 풀림");

            Assert.That(screen.Message, Is.EqualTo(LoginMessages.For(LoginFailure.SessionLost, null)));
            Assert.That(screen.NicknameVisible, Is.False);
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(_entered, Is.Zero);

            // 다시 가입 응답을 받으면 앞서 입력한 글이 아니라 그 계정에 붙은 이름이 들어 있다.
            _nicknameRevoked = false;
            _givenName = "새이름";
            DeepLinkListener.ResetStatics();
            screen.PressKakao();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");
            screen.Links.OnActivated("jamkkaebi://auth?code=handoff-2");
            yield return WaitFor(() => screen.NicknameVisible, "닉네임 단계");

            Assert.That(screen.NicknameText, Is.EqualTo("새이름"));
            Assert.That(screen.NicknameMessage, Is.EqualTo(LoginMessages.NicknamePrompt));
        }

        private IEnumerator ArriveAtNickname(LoginScreen screen)
        {
            screen.PressGoogle();
            yield return WaitFor(() => screen.Flow.State == LoginState.AwaitingReturn, "브라우저를 엶");
            screen.Links.OnActivated(ReturnLink);
            yield return WaitFor(() => screen.NicknameVisible, "닉네임 단계");
            Assert.That(screen.Flow.NewUser, Is.True);
        }

        [UnityTest]
        public IEnumerator AlreadySignedIn_EntersTheShellAtOnce()
        {
            ServerSession.Open(new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport));

            LoginScreen screen = Screen();
            yield return null;

            Assert.That(screen.Entering, Is.True);
            Assert.That(_entered, Is.EqualTo(1));
            Assert.That(screen.Flow, Is.Null);
            Assert.That(_sent, Is.Empty);
        }

        [UnityTest]
        public IEnumerator WithoutAServer_ExplainsAndDisablesTheButtons()
        {
            LoginScreen screen = Screen();
            yield return null;

            Assert.That(screen.Message, Is.EqualTo(LoginMessages.NoServer));
            Assert.That(screen.ProvidersEnabled, Is.False);
            screen.PressGoogle();
            yield return null;
            Assert.That(_sent, Is.Empty);
            Assert.That(_entered, Is.Zero);
        }

        [Test]
        public void LoadingScreen_ChoosesTheLoginSceneOnlyWhenAServerHasNoToken()
        {
            ServerSession.Open(new JamkkaebiApiClient("https://example.invalid", null, Transport));
            Assert.That(LoadingScreen.DecideNextScene(), Is.EqualTo(LoadingScreen.LoginScenePath));

            ServerSession.Open(new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport));
            Assert.That(LoadingScreen.DecideNextScene(), Is.EqualTo(LoadingScreen.ShellScenePath));
        }

        /// <summary>실제 로딩 씬을 띄워, 토큰 없는 서버 세션이면 셸이 아니라 실제 로그인 씬으로 넘어가는지 본다.</summary>
        [UnityTest]
        public IEnumerator LoadingScene_WithAServerButNoToken_HandsOverToTheLoginScene()
        {
            SignedOutClient();
            DeepLinkListener.LaunchUrlOverride = () => "";

            yield return SceneManager.LoadSceneAsync("Assets/Jamkkaebi/Scenes/Loading.unity", LoadSceneMode.Single);
            var loading = Object.FindFirstObjectByType<LoadingScreen>();
            Assert.That(loading, Is.Not.Null);
            yield return WaitFor(() => Object.FindFirstObjectByType<LoginScreen>() != null, "로그인 씬으로 넘어가기");
            yield return null;

            var screen = Object.FindFirstObjectByType<LoginScreen>();
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(LoadingScreen.LoginScenePath));
            Assert.That(Object.FindFirstObjectByType<LoadingScreen>(), Is.Null, "로딩 화면은 남지 않는다");
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null, "셸은 켜지지 않았다");
            Assert.That(screen.BackgroundLayerCount, Is.EqualTo(11), "홈과 같은 배경(흰 바탕과 1~10번)");
            Image logo = screen.transform.Find("Login Canvas/Safe Area/Design/Logo")?.GetComponent<Image>();
            Assert.That(logo, Is.Not.Null, "타이틀 로고가 보인다");
            Assert.That(logo.sprite, Is.Not.Null);
            Assert.That(screen.Message, Is.EqualTo(LoginMessages.Prompt));
            Assert.That(screen.ProvidersEnabled, Is.True);
            Assert.That(_sent, Is.Empty, "로그인 전에는 서버에 아무것도 보내지 않는다");
            Assert.That(_entered, Is.Zero);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        // 로그인 씬은 배치 모드에서 프레임 끝이 오지 않아 화면을 찍지 못한다. 캔버스를 잠깐 카메라에 붙여 렌더 텍스처로 직접 그려 남긴다.
        private static void RenderCanvas(Canvas canvas, string name)
        {
            var texture = new RenderTexture(1080, 2400, 24);
            var camera = new GameObject("Shot Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.targetTexture = texture;
            RenderMode mode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();

            RenderTexture.active = texture;
            var picture = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "Loading", "shots");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());

            canvas.renderMode = mode;
            canvas.worldCamera = null;
            Object.Destroy(picture);
            Object.Destroy(camera.gameObject);
            texture.Release();
            Object.Destroy(texture);
        }

        // 화면을 Logs/Loading/shots에 남긴다(눈으로 확인용). 프레임 끝을 기다리지 않고 Unity에 맡긴 뒤 몇 프레임만 기다린다.
        // 로그인 씬에서는 배치 모드에서 WaitForEndOfFrame이 돌아오지 않아 테스트가 멈췄다. 찍히지 않아도 테스트는 이어 간다.
        private static IEnumerator Shot(string name)
        {
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "Loading", "shots");
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            for (int i = 0; i < 5; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator LoadingScene_WithAKeptLoginAndNoServer_OffersRetry_AndARejectedTokenLeadsToLogin()
        {
            JamkkaebiApiClient client = SignedOutClient();
            DeepLinkListener.LaunchUrlOverride = () => "";
            ServerSession.Secrets.Save(ServerSession.RefreshTokenKey, client.BaseUrl + "\n" + Token(Account));
            _unreachable = true;

            yield return SceneManager.LoadSceneAsync("Assets/Jamkkaebi/Scenes/Loading.unity", LoadSceneMode.Single);
            var loading = Object.FindFirstObjectByType<LoadingScreen>();
            yield return WaitFor(() => loading.RetryVisible, "다시 시도 버튼");

            Assert.That(loading.Resumed, Is.EqualTo(SessionResume.Unreachable));
            Assert.That(loading.Message, Is.EqualTo(LoadingScreen.UnreachableMessage));
            Assert.That(loading.NextScenePath, Is.EqualTo(LoadingScreen.LoginScenePath), "아직 어느 씬도 읽지 않았다");
            Assert.That(loading.GetComponentInChildren<GraphicRaycaster>(), Is.Not.Null, "버튼을 누를 수 있어야 한다");
            // 다시 시도는 공용 버튼(그림·Pretendard 글자)으로 진행 막대 자리에 뜬다.
            Transform retry = FindDeep(loading.transform, LoadingScreen.RetryButtonName);
            Assert.That(retry.GetComponent<Image>().sprite, Is.Not.Null, "공용 버튼 그림을 쓴다");
            Assert.That(retry.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(LoadingScreen.RetryCaption));
            Assert.That(((RectTransform)retry).sizeDelta, Is.EqualTo(new Vector2(CommonPopup.ButtonWidth, CommonPopup.ButtonHeight)));
            yield return Shot("loading-retry");
            Assert.That(_sent, Is.EqualTo(new[] { "/api/auth/reissue" }), "스스로 다시 보내지 않는다");
            Assert.That(ServerSession.Secrets.Load(ServerSession.RefreshTokenKey), Is.Not.Null, "남긴 로그인은 그대로다");
            Assert.That(Object.FindFirstObjectByType<LoginScreen>(), Is.Null, "로그인 화면으로 넘기지 않는다");

            // 서버가 돌아왔는데 남긴 토큰은 만료됐다. 남긴 것을 지우고 로그인 화면으로 간다.
            _unreachable = false;
            _reissueRejected = true;
            loading.PressRetry();
            yield return WaitFor(() => Object.FindFirstObjectByType<LoginScreen>() != null, "로그인 씬으로 넘어가기");
            yield return null;

            Assert.That(_sent.Count, Is.EqualTo(2));
            Assert.That(ServerSession.Secrets.Load(ServerSession.RefreshTokenKey), Is.Null);
            Assert.That(Object.FindFirstObjectByType<LoginScreen>().ProvidersEnabled, Is.True);
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null, "셸은 켜지지 않았다");
        }

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            yield return null;
            if (_unreachable)
            {
                completed(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));
                yield break;
            }

            if (path == "/api/auth/reissue" && _reissueRejected)
            {
                completed(new ServerApiResult(false, "A005", "유효하지 않은 리프레시 토큰입니다.", null, 401));
                yield break;
            }

            if (path == "/api/auth/login/start")
            {
                completed(new ServerApiResult(true, "S000", "성공", new JObject { ["authorizeUrl"] = AuthorizeUrl }, 200));
                yield break;
            }

            if (path == "/api/auth/exchange")
            {
                completed(new ServerApiResult(true, "S000", "성공", new JObject
                {
                    ["accessToken"] = Token(Account),
                    ["refreshToken"] = Token(Account),
                    ["friendCode"] = Account,
                    ["nickname"] = _givenName,
                    ["newUser"] = _newUser
                }, 200));
                yield break;
            }

            if (path == "/api/users/me/nickname")
            {
                _lastNickname = (string)body["nickname"];
                if (_nicknameRevoked)
                {
                    completed(new ServerApiResult(false, "A003", "유효하지 않은 토큰입니다.", null, 401));
                    yield break;
                }

                if (_nicknameRejection != null)
                {
                    completed(ServerApiResult.Parse(new JObject
                    {
                        ["success"] = false,
                        ["code"] = "C001",
                        ["message"] = "잘못된 입력입니다.",
                        ["errors"] = new JArray { new JObject { ["field"] = "nickname", ["reason"] = _nicknameRejection } }
                    }.ToString(), 400));
                    yield break;
                }

                completed(new ServerApiResult(true, "NICKNAME_UPDATED", "닉네임을 변경했습니다.",
                    new JObject { ["friendCode"] = Account, ["nickname"] = _lastNickname }, 200));
                yield break;
            }

            completed(new ServerApiResult(false, "TEST_UNEXPECTED", "테스트가 기대하지 않은 요청입니다.", null, 500));
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
