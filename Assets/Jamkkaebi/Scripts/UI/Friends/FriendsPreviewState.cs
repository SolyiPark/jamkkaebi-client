using System;
using System.Collections.Generic;
using System.Linq;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>화면 검토용 메모리 상태입니다. 게임 보상이나 서버 저장을 변경하지 않습니다.</summary>
    public sealed class FriendsPreviewState
    {
        public const string OwnCode = "K7QM-3PVX";
        public string MyCode { get; private set; } = OwnCode;
        public bool ServerOwned { get; private set; }
        public int FriendLimit { get; private set; } = 30;
        public DateTime? NextResetAt { get; private set; }
        private int _serverRemaining;
        public List<FriendProfile> Friends { get; } = new List<FriendProfile>();
        public List<FriendProfile> Received { get; } = new List<FriendProfile>();
        public List<FriendProfile> Sent { get; } = new List<FriendProfile>();
        public List<FriendProfile> Recommendations { get; } = new List<FriendProfile>();
        public List<FriendProfile> Blocked { get; } = new List<FriendProfile>();
        public HashSet<string> Visited { get; } = new HashSet<string>();
        public bool VisitClaimed { get; private set; }
        public string GiftRecipient { get; private set; }
        /// <summary>서버 모드에서 이 화면이 방금 선물을 보낸 친구의 코드(정규화). 목록 재조회가 실패해도 누구에게 보냈는지 알기 위한 값이며, 다음 서버 요약이 상태를 통째로 바꾸면 사라진다.</summary>
        public string ServerGiftCode { get; private set; }
        public int ReceivedGifts { get; private set; } = 1;
        public int RemainingRecommendations => ServerOwned ? _serverRemaining : 3 - Recommendations.Count(p => Sent.Contains(p));
        public DateTime Day { get; private set; }
        // 코드별 친구 요청이 사라지는 시각. 서버 모드는 응답의 값, 모의 모드는 요청한 날 기준이다.
        private readonly Dictionary<string, DateTime> _requestExpiry = new Dictionary<string, DateTime>();
        /// <summary>친구 요청이 남아 있는 날 수.</summary>
        public const int RequestDays = 14;

        /// <summary>이 사람과 주고받은 친구 요청이 사라지는 시각. 모르면 null.</summary>
        public DateTime? RequestExpiry(FriendProfile profile) =>
            profile != null && _requestExpiry.TryGetValue(NormalizeCode(profile.Code), out DateTime at) ? at : (DateTime?)null;

        /// <summary>친구 요청이 사라지는 시각을 적는다. 서버 응답을 옮길 때 부른다.</summary>
        public void SetRequestExpiry(string code, DateTime at) => _requestExpiry[NormalizeCode(code)] = at;

        /// <summary>"13일 후 만료"처럼 남은 날을 쓴다. 오늘 사라지면 "오늘 만료", 모르면 빈 글이다.</summary>
        public static string ExpiryLabel(DateTime? expiresAt, DateTime now)
        {
            if (!expiresAt.HasValue) return "";
            int days = (expiresAt.Value.Date - now.Date).Days;
            return days > 0 ? days + "일 후 만료" : days == 0 ? "오늘 만료" : "만료됨";
        }

        /// <summary>프론트엔드 검토용 모의 친구·요청·추천·차단 상태를 지정 날짜로 초기화합니다.</summary>
        public FriendsPreviewState(DateTime now)
        {
            Day = now.Date;
            string[] names = { "달항아리", "청자빛", "수막새", "솟을대문", "처마끝", "단청", "기와소리", "백자구름", "고운흙", "돌담길", "솔바람", "푸른기와" };
            string[] codes = { "H2RX-9KTA", "C4BJ-7XPA", "S8MK-2YRA", "D2MN-4KPT", "E3ND-8KQA", "D7CH-6PXA", "K2WA-5MPT", "B2JA-6MRT", "G3UN-7NXT", "D4AM-8QPT", "S5QM-9RKT", "P6RN-2STX" };
            int[] percentages = { 66, 44, 33, 22, 11, 0, 0, 11, 22, 33, 44, 55 };
            // 프로필 그림으로 고른 도깨비(유물 번호). 0은 기본 그림이다.
            int[] spirits = { 5, 7, 2, 0, 1, 9, 4, 8, 3, 6, 0, 5 };
            for (int i = 0; i < names.Length; i++)
                Friends.Add(new FriendProfile(names[i], codes[i], i == 0 ? 21 : i == 1 ? 12 : i == 2 ? 4 : 0,
                    percentages[i], i < 3 ? "오늘 접속" : $"{(i == 3 ? 2 : i == 4 ? 5 : 13)}일 전 접속", i == 2,
                    spiritId: spirits[i] > 0 ? spirits[i] : (int?)null));
            Received.Add(new FriendProfile("기와지붕", "G7WA-3ABC", 8, 33, "2시간 전", spiritId: 7));
            Received.Add(new FriendProfile("반가사유", "B7GA-3ABC", 3, 22, "어제", spiritId: 6));
            Received.Add(new FriendProfile("석등", "S7DG-3ABC", 0, 11, "5일 전"));
            int[] receivedDays = { 13, 13, 9 };
            for (int i = 0; i < Received.Count; i++) SetRequestExpiry(Received[i].Code, Day.AddDays(receivedDays[i]));
            Recommendations.Add(new FriendProfile("고려청자", "G2RY-4ABC", 9, 44, restored: new[] { 2, 2, 0 }, spiritId: 4));
            Recommendations.Add(new FriendProfile("첨성대", "C2SM-4ABC", 3, 33, restored: new[] { 3, 0, 0 }, spiritId: 2));
            Recommendations.Add(new FriendProfile("앙부일구", "A2BG-4ABC", 1, 22, restored: new[] { 0, 0, 2 }, spiritId: 8));
            Sent.Add(Recommendations[1]);
            Sent.Add(new FriendProfile("한옥마루", "H3MR-4ABC", 2, 11));
            SetRequestExpiry(Sent[0].Code, Day.AddDays(12));
            SetRequestExpiry(Sent[1].Code, Day.AddDays(13));
            Blocked.Add(new FriendProfile("무명도깨비", "M3XA-8VQE", 0, 0, "2026.10.09 차단"));
            Blocked.Add(new FriendProfile("빈집", "T6PM-2KJD", 0, 0, "2026.10.02 차단", spiritId: 9));
            Blocked.Add(new FriendProfile("흙담", "Z9RH-4NCW", 0, 0, "2026.09.21 차단", spiritId: 3));
            Visited.Add(Friends[0].Code);
        }

        /// <summary>친구 코드의 공백·하이픈을 제거하고 대문자로 통일합니다.</summary>
        public static string NormalizeCode(string value) => new string((value ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
        /// <summary>정규화한 코드가 서버가 허용하는 문자로 된 8자리 식별자인지 검사합니다.</summary>
        public static bool IsValidCode(string value)
        {
            string code = NormalizeCode(value);
            return code.Length == 8 && code.All(c => "23456789ABCDEFGHJKMNPQRSTUVWXYZ".Contains(c));
        }
        /// <summary>모의 사용자 중 자기 자신·차단 사용자를 제외한 코드 일치 프로필을 찾습니다.</summary>
        public FriendProfile Find(string code)
        {
            if (!IsValidCode(code)) return null;
            string normalized = NormalizeCode(code);
            if (Blocked.Any(p => NormalizeCode(p.Code) == normalized)) return null;
            return Friends.Concat(Received).Concat(Sent).Concat(Recommendations)
                .FirstOrDefault(p => NormalizeCode(p.Code) == normalized);
        }
        /// <summary>모의 상태에서 자기 자신·차단·중복 친구 요청을 거부하고 새 요청을 추가합니다.</summary>
        public bool Request(FriendProfile profile)
        {
            if (profile == null || Sent.Count >= 10 || Friends.Contains(profile) || Sent.Contains(profile) ||
                Blocked.Contains(profile) || NormalizeCode(profile.Code) == NormalizeCode(OwnCode)) return false;
            Sent.Add(profile); SetRequestExpiry(profile.Code, Day.AddDays(RequestDays)); return true;
        }
        /// <summary>모의 받은 요청을 친구로 옮기고 받은·보낸 요청 목록을 정리합니다.</summary>
        public bool Accept(FriendProfile profile)
        {
            if (Friends.Count >= 30 || !Received.Remove(profile)) return false;
            Friends.Add(profile); Sent.Remove(profile); return true;
        }
        /// <summary>모의 상태의 하루 공통 방문 보상을 한 번만 수령 처리합니다.</summary>
        public bool ClaimVisit(FriendProfile profile)
        {
            if (!Friends.Contains(profile) || VisitClaimed) return false;
            VisitClaimed = true; Visited.Add(profile.Code); return true;
        }
        /// <summary>모의 상태의 수신함 여유와 하루 공통 선물 제한을 확인한 뒤 수신자를 기록합니다.</summary>
        public bool SendGift(FriendProfile profile)
        {
            if (!Friends.Contains(profile) || profile.GiftFull || GiftRecipient != null) return false;
            GiftRecipient = profile.Code; return true;
        }
        /// <summary>모의 친구 관계만 끊습니다. 차단하지 않으므로 다시 요청하거나 받을 수 있습니다.</summary>
        /// <returns>친구였으면 true.</returns>
        public bool Remove(FriendProfile profile) => Friends.Remove(profile);

        /// <summary>모의 친구·요청 관계를 제거하고 차단 목록에 넣습니다.</summary>
        public void Block(FriendProfile profile)
        {
            Friends.Remove(profile); Received.Remove(profile); Sent.Remove(profile);
            if (!Blocked.Contains(profile)) Blocked.Add(profile);
        }
        /// <summary>모의 모드에서 날짜가 넘어가면 일일 상태를 초기화합니다. 서버 상태는 기기 날짜로 변경하지 않습니다.</summary>
        public bool RefreshDay(DateTime now)
        {
            if (ServerOwned) return false;
            if (now.Date <= Day) return false;
            Day = now.Date; VisitClaimed = false; GiftRecipient = null; Visited.Clear(); return true;
        }
        /// <summary>서버 친구 코드·일일 행동·한도·다음 초기화 시각을 화면 상태에 반영합니다.</summary>
        public void ApplyServerSummary(string code, bool visitClaimed, bool giftSent, bool giftAvailable, int limit, int remaining, DateTime nextReset)
        {
            ServerOwned = true; MyCode = code; VisitClaimed = visitClaimed;
            GiftRecipient = giftSent ? "SERVER_SENT" : null; ReceivedGifts = giftAvailable ? 1 : 0;
            FriendLimit = limit; _serverRemaining = remaining; NextResetAt = nextReset;
        }
        /// <summary>서버 보상 성공을 재조회 전 표시해 갱신 실패가 중복 수령 입력을 허용하지 않게 합니다.</summary>
        public void MarkServerVisitClaimed()
        {
            if (ServerOwned) VisitClaimed = true;
        }
        /// <summary>서버 선물 성공을 하루 공통 표시로 기록하며 다음 서버 요약이 이를 교체합니다.</summary>
        /// <param name="code">선물을 받은 친구의 코드. 재조회가 실패했을 때 그 친구의 버튼을 보냄으로 그리는 데 쓴다.</param>
        public void MarkServerGiftSent(string code = null)
        {
            if (!ServerOwned) return;
            GiftRecipient = "SERVER_SENT";
            ServerGiftCode = string.IsNullOrEmpty(code) ? null : NormalizeCode(code);
        }
        /// <summary>더미 친구·요청·보상 상태를 제거해 서버 조회 실패가 모의 성공으로 보이지 않게 합니다.</summary>
        public void ClearForServer()
        {
            ServerOwned = true; MyCode = ""; Friends.Clear(); Received.Clear(); Sent.Clear(); Recommendations.Clear(); Blocked.Clear(); Visited.Clear();
            VisitClaimed = false; GiftRecipient = null; ServerGiftCode = null; ReceivedGifts = 0;
        }
    }
}
