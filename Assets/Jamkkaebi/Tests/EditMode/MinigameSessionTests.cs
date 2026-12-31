using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.EditMode
{
    public class MinigameSessionTests
    {
        MinigameBoardConfig config = new MinigameBoardConfig(
            width: 7,
            height: 8,
            shapeCount: 3,
            shapeCellTotal: 9,
            threatTileCount: 5,
            helperTileCount: 2,
            bonusTileCount: 0,
            reinforcedOnShapeCount: 2,
            reinforcedOnFieldCount: 1,
            destructiveToolLimit: 19,
            scoutToolLimit: 3,
            allowedThreatHits: 3 
        );

        private const long TestSeed = 12345678;

        [Test]
        public void Constructor_WithBaseConfig_InitializesGridAndResourcesPerSpec()
        {
            // Arrange & Act
            MinigameSession session = new MinigameSession(config, TestSeed);
            
            // Assert - 테스트 시드 보관
            Assert.AreEqual(TestSeed, session.Seed);
            
            // Assert - Grid 구조
            Assert.AreEqual(7, session.Grid.Width);
            Assert.AreEqual(8, session.Grid.Height);
            Assert.AreEqual(3, session.Grid.PolyominoGroups.Count);
            
            // Assert - 자원 초기값
            Assert.AreEqual(SessionState.InProgress, session.State);
            Assert.AreEqual(19, session.RemainingDestructiveToolUses);
            Assert.AreEqual(3, session.RemainingScoutToolUses);
            Assert.AreEqual(0f, session.DamageGauge);

            // Assert - 특수 타일 배치
            Assert.AreEqual(5, CountTiles(session.Grid, t => t.Content == TileContent.Threat));
            Assert.AreEqual(2, CountTiles(session.Grid, t => t.Content == TileContent.Helper));
            Assert.AreEqual(3, CountTiles(session.Grid, t => t.IsReinforced));
        }

        // ============================
        //      파괴형 도구 사용 테스트
        // ============================
        
        [Test]
        public void UseDestructiveTool_ThreatTileRevealed_IncreasesDamageGauge()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent> {{new Vector2Int(0, 0), TileContent.Threat}};
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);
            
            // Assert
            Assert.AreEqual(DestroyResult.Success, result);
            Assert.AreEqual(1f/3f, session.DamageGauge, 0.0001f);
            Assert.AreEqual(config.DestructiveToolLimit - 1, session.RemainingDestructiveToolUses);
        }

        [Test]
        public void UseDestructiveTool_ReinforcedThreatTile_FirstUseConsumesReinforcement_SecondUseReveals()
        {
            // Arrange
            Dictionary<Vector2Int, (TileContent, bool)> layout = new Dictionary<Vector2Int, (TileContent, bool)>
                { { new Vector2Int(0, 0), (TileContent.Threat, true) } };
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, config);
            Tile targetTile = grid.GetTile(0, 0);
            
            // Act 1: 첫 번째 시도
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);
            
            // Assert 1: 강화만 소모, 아직 안 열림, 게이지 변동 없음
            Assert.IsFalse(targetTile.IsReinforced);
            Assert.IsFalse(targetTile.IsRevealed);
            Assert.AreEqual(0f, session.DamageGauge, 0.0001f);
            
            // Act 2: 두 번째 시도
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);
            
            // Assert 2: 타일 개봉, 대미지 게이지 상승
            Assert.IsTrue(targetTile.IsRevealed);
            Assert.AreEqual(1f/3f, session.DamageGauge, 0.0001f);
        }

        [Test]
        public void UseDestructiveTool_OnRevealedTile_ReturnsNoValidTargets()
        {
            // Arrange
            MinigameGrid grid = BuildGrid(2, 2, new Dictionary<Vector2Int, TileContent>());
            MinigameSession session = new MinigameSession(grid, config);

            grid.GetTile(0, 0).Reveal();
            
            // Act: 이미 개봉된 타일에 안전형 도구 사용
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);
            
            // Assert: 결과는 NoValidTargets
            Assert.AreEqual(DestroyResult.NoValidTargets, result);
            Assert.AreEqual(config.DestructiveToolLimit, session.RemainingDestructiveToolUses);
        }

        [Test]
        public void UseDestructiveTool_OnFourFifthsRevealedTile_ReturnsSuccess()
        {
            // Arrange
            MinigameGrid grid = BuildGrid(3, 3, new Dictionary<Vector2Int, TileContent>());
            MinigameSession session = new MinigameSession(grid, config);
            
            grid.GetTile(1, 0).Reveal();
            grid.GetTile(0, 1).Reveal();
            grid.GetTile(1, 1).Reveal();
            grid.GetTile(1, 2).Reveal();
            
            // Act: 4칸만 개봉된 타일에 공격형 도구 사용
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Attack);
            
            // Assert: 결과는 Success
            Assert.AreEqual(DestroyResult.Success, result);
            Assert.AreEqual(config.DestructiveToolLimit - 1, session.RemainingDestructiveToolUses);
            Assert.IsTrue(grid.GetTile(2, 1).IsRevealed);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void Constructor_WithNonPositiveDestructiveToolLimit_ThrowsArgumentException(int limit)
        {
            // Arrange
            MinigameBoardConfig invalidConfig = WithDestructiveToolLimit(limit);
            MinigameGrid grid = BuildGrid(2, 2, new Dictionary<Vector2Int, TileContent>());

            // Act & Assert
            Assert.Throws<ArgumentException>(() => new MinigameSession(grid, invalidConfig));
        }

        [Test]
        public void UseDestructiveTool_SessionAlreadyFailed_ReturnsSessionNotInProgress()
        {
            // Arrange
            MinigameBoardConfig oneHitConfig = WithAllowedThreatHits(1);
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(1, 0), TileContent.Threat } };
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, oneHitConfig);

            // 허용 위협 횟수가 1이므로 위협 타일 하나를 열면 손상도가 100%가 되어 실패한다
            session.UseDestructiveTool(new Vector2Int(1, 0), DestructiveToolType.Safe);
            Assert.AreEqual(SessionState.Failed, session.State);
            
            // Act
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);
            
            // Assert
            Assert.AreEqual(DestroyResult.SessionNotInProgress, result);
            Assert.IsFalse(grid.GetTile(0, 0).IsRevealed);
        }

        [Test]
        public void UseDestructiveTool_HelperRevealed_RowHasMoreUnrevealedTiles_OpensRow()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                {new Vector2Int(1, 1), TileContent.Helper}
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            grid.GetTile(1, 0).Reveal(); // 세로 방향 미개봉 타일을 줄여둠
            
            List<TileRevealResult> results = CollectRevealResults(session);
            
            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert : y = 1인 가로 타일이 전체 열려야 함
            Assert.IsTrue(grid.GetTile(0, 1).IsRevealed);
            Assert.IsTrue(grid.GetTile(2, 1).IsRevealed);
            
            // Assert : 세로는 추가로 열리지 않아야 함
            Assert.IsFalse(grid.GetTile(1, 2).IsRevealed);
            
            // Assert: 세션이 알린 연쇄 방향이 가로여야 함
            Assert.AreEqual(HelperChainDirection.Horizontal, results.First(r => r.ChainDirection != HelperChainDirection.None).ChainDirection);
        }
        
        [Test]
        public void UseDestructiveTool_HelperRevealed_ColumnHasMoreUnrevealedTiles_OpensColumn()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                {new Vector2Int(1, 1), TileContent.Helper}
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            grid.GetTile(0, 1).Reveal(); // 가로 방향 미개봉 타일을 줄여둠
            
            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert : x = 1인 세로 타일이 전체 열려야 함
            Assert.IsTrue(grid.GetTile(1, 0).IsRevealed);
            Assert.IsTrue(grid.GetTile(1, 2).IsRevealed);
            
            // Assert : 가로는 추가로 열리지 않아야 함
            Assert.IsFalse(grid.GetTile(2, 1).IsRevealed);
        }
        
        [Test]
        public void UseDestructiveTool_HelperRevealed_SameNumberOfTilesRevealed_OpensRow()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                {new Vector2Int(1, 1), TileContent.Helper}
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            List<TileRevealResult> results = CollectRevealResults(session);
            
            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert : y = 1인 가로 타일이 전체 열려야 함
            Assert.IsTrue(grid.GetTile(0, 1).IsRevealed);
            Assert.IsTrue(grid.GetTile(2, 1).IsRevealed);
            
            // Assert : 세로는 추가로 열리지 않아야 함
            Assert.IsFalse(grid.GetTile(1, 0).IsRevealed);
            Assert.IsFalse(grid.GetTile(1, 2).IsRevealed);
            
            // Assert: 세션이 알린 연쇄 방향이 가로여야 함
            Assert.AreEqual(HelperChainDirection.Horizontal, results.First(r => r.ChainDirection != HelperChainDirection.None).ChainDirection);
        }
        
        [Test]
        public void UseDestructiveTool_HelperRevealed_AnotherHelperRevealed_OccursChainReaction()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                {new Vector2Int(1, 1), TileContent.Helper},
                {new Vector2Int(0, 1), TileContent.Helper}
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act : 먼저 y = 1인 가로 줄 오픈, 그 다음 (0, 1)의 헬퍼 타일이 공개되면 가로는 이미 모두 열렸기 때문에 세로를 열어야 함
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert : 연쇄 반응으로 인해 x = 0인 세로 타일이 열려야 함
            Assert.IsTrue(grid.GetTile(0, 0).IsRevealed);
            Assert.IsTrue(grid.GetTile(0, 2).IsRevealed);
        }

        [Test]
        public void UseDestructiveTool_HelperHitBesideOrigin_ReportsVerticalChain()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(0, 1), TileContent.Helper }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            List<TileRevealResult> results = CollectRevealResults(session);
            
            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Attack);
            
            // Assert: 도움 타일이 실제로 세로 줄을 열어야 함
            Assert.IsTrue(grid.GetTile(0, 0).IsRevealed);
            Assert.IsTrue(grid.GetTile(0, 2).IsRevealed);
            
            // Assert: 세션이 알린 결과의 연쇄 방향이 세로여야 함
            TileRevealResult helper = results.First(r => r.Content == TileContent.Helper);
            Assert.AreEqual(HelperChainDirection.Vertical, helper.ChainDirection);
            
            // Assert: 헬퍼 타일이 아닌 칸 하나는 None
            Assert.AreEqual(HelperChainDirection.None, results[0].ChainDirection);
        }
        
        [Test]
        public void UseDestructiveTool_ReinforcedHelper_ReportsChainDirectionOnlyWhenRevealed()
        {
            // Arrange
            Vector2Int helperCoord = new Vector2Int(1, 1);
            Dictionary<Vector2Int, (TileContent, bool)> layout = new Dictionary<Vector2Int, (TileContent, bool)>
            {
                { helperCoord, (TileContent.Helper, true) }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            List<TileRevealResult> results = CollectRevealResults(session);

            // Act 1: 첫 번째 사용은 강화만 벗긴다
            session.UseDestructiveTool(helperCoord, DestructiveToolType.Safe);

            // Assert 1: 도움 타일이지만 아직 열리지 않았으므로 연쇄 방향이 없어야 함
            TileRevealResult stripped = results.Single();
            Assert.AreEqual(RevealOutcome.ReinforcementConsumed, stripped.Outcome);
            Assert.AreEqual(HelperChainDirection.None, stripped.ChainDirection);

            // Act 2: 두 번째 사용에서 열린다
            results.Clear();
            session.UseDestructiveTool(helperCoord, DestructiveToolType.Safe);

            // Assert 2: 가로와 세로에 남은 칸 수가 같으므로 가로여야 함
            TileRevealResult revealed = results.Single(r => r.Coordinate == helperCoord);
            Assert.AreEqual(RevealOutcome.Revealed, revealed.Outcome);
            Assert.AreEqual(HelperChainDirection.Horizontal, revealed.ChainDirection);
        }

        // ============================
        //      정찰형 도구 사용 테스트
        // ============================
        
        [Test]
        public void UseScoutTool_CountsThreatsInSurroundingCells()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(0, 0), TileContent.Threat }, // origin 기준 대각선 위
                { new Vector2Int(1, 0), TileContent.Threat }, // origin 기준 위
                { new Vector2Int(1, 1), TileContent.Threat } // origin 본인
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act
            ScoutResult result = session.UseScoutTool(new Vector2Int(1, 1), out int threatCount);
            
            // Assert
            Assert.AreEqual(ScoutResult.Success, result);
            Assert.AreEqual(3, threatCount);
        }
        
        [Test]
        public void UseScoutTool_DoesNotRevealAnyTiles()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(0, 0), TileContent.Threat },
                { new Vector2Int(1, 0), TileContent.Threat },
                { new Vector2Int(1, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act
            session.UseScoutTool(new Vector2Int(1, 1), out int threatCount);
            
            // Assert : 타일이 개봉되지 않고, 손상 게이지도 변화 없음
            Assert.IsFalse(grid.GetTile(1, 1).IsRevealed);
            Assert.IsFalse(grid.GetTile(0, 0).IsRevealed);
            Assert.IsFalse(grid.GetTile(1, 0).IsRevealed);
            Assert.AreEqual(0f, session.DamageGauge, 0.0001f);
        }
        
        [Test]
        public void UseScoutTool_ConsumesOnlyScoutToolUses()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(0, 0), TileContent.Threat },
                { new Vector2Int(1, 0), TileContent.Threat },
                { new Vector2Int(1, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act
            session.UseScoutTool(new Vector2Int(1, 1), out int threatCount);
            
            // Assert : 정찰형 도구 자원만 소모되고 파괴형 도구 자원은 소모되지 않음
            Assert.AreEqual(config.ScoutToolLimit - 1, session.RemainingScoutToolUses);
            Assert.AreEqual(config.DestructiveToolLimit, session.RemainingDestructiveToolUses);
        }
        
        [Test]
        public void UseScoutTool_WithNoUsesRemaining_ReturnsNoUsesRemaining()
        {
            // Arrange
            MinigameBoardConfig zeroUsesConfig = WithScoutToolLimit(0);

            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(0, 0), TileContent.Threat },
                { new Vector2Int(1, 0), TileContent.Threat },
                { new Vector2Int(1, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, zeroUsesConfig);
            
            // Act
            ScoutResult result = session.UseScoutTool(new Vector2Int(0, 0), out int threatCount);
            
            // Assert
            Assert.AreEqual(ScoutResult.NoUsesRemaining, result);
            Assert.AreEqual(0, threatCount);
        }

        [Test]
        public void UseScoutTool_SameOriginTwice_ReturnsAlreadyScoutedWithoutConsumingUses()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(0, 0), TileContent.Threat } };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            session.UseScoutTool(new Vector2Int(1, 1), out _);

            // Act
            ScoutResult result = session.UseScoutTool(new Vector2Int(1, 1), out int threatCount);

            // Assert : 같은 칸은 다시 정찰하지 않고, 정찰 횟수도 한 번만 줄어든다
            Assert.AreEqual(ScoutResult.AlreadyScouted, result);
            Assert.AreEqual(0, threatCount);
            Assert.AreEqual(config.ScoutToolLimit - 1, session.RemainingScoutToolUses);
        }

        [Test]
        public void UseScoutTool_SameOriginAfterLastUse_ReturnsAlreadyScoutedNotNoUsesRemaining()
        {
            // Arrange : 정찰을 한 번만 쓸 수 있고, 그 한 번을 이미 썼다
            MinigameGrid grid = BuildGrid(3, 3, new Dictionary<Vector2Int, TileContent>());
            MinigameSession session = new MinigameSession(grid, WithScoutToolLimit(1));
            session.UseScoutTool(new Vector2Int(1, 1), out _);

            // Act
            ScoutResult sameOrigin = session.UseScoutTool(new Vector2Int(1, 1), out _);
            ScoutResult otherOrigin = session.UseScoutTool(new Vector2Int(0, 0), out _);

            // Assert : 같은 칸은 "이미 정찰한 칸", 새 칸은 "남은 횟수 없음"이다
            Assert.AreEqual(ScoutResult.AlreadyScouted, sameOrigin);
            Assert.AreEqual(ScoutResult.NoUsesRemaining, otherOrigin);
            Assert.AreEqual(0, session.RemainingScoutToolUses);
        }

        [Test]
        public void UseScoutTool_OverlappingButDifferentOrigin_Succeeds()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(0, 0), TileContent.Threat } };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, WithScoutToolLimit(2));
            session.UseScoutTool(new Vector2Int(1, 1), out _);

            // Act : 범위가 겹쳐도 누른 칸이 다르면 새 정찰이다
            ScoutResult result = session.UseScoutTool(new Vector2Int(0, 1), out int threatCount);

            // Assert
            Assert.AreEqual(ScoutResult.Success, result);
            Assert.AreEqual(1, threatCount);
            Assert.AreEqual(0, session.RemainingScoutToolUses);
        }

        [Test]
        public void UseScoutTool_SessionAlreadyFailed_ReturnsSessionNotInProgress()
        {
            // Arrange
            MinigameBoardConfig oneHitConfig = WithAllowedThreatHits(1);
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(1, 0), TileContent.Threat } };
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, oneHitConfig);

            // 허용 위협 횟수가 1이므로 위협 타일 하나를 열면 손상도가 100%가 되어 실패한다
            session.UseDestructiveTool(new Vector2Int(1, 0), DestructiveToolType.Safe);
            Assert.AreEqual(SessionState.Failed, session.State);
            
            // Act
            ScoutResult result = session.UseScoutTool(new Vector2Int(0, 0), out int threatCount);
            
            // Assert
            Assert.AreEqual(ScoutResult.SessionNotInProgress, result);
            Assert.AreEqual(0, threatCount);
        }
        
        // ==========================
        //      게임 종료 조건 테스트
        // ==========================

        [Test]
        public void UseDestructiveTool_RevealedAllPolyominoes_SetStateToSucceeded()
        {
            // Arrange
            MinigameGrid grid = BuildGrid(2, 2, new Dictionary<Vector2Int, TileContent>());
            MinigameSession session = new MinigameSession(grid, config);
            
            // Act: 기본으로 세팅되는 우하단 dot 폴리오미노를 개봉
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert
            Assert.IsTrue(grid.GetTile(1, 1).IsRevealed);
            Assert.AreEqual(SessionState.Succeeded, session.State);
            Assert.AreEqual(DestroyResult.Success, result);
        }

        [Test]
        public void UseDestructiveTool_RevealedLastTarget_NoRemainingUses_SetStateToSucceeded()
        {
            // Arrange
            MinigameBoardConfig oneUseConfig = WithDestructiveToolLimit(1);
            MinigameGrid grid = BuildGrid(2, 2, new Dictionary<Vector2Int, TileContent>());
            MinigameSession session = new MinigameSession(grid, oneUseConfig);
            
            // Act
            DestroyResult result = session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);
            
            // Assert
            Assert.IsTrue(grid.GetTile(1, 1).IsRevealed);
            Assert.AreEqual(0, session.RemainingDestructiveToolUses);
            Assert.AreEqual(SessionState.Succeeded, session.State);
            Assert.AreEqual(DestroyResult.Success, result);
        }
        
        // ==============================
        //      도움 타일 연쇄와 손상도
        // ==============================

        [Test]
        public void UseDestructiveTool_ThreatRevealedByHelperChain_DoesNotIncreaseDamageGauge()
        {
            // Arrange: 도움 타일이 가로줄(y = 1)을 열도록 세로 방향 미개봉 타일을 줄여 둔다
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(1, 1), TileContent.Helper },
                { new Vector2Int(0, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            grid.GetTile(1, 0).Reveal();

            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);

            // Assert: 위협은 열리지만 손상도는 그대로다
            Assert.IsTrue(grid.GetTile(0, 1).IsRevealed);
            Assert.AreEqual(0f, session.DamageGauge, 0.0001f);
        }

        [Test]
        public void UseDestructiveTool_ThreatInDirectAttackAreaAndHelperLine_CountsOnce()
        {
            // Arrange: 공격 범위가 위협(0, 1)을 직접 치고, 같은 시행의 도움 타일 연쇄 줄에도 위협이 들어 있다
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(1, 1), TileContent.Helper },
                { new Vector2Int(0, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);

            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Attack);

            // Assert: 직접 타격으로 한 번만 반영된다
            Assert.AreEqual(1f / 3f, session.DamageGauge, 0.0001f);
        }

        [Test]
        public void UseDestructiveTool_DirectThreatAndDifferentChainThreat_CountsOnlyDirectThreat()
        {
            // Arrange: 5*3 그리드. 공격 범위 안의 위협(1, 0)은 직접 타격으로, 범위 밖의 위협(3, 1)은 도움 타일 가로줄 연쇄로 열린다.
            // 도움 타일이 열릴 때 가로줄 미개봉 4칸 > 세로줄 2칸이라 가로줄이 선택되고, 더미 목표(4, 2)는 그 줄 밖에 있다.
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(1, 1), TileContent.Helper },
                { new Vector2Int(1, 0), TileContent.Threat },
                { new Vector2Int(3, 1), TileContent.Threat }
            };
            MinigameGrid grid = BuildGrid(5, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);

            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Attack);

            // Assert: 두 위협 모두 열리지만 손상도는 직접 타격 한 번분만 오른다
            Assert.IsTrue(grid.GetTile(1, 0).IsRevealed);
            Assert.IsTrue(grid.GetTile(3, 1).IsRevealed);
            Assert.AreEqual(1f / 3f, session.DamageGauge, 0.0001f);
        }

        [Test]
        public void UseDestructiveTool_ReinforcedThreatStrippedDirectlyThenRevealedByChain_DoesNotIncreaseDamageGauge()
        {
            // Arrange: 공격의 직접 타격은 위협(0, 1)의 강화만 벗기고, 같은 시행의 도움 타일 연쇄가 그 위협을 연다
            Dictionary<Vector2Int, (TileContent, bool)> layout = new Dictionary<Vector2Int, (TileContent, bool)>
            {
                { new Vector2Int(1, 1), (TileContent.Helper, false) },
                { new Vector2Int(0, 1), (TileContent.Threat, true) }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);

            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Attack);

            // Assert: 연쇄로 열린 것으로 보고 손상도를 올리지 않는다(플레이어에게 유리하게)
            Assert.IsTrue(grid.GetTile(0, 1).IsRevealed);
            Assert.AreEqual(0f, session.DamageGauge, 0.0001f);
        }

        // ==============================
        //      정성 보너스 타일 집계
        // ==============================

        [Test]
        public void UseDestructiveTool_BonusTileRevealed_IncreasesRevealedBonusTileCount()
        {
            // Arrange
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(0, 0), TileContent.Bonus } };
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, config);

            // Act
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);

            // Assert: 보너스만 세고 손상도는 오르지 않는다
            Assert.AreEqual(1, session.RevealedBonusTileCount);
            Assert.AreEqual(0f, session.DamageGauge, 0.0001f);
        }

        [Test]
        public void UseDestructiveTool_ReinforcedBonusTile_CountsOnlyWhenRevealed()
        {
            // Arrange
            Dictionary<Vector2Int, (TileContent, bool)> layout = new Dictionary<Vector2Int, (TileContent, bool)>
                { { new Vector2Int(0, 0), (TileContent.Bonus, true) } };
            MinigameGrid grid = BuildGrid(2, 2, layout);
            MinigameSession session = new MinigameSession(grid, config);

            // Act 1: 첫 타격은 강화만 벗긴다
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);

            // Assert 1
            Assert.AreEqual(0, session.RevealedBonusTileCount);

            // Act 2: 두 번째 타격에서 열린다
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);

            // Assert 2
            Assert.AreEqual(1, session.RevealedBonusTileCount);
        }

        [Test]
        public void UseDestructiveTool_BonusRevealedByHelperChain_CountsBonus()
        {
            // Arrange: 도움 타일이 가로줄(y = 1)을 열도록 세로 방향 미개봉 타일을 줄여 둔다
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
            {
                { new Vector2Int(1, 1), TileContent.Helper },
                { new Vector2Int(0, 1), TileContent.Bonus }
            };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            grid.GetTile(1, 0).Reveal();

            // Act
            session.UseDestructiveTool(new Vector2Int(1, 1), DestructiveToolType.Safe);

            // Assert
            Assert.IsTrue(grid.GetTile(0, 1).IsRevealed);
            Assert.AreEqual(1, session.RevealedBonusTileCount);
        }

        [Test]
        public void UseDestructiveTool_AlreadyRevealedBonusInArea_DoesNotCountAgain()
        {
            // Arrange: 3*3이라 더미 목표(2, 2)는 공격 범위에 들어가지 않는다
            Dictionary<Vector2Int, TileContent> layout = new Dictionary<Vector2Int, TileContent>
                { { new Vector2Int(0, 0), TileContent.Bonus } };
            MinigameGrid grid = BuildGrid(3, 3, layout);
            MinigameSession session = new MinigameSession(grid, config);
            session.UseDestructiveTool(new Vector2Int(0, 0), DestructiveToolType.Safe);

            // Act: 이미 열린 보너스(0, 0)를 포함하는 공격 파괴
            session.UseDestructiveTool(new Vector2Int(1, 0), DestructiveToolType.Attack);

            // Assert
            Assert.AreEqual(1, session.RevealedBonusTileCount);
        }

        // ==============
        //      헬퍼들
        // ==============
        
        private int CountTiles(MinigameGrid grid, Func<Tile, bool> predicate)
        {
            int count = 0;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int y = 0; y < grid.Height; y++)
                {
                    if (predicate(grid.GetTile(x, y)))
                    {
                        count++;
                    }
                }
            }
            
            return count;
        }

        /// <summary>
        /// 세션이 알리는 타일 결과를 모으는 리스트를 만든다. 도구를 쓰기 전에 불러야 한다.
        /// </summary>
        /// <remarks>
        /// 어댑터처럼 이미 열려 있던 칸(AlreadyRevealed)은 뺀다. 리스트는 도구를 쓸 때마다 이어서 채워진다.
        /// </remarks>
        private static List<TileRevealResult> CollectRevealResults(MinigameSession session)
        {
            List<TileRevealResult> results = new List<TileRevealResult>();

            session.TileRevealAttempted += r =>
            {
                if (r.Outcome == RevealOutcome.AlreadyRevealed) return;
                results.Add(r);
            };

            return results;
        }

        private MinigameGrid BuildGrid(int width, int height, Dictionary<Vector2Int, TileContent> layout,
            IReadOnlyList<PolyominoGroup> groups = null)
        {
            Dictionary<Vector2Int, (TileContent, bool)> expandedLayout =
                layout.ToDictionary(kvp => kvp.Key, kvp => (kvp.Value, false));
            
            return BuildGrid(width, height, expandedLayout, groups);
        }
        
        private MinigameGrid BuildGrid(int width, int height, Dictionary<Vector2Int, (TileContent Content, bool IsReinforced)> layout,
            IReadOnlyList<PolyominoGroup> groups = null)
        {
            Tile[,] tiles = new Tile[width, height];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Vector2Int coord = new Vector2Int(x, y);
                    
                    // Key가 없는 경우 tileInfo에 기본값을 채움.
                    // Content의 기본값은 Empty(열거형의 첫번째 값), bool의 기본값은 false
                    // 따라서 layout으로 지정하지 않은 좌표에 대해서는 내용물이 없는 일반 타일을 설치
                    layout.TryGetValue(coord, out var tileInfo);
                    
                    tiles[x, y] = new Tile(tileInfo.Content, tileInfo.IsReinforced);
                }
            }
            
            // 폴리오미노 그룹이 지정되지 않았다면(null이라면) 오른쪽 최상단에 한칸짜리 더미 폴리오미노 생성
            // EvaluateEndCondition의 AreAllPolyominoesExcavated()가 리스트가 비어 있으면 true를 반환하기 때문
            // 테스트에 폴리오미노가 필요하지 않아서 지정하지 않은 경우에, 폴리오미노가 없어서 바로 Succeeded 상태가 되는 것을 방지하기 위함
            IReadOnlyList<PolyominoGroup> finalGroups = groups ?? new List<PolyominoGroup>
            {
                new PolyominoGroup(PolyominoShape.Dot,
                    new List<Vector2Int> { new Vector2Int(width - 1, height - 1) })
            };
            
            return new MinigameGrid(tiles, finalGroups);
        }
        
        private MinigameBoardConfig WithDestructiveToolLimit(int limit)
        {
            return new MinigameBoardConfig(
                width: config.Width, height: config.Height,
                shapeCount: config.ShapeCount, shapeCellTotal: config.ShapeCellTotal,
                threatTileCount: config.ThreatTileCount, helperTileCount: config.HelperTileCount, bonusTileCount: config.BonusTileCount,
                reinforcedOnShapeCount: config.ReinforcedOnShapeCount, reinforcedOnFieldCount: config.ReinforcedOnFieldCount,
                destructiveToolLimit: limit, scoutToolLimit: config.ScoutToolLimit,
                allowedThreatHits: config.AllowedThreatHits
            );
        }
        
        private MinigameBoardConfig WithScoutToolLimit(int limit)
        {
            return new MinigameBoardConfig(
                width: config.Width, height: config.Height,
                shapeCount: config.ShapeCount, shapeCellTotal: config.ShapeCellTotal,
                threatTileCount: config.ThreatTileCount, helperTileCount: config.HelperTileCount, bonusTileCount: config.BonusTileCount,
                reinforcedOnShapeCount: config.ReinforcedOnShapeCount, reinforcedOnFieldCount: config.ReinforcedOnFieldCount,
                destructiveToolLimit: config.DestructiveToolLimit, scoutToolLimit: limit,
                allowedThreatHits: config.AllowedThreatHits
            );
        }
        
        private MinigameBoardConfig WithAllowedThreatHits(int limit)
        {
            return new MinigameBoardConfig(
                width: config.Width, height: config.Height,
                shapeCount: config.ShapeCount, shapeCellTotal: config.ShapeCellTotal,
                threatTileCount: config.ThreatTileCount, helperTileCount: config.HelperTileCount, bonusTileCount: config.BonusTileCount,
                reinforcedOnShapeCount: config.ReinforcedOnShapeCount, reinforcedOnFieldCount: config.ReinforcedOnFieldCount,
                destructiveToolLimit: config.DestructiveToolLimit, scoutToolLimit: config.ScoutToolLimit,
                allowedThreatHits: limit
            );
        }
    }
}