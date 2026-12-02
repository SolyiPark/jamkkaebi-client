namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary><see cref="AccountPanel"/>이 지금 보이는 단계.</summary>
    public enum AccountPanelStep
    {
        /// <summary>닉네임과 친구 코드를 보인다.</summary>
        Info,

        /// <summary>로그아웃할지 묻는다.</summary>
        Confirm,

        /// <summary>로그아웃하고 있다. 끝날 때까지 닫을 수 없다.</summary>
        SigningOut,
    }
}
