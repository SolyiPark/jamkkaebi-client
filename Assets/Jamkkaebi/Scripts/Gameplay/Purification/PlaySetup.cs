using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;

namespace Jamkkaebi.Scripts.Gameplay.Purification
{
    /// <summary>
    /// 미니게임 한 판을 시작하는 데 필요한 값. 정화 시작 응답(서버 PurificationStartResponse)에서 만든다.
    /// 어댑터는 인스펙터 값 대신 이 값으로 판을 연다(4-2).
    /// </summary>
    public sealed class PlaySetup
    {
        /// <summary>정화하는 유물(서버 RelicMaster.id). 초상화 같은 유물별 그림을 고를 때 쓴다.</summary>
        public int RelicId { get; }
        public Phase Phase { get; }
        public MinigameDifficulty Difficulty { get; }
        public SealMedium SealMedium { get; }

        /// <summary>보드 시드. 같은 설정·같은 시드면 같은 보드가 나온다.</summary>
        public long Seed { get; }

        /// <summary>
        /// 서버가 정한 보드(정화 시작 응답의 board). 있으면 어댑터의 난이도 표 대신 이 값으로 판을 만든다.
        /// 모의 백엔드처럼 보드 값이 없으면 null이고, 난이도 표에서 고른다.
        /// </summary>
        public MinigameBoardConfig? Board { get; }

        /// <summary>
        /// 보드가 없을 때(모의 백엔드) 난이도 표에서 고른 보드에 더할 돋보기 수. 건물 레벨 효과를 흉내 낸다.
        /// 서버 보드에는 서버가 이미 더해 보내므로 <see cref="Board"/>가 있으면 쓰지 않는다.
        /// </summary>
        public int ScoutBonus { get; }

        /// <summary>
        /// 보드가 없을 때(모의 백엔드) 난이도 표 보드의 허용 위협 수에 더할 값. 건물의 손상도 완화 효과를 흉내 낸다.
        /// 서버 보드는 서버가 보낸 허용 위협 수를 쓰므로 <see cref="Board"/>가 있으면 쓰지 않는다.
        /// </summary>
        public int ThreatHitBonus { get; }

        /// <summary>
        /// 아직 깨어나지 않은 도깨비라 판에서 모습을 숨기는지(최초 정화). 손상도 게이지 위의 도깨비 초상화를 보이지 않는다.
        /// 깨어날 때 처음 보여 주는 모습을 미리 드러내지 않기 위해서다.
        /// </summary>
        public bool HidesSpirit { get; }

        /// <exception cref="ArgumentOutOfRangeException">relicId가 1보다 작거나 scoutBonus·threatHitBonus가 음수인 경우.</exception>
        public PlaySetup(int relicId, Phase phase, MinigameDifficulty difficulty, SealMedium sealMedium, long seed,
            MinigameBoardConfig? board = null, int scoutBonus = 0, int threatHitBonus = 0, bool hidesSpirit = false)
        {
            if (relicId <= 0) throw new ArgumentOutOfRangeException(nameof(relicId), "relicId는 1부터 시작합니다.");
            if (!Enum.IsDefined(typeof(Phase), phase))
                throw new ArgumentException($"Phase {phase}는 정의되지 않았습니다.", nameof(phase));
            if (!Enum.IsDefined(typeof(MinigameDifficulty), difficulty))
                throw new ArgumentException($"MinigameDifficulty {difficulty}는 정의되지 않았습니다.", nameof(difficulty));
            if (!Enum.IsDefined(typeof(SealMedium), sealMedium))
                throw new ArgumentException($"SealMedium {sealMedium}은 정의되지 않았습니다.", nameof(sealMedium));
            if (scoutBonus < 0) throw new ArgumentOutOfRangeException(nameof(scoutBonus), "돋보기 보너스는 0 이상입니다.");
            if (threatHitBonus < 0) throw new ArgumentOutOfRangeException(nameof(threatHitBonus), "허용 위협 보너스는 0 이상입니다.");
            
            RelicId = relicId;
            Phase = phase;
            Difficulty = difficulty;
            SealMedium = sealMedium;
            Seed = seed;
            Board = board;
            ScoutBonus = scoutBonus;
            ThreatHitBonus = threatHitBonus;
            HidesSpirit = hidesSpirit;
        }
    }
}