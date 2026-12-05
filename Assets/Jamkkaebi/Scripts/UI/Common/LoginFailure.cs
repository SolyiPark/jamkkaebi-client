namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>로그인이 실패한 사유. 화면이 사유별 안내를 고르는 데 쓴다. 어느 것이든 처음부터 다시 로그인한다.</summary>
    public enum LoginFailure
    {
        None,

        /// <summary>서버에 닿지 못했다(연결 실패, 서버가 꺼져 있거나 다시 뜨는 중의 5xx).</summary>
        Unreachable,

        /// <summary>브라우저에서 로그인을 취소했거나 제공자 쪽에서 실패했다(<c>error=login_failed</c> 등).</summary>
        ProviderFailed,

        /// <summary>서버의 로그인 세션이 없거나 10분을 넘겼다(<c>error=invalid_login_session</c>).</summary>
        SessionExpired,

        /// <summary>인계 코드가 만료됐거나 이미 쓰였거나 verifier가 맞지 않는다(A008).</summary>
        HandoffRejected,

        /// <summary>돌아왔는데 이 기기에 진행 중이던 로그인(verifier)이 없다.</summary>
        PendingLost,

        /// <summary>서버 응답을 읽을 수 없다(브라우저로 열 주소가 없거나 올바르지 않음, 토큰 없음).</summary>
        InvalidResponse,

        /// <summary>받은 토큰의 계정과 응답의 계정이 다르다. 받은 토큰은 버렸다.</summary>
        AccountMismatch,

        /// <summary>그 밖에 서버가 거절했다. <see cref="LoginFlow.FailureMessage"/>에 서버의 안내 문장이 있다.</summary>
        Rejected,

        /// <summary>로그인은 됐는데 닉네임을 정하는 사이 토큰이 폐기됐다(A003·A005). 토큰은 지워졌다.</summary>
        SessionLost,
    }
}
