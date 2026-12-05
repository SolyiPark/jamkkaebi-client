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

        /// <summary>
        /// 가장 길었던 연속 정화 성공 일수. 모르면(모의 모드, 아직 받지 못함, 서버가 주지 않음) null이고 그 줄을 감춘다.
        /// </summary>
        public int? BestStreakDays { get; }

        /// <summary>최고 기록 자리에 보일 글자. 모르면 빈 글자.</summary>
        public string BestStreak => BestStreakDays.HasValue ? $"{BestStreakDays.Value}일" : string.Empty;

        /// <summary>친구 코드를 복사할 수 있는지. 친구 코드를 알 때만이다.</summary>
        public bool CanCopy { get; }

        /// <summary>로그아웃을 보일지. 서버에 로그인해 있을 때만이다. 모의 모드와 토큰이 없는 상태에서는 감춘다.</summary>
        public bool CanSignOut { get; }

        /// <summary>
        /// 닉네임과 프로필 도깨비를 바꿀 수 있는지. 서버에 로그인해 있고 계정을 알 때만이다.
        /// 모의 모드에는 바꿀 계정이 없고, 계정을 모르면 응답이 누구의 것인지 견줄 수 없다.
        /// </summary>
        public bool CanEdit => CanCopy && CanSignOut;

        private AccountPanelData(string nickname, string friendCode, int? bestStreakDays, bool canCopy, bool canSignOut)
        {
            Nickname = nickname;
            FriendCode = friendCode;
            BestStreakDays = bestStreakDays;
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
            return new AccountPanelData(nickname ?? string.Empty, known ? friendCode : NoFriendCode,
                account?.SuccessStreak?.BestDays, known, signedIn);
        }
    }
}
