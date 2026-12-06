namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>설정창(<see cref="SettingsPanel"/>) 위에 떠 있는 확인 팝업.</summary>
    public enum SettingsDialog
    {
        /// <summary>떠 있는 팝업이 없다.</summary>
        None,

        /// <summary>로그아웃할지 묻는다.</summary>
        SignOut,

        /// <summary>로그아웃하고 있다. 끝날 때까지 닫을 수 없다.</summary>
        SigningOut,

        /// <summary>탈퇴를 안내한다. 서버에 탈퇴 API가 생기기 전까지 탈퇴 버튼은 꺼져 있다.</summary>
        Withdraw,

        /// <summary>받아 둔 대사 모델을 지울지 묻는다.</summary>
        DeleteModel
    }
}
