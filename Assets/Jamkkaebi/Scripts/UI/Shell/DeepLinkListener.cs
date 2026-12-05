using System;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 앱을 깨운 주소(딥링크)를 듣고, 로그인에서 돌아온 주소(<c>jamkkaebi://auth…</c>)만 넘긴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>앱이 떠 있을 때는 <c>Application.deepLinkActivated</c>가, 꺼져 있다가 주소로 켜졌을 때는 <c>Application.absoluteURL</c>이 주소를 준다.</item>
    /// <item>
    /// <c>absoluteURL</c>은 마지막 주소를 계속 들고 있다. 로그인한 뒤 로그아웃해 로그인 화면으로 돌아오면 이미 쓴 주소가 그대로 남아 있으므로,
    /// 한 번 넘긴 주소는 켜질 때의 주소로 다시 넘기지 않는다. 알림으로 온 주소는 늘 넘긴다(취소하고 돌아온 주소는 매번 같다).
    /// </item>
    /// <item>주소에는 한 번만 쓰는 인계 코드가 들어 있어 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class DeepLinkListener : MonoBehaviour
    {
        /// <summary>검증용. <c>Application.absoluteURL</c> 대신 이것을 읽는다.</summary>
        internal static Func<string> LaunchUrlOverride { get; set; }

        // 이 실행에서 마지막으로 넘긴 주소. 씬이 바뀌어도 남는다.
        private static string _lastDelivered;

        /// <summary>로그인에서 돌아온 주소를 받았다.</summary>
        public event Action<string> Received;

        private void OnEnable() => Application.deepLinkActivated += OnActivated;

        private void OnDisable() => Application.deepLinkActivated -= OnActivated;

        /// <summary>
        /// 앱이 켜질 때(또는 듣는 쪽이 없던 사이에) 받은 주소를 넘긴다. 이미 넘긴 주소면 넘기지 않는다.
        /// </summary>
        /// <returns>넘겼으면 true. 주소가 없거나 로그인에서 돌아온 것이 아니거나 이미 넘긴 것이면 false.</returns>
        public bool DeliverLaunchUrl()
        {
            string url = LaunchUrlOverride != null ? LaunchUrlOverride() : Application.absoluteURL;
            if (!AuthDeepLink.TryParse(url, out _)) return false;
            if (string.Equals(url, _lastDelivered, StringComparison.Ordinal)) return false;
            Deliver(url);
            return true;
        }

        /// <summary>알림으로 온 주소를 넘긴다. 검증에서도 이것으로 주소가 온 것을 흉내 낸다.</summary>
        internal void OnActivated(string url)
        {
            if (AuthDeepLink.TryParse(url, out _)) Deliver(url);
        }

        private void Deliver(string url)
        {
            _lastDelivered = url;
            Received?.Invoke(url);
        }

        /// <summary>Play에 들어갈 때 앞 실행의 것을 버린다(도메인을 다시 올리지 않는 에디터 설정 대비). 검증에서도 부른다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _lastDelivered = null;
            LaunchUrlOverride = null;
        }
    }
}
