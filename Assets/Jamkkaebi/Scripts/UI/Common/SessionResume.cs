namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>앱을 켤 때 기기에 남긴 로그인으로 이어 가려 한 결과(<see cref="ServerSession.Resume"/>).</summary>
    public enum SessionResume
    {
        /// <summary>이을 것이 없다. 서버를 쓰지 않거나(모의 모드) 이미 로그인돼 있다.</summary>
        NotNeeded,

        /// <summary>남긴 로그인으로 새 토큰을 받았다.</summary>
        SignedIn,

        /// <summary>남긴 로그인이 없거나 서버가 받아 주지 않았다(만료, 폐기). 남긴 것은 지웠다. 로그인 화면으로 간다.</summary>
        NeedsLogin,

        /// <summary>서버에 닿지 못했다. 남긴 로그인은 그대로 있다. 다시 시도할 수 있다.</summary>
        Unreachable,
    }
}
