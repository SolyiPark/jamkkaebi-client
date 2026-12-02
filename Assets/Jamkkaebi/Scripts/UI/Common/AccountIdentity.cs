using System;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 지금 로그인한 계정. 계정은 친구 코드(서버 토큰의 subject)로만 가르고 서버 주소는 보지 않는다.
    /// 값이 바뀌면 새 객체로 갈아 끼운다.
    /// </summary>
    public sealed class AccountIdentity
    {
        /// <summary>친구 코드. 비어 있지 않다.</summary>
        public string FriendCode { get; }

        /// <summary>서버가 알려 준 닉네임(화면에 그릴 수 있게 다듬은 값). 아직 받지 못했으면 null.</summary>
        public string Nickname { get; }

        /// <summary>
        /// 프로필 그림으로 고른 도깨비의 유물 번호(서버의 spiritId). 고르지 않았거나 아직 받지 못했으면 null이고 기본 그림을 쓴다.
        /// </summary>
        public int? SpiritId { get; }

        /// <summary>
        /// 연속 정화 성공 기록. 아직 받지 못했거나 서버가 주지 않으면 null이고, 그때 화면은 씬의 값을 그대로 둔다.
        /// </summary>
        public SuccessStreak SuccessStreak { get; }

        /// <exception cref="ArgumentException">friendCode가 비어 있는 경우.</exception>
        public AccountIdentity(string friendCode, string nickname = null, int? spiritId = null, SuccessStreak successStreak = null)
        {
            if (string.IsNullOrWhiteSpace(friendCode)) throw new ArgumentException("친구 코드가 필요합니다.", nameof(friendCode));
            FriendCode = friendCode;
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname;
            SpiritId = spiritId;
            SuccessStreak = successStreak;
        }
    }
}
