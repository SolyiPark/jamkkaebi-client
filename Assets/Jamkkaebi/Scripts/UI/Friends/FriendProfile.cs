using System;
using System.Collections.Generic;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>친구 화면에서 사용하는 로컬 미리보기 프로필입니다. 서버 DTO가 아닙니다.</summary>
    public sealed class FriendProfile
    {
        public string Name { get; }
        public string Code { get; }
        public int Streak { get; }
        public int CollectionPercent { get; }
        public string LastSeen { get; }
        public bool GiftFull { get; }
        public string GiftState { get; }
        public bool Requested { get; }
        public IReadOnlyList<int> RestoredByEra { get; }
        /// <summary>프로필 그림으로 고른 도깨비의 유물 번호. 기본 그림이면 null이다.</summary>
        public int? SpiritId { get; }
        /// <summary>프로필·친구 코드·복원 통계와 선물·요청 표시 상태를 보관합니다.</summary>
        public FriendProfile(string name, string code, int streak, int percent, string lastSeen = "오늘 접속", bool giftFull = false, int[] restored = null, string giftState = "AVAILABLE", bool requested = false, int? spiritId = null)
        {
            SpiritId = spiritId;
            Name = name; Code = code; Streak = streak; CollectionPercent = percent;
            LastSeen = lastSeen; GiftFull = giftFull;
            GiftState = giftState;
            Requested = requested;
            RestoredByEra = Array.AsReadOnly(restored ?? new[] { Math.Min(3, percent / 11), Math.Min(2, Math.Max(0, percent / 11 - 3)), Math.Max(0, percent / 11 - 5) });
        }
    }
}
