using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 발굴 미니게임의 진동. 판의 일(<see cref="MinigameSessionAdapter"/>의 이벤트)마다 종류가 다른 진동을 준다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>타일을 깼다: 가벼운 톡(<see cref="HapticPattern.Light"/>). 강화만 벗겨져도 같다. 도움 타일 연쇄로 깨지는 타일도 톡톡 이어진다.</item>
    /// <item>위협 타일을 찾았다: 강한 쿵쿵(<see cref="HapticPattern.Warning"/>).</item>
    /// <item>도움 타일을 찾았다: 올라가는 두 박자(<see cref="HapticPattern.Success"/>).</item>
    /// <item>판을 실패했다: 세 번 떨며 잦아든다(<see cref="HapticPattern.Failure"/>).</item>
    /// <item>타일이 깨지는 화면 시점(<see cref="MinigameSessionAdapter.TileBroken"/>)에 떤다. 판이 끝난 뒤에 깨지는 타일(정답 보여 주기, 늦게 도착한 연쇄)은 떨지 않는다.</item>
    /// <item>몰린 진동은 <see cref="HapticThrottle"/>이 거른다. 설정에서 진동을 끄면 <see cref="Haptics"/>가 떨지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class MinigameHaptics : MonoBehaviour
    {
        [SerializeField] private MinigameSessionAdapter _adapter;

        private readonly HapticThrottle _throttle = new HapticThrottle();

        // 판이 끝났는지. 끝난 뒤 늦게 도착한 타일(도움 연쇄 등)이 실패 진동을 끊지 않게 그 진동은 거른다.
        private bool _ended;

        /// <summary>타일이 깨졌을 때 떨 진동. 떨지 않으면 null.</summary>
        public static HapticPattern? ForBreak(TileBreakInfo info)
        {
            if (info.IsEndReveal) return null;
            // 강화만 벗겨졌으면 내용물이 아직 보이지 않는다
            if (!info.IsFullBreak) return HapticPattern.Light;
            switch (info.Content)
            {
                case TileContent.Threat: return HapticPattern.Warning;
                case TileContent.Helper: return HapticPattern.Success;
                default: return HapticPattern.Light;
            }
        }

        /// <summary>판이 끝났을 때 떨 진동. 떨지 않으면 null.</summary>
        public static HapticPattern? ForSessionEnd(SessionState state) =>
            state == SessionState.Failed ? HapticPattern.Failure : (HapticPattern?)null;

        private void OnEnable()
        {
            if (_adapter == null) return;
            _adapter.SessionBegan += OnSessionBegan;
            _adapter.TileBroken += OnTileBroken;
            _adapter.SessionEnded += OnSessionEnded;
        }

        private void OnDisable()
        {
            if (_adapter == null) return;
            _adapter.SessionBegan -= OnSessionBegan;
            _adapter.TileBroken -= OnTileBroken;
            _adapter.SessionEnded -= OnSessionEnded;
        }

        private void OnSessionBegan()
        {
            _throttle.Reset();
            _ended = false;
        }

        private void OnTileBroken(TileBreakInfo info)
        {
            if (!_ended) Play(ForBreak(info));
        }

        private void OnSessionEnded(SessionState state)
        {
            _ended = true;
            Play(ForSessionEnd(state));
        }

        private void Play(HapticPattern? pattern)
        {
            // 일시 정지(timeScale 0)와 상관없이 실제 시간으로 잰다
            if (pattern.HasValue && _throttle.TryPass(pattern.Value, Time.unscaledTime)) Haptics.Play(pattern.Value);
        }
    }
}
