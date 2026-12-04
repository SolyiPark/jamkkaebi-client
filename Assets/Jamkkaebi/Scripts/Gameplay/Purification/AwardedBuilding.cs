using System;

namespace Jamkkaebi.Scripts.Gameplay.Purification
{
    /// <summary>정산이 지급한 건물 한 채. 한 시대의 유물을 모두 깨우면 그 시대의 건물을 받는다.</summary>
    public sealed class AwardedBuilding
    {
        /// <summary>건물 번호. 1부터 시작하며 시대 순서와 같다.</summary>
        public int BuildingId { get; }

        /// <summary>건물 이름. 백엔드가 알려 주지 않았으면 null이고, 보이는 쪽이 채운다.</summary>
        public string Name { get; }

        /// <exception cref="ArgumentOutOfRangeException">buildingId가 1보다 작은 경우.</exception>
        public AwardedBuilding(int buildingId, string name = null)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            BuildingId = buildingId;
            Name = string.IsNullOrWhiteSpace(name) ? null : name;
        }
    }
}
