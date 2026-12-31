using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Minigame
{
    /// <summary>
    /// 발굴 미니게임의 효과음. 판의 일(<see cref="MinigameSessionAdapter"/>의 이벤트)마다 소리를 낸다.
    /// 진동(<see cref="MinigameHaptics"/>)과 같은 자리에서 같은 갈래로 고른다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>판 시작: <see cref="SoundEffect.MinigameStart"/>. 성공·실패 소리(<see cref="SoundEffect.MinigameClear"/>·<see cref="SoundEffect.MinigameFail"/>)는
    /// 판이 끝난 순간이 아니라 정답 공개 뒤 결과 창이 열릴 때 <see cref="ResultPopup"/>이 낸다.</item>
    /// <item>타일이 깨졌다: 내용물로 고른다(<see cref="ForBreak"/>). 강화만 벗겨져도 <see cref="SoundEffect.DigTile"/>이다.
    /// 위협 타일은 손상 소리(<see cref="SoundEffect.DigDamage"/>)만 내고 깨질 때는 소리가 없다.</item>
    /// <item>도움 타일 연쇄 시작, 정찰, 도구 바꾸기, 손상도 오름, 도구를 못 씀에도 각각 소리를 낸다.</item>
    /// <item>판이 끝난 뒤 정답을 보여 주며 차례로 여는 타일은 <see cref="SoundEffect.DigTile"/>이 드르륵 이어진다.
    /// 늦게 도착한 연쇄 타일과 손상은 소리를 내지 않는다.</item>
    /// <item>몰린 같은 소리는 <see cref="SoundManager"/>가 거른다. 설정에서 효과음을 끄면 내지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class MinigameSounds : MonoBehaviour
    {
        [SerializeField] private MinigameSessionAdapter _adapter;

        [Tooltip("정답 공개로 남은 칸이 열릴 때 깨짐 소리 사이의 가장 짧은 간격(초). 칸은 더 촘촘히 열리므로 이 간격으로 솎아 낸다.")]
        [SerializeField] [Min(0f)] private float _revealSoundInterval = 0.12f;
        [Tooltip("정답 공개 깨짐 소리의 음량 배율. 판 중에 직접 깰 때보다 작게 낸다.")]
        [SerializeField] [Range(0f, 1f)] private float _revealSoundVolume = 0.45f;

        // 판이 끝났는지. 끝난 뒤 늦게 도착한 타일이 결과 소리를 덮지 않게 거른다.
        private bool _ended;
        // 마지막 정답 공개 소리를 낸 시각(unscaled). 판을 시작할 때 되돌린다.
        private float _lastRevealSound = float.NegativeInfinity;

        /// <summary>타일이 깨졌을 때 낼 소리. 내지 않으면 <see cref="SoundEffect.None"/>.</summary>
        public static SoundEffect ForBreak(TileBreakInfo info)
        {
            // 판이 끝난 뒤 남은 칸을 차례로 여는 정답 공개는 내용물과 상관없이 보통 깨짐 소리다.
            // 칸이 짧은 간격으로 이어 열리므로 따로 솎아 작게 내면 드르륵 이어진다(PlayReveal).
            if (info.IsEndReveal) return SoundEffect.DigTile;
            // 강화만 벗겨졌으면 내용물이 아직 보이지 않는다
            if (!info.IsFullBreak) return SoundEffect.DigTile;
            switch (info.Content)
            {
                // 위협 타일은 도구를 쓴 즉시 손상 소리(DigDamage)가 나므로 깨질 때는 따로 내지 않는다
                case TileContent.Threat: return SoundEffect.None;
                case TileContent.Target: return SoundEffect.DigFound;
                case TileContent.Bonus: return SoundEffect.DigBonus;
                // 도움 타일은 연쇄 시작(HelperChainStarted)에서 DigHelper를 낸다
                default: return SoundEffect.DigTile;
            }
        }

        private void OnEnable()
        {
            if (_adapter == null) return;
            _adapter.SessionBegan += OnSessionBegan;
            _adapter.ToolSelectionChanged += OnToolSelectionChanged;
            _adapter.ScoutRevealed += OnScoutRevealed;
            _adapter.TileBroken += OnTileBroken;
            _adapter.DamageTaken += OnDamageTaken;
            _adapter.HelperChainStarted += OnHelperChainStarted;
            _adapter.TileActionRejected += OnTileActionRejected;
            _adapter.SessionEnded += OnSessionEnded;
        }

        private void OnDisable()
        {
            if (_adapter == null) return;
            _adapter.SessionBegan -= OnSessionBegan;
            _adapter.ToolSelectionChanged -= OnToolSelectionChanged;
            _adapter.ScoutRevealed -= OnScoutRevealed;
            _adapter.TileBroken -= OnTileBroken;
            _adapter.DamageTaken -= OnDamageTaken;
            _adapter.HelperChainStarted -= OnHelperChainStarted;
            _adapter.TileActionRejected -= OnTileActionRejected;
            _adapter.SessionEnded -= OnSessionEnded;
        }

        private void OnSessionBegan()
        {
            _ended = false;
            _lastRevealSound = float.NegativeInfinity;
            SoundManager.Play(SoundEffect.MinigameStart);
        }

        private void OnToolSelectionChanged(ToolMode mode) => SoundManager.Play(SoundEffect.ToolSelect);

        private void OnScoutRevealed(Vector2Int coord, int threats) => PlayWhileRunning(SoundEffect.DigScout);

        private void OnTileBroken(TileBreakInfo info)
        {
            // 정답 공개는 판이 끝난 뒤에 열리므로 끝난 뒤에도 낸다. 늦게 도착한 연쇄 타일은 거른다.
            if (info.IsEndReveal) PlayReveal(ForBreak(info));
            else PlayWhileRunning(ForBreak(info));
        }

        // 정답 공개 소리는 따로 솎고 작게 낸다. 판 중의 깨짐 소리 간격·음량은 그대로 둔다.
        private void PlayReveal(SoundEffect sound)
        {
            float now = Time.unscaledTime;
            if (now - _lastRevealSound < _revealSoundInterval) return;
            if (SoundManager.Play(sound, _revealSoundVolume)) _lastRevealSound = now;
        }

        private void OnDamageTaken(float amount) => PlayWhileRunning(SoundEffect.DigDamage);

        private void OnHelperChainStarted(Vector2Int coord, HelperChainDirection chainDirection) => PlayWhileRunning(SoundEffect.DigHelper);

        private void OnTileActionRejected(Vector2Int coord, TileActionRejectReason reason) =>
            PlayWhileRunning(SoundEffect.Error);

        // 판이 끝난 뒤의 타일·손상 소리를 거르기만 한다. 결과 소리는 결과 창이 열릴 때 낸다.
        private void OnSessionEnded(SessionState state) => _ended = true;

        private void PlayWhileRunning(SoundEffect sound)
        {
            if (!_ended) SoundManager.Play(sound);
        }
    }
}
