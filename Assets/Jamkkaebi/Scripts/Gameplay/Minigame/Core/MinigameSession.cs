using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Minigame.Core
{
    public class MinigameSession
    {
        public MinigameGrid Grid { get; }                               // 미니게임 대상 그리드
        public SessionState State { get; private set; }                             // 게임 상태 (진행 중, 성공, 실패)

        public float DamageGauge                                        // 손상도 게이지
        {
            // (지금까지 열린 위협 타일의 개수)와 (허용 위협타일 개수)의 비율로 계산
            // damagePerThreat을 누적계산하면 합이 1이 되지 않는 문제가 있음
            // public float DamageGauge => Mathf.Clamp((float)_threatHtisRevealed / _allowedThreatHits);
            get { return Mathf.Clamp01((float)_threatHitsRevealed / _allowedThreatHits); }
        }

        private readonly int _allowedThreatHits;                        // 허용 위협타일 개수
        private int _threatHitsRevealed;                                // 지금까지 열린 위협 타일 개수
        private readonly HashSet<Vector2Int> _scoutedOrigins = new HashSet<Vector2Int>();   // 정찰 도구를 쓴 칸
        public int RemainingDestructiveToolUses { get; private set; }   // 남은 타일 파괴 시도 횟수(공격형, 안전형 도구)
        public int RemainingScoutToolUses { get; private set; }         // 남은 정찰 도구 사용 횟수

        /// <summary>
        /// 이번 세션에서 열린 정성 보너스 타일 수. 결과 보고에 쓴다.
        /// </summary>
        /// <remarks>
        /// 안전·공격 파괴와 도움 타일 연쇄 등 어떤 방식으로 열려도 센다. 강화된 보너스는 강화가 벗겨지고 실제로 열릴 때 한 번만 센다.
        /// </remarks>
        public int RevealedBonusTileCount { get; private set; }

        public long Seed { get; }
        
        public event Action<TileRevealResult> TileRevealAttempted;
        
        public MinigameSession(MinigameBoardConfig config, long seed)
            : this(MinigameGridGenerator.Generate(config, seed), config)
        {
            Seed = seed;
        }

        /// <summary>
        /// 이미 만들어진 그리드와 설정으로 진행 중 상태의 세션을 만든다.
        /// </summary>
        /// <param name="grid">세션에서 사용할 그리드.</param>
        /// <param name="config">도구 사용 횟수, 허용 위협 횟수 등이 담긴 설정.</param>
        /// <exception cref="ArgumentException">설정의 파괴 도구 사용 횟수가 1 미만일 때.</exception>
        public MinigameSession(MinigameGrid grid, MinigameBoardConfig config)
        {
            // 파괴 도구가 없으면 플레이가 성립하지 않으므로 잘못된 설정으로 본다.
            if (config.DestructiveToolLimit < 1)
            {
                throw new ArgumentException(
                    $"파괴 도구 사용 횟수는 1 이상이어야 합니다. (입력값: {config.DestructiveToolLimit})", nameof(config));
            }

            Grid = grid;
            State = SessionState.InProgress;
            _allowedThreatHits = config.AllowedThreatHits;
            _threatHitsRevealed = 0;
            RemainingDestructiveToolUses = config.DestructiveToolLimit;
            RemainingScoutToolUses = config.ScoutToolLimit;
        }

        public void EvaluateEndCondition()
        {
            if (State != SessionState.InProgress)
            {
                return;
            }
            
            bool allExcavated = Grid.AreAllPolyominoesExcavated();

            // 성공/실패 판단. 성공 검사를 우선하여, 실패 조건 충족과 성공 조건 충족이 동시에 발생하면 성공으로 판정
            if (allExcavated)
            {
                State = SessionState.Succeeded;
            }
            else if (DamageGauge >= 1.0f || RemainingDestructiveToolUses <= 0)
            {
                State = SessionState.Failed;
            }
        }

        private List<Vector2Int> GetAffectedCoordinates(Vector2Int origin, DestructiveToolType type)
        {
            List<Vector2Int> candidates = new List<Vector2Int>();

            switch (type)
            {
                case DestructiveToolType.Safe:
                    candidates.Add(origin);
                    break;
                case DestructiveToolType.Attack:
                    candidates.Add(origin);
                    candidates.Add(new Vector2Int(origin.x, origin.y-1));
                    candidates.Add(new Vector2Int(origin.x-1, origin.y));
                    candidates.Add(new Vector2Int(origin.x+1, origin.y));
                    candidates.Add(new Vector2Int(origin.x, origin.y+1));
                    break;
                default:
                    throw new ArgumentException($"{type}은 잘못된 파괴형 도구입니다.", nameof(type));
            }
            
            return candidates.Where(c => Grid.InBounds(c.x, c.y)).ToList();
        }

        public DestroyResult UseDestructiveTool(Vector2Int origin, DestructiveToolType type)
        {
            // 가드1: 세션이 진행중이 아닐 때 -> SessionNotInProgress 반환
            if (State != SessionState.InProgress)
            {
                return DestroyResult.SessionNotInProgress;
            }
            
            // 가드2: 도구 사용 횟수를 모두 소진했을 때 -> NoUsesRemaining 반환
            // 생성자가 0회 설정을 막고, 횟수가 0이 되는 순간 실패로 판정되므로 현재는 도달하지 않는다. 방어용으로 남겨 둔다.
            if (RemainingDestructiveToolUses <= 0)
            {
                return DestroyResult.NoUsesRemaining;
            }
            
            // 가드3: origin이 범위 바깥일 때
            if (!Grid.InBounds(origin.x, origin.y))
            {
                return DestroyResult.InvalidOrigin;
            }
            
            // 이번 시행에서 영향받는 좌표 구하기(InBound 검사만 완료됨, 이미 Reveal되었는지 여부는 다음 step에)
            List<Vector2Int> coordinates = GetAffectedCoordinates(origin, type);

            List<TileRevealResult> results = new  List<TileRevealResult>();
            
            // Helper 타일이 연쇄반응을 일으킬 수 있기 때문에 queue 사용
            Queue<Vector2Int> toProcess = new Queue<Vector2Int>(coordinates);
            
            // queue의 앞쪽 coordinates.Count개는 도구가 직접 친 칸이고, 그 뒤는 도움 타일 연쇄로 추가된 칸이다.
            int processedCount = 0;
            int newThreatHits = 0;

            while (toProcess.Count > 0)
            {
                // queue에서 좌표를 뽑아 RevealOutcome 만들고 results에 추가
                Vector2Int c = toProcess.Dequeue();
                bool isDirectHit = processedCount < coordinates.Count;
                processedCount++;
                
                Tile tile = Grid.GetTile(c.x, c.y);
                RevealOutcome outcome = tile.Reveal();
                
                // 위협 타일은 도구가 직접 쳐서 열었을 때만 손상도에 반영한다.
                // 도움 타일 연쇄로 열린 위협은 피해를 주지 않는다(힐링 톤: 도움 타일이 플레이어에게 불리하게 작용하지 않도록).
                // 직접 친 칸의 강화만 벗겨지고 같은 시행의 연쇄에서 열린 경우도 연쇄로 열린 것으로 본다.
                if (isDirectHit && tile.Content == TileContent.Threat && outcome == RevealOutcome.Revealed)
                {
                    newThreatHits++;
                }
                
                HelperChainDirection chainDirection = HelperChainDirection.None;

                // Helper 타일 개봉 분기
                // 가로와 세로 중 남은 타일이 더 많은 방향으로 queue에 등록
                // 남은 타일 개수가 같다면 가로를 우선으로
                if (tile.Content == TileContent.Helper && outcome == RevealOutcome.Revealed)
                {
                    IReadOnlyList<Vector2Int> row = Grid.GetRow(c.y);
                    IReadOnlyList<Vector2Int> column = Grid.GetColumn(c.x);
                    
                    int rowTileCount = row.Count(t => !Grid.GetTile(t.x, t.y).IsRevealed);
                    int colTileCount = column.Count(t => !Grid.GetTile(t.x, t.y).IsRevealed);
                    
                    if (rowTileCount >= colTileCount)
                    {
                        chainDirection = HelperChainDirection.Horizontal;
                        foreach (Vector2Int coord in row)
                        {
                            toProcess.Enqueue(coord);
                        }
                    }
                    else
                    {
                        chainDirection = HelperChainDirection.Vertical;
                        foreach (Vector2Int coord in column)
                        {
                            toProcess.Enqueue(coord);
                        }
                    }
                }
                
                results.Add(new TileRevealResult(c, tile.Content, outcome, chainDirection));
            }
            
            // 가드4: 이번 시행에 영향받는 좌표의 타일이 이미 모두 열려있다면 -> NoValidTargets 반환
            if (results.All(r => r.Outcome == RevealOutcome.AlreadyRevealed))
            {
                return DestroyResult.NoValidTargets;
            }

            // 이번 시행에서 직접 쳐서 열린 위협 타일 개수를 카운터에 누적
            _threatHitsRevealed += newThreatHits;
            
            // 이번 시행으로 열린 보너스 타일 개수를 누적
            RevealedBonusTileCount += results.Count(r =>
                r.Content == TileContent.Bonus && r.Outcome == RevealOutcome.Revealed);
            
            // 도구 사용 횟수 차감
            RemainingDestructiveToolUses -= 1;
            
            EvaluateEndCondition();
            
            // TileRevealAttempted 이벤트 발행
            foreach (TileRevealResult r in results)
            {
                TileRevealAttempted?.Invoke(r);
            }
            
            return DestroyResult.Success;       // 정상 종료
        }

        public ScoutResult UseScoutTool(Vector2Int origin, out int threatCount)
        {
            threatCount = 0;
            
            // 가드1: 세션이 진행중이 아닐 때 -> SessionNotInProgress 반환
            if (State != SessionState.InProgress)
            {
                return ScoutResult.SessionNotInProgress;
            }
            
            // 가드2: 이미 정찰한 칸일 때 -> AlreadyScouted 반환
            // 정찰은 타일을 바꾸지 않아 같은 칸의 결과는 늘 같다. 횟수만 날리지 않도록 막는다.
            // 마지막 정찰 뒤 같은 칸을 다시 눌러도 "남은 횟수 없음"이 아니라 이 안내가 나오도록 횟수 검사보다 먼저 본다.
            // 범위 밖 칸은 정찰 기록에 들어가지 않으므로 범위 검사보다 먼저 봐도 된다.
            if (_scoutedOrigins.Contains(origin))
            {
                return ScoutResult.AlreadyScouted;
            }

            // 가드3: 도구 사용 횟수를 모두 소진했을 때 -> NoUsesRemaining 반환
            if (RemainingScoutToolUses <= 0)
            {
                return ScoutResult.NoUsesRemaining;
            }

            // 가드4: origin이 범위 바깥일 때
            if (!Grid.InBounds(origin.x, origin.y))
            {
                return ScoutResult.InvalidOrigin;
            }

            IReadOnlyList<Vector2Int> coordinates = GetScoutArea(origin);

            threatCount = coordinates.Count(c => Grid.GetTile(c.x, c.y).Content == TileContent.Threat);

            RemainingScoutToolUses -= 1;
            _scoutedOrigins.Add(origin);

            return ScoutResult.Success;
        }

        /// <summary>
        /// 정찰 도구가 살피는 칸 목록. origin을 포함한 3×3 중 그리드 안에 있는 칸만 돌려준다.
        /// </summary>
        /// <remarks>화면에서 정찰 범위를 표시할 때도 같은 범위를 쓰도록 공개한다.</remarks>
        public IReadOnlyList<Vector2Int> GetScoutArea(Vector2Int origin)
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    candidates.Add(new Vector2Int(origin.x + dx, origin.y + dy));
                }
            }
            
            return candidates.Where(c => Grid.InBounds(c.x, c.y)).ToList();
        }
    }
}