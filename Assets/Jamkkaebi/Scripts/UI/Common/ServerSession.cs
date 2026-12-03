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
    /// <item>토큰은 클라이언트의 메모리에만 있다. 여기서 기기에 남기지 않고, 토큰과 친구 코드를 기록하지 않는다.</item>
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

        /// <summary>
        /// 로그인 도중의 값(verifier)을 잠깐 두는 곳. 씬이 바뀌어도 같은 것을 쓴다.
        /// 지금은 메모리에만 두는 구현이라 앱이 꺼지면 사라진다. 기기에 남기는 구현은 그것을 만드는 변경에서 갈아 끼운다.
        /// </summary>
        public static ISecretStore Secrets { get; set; } = new MemorySecretStore();

        /// <summary>지금 계정이 바뀌었다(다른 계정, 닉네임·프로필 그림·연속 기록, 로그아웃).</summary>
        public static event Action AccountChanged;

        private static ServerSessionRunner _runner;
        // 다른 응답(정화 정산)이 연속 기록을 알린 횟수. 프로필 조회가 나가 있는 사이 바뀌었으면 그 조회의 연속 기록은 묵은 것이다.
        private static int _streakObserved;
        // 프로필 조회를 내보낸 순서와, 세션에 넣은 응답 가운데 가장 나중에 내보낸 조회의 순서. 먼저 내보낸 조회의 응답이 늦게 와도 넣지 않는다.
        private static int _profileRequests;
        private static int _profileApplied;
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
            yield return api.Send("GET", "/api/users/me", null, value => result = value);
            // 기다리는 사이 세션의 클라이언트가 바뀌었으면 이 응답은 앞 세션의 것이다.
            if (!ReferenceEquals(api, Api)) yield break;
            // 기다리는 사이 정산 응답이 연속 기록을 알렸으면, 이 조회는 그 정산 전에 읽은 값일 수 있다. 연속 기록만 지금 것을 둔다.
            if (result != null && result.Success && request > _profileApplied
                && ApplyProfile(result.Data, keepStreak: observed != _streakObserved))
                _profileApplied = request;
            completed?.Invoke(result);
        }

        /// <summary>프로필 응답(<c>friendCode</c>, <c>nickname</c>, <c>spiritId</c>, <c>successStreak</c>)을 지금 계정에 넣는다.</summary>
        /// <remarks>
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
                string.IsNullOrWhiteSpace(nickname) ? null : DisplayName.Clean(nickname), SpiritIdOf(data), streak));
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
                SetAccount(new AccountIdentity(Account.FriendCode, Account.Nickname, Account.SpiritId, streak));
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
        /// <returns>
        /// 세션의 클라이언트가 받은 응답이면 세션의 지금 닉네임(계정이 없으면 null). 앞 계정의 응답이어도 그 닉네임을 돌려주지 않는다.
        /// 세션의 클라이언트가 아니면 받은 값 그대로.
        /// </returns>
        public static string ObserveNickname(JamkkaebiApiClient source, string friendCode, string nickname)
        {
            if (source == null || !ReferenceEquals(source, Api)) return nickname;
            if (Account == null || !string.Equals(Account.FriendCode, friendCode, StringComparison.Ordinal)) return Account?.Nickname;
            if (!string.IsNullOrWhiteSpace(nickname) && !string.Equals(Account.Nickname, nickname, StringComparison.Ordinal))
                SetAccount(new AccountIdentity(Account.FriendCode, nickname, Account.SpiritId, Account.SuccessStreak));
            return Account.Nickname;
        }

        /// <summary>
        /// 클라이언트의 토큰이 바뀌었다(재발급·교환·로그아웃·A003/A005). 계정이 달라졌을 때만 지금 계정을 갈아 끼운다.
        /// 같은 계정의 재발급이면 닉네임과 프로필 그림, 연속 기록을 그대로 둔다. 토큰을 기기에 남기지 않는다.
        /// </summary>
        private static void OnTokensChanged()
        {
            if (Api == null) return;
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
            Secrets = new MemorySecretStore();
            _runner = null;
            _streakObserved = 0;
            _profileRequests = 0;
            _profileApplied = 0;
            _quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }
    }
}
