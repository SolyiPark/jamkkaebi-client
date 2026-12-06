using System;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 진동 종류(<see cref="HapticPattern"/>)마다 Android 기기에 줄 박자(ms)와 세기(0~255).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>박자는 "쉼, 떨림, 쉼, 떨림…" 순서다. 첫 쉼은 0이라 바로 떤다. 세기의 0은 쉼이다.</item>
    /// <item>Android 8.0(API 26)부터는 세기까지 쓰고(VibrationEffect.createWaveform), 그 아래는 박자만 쓴다.
    /// 세기를 조절하지 못하는 기기도 박자만 쓴다.</item>
    /// <item>iOS는 이 값을 쓰지 않고 시스템의 햅틱 종류에 대응시킨다(Plugins/iOS/JamkkaebiHaptics.mm).</item>
    /// </list>
    /// </remarks>
    public static class HapticWaveform
    {
        /// <summary>박자(ms). 고쳐 쓰지 않도록 새 배열을 돌려준다.</summary>
        public static long[] Timings(HapticPattern pattern)
        {
            switch (pattern)
            {
                case HapticPattern.Light: return new long[] { 0, 18 };
                case HapticPattern.Medium: return new long[] { 0, 35 };
                case HapticPattern.Heavy: return new long[] { 0, 60 };
                case HapticPattern.Success: return new long[] { 0, 25, 70, 45 };
                case HapticPattern.Warning: return new long[] { 0, 70, 90, 70 };
                case HapticPattern.Failure: return new long[] { 0, 90, 50, 90, 50, 300 };
                default: throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null);
            }
        }

        /// <summary>박자마다의 세기(0~255). 길이는 <see cref="Timings"/>와 같다. 고쳐 쓰지 않도록 새 배열을 돌려준다.</summary>
        public static int[] Amplitudes(HapticPattern pattern)
        {
            switch (pattern)
            {
                case HapticPattern.Light: return new[] { 0, 80 };
                case HapticPattern.Medium: return new[] { 0, 160 };
                case HapticPattern.Heavy: return new[] { 0, 255 };
                case HapticPattern.Success: return new[] { 0, 90, 0, 200 };
                case HapticPattern.Warning: return new[] { 0, 255, 0, 220 };
                case HapticPattern.Failure: return new[] { 0, 255, 0, 200, 0, 90 };
                default: throw new ArgumentOutOfRangeException(nameof(pattern), pattern, null);
            }
        }

        /// <summary>처음부터 마지막 떨림이 끝날 때까지 걸리는 시간(초).</summary>
        public static float DurationSeconds(HapticPattern pattern)
        {
            long total = 0;
            foreach (long step in Timings(pattern)) total += step;
            return total / 1000f;
        }
    }
}
