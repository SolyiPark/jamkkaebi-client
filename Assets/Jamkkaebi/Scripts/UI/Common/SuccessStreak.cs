using System;
using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 서버가 알려 준 연속 정화 성공 기록. 접속이 아니라 정화 한 판을 성공으로 정산한 날이 연달아 며칠인지다.
    /// </summary>
    /// <remarks>
    /// 날짜가 바뀌면 달라지는 값이다(오늘 성공했는지, 끊겼는지). 서버가 응답을 만든 날의 값이고 클라이언트는 날짜를 따져 고치지 않는다.
    /// 날이 바뀌면 프로필을 다시 물어 새 값을 받는다.
    /// </remarks>
    public sealed class SuccessStreak : IEquatable<SuccessStreak>
    {
        /// <summary>지금 이어지고 있는 일수. 어제도 오늘도 성공하지 않았으면 0.</summary>
        public int Days { get; }

        /// <summary>지금까지 가장 길었던 일수. <see cref="Days"/>보다 작지 않다.</summary>
        public int BestDays { get; }

        /// <summary>오늘 이미 성공했는지. false이고 <see cref="Days"/>가 1 이상이면 오늘 성공해야 이어진다.</summary>
        public bool SucceededToday { get; }

        /// <exception cref="ArgumentOutOfRangeException">일수가 음수인 경우.</exception>
        public SuccessStreak(int days, int bestDays, bool succeededToday)
        {
            if (days < 0) throw new ArgumentOutOfRangeException(nameof(days));
            if (bestDays < 0) throw new ArgumentOutOfRangeException(nameof(bestDays));
            Days = days;
            BestDays = Math.Max(days, bestDays);
            SucceededToday = succeededToday;
        }

        /// <summary>
        /// 프로필 응답이나 정화 정산 응답의 <c>successStreak</c>(<c>days</c>, <c>bestDays</c>, <c>succeededToday</c>)를 읽는다.
        /// </summary>
        /// <param name="response">응답의 data.</param>
        /// <returns>기록. 응답에 그 값이 없거나(이 값을 주기 전의 서버) 모양이 다르면 null.</returns>
        public static SuccessStreak Read(JToken response)
        {
            if (!(response is JObject data) || !(data["successStreak"] is JObject streak)) return null;
            if (!Count(streak["days"], out int days) || !Count(streak["bestDays"], out int bestDays)) return null;
            JToken today = streak["succeededToday"];
            if (today == null || today.Type != JTokenType.Boolean) return null;
            return new SuccessStreak(days, bestDays, (bool)today);
        }

        private static bool Count(JToken token, out int value)
        {
            value = 0;
            if (token == null || token.Type != JTokenType.Integer) return false;
            // long으로 바꾸면 그 범위도 넘는 수에서 예외가 난다. 글로 읽어 범위를 넘는 수를 걸러 낸다.
            return int.TryParse(token.ToString(Newtonsoft.Json.Formatting.None), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out value) && value >= 0;
        }

        public bool Equals(SuccessStreak other) =>
            other != null && Days == other.Days && BestDays == other.BestDays && SucceededToday == other.SucceededToday;

        public override bool Equals(object obj) => Equals(obj as SuccessStreak);

        public override int GetHashCode() => (Days * 397 ^ BestDays) * 2 + (SucceededToday ? 1 : 0);
    }
}
