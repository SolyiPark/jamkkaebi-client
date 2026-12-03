using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 소셜 로그인 왕복의 상태 흐름. 화면이 없고, 요청은 API 클라이언트로, 브라우저 열기와 verifier 보관은 받은 것으로 한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>순서: <see cref="Begin"/>(시작 요청 → 브라우저) → 앱으로 돌아온 주소를 <see cref="HandleDeepLink"/>에 → 토큰 교환 → 끝.
    /// 새로 가입한 계정이면 끝나기 전에 닉네임 단계(<see cref="SubmitNickname"/>)를 거친다.</item>
    /// <item>스스로 되풀이하지 않는다. 실패하면 <see cref="LoginState.Failed"/>에 머물고, 다시 하려면 <see cref="Begin"/>을 다시 부른다.</item>
    /// <item>verifier는 브라우저에 가 있는 동안만 보관소에 둔다. 그사이 앱이 꺼졌다 켜져도 돌아온 인계 코드와 함께 교환을 이어 간다.
    /// 교환을 시작할 때 지우므로 한 번만 쓰인다.</item>
    /// <item>토큰, verifier, 인계 코드, 친구 코드를 기록하지 않는다.</item>
    /// <item>코루틴을 돌리는 것은 부르는 쪽이다. 교환 도중 그 코루틴이 멈추면 이 흐름의 상태는 교환 중에 머물지만,
    /// 클라이언트가 서버 세션에 있으면 응답의 토큰은 클라이언트에 들어간다.</item>
    /// </list>
    /// </remarks>
    public sealed class LoginFlow
    {
        /// <summary>보관소에서 verifier를 두는 열쇠.</summary>
        public const string VerifierKey = "login.verifier";

        private readonly JamkkaebiApiClient _api;
        private readonly ISecretStore _store;
        private readonly Action<string> _openBrowser;
        private string _verifier;
        // 시도가 바뀌면(다시 시작, 취소) 앞 시도의 늦은 응답을 버리는 데 쓴다.
        private int _attempt;
        // 같은 주소가 두 경로(켜질 때의 주소, 돌아왔다는 알림)로 두 번 올 수 있어 마지막으로 다룬 것을 기억한다.
        private string _handledLink;

        public LoginState State { get; private set; }

        /// <summary>실패한 사유. 실패 상태가 아니면 <see cref="LoginFailure.None"/>.</summary>
        public LoginFailure Failure { get; private set; }

        /// <summary>실패를 알린 응답의 안내 문장(사용자에게 그대로 보여도 되는 문장). 없으면 null.</summary>
        public string FailureMessage { get; private set; }

        /// <summary>이번 로그인으로 새로 가입했는지. 교환이 성공한 뒤에만 뜻이 있다.</summary>
        public bool NewUser { get; private set; }

        /// <summary>
        /// 로그인한 계정의 지금 닉네임(서버가 소셜 이름으로 붙였거나 기본값). 닉네임 단계의 입력 칸에 먼저 넣어 둔다. 없으면 null.
        /// </summary>
        public string Nickname { get; private set; }

        /// <summary>닉네임 요청이 진행 중인지.</summary>
        public bool NicknameBusy { get; private set; }

        /// <summary>닉네임을 정하지 못한 사유. 없으면 <see cref="Common.NicknameFailure.None"/>.</summary>
        public NicknameFailure NicknameFailure { get; private set; }

        /// <summary>서버가 닉네임을 거절하며 적은 사유(사용자에게 그대로 보여도 되는 문장). 없으면 null.</summary>
        public string NicknameFailureMessage { get; private set; }

        /// <summary><see cref="State"/>나 닉네임 단계의 진행(<see cref="NicknameBusy"/>, <see cref="NicknameFailure"/>)이 바뀌었다.</summary>
        public event Action StateChanged;

        /// <param name="api">공용 API 클라이언트.</param>
        /// <param name="store">verifier를 잠깐 둘 곳.</param>
        /// <param name="openBrowser">시스템 브라우저로 주소를 여는 함수. http(s) 주소만 넘긴다.</param>
        public LoginFlow(JamkkaebiApiClient api, ISecretStore store, Action<string> openBrowser)
        {
            _api = api ?? throw new ArgumentNullException(nameof(api));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _openBrowser = openBrowser ?? throw new ArgumentNullException(nameof(openBrowser));
        }

        /// <summary>
        /// 로그인을 시작한다. 서버에서 인증 주소를 받아 브라우저로 연다.
        /// 브라우저에서 돌아오기를 기다리는 중이나 실패한 뒤에 부르면 처음부터 다시 시작한다.
        /// 요청이 진행 중이거나 이미 로그인됐으면 아무것도 하지 않는다.
        /// </summary>
        /// <param name="provider"><c>GOOGLE</c> 또는 <c>KAKAO</c>.</param>
        /// <exception cref="ArgumentException">지원하지 않는 제공자.</exception>
        public IEnumerator Begin(string provider)
        {
            if (provider != "GOOGLE" && provider != "KAKAO") throw new ArgumentException("지원하지 않는 로그인 제공자입니다.", nameof(provider));
            return BeginRoutine(provider);
        }

        private IEnumerator BeginRoutine(string provider)
        {
            if (State != LoginState.Idle && State != LoginState.AwaitingReturn && State != LoginState.Failed) yield break;
            int attempt = ++_attempt;
            ForgetVerifier();
            _handledLink = null;
            NicknameBusy = false;
            NicknameFailure = NicknameFailure.None;
            NicknameFailureMessage = null;
            string verifier = JamkkaebiApiClient.CreateVerifier();
            Set(LoginState.Starting);

            ServerApiResult result = null;
            yield return _api.StartLogin(provider, verifier, value => result = value);
            if (attempt != _attempt) yield break;
            if (result == null || !result.Success)
            {
                Fail(FailureOf(result), result?.Message);
                yield break;
            }

            string url = result.Data is JObject data && data["authorizeUrl"]?.Type == JTokenType.String
                ? (string)data["authorizeUrl"]
                : null;
            // 서버가 준 주소라도 웹 주소가 아니면 열지 않는다.
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                Fail(LoginFailure.InvalidResponse, null);
                yield break;
            }

            RememberVerifier(verifier);
            Set(LoginState.AwaitingReturn);
            _openBrowser(url);
        }

        /// <summary>
        /// 앱을 깨운 주소를 받는다. 로그인에서 돌아온 주소면 인계 코드를 토큰으로 바꾼다. 다른 주소는 무시한다.
        /// </summary>
        /// <remarks>
        /// 대기 상태에서도 받는다(브라우저에 가 있는 동안 앱이 꺼졌다가 이 주소로 다시 켜진 경우). 그때는 보관소의 verifier를 쓴다.
        /// 요청이 진행 중이거나 이미 로그인됐으면 무시하고, 방금 다룬 것과 같은 주소도 무시한다.
        /// </remarks>
        /// <param name="url"><c>Application.deepLinkActivated</c>나 <c>Application.absoluteURL</c>의 값.</param>
        public IEnumerator HandleDeepLink(string url)
        {
            if (!AuthDeepLink.TryParse(url, out AuthDeepLink link)) yield break;
            if (State != LoginState.Idle && State != LoginState.AwaitingReturn && State != LoginState.Failed) yield break;
            if (string.Equals(url, _handledLink, StringComparison.Ordinal)) yield break;
            _handledLink = url;

            int attempt = ++_attempt;
            string verifier = _verifier ?? LoadVerifier();
            ForgetVerifier();
            if (link.IsError)
            {
                Fail(link.Error == AuthDeepLink.InvalidSessionError ? LoginFailure.SessionExpired : LoginFailure.ProviderFailed, null);
                yield break;
            }

            if (string.IsNullOrEmpty(verifier))
            {
                Fail(LoginFailure.PendingLost, null);
                yield break;
            }

            Set(LoginState.Exchanging);
            ServerApiResult result = null;
            yield return _api.Exchange(link.Code, verifier, value => result = value);
            if (attempt != _attempt) yield break;
            if (result == null || !result.Success)
            {
                Fail(FailureOf(result), result?.Message);
                yield break;
            }

            var data = result.Data as JObject;
            string friendCode = data?["friendCode"]?.Type == JTokenType.String ? (string)data["friendCode"] : null;
            NewUser = data?["newUser"]?.Type == JTokenType.Boolean && (bool)data["newUser"];
            string nickname = data?["nickname"]?.Type == JTokenType.String ? (string)data["nickname"] : null;
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : DisplayName.Clean(nickname);
            // 교환 응답에 실린 닉네임을 세션의 지금 계정에 넣는다(닉네임의 원본은 세션 하나다).
            if (ReferenceEquals(ServerSession.Api, _api) && friendCode != null) ServerSession.ApplyProfile(data);
            Set(NewUser ? LoginState.NicknameRequired : LoginState.Completed);
        }

        /// <summary>
        /// 새 가입자가 고른 닉네임을 서버에 보낸다. <see cref="LoginState.NicknameRequired"/>에서만 듣고, 앞 요청이 진행 중이면 무시한다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>규칙(<see cref="NicknameRule"/>)에 걸리면 보내지 않는다. 서버가 붙여 준 이름 그대로면 바꿀 것이 없어 보내지 않고 끝낸다.</item>
        /// <item>실패하면 같은 단계에 머물고 사유를 <see cref="NicknameFailure"/>에 둔다. 스스로 다시 보내지 않는다. 고쳐서 다시 부르면 된다.</item>
        /// <item>보내는 사이 토큰이 폐기됐으면(A003·A005) 로그인이 풀린 것이라 <see cref="LoginFailure.SessionLost"/>로 실패한다.</item>
        /// </list>
        /// </remarks>
        /// <param name="nickname">입력한 닉네임. 앞뒤 공백은 뗀다.</param>
        public IEnumerator SubmitNickname(string nickname)
        {
            if (State != LoginState.NicknameRequired || NicknameBusy) yield break;
            NicknameFailure problem = NicknameRule.Check(nickname, out string normalized);
            if (problem != NicknameFailure.None)
            {
                SetNickname(false, problem, null);
                yield break;
            }

            if (string.Equals(normalized, Nickname, StringComparison.Ordinal))
            {
                SetNickname(false, NicknameFailure.None, null);
                Set(LoginState.Completed);
                yield break;
            }

            int attempt = _attempt;
            SetNickname(true, NicknameFailure.None, null);
            ServerApiResult result = null;
            yield return _api.Send("PATCH", "/api/users/me/nickname", new JObject { ["nickname"] = normalized }, value => result = value);
            if (attempt != _attempt || State != LoginState.NicknameRequired) yield break;

            if (result != null && result.Success)
            {
                if (ReferenceEquals(ServerSession.Api, _api)) ServerSession.ApplyProfile(result.Data);
                NicknameBusy = false;
                Set(LoginState.Completed);
                yield break;
            }

            if (!_api.Authenticated)
            {
                NicknameBusy = false;
                _attempt++;
                Fail(LoginFailure.SessionLost, null);
                yield break;
            }

            if (result == null || result.Code == "NETWORK_ERROR" || result.Status >= 500)
                SetNickname(false, NicknameFailure.Unreachable, null);
            else
                SetNickname(false, NicknameFailure.Rejected, result.FieldReason("nickname") ?? result.Message);
        }

        private void SetNickname(bool busy, NicknameFailure failure, string message)
        {
            NicknameBusy = busy;
            NicknameFailure = failure;
            NicknameFailureMessage = string.IsNullOrWhiteSpace(message) ? null : message;
            StateChanged?.Invoke();
        }

        /// <summary>
        /// 진행 중인 로그인을 버리고 대기로 돌아간다. 보관소의 verifier도 지운다.
        /// 앱이 인계 코드 없이 켜졌을 때 앞 실행이 남긴 verifier를 치우는 데도 쓴다.
        /// </summary>
        /// <returns>
        /// 돌아갔으면 true. 토큰 교환 중이거나 이미 로그인됐으면 false이고 그대로 둔다(교환 응답의 토큰이 메모리에 들어가는 것을 여기서 막을 수 없다).
        /// </returns>
        public bool Reset()
        {
            if (State == LoginState.Exchanging || State == LoginState.NicknameRequired || State == LoginState.Completed) return false;
            _attempt++;
            ForgetVerifier();
            _handledLink = null;
            Set(LoginState.Idle);
            return true;
        }

        private static LoginFailure FailureOf(ServerApiResult result)
        {
            if (result == null) return LoginFailure.Unreachable;
            // 서버가 꺼져 있으면 연결 실패, 다시 뜨는 중이면 응답 봉투 없는 502다.
            if (result.Code == "NETWORK_ERROR" || result.Status >= 500) return LoginFailure.Unreachable;
            if (result.Code == "A008") return LoginFailure.HandoffRejected;
            if (result.Code == "AUTH_ACCOUNT_MISMATCH") return LoginFailure.AccountMismatch;
            if (result.Code == "INVALID_RESPONSE") return LoginFailure.InvalidResponse;
            return LoginFailure.Rejected;
        }

        private void RememberVerifier(string verifier)
        {
            _verifier = verifier;
            try { _store.Save(VerifierKey, verifier); }
            catch (Exception error)
            {
                // 보관하지 못해도 메모리의 값으로 이번 왕복은 된다. 그사이 앱이 꺼지면 처음부터 다시 한다.
                Debug.LogWarning("[Login] 로그인 도중의 값을 보관하지 못했습니다. (" + error.GetType().Name + ")");
            }
        }

        private string LoadVerifier()
        {
            try { return _store.Load(VerifierKey); }
            catch (Exception error)
            {
                Debug.LogWarning("[Login] 보관한 값을 읽지 못했습니다. (" + error.GetType().Name + ")");
                return null;
            }
        }

        private void ForgetVerifier()
        {
            _verifier = null;
            try { _store.Delete(VerifierKey); }
            catch (Exception error)
            {
                Debug.LogWarning("[Login] 보관한 값을 지우지 못했습니다. (" + error.GetType().Name + ")");
            }
        }

        private void Fail(LoginFailure failure, string message)
        {
            Failure = failure;
            FailureMessage = string.IsNullOrWhiteSpace(message) ? null : message;
            Set(LoginState.Failed);
        }

        private void Set(LoginState state)
        {
            if (state != LoginState.Failed)
            {
                Failure = LoginFailure.None;
                FailureMessage = null;
            }

            if (State == state && state != LoginState.Failed) return;
            State = state;
            StateChanged?.Invoke();
        }
    }
}
