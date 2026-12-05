namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>프로필 도깨비를 바꾸지 못한 사유. 어느 것이든 다시 고를 수 있다.</summary>
    public enum ProfileEditFailure
    {
        None,

        /// <summary>서버가 거절했다(아직 깨우지 않은 도깨비 등). <see cref="ProfileEditFlow.AvatarFailureMessage"/>에 서버가 적은 사유가 있다.</summary>
        Rejected,

        /// <summary>서버에 닿지 못했다(연결 실패, 5xx). 서버에 반영됐는지는 알 수 없다.</summary>
        Unreachable,
    }
}
