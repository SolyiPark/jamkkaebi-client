using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 짧은 시간에 진동이 몰릴 때 무엇을 떨지 고른다. 새 진동은 앞의 진동을 끊으므로, 가벼운 톡이 중요한 진동을 지우지 않게 한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>가벼운 톡(<see cref="HapticPattern.Light"/>)은 <see cref="MinLightInterval"/>보다 잦으면 거른다(도움 타일 연쇄로 타일이 0.05초마다 깨진다).</item>
    /// <item>다른 진동이 떠는 동안에는 가벼운 톡을 거른다.</item>
    /// <item>가벼운 톡이 아닌 진동은 언제나 통과한다. 나중 일이 앞의 진동을 끊는다(위협 다음 실패).</item>
    /// </list>
    /// </remarks>
    public sealed class HapticThrottle
    {
        /// <summary>가벼운 톡 사이의 가장 짧은 간격(초).</summary>
        public const float MinLightInterval = 0.07f;

        private float _lastLight = float.NegativeInfinity;
        private float _busyUntil = float.NegativeInfinity;

        /// <summary>지금(now, 초) 이 진동을 떨어도 되면 true를 돌려주고 떤 것으로 기록한다.</summary>
        public bool TryPass(HapticPattern pattern, float now)
        {
            if (pattern == HapticPattern.Light)
            {
                if (now < _busyUntil || now - _lastLight < MinLightInterval) return false;
                _lastLight = now;
                return true;
            }
            _busyUntil = now + HapticWaveform.DurationSeconds(pattern);
            return true;
        }

        /// <summary>새 판을 위해 기록을 지운다.</summary>
        public void Reset()
        {
            _lastLight = float.NegativeInfinity;
            _busyUntil = float.NegativeInfinity;
        }
    }
}
