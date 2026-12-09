using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Purification;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>시작한 정화 한 판. 서버 PurificationStartResponse 중 필요한 부분.</summary>
    public sealed class PurificationSession
    {
        /// <summary>결과 보고에 쓰는 1회용 토큰.</summary>
        public string SessionToken { get; }

        public int RelicId { get; }
        public EntryRoute Route { get; }
        public Phase Phase { get; }
        public MinigameDifficulty Difficulty { get; }
        public SealMedium SealMedium { get; }
        public long Seed { get; }

        /// <summary>서버가 정한 보드. 모의 백엔드는 보드를 주지 않아 null이고, 미니게임이 난이도 표에서 고른다.</summary>
        public MinigameBoardConfig? Board { get; }

        /// <summary>보드가 없을 때(모의 백엔드) 난이도 표 보드에 더할 돋보기 수(<see cref="PlaySetup.ScoutBonus"/>).</summary>
        public int ScoutBonus { get; }

        /// <summary>보드가 없을 때(모의 백엔드) 난이도 표 보드의 허용 위협 수에 더할 값(<see cref="PlaySetup.ThreatHitBonus"/>).</summary>
        public int ThreatHitBonus { get; }

        public PurificationSession(string sessionToken, int relicId, EntryRoute route,
            Phase phase, MinigameDifficulty difficulty, SealMedium sealMedium, long seed,
            MinigameBoardConfig? board = null, int scoutBonus = 0, int threatHitBonus = 0)
        {
            if (sessionToken == null) throw new ArgumentNullException(nameof(sessionToken));
            if (sessionToken.Length == 0) throw new ArgumentException("sessionToken이 비어있습니다.", nameof(sessionToken));
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (!Enum.IsDefined(typeof(EntryRoute), route))
                throw new ArgumentException($"정화 진입 경로 {route}는 정의되지 않았습니다.", nameof(route));
            if (!Enum.IsDefined(typeof(Phase), phase))
                throw new ArgumentException($"페이즈 {phase}는 정의되지 않았습니다.", nameof(phase));
            if (!Enum.IsDefined(typeof(MinigameDifficulty), difficulty))
                throw new ArgumentException($"미니게임 난이도 {difficulty}는 정의되지 않았습니다.", nameof(difficulty));
            if (!Enum.IsDefined(typeof(SealMedium), sealMedium))
                throw new ArgumentException($"SealMedium {sealMedium}은 정의되지 않았습니다.", nameof(sealMedium));

            SessionToken = sessionToken;
            RelicId = relicId;
            Route = route;
            Phase = phase;
            Difficulty = difficulty;
            SealMedium = sealMedium;
            Seed = seed;
            if (scoutBonus < 0) throw new ArgumentOutOfRangeException(nameof(scoutBonus), "돋보기 보너스는 0 이상입니다.");
            if (threatHitBonus < 0) throw new ArgumentOutOfRangeException(nameof(threatHitBonus), "허용 위협 보너스는 0 이상입니다.");
            Board = board;
            ScoutBonus = scoutBonus;
            ThreatHitBonus = threatHitBonus;
        }

        public PlaySetup ToSetup()
        {
            // 최초 정화는 도깨비가 아직 깨어나지 않았으므로 판에서 모습을 숨긴다.
            return new PlaySetup(RelicId, Phase, Difficulty, SealMedium, Seed, Board, ScoutBonus, ThreatHitBonus,
                hidesSpirit: Route == EntryRoute.First);
        }
    }
}