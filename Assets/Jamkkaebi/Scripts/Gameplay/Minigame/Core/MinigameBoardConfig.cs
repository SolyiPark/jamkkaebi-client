namespace Jamkkaebi.Scripts.Gameplay.Minigame.Core
{
    /// <summary>
    /// 미니게임 한 판의 보드와 자원 설정. 서버 보드 파라미터와 클라이언트 고정 규칙을 합친 값이다.
    /// </summary>
    public readonly struct MinigameBoardConfig
    {
        public int Width { get; }
        public int Height { get; }
        /// <summary>찾아야 할 목표 형상(폴리오미노)의 개수.</summary>
        public int ShapeCount { get; }
        /// <summary>목표 형상들이 차지하는 칸 수의 합.</summary>
        public int ShapeCellTotal { get; }
        public int ThreatTileCount { get; }
        public int HelperTileCount { get; }
        /// <summary>형상 밖 일반 칸에 숨길 정성 보너스 타일 수.</summary>
        public int BonusTileCount { get; }
        /// <summary>목표 형상 칸 중에서 강화할 칸 수.</summary>
        public int ReinforcedOnShapeCount { get; }
        /// <summary>형상 밖 일반 칸(목표·위협·도움이 아닌 칸) 중에서 강화할 칸 수.</summary>
        public int ReinforcedOnFieldCount { get; }
        public int DestructiveToolLimit { get; }
        public int ScoutToolLimit { get; }
        public int AllowedThreatHits { get; }

        public MinigameBoardConfig(int width, int height, int shapeCount, int shapeCellTotal, int threatTileCount,
            int helperTileCount, int bonusTileCount, int reinforcedOnShapeCount, int reinforcedOnFieldCount, int destructiveToolLimit, int scoutToolLimit, int allowedThreatHits)
        {
            Width = width;
            Height = height;
            ShapeCount = shapeCount;
            ShapeCellTotal = shapeCellTotal;
            ThreatTileCount = threatTileCount;
            HelperTileCount = helperTileCount;
            BonusTileCount = bonusTileCount;
            ReinforcedOnShapeCount = reinforcedOnShapeCount;
            ReinforcedOnFieldCount = reinforcedOnFieldCount;
            DestructiveToolLimit = destructiveToolLimit;
            ScoutToolLimit = scoutToolLimit;
            AllowedThreatHits = allowedThreatHits;
        }

        /// <summary>돋보기 수만 바꾼 설정. 돋보기 수는 보드 생성에 쓰이지 않아 같은 시드면 같은 보드가 나온다.</summary>
        public MinigameBoardConfig WithScoutToolLimit(int scoutToolLimit) =>
            new MinigameBoardConfig(Width, Height, ShapeCount, ShapeCellTotal, ThreatTileCount, HelperTileCount,
                BonusTileCount, ReinforcedOnShapeCount, ReinforcedOnFieldCount, DestructiveToolLimit, scoutToolLimit,
                AllowedThreatHits);

        /// <summary>허용 위협 수만 바꾼 설정. 허용 위협 수는 보드 생성에 쓰이지 않아 같은 시드면 같은 보드가 나온다.</summary>
        public MinigameBoardConfig WithAllowedThreatHits(int allowedThreatHits) =>
            new MinigameBoardConfig(Width, Height, ShapeCount, ShapeCellTotal, ThreatTileCount, HelperTileCount,
                BonusTileCount, ReinforcedOnShapeCount, ReinforcedOnFieldCount, DestructiveToolLimit, ScoutToolLimit,
                allowedThreatHits);
    }
}
