using System;
using System.Collections;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 셸에 있는 동안 로그인이 풀리면(서버가 토큰을 거절해 클라이언트가 토큰을 지움) 로딩 씬을 다시 불러 로그인 화면으로 돌려보낸다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>씬에 두지 않는다. 셸(<see cref="TabHost"/>)이 붙인다. 모의 모드(세션에 클라이언트가 없음)에서는 아무것도 하지 않는다.</item>
    /// <item>로그인돼 있다가 풀린 때만 움직인다. 처음부터 토큰 없이 뜬 셸은 건드리지 않는다.</item>
    /// <item>서버에 닿지 못한 것(네트워크 실패, 5xx)은 토큰을 지우지 않으므로 여기까지 오지 않는다.</item>
    /// <item>설정창의 로그아웃은 그 창이 로딩 씬을 다시 부른다. 그동안에는 여기서 부르지 않는다.</item>
    /// <item>
    /// 하던 일을 기다려 주지 않는다. 로그인이 풀리면 서버 요청이 모두 실패하므로 머물러도 할 수 있는 것이 없다.
    /// 보고하지 못한 정화 결과는 씬과 함께 사라진다(그 판의 토큰이 메모리에만 있다).
    /// </item>
    /// <item>토큰을 지운 알림 안에서 바로 씬을 바꾸지 않고 다음 프레임에 바꾼다. 그 알림은 응답을 처리하는 도중에 온다.</item>
    /// </list>
    /// </remarks>
    public sealed class SessionExpiryWatcher : MonoBehaviour
    {
        /// <summary>검증용. 로딩 씬을 다시 불러오는 대신 이것을 부른다.</summary>
        internal static Action ReloadOverride { get; set; }

        private Func<bool> _signingOut;
        // 토큰이 바뀌는 것을 듣고 있는 클라이언트.
        private JamkkaebiApiClient _watched;
        private bool _wasAuthenticated;
        private bool _reloaded;

        /// <summary>로그인이 풀려 로딩 씬으로 돌아가기로 했는지. 한 번 정하면 바뀌지 않는다.</summary>
        public bool Returning { get; private set; }

        /// <summary>사용자가 고른 로그아웃이 진행 중인지 알려 줄 것을 잇는다.</summary>
        /// <param name="signingOut">
        /// 설정창이 로그아웃을 보내고 있으면 true. 그때 토큰이 지워지는 것은 로그인이 풀린 것이 아니고, 씬은 그 창이 다시 부른다.
        /// null이면 토큰이 지워질 때마다 돌아간다.
        /// </param>
        public void Initialize(Func<bool> signingOut) => _signingOut = signingOut;

        private void OnEnable()
        {
            _watched = ServerSession.Api;
            if (_watched == null) return;
            _watched.TokensChanged += OnTokensChanged;
            // 꺼져 있는 사이 풀렸으면 켜질 때 알아챈다.
            OnTokensChanged();
        }

        private void OnDisable()
        {
            if (_watched != null) _watched.TokensChanged -= OnTokensChanged;
            _watched = null;
        }

        private void OnTokensChanged()
        {
            bool authenticated = _watched.Authenticated;
            bool lost = _wasAuthenticated && !authenticated;
            _wasAuthenticated = authenticated;
            if (!lost || Returning) return;
            if (_signingOut != null && _signingOut()) return;
            Returning = true;
            LoginScreen.EntryNotice = LoginMessages.SignedOutByServer;
            Debug.LogWarning("[Session] 로그인이 풀려 로그인 화면으로 돌아갑니다.");
        }

        private void Update()
        {
            if (!Returning || _reloaded) return;
            _reloaded = true;
            StartCoroutine(Reload());
        }

        /// <summary>
        /// 대사를 멈추고 기기 안 모델이 다 내려가길 기다린 뒤 로딩 씬을 다시 부른다. 대사를 만드는 중에 셸과 함께 모델을 지우면
        /// 앱이 꺼질 수 있다(<see cref="NpcModelHost"/>). 붙은 모델이 없으면 기다리지 않고 바로 부른다.
        /// </summary>
        private IEnumerator Reload()
        {
            if (SharedRecords.Current) SharedRecords.Current.ReleaseDialogue();
            float since = Time.realtimeSinceStartup;
            while (NpcModelHost.StillUnloading(since)) yield return null;
            if (ReloadOverride != null) ReloadOverride();
            else SceneManager.LoadScene(SettingsPanel.LoadingScenePath, LoadSceneMode.Single);
        }
    }
}
