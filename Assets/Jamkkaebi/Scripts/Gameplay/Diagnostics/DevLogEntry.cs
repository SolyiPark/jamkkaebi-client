using System;
using System.Globalization;

namespace Jamkkaebi.Scripts.Gameplay.Diagnostics
{
    /// <summary>디버그 기록 한 줄: 기록을 시작한 뒤 흐른 시간, 갈래, 글.</summary>
    public sealed class DevLogEntry
    {
        /// <summary>기록을 시작한 뒤 흐른 시간(초).</summary>
        public double Seconds { get; }

        /// <summary>갈래. <see cref="DevLog"/>의 갈래 상수 가운데 하나다.</summary>
        public string Category { get; }

        public string Message { get; }

        /// <exception cref="ArgumentNullException">category나 message가 null인 경우.</exception>
        public DevLogEntry(double seconds, string category, string message)
        {
            Seconds = seconds;
            Category = category ?? throw new ArgumentNullException(nameof(category));
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>화면과 파일에 쓰는 한 줄. 예: <c>[  12.34] 로딩 | 셸 준비됨</c>.</summary>
        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "[{0,7:0.00}] {1} | {2}", Seconds, Category, Message);
    }
}
