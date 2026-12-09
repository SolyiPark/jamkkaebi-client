namespace Jamkkaebi.Scripts.Gameplay.Minigame.Core
{
    public enum ScoutResult
    {
        Success,
        NoUsesRemaining,
        SessionNotInProgress,
        InvalidOrigin,
        /// <summary>이미 정찰한 칸이다. 결과가 같으므로 횟수를 쓰지 않는다.</summary>
        AlreadyScouted
    }
}