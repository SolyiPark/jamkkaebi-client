using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>계정 창이 그리는 값. 프로필 바의 닉네임과 서버 세션의 지금 계정에서 만든다.</summary>
    public readonly struct AccountPanelData
    {
        /// <summary>친구 코드를 모를 때 그 자리에 보이는 글자.</summary>
        public const string NoFriendCode = "-";

        /// <summary>보일 닉네임. 프로필 바가 보이는 것과 같은 값이다.</summary>
        public string Nickname { get; }

        /// <summary>보일 친구 코드. 모르면 <see cref="NoFriendCode"/>.</summary>
        public string FriendCode { get; }

        /// <summary>친구 코드를 복사할 수 있는지. 친구 코드를 알 때만이다.</summary>
        public bool CanCopy { get; }

        /// <summary>로그아웃을 보일지. 서버에 로그인해 있을 때만이다. 모의 모드와 토큰이 없는 상태에서는 감춘다.</summary>
        public bool CanSignOut { get; }

        private AccountPanelData(string nickname, string friendCode, bool canCopy, bool canSignOut)
        {
            Nickname = nickname;
            FriendCode = friendCode;
            CanCopy = canCopy;
            CanSignOut = canSignOut;
        }

        /// <summary>계정 창이 그릴 값을 만든다.</summary>
        /// <param name="nickname">프로필 바의 닉네임.</param>
        /// <param name="account">서버 세션의 지금 계정. 모의 모드이거나 로그인하지 않았으면 null.</param>
        /// <param name="signedIn">공용 클라이언트가 있고 토큰을 들고 있는지.</param>
        public static AccountPanelData Create(string nickname, AccountIdentity account, bool signedIn)
        {
            string friendCode = account?.FriendCode;
            bool known = !string.IsNullOrWhiteSpace(friendCode);
            return new AccountPanelData(nickname ?? string.Empty, known ? friendCode : NoFriendCode, known, signedIn);
        }
    }
}
