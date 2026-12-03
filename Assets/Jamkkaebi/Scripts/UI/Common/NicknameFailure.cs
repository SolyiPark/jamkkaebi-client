namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>닉네임을 정하지 못한 사유. 화면이 사유별 안내를 고르는 데 쓴다. 어느 것이든 고쳐서 다시 보낼 수 있다.</summary>
    public enum NicknameFailure
    {
        None,

        /// <summary>앞뒤 공백을 떼면 <see cref="NicknameRule.MinLength"/>자보다 짧다. 서버에 보내지 않았다.</summary>
        TooShort,

        /// <summary><see cref="NicknameRule.MaxLength"/>자를 넘는다. 서버에 보내지 않았다.</summary>
        TooLong,

        /// <summary>줄바꿈 같은 제어 문자나 꺾쇠가 들어 있다. 서버에 보내지 않았다.</summary>
        DisallowedCharacter,

        /// <summary>서버가 거절했다(금칙어 등). <see cref="LoginFlow.NicknameFailureMessage"/>에 서버가 적은 사유가 있다.</summary>
        Rejected,

        /// <summary>서버에 닿지 못했다(연결 실패, 5xx).</summary>
        Unreachable,
    }
}
