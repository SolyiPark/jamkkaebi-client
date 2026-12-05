using System;

namespace Jamkkaebi.Scripts.Gameplay.Purification
{
    /// <summary>
    /// 건물 한 채. 정산이 지급한 건물이나 작업대 조회의 보유 건물이다. 한 시대의 유물을 모두 깨우면 그 시대의 건물을 받고,
    /// 그 시대의 결정을 써서 레벨을 올린다.
    /// </summary>
    public sealed class AwardedBuilding
    {
        /// <summary>건물 번호. 1부터 시작하며 시대 순서와 같다.</summary>
        public int BuildingId { get; }

        /// <summary>건물 이름. 백엔드가 알려 주지 않았으면 null이고, 보이는 쪽이 채운다.</summary>
        public string Name { get; }

        /// <summary>지금 레벨. 처음 받으면 1이다.</summary>
        public int Level { get; }

        /// <summary>최대 레벨. 백엔드가 알려 주지 않았으면 지금 레벨과 같다(더 올릴 수 있는지 모른다).</summary>
        public int MaxLevel { get; }

        /// <exception cref="ArgumentOutOfRangeException">buildingId나 level이 1보다 작거나, maxLevel이 level보다 작은 경우.</exception>
        public AwardedBuilding(int buildingId, string name = null, int level = 1, int? maxLevel = null)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            if (level <= 0) throw new ArgumentOutOfRangeException(nameof(level), "level은 1부터 시작합니다.");
            int max = maxLevel ?? level;
            if (max < level) throw new ArgumentOutOfRangeException(nameof(maxLevel), "maxLevel은 level보다 작을 수 없습니다.");
            BuildingId = buildingId;
            Name = string.IsNullOrWhiteSpace(name) ? null : name;
            Level = level;
            MaxLevel = max;
        }
    }
}
