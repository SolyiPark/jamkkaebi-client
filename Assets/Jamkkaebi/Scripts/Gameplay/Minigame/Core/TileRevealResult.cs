using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Minigame.Core
{
    public readonly struct TileRevealResult
    {
        public Vector2Int Coordinate { get; }
        public TileContent Content { get; }
        public RevealOutcome Outcome { get; }
        public HelperChainDirection ChainDirection { get; }

        public TileRevealResult(Vector2Int coordinate, TileContent tileContent, RevealOutcome outcome, HelperChainDirection chainDirection)
        {
            Coordinate = coordinate;
            Content = tileContent;
            Outcome = outcome;
            ChainDirection = chainDirection;
        }
    }
}