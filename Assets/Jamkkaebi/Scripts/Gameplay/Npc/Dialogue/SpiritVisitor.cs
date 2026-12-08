using System;
using System.Collections.Generic;
using System.Linq;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>
    /// 친구 전시관을 구경하는 손님(나). 친구 전시관 응답(GET /api/friends/{code}/exhibition)이 주는 값을 그대로 담는다.
    /// 도깨비는 이 값으로 처음 온 친구인지 여러 번 온 친구인지, 손님을 닉네임으로 부를지 '발굴자'로 부를지를 정한다.
    /// </summary>
    public sealed class SpiritVisitor
    {
        /// <summary>
        /// 방문 기록을 모르는 손님. 닉네임은 게임 시계의 것을 쓰고, 도깨비는 처음 온 친구로 맞는다.
        /// 친구 전시관 응답에 방문 기록이 없을 때(모의 모드, 그 값을 보내지 않는 서버) 쓴다.
        /// </summary>
        public static readonly SpiritVisitor Unknown = new SpiritVisitor(null, null, null);

        /// <summary>손님의 닉네임(응답의 visitorNickname). 모르면 null이고, 대사 쪽이 게임 시계의 닉네임으로 채운다.</summary>
        public string Nickname { get; }

        /// <summary>
        /// 최근 30일(오늘 포함) 이 친구 전시관을 방문한 날들(응답의 recentVisitDates, 한국 달력 날짜). 모르면 null.
        /// 도깨비가 말하는 "N일 전"은 이 기록 그대로다.
        /// </summary>
        public IReadOnlyList<DateTime> VisitDates { get; }

        /// <summary>최근 30일 동안 방문한 날 수(응답의 recentVisitDays). 방문한 날들(<see cref="VisitDates"/>)을 모를 때만 쓴다. 모르면 null.</summary>
        public int? RecentVisitDays { get; }

        /// <param name="nickname">손님의 닉네임. 비었으면 모르는 값으로 둔다.</param>
        /// <param name="visitDates">방문한 날들. 시각이 붙어 있으면 날짜만 남긴다. 모르면 null.</param>
        /// <param name="recentVisitDays">방문한 날 수. 모르면 null.</param>
        /// <exception cref="ArgumentOutOfRangeException">recentVisitDays가 음수인 경우.</exception>
        public SpiritVisitor(string nickname, IEnumerable<DateTime> visitDates, int? recentVisitDays)
        {
            if (recentVisitDays < 0)
                throw new ArgumentOutOfRangeException(nameof(recentVisitDays), "방문한 날 수는 0 이상이어야 합니다.");
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname;
            VisitDates = visitDates == null ? null : Array.AsReadOnly(visitDates.Select(date => date.Date).ToArray());
            RecentVisitDays = recentVisitDays;
        }
    }
}
