using System;
using System.Collections;
using System.Text;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>서버의 ApiResponse·Bearer 인증·회전 토큰 계약. 토큰을 자산이나 PlayerPrefs에 저장하지 않습니다.</summary>
    public sealed class JamkkaebiApiClient
    {
        private string _accessToken;
        private string _refreshToken;
        // 토큰을 바꾸는 요청(재발급, 로그인 교환)이 지나는 관문. 한 번에 하나만 들어간다.
        private bool _gateBusy;
        // 응답까지 간 재발급의 수. 관문을 기다린 요청이 "기다리는 사이 재발급이 끝났는가"를 가리는 데 쓴다.
        private int _reissues;
        private ServerApiResult _refreshResult;
        // 로그인 세션의 번호. 재발급이 아닌 일로 토큰이 바뀌면(로그인 교환, 로그아웃, 밖에서 넣음) 올라간다.
        // 앞 세션에서 나간 요청을 새 세션의 토큰으로 다시 보내지 않는 데 쓴다.
        private int _session;
        private bool _renewing;
        private readonly Func<string, string, JObject, bool, Action<ServerApiResult>, IEnumerator> _transport;
        public string BaseUrl { get; }
        /// <summary>
        /// 요청을 실제로 내보내기 직전마다 불러 그 결과에 붙일 시각 표시를 받는다(ServerApiResult.Sent). 셸이 게임 시계의 것을 넣는다.
        /// 응답의 서버 시각이 언제 것인지 가리는 데 쓴다. 비워 두면 표시를 붙이지 않는다.
        /// </summary>
        public Func<Jamkkaebi.Scripts.Gameplay.Data.GameClock.RequestMark> MarkSend { get; set; }
        public bool Authenticated => !string.IsNullOrEmpty(_accessToken);
        /// <summary>
        /// 지금 가진 refresh 토큰. 없으면 null. 서버 세션이 기기의 안전한 보관소에 남기는 데만 쓴다. 기록하거나 다른 곳에 넘기지 않는다.
        /// </summary>
        internal string RefreshToken => string.IsNullOrEmpty(_refreshToken) ? null : _refreshToken;
        /// <summary>
        /// 지금 가진 토큰의 계정(토큰의 subject, 서버의 친구 코드). 토큰이 없거나 읽을 수 없으면 null.
        /// 서명을 검증한 값이 아니므로 기기 파일을 계정별로 가르는 데만 쓴다.
        /// </summary>
        public string AccountSubject => ServerAccount.SubjectOf(_accessToken) ?? ServerAccount.SubjectOf(_refreshToken);
        /// <summary>
        /// 메모리의 토큰이 실제로 바뀐 직후에 알린다(재발급, 로그인 교환, 로그아웃, A003·A004·A005로 지워짐).
        /// 토큰 값은 싣지 않는다. 요청 코루틴 안에서 불리므로 듣는 쪽은 예외를 던지지 않아야 한다.
        /// </summary>
        public event Action TokensChanged;
        /// <summary>
        /// 토큰을 바꾸는 요청(재발급, 로그인 교환)을 끝까지 돌려 줄 곳. 받은 코루틴을 맡았으면 true를 돌려준다.
        /// </summary>
        /// <remarks>
        /// 이런 요청을 부른 화면의 코루틴에서 돌리면, 응답 전에 화면이 꺼질 때 서버는 토큰을 돌렸는데 클라이언트는 옛 토큰을 들고 남는다.
        /// 서버 세션이 씬과 함께 내려가지 않는 곳을 넣는다. 비어 있거나 false를 돌려주면 부른 코루틴 안에서 돈다(테스트, 에디터의 편집 모드).
        /// </remarks>
        public Func<IEnumerator, bool> RunDetached { get; set; }
        /// <summary>HTTP 기본 주소를 검증하고 메모리 토큰으로 API 클라이언트를 초기화합니다.</summary>
        public JamkkaebiApiClient(string baseUrl, string accessToken = null, string refreshToken = null)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "https" && uri.Scheme != "http") || !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new ArgumentException("서버 기본 주소가 올바르지 않습니다.");
            BaseUrl = baseUrl.TrimEnd('/'); SetTokens(accessToken, refreshToken);
        }
        /// <summary>인증·갱신 경로를 보존하면서 검증용으로 한 번의 전송 경계만 교체합니다.</summary>
        internal JamkkaebiApiClient(string baseUrl, string accessToken,
            Func<string, string, JObject, bool, Action<ServerApiResult>, IEnumerator> transport)
            : this(baseUrl, accessToken)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }
        /// <summary>인증 토큰을 메모리에만 교체하며 null을 전달하면 해당 토큰을 제거합니다.</summary>
        public void SetTokens(string accessToken, string refreshToken)
        {
            bool changed = _accessToken != accessToken || _refreshToken != refreshToken;
            _accessToken = accessToken; _refreshToken = refreshToken;
            if (!changed) return;
            if (!_renewing) _session++;
            TokensChanged?.Invoke();
        }
        private static ServerApiResult SessionChanged() =>
            new ServerApiResult(false, "AUTH_SESSION_CHANGED", "로그인 정보가 바뀌었어요. 다시 시도해 주세요.");
        /// <summary>인증 HTTP 요청을 보내고 만료 시 공유 갱신을 거쳐 한 번 재요청한 결과를 전달합니다.</summary>
        public IEnumerator Send(string method, string path, JObject body, Action<ServerApiResult> completed, bool authenticated = true)
        {
            if (!path.StartsWith("/api/", StringComparison.Ordinal) || path.Contains("://")) throw new ArgumentException("API 경로가 올바르지 않습니다.");
            if (authenticated && !Authenticated)
            { completed(new ServerApiResult(false, "AUTH_REQUIRED", "로그인이 필요해요.")); yield break; }
            ServerApiResult result = null;
            // 이 요청이 들고 나간 access 토큰. 응답을 기다리는 사이 다른 요청이 토큰을 갱신했는지 가리는 데 쓴다.
            string sentWith = _accessToken;
            // 보낼 때의 로그인 세션과, 그때까지 끝난 재발급의 수.
            int session = _session, reissues = _reissues;
            yield return SendOnce(method, path, body, authenticated, value => result = value);
            if (authenticated && result.Code == "A004" && !string.IsNullOrEmpty(_refreshToken))
            {
                ServerApiResult failure = null;
                yield return Refresh(sentWith, session, reissues, value => failure = value);
                if (failure == null) yield return SendOnce(method, path, body, true, value => result = value);
                else result = failure;
            }
            // 응답을 기다리는 사이 로그인 세션이 바뀌었으면(로그아웃, 다른 계정으로 로그인) 이 응답은 앞 세션의 것이다.
            // 부른 쪽이 지금 계정의 것으로 쓰지 않게 내주지 않고, 앞 세션의 거절로 새 세션의 토큰을 지우지도 않는다.
            if (authenticated && _session != session) result = SessionChanged();
            else if (authenticated && (result.Code == "A003" || result.Code == "A004" || result.Code == "A005")) SetTokens(null, null);
            completed(result);
        }
        /// <summary>
        /// 가진 refresh 토큰으로 재발급을 한 번 한다(앱을 켤 때 로그인을 잇는 데 쓴다).
        /// 이미 진행 중인 재발급이 있으면 새로 보내지 않고 그것을 기다린다. 같은 refresh 토큰이 두 번 나가지 않는다.
        /// </summary>
        /// <param name="completed">성공이면 새 토큰이 메모리에 들어간 뒤다. 결과에 토큰은 싣지 않는다.</param>
        public IEnumerator Reissue(Action<ServerApiResult> completed)
        {
            if (string.IsNullOrEmpty(_refreshToken))
            { completed(new ServerApiResult(false, "AUTH_REQUIRED", "로그인이 필요해요.")); yield break; }
            ServerApiResult failure = null;
            yield return Refresh(_accessToken, _session, _reissues, value => failure = value);
            completed(failure ?? new ServerApiResult(true, "OK", null));
        }
        /// <summary>
        /// <paramref name="sentWith"/>(요청이 들고 나간 access 토큰)가 더는 못 쓰는 토큰일 때, 관문을 지나 새 토큰을 얻는다.
        /// </summary>
        /// <param name="session">요청을 보낼 때의 로그인 세션. 그사이 바뀌었으면 새 세션의 토큰을 내주지 않고 실패로 답한다.</param>
        /// <param name="reissues">
        /// 요청을 보낼 때까지 끝난 재발급의 수. 그 뒤에 재발급이 끝났는데 새 토큰이 없으면 그 재발급이 실패한 것이므로,
        /// 같은 refresh 토큰으로 다시 보내지 않고 그 실패를 돌려준다(응답만 잃은 재발급일 수 있고, 다시 보내면 서버가 탈취로 본다).
        /// 실패 뒤에 새로 보낸 요청은 다시 재발급을 해 볼 수 있다.
        /// </param>
        /// <param name="completed">새 access 토큰이 메모리에 있으면 null, 얻지 못했으면 그 실패.</param>
        private IEnumerator Refresh(string sentWith, int session, int reissues, Action<ServerApiResult> completed)
        {
            while (_gateBusy) yield return null;
            if (_session == session && !Renewed(sentWith) && _reissues == reissues)
                yield return EnterGate(ReissueIfStale(sentWith, session, reissues));
            if (_session != session) { completed(SessionChanged()); yield break; }
            if (Renewed(sentWith)) { completed(null); yield break; }
            // 성공 응답이 남아 있는데 토큰이 없는 경우에도 토큰이 든 그 응답을 요청의 결과로 내주지 않는다.
            completed(_refreshResult == null || _refreshResult.Success ? SessionChanged() : _refreshResult);
        }
        /// <summary>
        /// 관문 안에서 다시 확인하고 재발급한다. 관문을 기다리는 사이 다른 요청이 재발급을 끝냈거나(성공이든 실패든)
        /// 로그인 세션이 바뀌었으면 보내지 않는다.
        /// </summary>
        private IEnumerator ReissueIfStale(string sentWith, int session, int reissues)
        {
            if (_session != session || Renewed(sentWith) || _reissues != reissues) yield break;
            if (string.IsNullOrEmpty(_refreshToken))
            { _refreshResult = new ServerApiResult(false, "AUTH_REQUIRED", "로그인이 필요해요."); yield break; }
            yield return ReissueRoutine();
        }
        private bool Renewed(string sentWith) => !string.IsNullOrEmpty(_accessToken) && _accessToken != sentWith;
        /// <summary>재발급 요청 하나. 관문 안에서만 돈다.</summary>
        private IEnumerator ReissueRoutine()
        {
            string sent = _refreshToken;
            // 돌리던 곳이 멈춰도 기다리던 요청이 null이나 앞 재발급의 성공 응답을 쓰지 않는다.
            _refreshResult = new ServerApiResult(false, "AUTH_REFRESH_INTERRUPTED", "인증 갱신이 중단됐어요. 다시 로그인해 주세요.");
            ServerApiResult response = null;
            yield return SendOnce("POST", "/api/auth/reissue", new JObject { ["refreshToken"] = sent, ["deviceLabel"] = "Unity client" }, false, value => response = value);
            _reissues++;
            // 응답을 기다리는 사이 토큰이 바뀌었으면(로그아웃 등) 이 응답은 앞 토큰의 것이라 넣지 않는다.
            if (_refreshToken != sent) { _refreshResult = SessionChanged(); yield break; }
            // 재발급으로 바뀌는 토큰은 같은 로그인 세션의 것이다.
            _renewing = true;
            try
            {
                if (response.Success) _refreshResult = ApplyTokenResponse(response);
                else
                {
                    if (response.Code == "A005") SetTokens(null, null);
                    _refreshResult = response;
                }
            }
            finally { _renewing = false; }
        }
        /// <summary>
        /// 토큰을 바꾸는 요청을 관문에 넣는다. 앞의 것이 끝나기를 기다린 뒤 들어가고, 끝날 때까지 부른 쪽을 붙잡는다.
        /// 맡길 곳(<see cref="RunDetached"/>)이 있으면 기다리는 것부터 거기서 돌려, 부른 코루틴이 멈춰도 요청은 응답까지 간다.
        /// </summary>
        private IEnumerator EnterGate(IEnumerator work)
        {
            bool finished = false;
            IEnumerator queued = Queued(work, () => finished = true);
            if (RunDetached != null && RunDetached(queued)) { while (!finished) yield return null; }
            else yield return queued;
        }
        /// <summary>
        /// 관문이 비기를 기다렸다가 들어가 일을 끝까지 돌리고 관문을 연다.
        /// 안쪽 코루틴을 직접 펼쳐 돌려, 어디서 예외가 나도 관문이 닫힌 채 남지 않는다.
        /// </summary>
        private IEnumerator Queued(IEnumerator work, Action finished)
        {
            while (_gateBusy) yield return null;
            _gateBusy = true;
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(work);
            try
            {
                while (stack.Count > 0)
                {
                    IEnumerator top = stack.Peek();
                    if (!top.MoveNext()) stack.Pop();
                    else if (top.Current is IEnumerator inner) stack.Push(inner);
                    else yield return top.Current;
                }
            }
            finally
            {
                _gateBusy = false;
                finished();
            }
        }
        /// <summary>UnityWebRequest로 한 번 요청하고 네트워크 오류와 서버 응답 오류를 구분합니다.</summary>
        private IEnumerator SendOnce(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            // 인증 갱신을 기다린 뒤의 재전송도 여기를 다시 지나므로, 표시는 늘 이 응답을 낳은 전송의 것이다.
            Jamkkaebi.Scripts.Gameplay.Data.GameClock.RequestMark? sent = MarkSend?.Invoke();
            Action<ServerApiResult> deliver = completed;
            completed = value =>
            {
                if (value != null) value.Sent = sent;
                deliver(value);
            };
            if (_transport != null)
            {
                yield return _transport(method, path, body, authenticated, completed);
                yield break;
            }
            using (var request = new UnityWebRequest(BaseUrl + path, method))
            {
                request.downloadHandler = new DownloadHandlerBuffer(); request.timeout = 15;
                request.SetRequestHeader("Accept", "application/json");
                if (authenticated) request.SetRequestHeader("Authorization", "Bearer " + _accessToken);
                if (body != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Formatting.None)));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                var operation = request.SendWebRequest();
                while (!operation.isDone) yield return null;
                ServerApiResult result;
                if (request.result == UnityWebRequest.Result.ConnectionError)
                    result = new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요.", status: request.responseCode);
                else
                {
                    try { result = ServerApiResult.Parse(request.downloadHandler.text, request.responseCode); }
                    catch (Exception error) { result = new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요. (" + error.GetType().Name + ")", status: request.responseCode); }
                }
                completed(result);
            }
        }
        /// <summary>로그인 응답에 두 토큰이 모두 있을 때만 메모리 인증 상태를 교체합니다.</summary>
        public void ApplyTokens(JToken data)
        {
            string access = (string)data?["accessToken"], refresh = (string)data?["refreshToken"];
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) throw new FormatException("로그인 응답에 토큰이 없습니다.");
            SetTokens(access, refresh);
        }
        /// <summary>토큰 응답을 검증하고 형식 오류가 있으면 인증 상태를 제거한 실패 결과를 반환합니다.</summary>
        private ServerApiResult ApplyTokenResponse(ServerApiResult result)
        {
            try { ApplyTokens(result.Data); return result; }
            catch (FormatException) { SetTokens(null, null); return new ServerApiResult(false, "INVALID_RESPONSE", "로그인 응답을 읽을 수 없어요.", status: result.Status); }
        }
        /// <summary>로그인 handoff 검증에 사용할 암호학적 난수 verifier를 생성합니다.</summary>
        /// <remarks>
        /// 해시(<see cref="VerifierHash"/>)에 '+'가 들어가는 verifier는 버리고 다시 뽑습니다. 서버가 해시를 로그인 주소의 쿼리에 그대로 실어
        /// 되돌려 받을 때 '+'가 공백으로 바뀌어, 교환에서 해시가 맞지 않고(A008 "로그인 확인 시간이 지났어요") 로그인이 실패하기 때문입니다.
        /// 해시 44자에 '+'가 없을 확률은 절반쯤이라 보통 한두 번에 끝납니다. 서버가 쿼리를 인코딩하도록 고쳐지면 없어도 됩니다.
        /// </remarks>
        public static string CreateVerifier()
        {
            using (var random = RandomNumberGenerator.Create())
            {
                var bytes = new byte[32];
                while (true)
                {
                    random.GetBytes(bytes);
                    string verifier = Convert.ToBase64String(bytes);
                    if (VerifierHash(verifier).IndexOf('+') < 0) return verifier;
                }
            }
        }
        /// <summary>verifier의 SHA-256 해시(Base64). 로그인 시작 요청에 실어 보내고, 서버가 교환 때 verifier와 맞춰 봅니다.</summary>
        public static string VerifierHash(string verifier)
        {
            if (verifier == null) throw new ArgumentNullException(nameof(verifier));
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(verifier)));
        }
        /// <summary>지원 제공자와 verifier의 SHA-256 해시로 OAuth 시작 주소를 요청합니다.</summary>
        public IEnumerator StartLogin(string provider, string verifier, Action<ServerApiResult> completed)
        {
            if (provider != "GOOGLE" && provider != "KAKAO") throw new ArgumentException("지원하지 않는 로그인 제공자입니다.");
            return Send("POST", "/api/auth/login/start", new JObject { ["provider"] = provider, ["verifierHash"] = VerifierHash(verifier) },
                completed, false);
        }
        /// <summary>handoff와 verifier를 토큰으로 교환하고 성공한 토큰을 메모리에 반영합니다.</summary>
        /// <remarks>재발급과 같은 관문을 지난다. 진행 중인 재발급이 끝난 뒤에 나가고, 부른 코루틴이 멈춰도 응답의 토큰은 메모리에 들어간다.</remarks>
        public IEnumerator Exchange(string handoff, string verifier, Action<ServerApiResult> completed)
        {
            var result = new ServerApiResult(false, "AUTH_EXCHANGE_INTERRUPTED", "로그인이 중단됐어요. 다시 로그인해 주세요.");
            yield return EnterGate(ExchangeRoutine(handoff, verifier, value => result = value));
            completed(result);
        }
        private IEnumerator ExchangeRoutine(string handoff, string verifier, Action<ServerApiResult> completed)
        {
            ServerApiResult response = null;
            yield return SendOnce("POST", "/api/auth/exchange", new JObject { ["handoff"] = handoff, ["verifier"] = verifier, ["deviceLabel"] = "Unity client" }, false, value => response = value);
            if (response.Success && !SameAccount(response.Data))
            {
                // 화면이 꺼져 부른 쪽이 검사하지 못해도 다른 계정의 토큰이 들어가지 않게, 토큰을 넣기 전에 여기서 거른다.
                completed(new ServerApiResult(false, "AUTH_ACCOUNT_MISMATCH", "로그인 응답의 계정이 맞지 않아요. 다시 로그인해 주세요.", status: response.Status));
                yield break;
            }
            completed(response.Success ? ApplyTokenResponse(response) : response);
        }
        /// <summary>교환 응답의 친구 코드와 그 응답에 든 토큰의 계정이 같은지 본다. 어느 쪽이든 읽을 수 없으면 가리지 않는다.</summary>
        private static bool SameAccount(JToken data)
        {
            if (!(data is JObject response)) return true;
            string friendCode = response["friendCode"]?.Type == JTokenType.String ? (string)response["friendCode"] : null;
            string access = response["accessToken"]?.Type == JTokenType.String ? (string)response["accessToken"] : null;
            string refresh = response["refreshToken"]?.Type == JTokenType.String ? (string)response["refreshToken"] : null;
            if (string.IsNullOrEmpty(friendCode)) return true;
            foreach (string subject in new[] { ServerAccount.SubjectOf(access), ServerAccount.SubjectOf(refresh) })
                if (subject != null && !string.Equals(subject, friendCode, StringComparison.Ordinal)) return false;
            return true;
        }
        /// <summary>서버 로그아웃에 성공한 경우 클라이언트의 메모리 토큰을 제거합니다.</summary>
        public IEnumerator Logout(Action<ServerApiResult> completed) => Send("POST", "/api/auth/logout", null, result =>
        { if (result.Success) SetTokens(null, null); completed(result); });
        /// <summary>
        /// 이 기기에서 로그아웃한다. 서버에 로그아웃을 알리고, 그 응답이 성공이든 실패든 메모리의 토큰을 지운다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>서버에 닿지 못해도 기기는 로그아웃된다. 그때 서버의 refresh 토큰은 만료될 때까지 남는다.</item>
        /// <item>재발급·로그인 교환과 같은 관문을 지난다. 진행 중인 것이 끝난 뒤에 나가고, 맡길 곳(<see cref="RunDetached"/>)이 있으면
        /// 거기서 돌아 부른 화면이 꺼져도 토큰은 지워진다.</item>
        /// <item>관문을 기다리는 사이 다른 로그인으로 바뀌었으면(교환이 끝남) 보내지 않는다. 서버의 로그아웃은 그 계정의 refresh 토큰을
        /// 모두 폐기하므로, 보내면 방금 받은 새 토큰도 못 쓰게 된다. 응답을 기다리는 사이 바뀌었으면 그 토큰은 지우지 않는다.</item>
        /// </list>
        /// </remarks>
        /// <param name="completed">
        /// 서버의 답. 토큰이 없어 보내지 않았으면 <c>AUTH_REQUIRED</c>, 그사이 다른 로그인으로 바뀌었으면 <c>AUTH_SESSION_CHANGED</c>이고
        /// 이때는 토큰이 남아 있다. 그 밖에는 불릴 때 토큰이 지워진 뒤다.
        /// </param>
        public IEnumerator SignOut(Action<ServerApiResult> completed)
        {
            var result = new ServerApiResult(false, "AUTH_SIGN_OUT_INTERRUPTED", "로그아웃이 중단됐어요.");
            yield return EnterGate(SignOutRoutine(_session, value => result = value));
            completed(result);
        }
        /// <summary>로그아웃 요청 하나. 관문 안에서만 돈다.</summary>
        /// <param name="session">로그아웃을 부를 때의 로그인 세션.</param>
        private IEnumerator SignOutRoutine(int session, Action<ServerApiResult> completed)
        {
            if (_session != session) { completed(SessionChanged()); yield break; }
            var result = new ServerApiResult(false, "AUTH_REQUIRED", "로그인이 필요해요.");
            if (Authenticated)
            {
                yield return SendOnce("POST", "/api/auth/logout", null, true, value => result = value);
                // 관문 안이라 Send의 자동 재발급(관문을 기다린다)을 쓰지 않고 여기서 직접 재발급한다.
                if (result.Code == "A004" && _session == session && !string.IsNullOrEmpty(_refreshToken))
                {
                    yield return ReissueRoutine();
                    if (_session == session && _refreshResult != null && _refreshResult.Success && Authenticated)
                        yield return SendOnce("POST", "/api/auth/logout", null, true, value => result = value);
                    else if (_refreshResult != null && !_refreshResult.Success) result = _refreshResult;
                }
            }
            // 세션 번호가 그대로면 아직 이 로그인의 토큰이다. 달라졌으면 이미 지워졌거나 다른 로그인의 것이다.
            if (_session == session) SetTokens(null, null);
            else if (Authenticated) result = SessionChanged();
            completed(result);
        }
    }
}
