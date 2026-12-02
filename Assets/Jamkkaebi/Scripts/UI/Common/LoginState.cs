namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary><see cref="LoginFlow"/>가 지금 있는 단계.</summary>
    public enum LoginState
    {
        /// <summary>아무것도 하지 않는다. 제공자를 고르기를 기다린다.</summary>
        Idle,

        /// <summary>서버에 로그인 시작을 요청하고 있다.</summary>
        Starting,

        /// <summary>브라우저를 열었고 앱으로 돌아오기를 기다린다.</summary>
        AwaitingReturn,

        /// <summary>돌아온 인계 코드를 토큰으로 바꾸고 있다.</summary>
        Exchanging,

        /// <summary>로그인은 됐고, 새로 가입한 계정이라 닉네임을 정해야 한다.</summary>
        NicknameRequired,

        /// <summary>로그인이 끝났다.</summary>
        Completed,

        /// <summary>실패했다. 사유는 <see cref="LoginFlow.Failure"/>. 처음부터 다시 시작할 수 있다.</summary>
        Failed,
    }
}
