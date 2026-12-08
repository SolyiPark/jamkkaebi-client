using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 프로세스가 켜져 있는 동안의 서버 세션. 공용 API 클라이언트 하나와 지금 계정을 들고 있고 씬에 속하지 않는다.
    /// 시작 씬을 다시 불러와도 토큰과 계정이 남는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>클라이언트는 하나다. 셸은 여기 것이 있으면 그것을 쓰고, 없을 때만 만들어 넣는다(회전하는 refresh 토큰을 둘이 나눠 쓰지 않는다).</item>
    /// <item>
    /// access 토큰은 클라이언트의 메모리에만 있다. refresh 토큰만 <see cref="Secrets"/>에 남겨 앱을 다시 켰을 때 잇는다(<see cref="Resume"/>).
    /// 토큰이 바뀔 때마다 남긴 것을 맞추고, 로그아웃이나 폐기로 토큰이 없어지면 지운다. 평문으로 기기에 쓰지 않고, 토큰과 친구 코드를 기록하지 않는다.
    /// </item>
    /// <item>모의 모드에는 클라이언트도 계정도 없다.</item>
    /// <item>토큰을 바꾸는 요청(재발급, 로그인 교환)은 화면의 코루틴이 아니라 씬과 함께 내려가지 않는 세션의 것에서 돈다.
    /// 요청을 부른 탭이 꺼지거나 씬이 내려가도 응답의 새 토큰이 클라이언트에 들어간다.</item>
    /// <item>정적 값이라 에디터에서 도메인을 다시 올리지 않고 Play에 들어가도 앞 실행의 것이 남지 않게 Play 진입 때 비운다.</item>
    /// </list>
    /// </remarks>
    public static class ServerSession
    {
        /// <summary>공용 서버 API 클라이언트. 모의 모드이거나 아직 넣지 않았으면 null.</summary>
        public static JamkkaebiApiClient Api { get; private set; }

        /// <summary>
        /// 지금 계정. 토큰이 없거나 토큰에서 계정을 읽지 못했고 프로필도 받지 못했으면 null.
        /// 닉네임의 원본은 이것 하나다.
        /// </summary>
        public static AccountIdentity Account { get; private set; }

        /// <summary>보관소에서 refresh 토큰을 두는 열쇠. 값에는 그 토큰을 준 서버의 주소가 함께 들어 있다.</summary>
        public const string RefreshTokenKey = "session.refresh";

        /// <summary>
        /// 로그인 도중의 값(verifier)과 refresh 토큰을 두는 곳. 씬이 바뀌어도 같은 것을 쓴다.
        /// Android 기기에서는 Keystore로 감싸(<see cref="AndroidKeystoreSecretStore"/>), iOS 기기에서는 Keychain에(<see cref="IosKeychainSecretStore"/>) 남기고,
        /// 에디터와 그 밖의 플랫폼에서는 메모리에만 둔다.
        /// </summary>
        /// <remarks>기기용 구현은 Play에 들어갈 때(<c>ResetOnPlay</c>) 넣는다. 그 전의 값은 메모리 구현이다.</remarks>
        public static ISecretStore Secrets { get; set; } = new MemorySecretStore();

        /// <summary>지금 계정이 바뀌었다(다른 계정, 닉네임·프로필 그림·연속 기록·정성 잔액, 로그아웃).</summary>
        public static event Action AccountChanged;

        /// <summary>
        /// 세션이 들고 있는 프로필이 묵었다(<see cref="MarkProfileStale"/>). 코루틴을 가진 쪽(셸)이 듣고 프로필을 다시 조회한다.
        /// </summary>
        public static event Action ProfileStale;

        private static ServerSessionRunner _runner;
        // 다른 응답(정화 정산)이 연속 기록을 알린 횟수. 프로필 조회가 나가 있는 사이 바뀌었으면 그 조회의 연속 기록은 묵은 것이다.
        private static int _streakObserved;
        // 프로필 조회를 내보낸 순서와, 세션에 넣은 응답 가운데 가장 나중에 내보낸 조회의 순서. 먼저 내보낸 조회의 응답이 늦게 와도 넣지 않는다.
        private static int _profileRequests;
        private static int _profileApplied;
        // 내보내고 아직 답을 받지 못한 프로필 조회의 수. 조회를 돌리던 쪽이 답을 받기 전에 사라지면(셸을 다시 부름) 줄지 않고 남는다.
        // 그때는 바꾸는 요청마다 조회를 한 번 더 하게 될 뿐이다.
        private static int _profileInFlight;

        /// <summary>
        /// 내 프로필을 바꾼 횟수(<see cref="ChangeProfile"/>). 다른 응답에 실려 온 닉네임을 세션에 알리는 쪽(<see cref="ObserveNickname"/>)이
        /// 요청을 보낼 때의 값을 기억했다가 함께 준다. 그사이 바뀌었으면 그 응답의 닉네임은 바꾸기 전의 것일 수 있다.
        /// </summary>
        public static int ProfileRevision { get; private set; }
        private static bool _quitting;

        /// <summary>
        /// 세션의 클라이언트를 정한다. 앞의 클라이언트는 내려놓고, 새 클라이언트의 토큰에서 계정을 읽는다.
        /// </summary>
        /// <param name="api">공용 클라이언트. null이면 세션을 비운다(<see cref="Close"/>).</param>
        public static void Open(JamkkaebiApiClient api)
        {
            if (ReferenceEquals(Api, api)) return;
            if (Api != null)
            {
                Api.TokensChanged -= OnTokensChanged;
                Api.RunDetached = null;
            }
            Api = api;
            if (Api != null)
            {
                Api.TokensChanged += OnTokensChanged;
                Api.RunDetached = RunDetached;
            }
            string subject = Api?.AccountSubject;
            SetAccount(subject == null ? null : new AccountIdentity(subject));
        }

        /// <summary>세션을 비운다. 클라이언트의 토큰은 건드리지 않는다.</summary>
        public static void Close() => Open(null);

        /// <summary>
        /// <c>GET /api/users/me</c>로 지금 계정의 닉네임과 프로필 그림, 연속 기록을 받아 세션에 넣는다. 실패하면 세션을 그대로 두고 다시 보내지 않는다.
        /// </summary>
        /// <remarks>
        /// 조회가 겹쳐 나가 있을 수 있다(셸이 뜰 때의 조회와 날짜가 바뀔 때의 조회). 나중에 내보낸 조회의 응답을 이미 넣었으면
        /// 먼저 내보낸 조회의 응답은 묵은 것이라 넣지 않는다.
        /// </remarks>
        /// <param name="completed">응답. 클라이언트가 없으면 부르지 않는다.</param>
        public static IEnumerator LoadProfile(Action<ServerApiResult> completed = null)
        {
            JamkkaebiApiClient api = Api;
            if (api == null) yield break;
            ServerApiResult result = null;
            int observed = _streakObserved;
            int request = ++_profileRequests;
            _profileInFlight++;
            yield return api.Send("GET", "/api/users/me", null, value => result = value);
            _profileInFlight--;
            // 기다리는 사이 세션의 클라이언트가 바뀌었으면 이 응답은 앞 세션의 것이다.
            if (!ReferenceEquals(api, Api)) yield break;
            // 기다리는 사이 정산 응답이 연속 기록을 알렸으면, 이 조회는 그 정산 전에 읽은 값일 수 있다. 연속 기록만 지금 것을 둔다.
            if (result != null && result.Success && request > _profileApplied
                && ApplyProfile(result.Data, keepStreak: observed != _streakObserved))
                _profileApplied = request;
            completed?.Invoke(result);
        }

        /// <summary>
        /// 내 프로필을 바꾸는 요청(닉네임 <c>PATCH /api/users/me/nickname</c>, 프로필 도깨비 <c>PATCH /api/users/me/avatar</c>)을
        /// 한 번 보내고, 성공하면 응답의 프로필을 지금 계정에 넣는다. 실패하면 세션을 그대로 두고 다시 보내지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>성공한 응답을 넣으면 그때까지 내보낸 프로필 조회의 응답은 바꾸기 전의 값일 수 있어 넣지 않는다.</item>
        /// <item>요청이 나가 있는 사이 프로필 조회가 나갔거나 아직 답을 받지 못한 조회가 있으면, 그 조회가 더 새 값(정성)을 읽었을 수 있다.
        /// 이 응답을 넣은 뒤 <see cref="ProfileStale"/>로 한 번 더 조회하게 한다.</item>
        /// <item>기다리는 사이 세션의 클라이언트가 바뀌었거나 응답의 계정이 토큰의 계정과 다르면 넣지 않는다.</item>
        /// </list>
        /// </remarks>
        /// <param name="path">요청 경로.</param>
        /// <param name="body">요청 본문.</param>
        /// <param name="completed">응답과, 그 프로필을 세션에 넣었는지. 클라이언트가 없으면 응답은 null이다.</param>
        /// <exception cref="ArgumentNullException">completed가 null인 경우.</exception>
        public static IEnumerator ChangeProfile(string path, JObject body, Action<ServerApiResult, bool> completed)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            JamkkaebiApiClient api = Api;
            if (api == null)
            {
                completed(null, false);
                yield break;
            }

            ServerApiResult result = null;
            int observed = _streakObserved;
            int issued = _profileRequests;
            // 먼저 나간 조회가 바꾸는 요청을 기다리는 사이에 끝나도 겹친 것이다.
            bool queryWasOut = _profileInFlight > 0;
            yield return api.Send("PATCH", path, body, value => result = value);
            bool applied = false;
            if (ReferenceEquals(api, Api) && result != null && result.Success)
            {
                bool queryOverlapped = queryWasOut || _profileRequests != issued || _profileInFlight > 0;
                applied = ApplyProfile(result.Data, keepStreak: observed != _streakObserved);
                if (applied)
                {
                    ProfileRevision++;
                    _profileApplied = _profileRequests;
                    if (queryOverlapped) ProfileStale?.Invoke();
                }
            }
            completed(result, applied);
        }

        /// <summary>
        /// 프로필 응답(<c>friendCode</c>, <c>nickname</c>, <c>spiritId</c>, <c>successStreak</c>, <c>jeongseong</c>)을 지금 계정에 넣는다.
        /// </summary>
        /// <remarks>
        /// <c>jeongseong</c>이 없거나 0 이상의 정수가 아니면(그 값을 주기 전의 서버) 잔액을 모르는 것으로 둔다.
        /// <c>spiritId</c>는 고르지 않았으면 null이거나 키가 없다. 둘 다 "기본 그림"으로 읽는다.
        /// <c>successStreak</c>가 없으면(그 값을 주기 전의 서버) 연속 기록을 모르는 것으로 둔다.
        /// 응답의 친구 코드가 토큰의 계정과 다르면 다른 계정의 프로필이므로 넣지 않고 경고를 남긴다.
        /// </remarks>
        /// <returns>넣었으면 true. 응답을 읽지 못했거나 토큰의 계정과 달라 넣지 않았으면 false.</returns>
        public static bool ApplyProfile(JToken data) => ApplyProfile(data, false);

        private static bool ApplyProfile(JToken data, bool keepStreak)
        {
            // 응답을 기다리는 사이 토큰이 지워졌으면(로그아웃, A003·A005) 비운 계정을 다시 채우지 않는다.
            if (Api == null || !Api.Authenticated) return false;
            string friendCode = Text(data, "friendCode");
            if (string.IsNullOrWhiteSpace(friendCode))
            {
                Debug.LogWarning("[Server] 프로필 응답에 친구 코드가 없어 반영하지 않습니다.");
                return false;
            }

            string subject = Api.AccountSubject;
            if (subject != null && !string.Equals(subject, friendCode, StringComparison.Ordinal))
            {
                Debug.LogWarning("[Server] 프로필 응답의 계정이 토큰의 계정과 달라 반영하지 않습니다.");
                return false;
            }

            string nickname = Text(data, "nickname");
            SuccessStreak streak = keepStreak && Account != null && string.Equals(Account.FriendCode, friendCode, StringComparison.Ordinal)
                ? Account.SuccessStreak
                : SuccessStreak.Read(data);
            SetAccount(new AccountIdentity(friendCode,
                string.IsNullOrWhiteSpace(nickname) ? null : DisplayName.Clean(nickname), SpiritIdOf(data), streak, JeongseongOf(data)));
            return true;
        }

        /// <summary>
        /// 정성이 바뀌는 응답(정화 정산, 상자 열기, 방문 보상)을 받았다고 알린다. 잔액은 프로필 응답에서만 오므로,
        /// 받은 양을 더해 맞추지 않고 <see cref="ProfileStale"/>로 다시 조회하게 한다.
        /// </summary>
        /// <param name="source">그 응답을 받은 클라이언트. 세션의 클라이언트가 아니거나 로그인이 풀렸으면 알리지 않는다.</param>
        /// <returns>알렸으면 true.</returns>
        public static bool MarkProfileStale(JamkkaebiApiClient source)
        {
            if (source == null || !ReferenceEquals(source, Api) || !Api.Authenticated) return false;
            ProfileStale?.Invoke();
            return true;
        }

        /// <summary>
        /// 다른 응답(정화 정산)에 실려 온 연속 기록을 세션에 알린다. 성공한 판을 정산한 직후 프로필 바가 바로 바뀌게 한다.
        /// </summary>
        /// <param name="source">그 응답을 받은 클라이언트. 세션의 클라이언트가 아니면 세션을 건드리지 않는다.</param>
        /// <param name="friendCode">
        /// 그 응답의 요청을 보낼 때의 지금 계정(친구 코드). 지금 계정과 다르면 요청을 보낸 뒤 계정이 바뀐 것이라 세션을 건드리지 않는다.
        /// </param>
        /// <param name="streak">응답의 연속 기록. 없으면 null이고 세션의 기록을 지우지 않는다.</param>
        /// <returns>세션에 넣었으면(값이 같아 그대로 둔 경우 포함) true.</returns>
        public static bool ObserveSuccessStreak(JamkkaebiApiClient source, string friendCode, SuccessStreak streak)
        {
            if (streak == null || source == null || !ReferenceEquals(source, Api)) return false;
            if (Account == null || !string.Equals(Account.FriendCode, friendCode, StringComparison.Ordinal)) return false;
            _streakObserved++;
            if (!streak.Equals(Account.SuccessStreak))
                SetAccount(new AccountIdentity(Account.FriendCode, Account.Nickname, Account.SpiritId, streak, Account.Jeongseong));
            return true;
        }

        /// <summary>
        /// 다른 응답(전시관)에 실려 온 내 닉네임을 세션에 알리고, 부른 쪽이 쓸 닉네임을 돌려준다.
        /// 닉네임을 쓰는 곳이 모두 세션의 값 하나를 보게 하려는 것이다.
        /// </summary>
        /// <param name="source">그 응답을 받은 클라이언트. 세션의 클라이언트가 아니면 세션을 건드리지 않는다.</param>
        /// <param name="friendCode">
        /// 그 응답의 요청을 보낼 때의 지금 계정(친구 코드). 지금 계정과 다르면 요청을 보낸 뒤 계정이 바뀐 것이라 세션을 건드리지 않는다.
        /// </param>
        /// <param name="nickname">응답의 닉네임(이미 다듬은 값). 없으면 null이고 세션의 닉네임을 지우지 않는다.</param>
        /// <param name="revision">
        /// 그 응답의 요청을 보낼 때의 <see cref="ProfileRevision"/>. 지금 값과 다르면 요청을 보낸 뒤 닉네임을 바꿨을 수 있어 세션을 건드리지 않는다.
        /// null이면 견주지 않는다.
        /// </param>
        /// <returns>
        /// 세션의 클라이언트가 받은 응답이면 세션의 지금 닉네임(계정이 없으면 null). 앞 계정의 응답이어도 그 닉네임을 돌려주지 않는다.
        /// 세션의 클라이언트가 아니면 받은 값 그대로.
        /// </returns>
        public static string ObserveNickname(JamkkaebiApiClient source, string friendCode, string nickname, int? revision = null)
        {
            if (source == null || !ReferenceEquals(source, Api)) return nickname;
            if (Account == null || !string.Equals(Account.FriendCode, friendCode, StringComparison.Ordinal)) return Account?.Nickname;
            if (revision.HasValue && revision.Value != ProfileRevision) return Account.Nickname;
            if (!string.IsNullOrWhiteSpace(nickname) && !string.Equals(Account.Nickname, nickname, StringComparison.Ordinal))
                SetAccount(new AccountIdentity(Account.FriendCode, nickname, Account.SpiritId, Account.SuccessStreak, Account.Jeongseong));
            return Account.Nickname;
        }

        /// <summary>
        /// 클라이언트의 토큰이 바뀌었다(재발급·교환·로그아웃·A003/A005). 계정이 달라졌을 때만 지금 계정을 갈아 끼운다.
        /// 같은 계정의 재발급이면 닉네임과 프로필 그림, 연속 기록을 그대로 둔다. 기기에 남긴 refresh 토큰도 이때 맞춘다.
        /// </summary>
        private static void OnTokensChanged()
        {
            if (Api == null) return;
            KeepRefreshToken();
            if (!Api.Authenticated)
            {
                SetAccount(null);
                return;
            }

            string subject = Api.AccountSubject;
            // 계정을 읽을 수 없는 토큰이면 프로필 응답으로 알게 된 계정을 그대로 둔다.
            if (subject == null || (Account != null && string.Equals(Account.FriendCode, subject, StringComparison.Ordinal))) return;
            SetAccount(new AccountIdentity(subject));
        }

        /// <summary>
        /// 앱을 켤 때 기기에 남긴 refresh 토큰으로 재발급을 한 번 해 로그인을 잇는다. 스스로 되풀이하지 않는다.
        /// </summary>
        /// <remarks>
        /// <list type="bullet">
        /// <item>서버가 받아 주지 않으면(만료, 폐기, 그 밖의 거절) 남긴 것을 지우고 <see cref="SessionResume.NeedsLogin"/>이다.</item>
        /// <item>서버에 닿지 못하면 남긴 것을 그대로 두고 <see cref="SessionResume.Unreachable"/>이다. 다시 부르면 다시 해 본다.
        /// 모의 모드로 떨어뜨리지 않는다.</item>
        /// <item>재발급은 클라이언트의 관문을 지나므로 다른 재발급과 겹쳐 같은 토큰이 두 번 나가지 않는다.</item>
        /// </list>
        /// </remarks>
        /// <param name="completed">결과. 성공이면 새 토큰이 클라이언트에 들어가고 기기에 남긴 것도 새 것으로 바뀐 뒤다.</param>
        public static IEnumerator Resume(Action<SessionResume> completed)
        {
            JamkkaebiApiClient api = Api;
            if (api == null || api.Authenticated)
            {
                completed(SessionResume.NotNeeded);
                yield break;
            }

            if (api.RefreshToken == null)
            {
                string stored = LoadRefreshToken(api.BaseUrl);
                if (stored == null)
                {
                    completed(SessionResume.NeedsLogin);
                    yield break;
                }
                api.SetTokens(null, stored);
            }

            ServerApiResult result = null;
            yield return api.Reissue(value => result = value);
            // 기다리는 사이 세션의 클라이언트가 바뀌었으면 지금 클라이언트의 상태로 답한다.
            if (!ReferenceEquals(api, Api))
            {
                completed(Api != null && Api.Authenticated ? SessionResume.SignedIn : SessionResume.NeedsLogin);
                yield break;
            }

            if (api.Authenticated)
            {
                completed(SessionResume.SignedIn);
                yield break;
            }

            // 서버가 꺼져 있거나 다시 뜨는 중(응답 봉투 없는 5xx), 재발급이 도중에 멈춘 경우다. 남긴 것은 아직 쓸 수 있을지 모른다.
            if (result == null || result.Code == "NETWORK_ERROR" || result.Status >= 500 || result.Code == "AUTH_REFRESH_INTERRUPTED")
            {
                completed(SessionResume.Unreachable);
                yield break;
            }

            // 서버가 거절했다. 같은 토큰으로 다시 물어도 같으므로 버린다.
            api.SetTokens(null, null);
            DeleteRefreshToken();
            completed(SessionResume.NeedsLogin);
        }

        /// <summary>
        /// 클라이언트의 refresh 토큰을 기기의 보관소에 맞춘다. 있으면 그 서버의 주소와 함께 남기고, 없으면(로그아웃, A003·A005) 지운다.
        /// access 토큰은 남기지 않는다. 남기지 못해도 이번 실행은 그대로 가고, 다음에 켤 때 다시 로그인하게 된다.
        /// </summary>
        private static void KeepRefreshToken()
        {
            string token = Api.RefreshToken;
            if (token == null)
            {
                DeleteRefreshToken();
                return;
            }

            try { Secrets.Save(RefreshTokenKey, Api.BaseUrl + "\n" + token); }
            catch (Exception error)
            {
                Debug.LogWarning("[Server] 로그인 정보를 기기에 남기지 못했습니다. (" + error.GetType().Name + ")");
            }
        }

        /// <summary>기기에 남긴 refresh 토큰. 없거나 다른 서버의 것이면 null이고, 다른 서버의 것은 지운다(다른 서버에 보내지 않는다).</summary>
        private static string LoadRefreshToken(string baseUrl)
        {
            string stored;
            try { stored = Secrets.Load(RefreshTokenKey); }
            catch (Exception error)
            {
                Debug.LogWarning("[Server] 기기에 남긴 로그인 정보를 읽지 못했습니다. (" + error.GetType().Name + ")");
                return null;
            }

            if (string.IsNullOrEmpty(stored)) return null;
            int split = stored.IndexOf('\n');
            if (split <= 0 || split == stored.Length - 1 || !string.Equals(stored.Substring(0, split), baseUrl, StringComparison.Ordinal))
            {
                DeleteRefreshToken();
                return null;
            }
            return stored.Substring(split + 1);
        }

        private static void DeleteRefreshToken()
        {
            try { Secrets.Delete(RefreshTokenKey); }
            catch (Exception error)
            {
                Debug.LogWarning("[Server] 기기에 남긴 로그인 정보를 지우지 못했습니다. (" + error.GetType().Name + ")");
            }
        }

        /// <summary>
        /// 실행 환경에 맞는 보관소. Android 기기에서는 Keystore로 감싸, iOS 기기에서는 Keychain에 남기고,
        /// 그 밖에는(에디터 포함) 메모리에만 둔다.
        /// </summary>
        private static ISecretStore CreateSecrets()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.Android: return new AndroidKeystoreSecretStore();
                case RuntimePlatform.IPhonePlayer: return new IosKeychainSecretStore();
                default: return new MemorySecretStore();
            }
        }

        /// <summary>
        /// 클라이언트가 맡긴 코루틴(재발급, 로그인 교환)을 씬과 함께 내려가지 않는 곳에서 돌린다.
        /// </summary>
        /// <returns>맡았으면 true. Play 중이 아니거나 앱이 끝나는 중이면 false이고 부른 쪽의 코루틴에서 돈다.</returns>
        private static bool RunDetached(IEnumerator routine)
        {
            if (!Application.isPlaying || _quitting) return false;
            if (_runner == null)
            {
                var host = new GameObject("ServerSession");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _runner = host.AddComponent<ServerSessionRunner>();
            }
            _runner.StartCoroutine(routine);
            return true;
        }

        private static void SetAccount(AccountIdentity account)
        {
            if (ReferenceEquals(Account, account)) return;
            Account = account;
            AccountChanged?.Invoke();
        }

        private static string Text(JToken data, string key)
        {
            JToken value = data is JObject ? data[key] : null;
            return value != null && value.Type == JTokenType.String ? (string)value : null;
        }

        private static int? SpiritIdOf(JToken data)
        {
            JToken value = data is JObject ? data["spiritId"] : null;
            if (value == null || value.Type != JTokenType.Integer) return null;
            long id = (long)value;
            return id > 0 && id <= int.MaxValue ? (int)id : (int?)null;
        }

        private static int? JeongseongOf(JToken data)
        {
            JToken value = data is JObject ? data["jeongseong"] : null;
            if (value == null || value.Type != JTokenType.Integer) return null;
            long amount = (long)value;
            return amount >= 0 && amount <= int.MaxValue ? (int)amount : (int?)null;
        }

        private static void OnQuitting() => _quitting = true;

        /// <summary>Play에 들어갈 때 앞 실행의 세션과 구독을 버린다(도메인을 다시 올리지 않는 에디터 설정 대비).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            if (Api != null)
            {
                Api.TokensChanged -= OnTokensChanged;
                Api.RunDetached = null;
            }
            Api = null;
            Account = null;
            AccountChanged = null;
            ProfileStale = null;
            Secrets = CreateSecrets();
            _runner = null;
            _streakObserved = 0;
            _profileRequests = 0;
            _profileApplied = 0;
            _profileInFlight = 0;
            ProfileRevision = 0;
            _quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }
    }
}
