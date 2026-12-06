using System;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>건물의 다음 레벨(서버 NextLevelView). 최대 레벨이면 이 값이 없다.</summary>
    public sealed class BuildingNextLevel
    {
        /// <summary>올라갈 레벨.</summary>
        public int Level { get; }

        /// <summary>그 레벨로 올리는 데 드는 정성. 비용이 아직 정해지지 않았으면 null이고, 그동안은 올릴 수 없다.</summary>
        public int? Cost { get; }

        /// <summary>지금 가진 정성으로 올릴 수 있는지(서버 판정).</summary>
        public bool Affordable { get; }

        /// <exception cref="ArgumentOutOfRangeException">level이 2보다 작거나 cost가 음수인 경우.</exception>
        public BuildingNextLevel(int level, int? cost, bool affordable)
        {
            if (level < 2) throw new ArgumentOutOfRangeException(nameof(level), "다음 레벨은 2 이상입니다.");
            if (cost < 0) throw new ArgumentOutOfRangeException(nameof(cost), "비용은 0 이상입니다.");
            Level = level;
            Cost = cost;
            Affordable = affordable && cost.HasValue;
        }
    }

    /// <summary>건물 상세(GET /api/buildings/{buildingId})에서 작업대의 건물 강화 화면이 쓰는 부분.</summary>
    public sealed class BuildingLevelInfo
    {
        public int BuildingId { get; }

        /// <summary>건물 이름. 백엔드가 주지 않았으면 null이고, 보이는 쪽이 도감 이름으로 채운다.</summary>
        public string Name { get; }

        public int Level { get; }
        public int MaxLevel { get; }

        /// <summary>가진 정성.</summary>
        public int Balance { get; }

        /// <summary>다음 레벨. 최대 레벨이면 null.</summary>
        public BuildingNextLevel Next { get; }

        /// <exception cref="ArgumentOutOfRangeException">번호·레벨이 1보다 작거나, 최대 레벨이 레벨보다 작거나, 정성이 음수이거나,
        /// 다음 레벨이 지금 레벨 + 1이 아니거나, 최대 레벨이 아닌데 다음 레벨이 없는 경우.</exception>
        public BuildingLevelInfo(int buildingId, string name, int level, int maxLevel, int balance, BuildingNextLevel next)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            if (level <= 0) throw new ArgumentOutOfRangeException(nameof(level), "level은 1부터 시작합니다.");
            if (maxLevel < level) throw new ArgumentOutOfRangeException(nameof(maxLevel), "maxLevel은 level보다 작을 수 없습니다.");
            if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance), "정성은 0 이상입니다.");
            if (next != null && next.Level != level + 1)
                throw new ArgumentOutOfRangeException(nameof(next), "다음 레벨은 지금 레벨 + 1이어야 합니다.");
            if ((next == null) != (level >= maxLevel))
                throw new ArgumentOutOfRangeException(nameof(next), "최대 레벨일 때만 다음 레벨이 없습니다.");
            BuildingId = buildingId;
            Name = string.IsNullOrWhiteSpace(name) ? null : name;
            Level = level;
            MaxLevel = maxLevel;
            Balance = balance;
            Next = next;
        }

        /// <summary>강화 응답을 반영한 상세. 이름·최대 레벨은 그대로 두고 레벨·정성·다음 레벨만 바꾼다.</summary>
        /// <exception cref="ArgumentNullException">result가 null인 경우.</exception>
        public BuildingLevelInfo With(BuildingLevelUpResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            return new BuildingLevelInfo(BuildingId, Name, result.Level, MaxLevel, result.Balance, result.Next);
        }
    }

    /// <summary>건물 강화 결과(POST /api/buildings/{buildingId}/level-up).</summary>
    public sealed class BuildingLevelUpResult
    {
        /// <summary>강화 뒤의 레벨.</summary>
        public int Level { get; }

        /// <summary>이번에 쓴 정성. 같은 목표 레벨로 다시 보낸 요청이면(이미 올랐음) 0이다.</summary>
        public int Spent { get; }

        /// <summary>강화 뒤에 남은 정성.</summary>
        public int Balance { get; }

        /// <summary>다음 레벨. 최대 레벨이면 null.</summary>
        public BuildingNextLevel Next { get; }

        /// <exception cref="ArgumentOutOfRangeException">
        /// level이 1보다 작거나, spent·balance가 음수이거나, next의 레벨이 level + 1이 아닌 경우.
        /// </exception>
        public BuildingLevelUpResult(int level, int spent, int balance, BuildingNextLevel next)
        {
            if (level <= 0) throw new ArgumentOutOfRangeException(nameof(level), "level은 1부터 시작합니다.");
            // 맞지 않는 다음 레벨을 여기서 막아야 매퍼가 형식 오류로 바꾼다. 그냥 두면 화면이 With에서 예외를 맞는다.
            if (next != null && next.Level != level + 1)
                throw new ArgumentOutOfRangeException(nameof(next), "다음 레벨은 지금 레벨 + 1이어야 합니다.");
            if (spent < 0) throw new ArgumentOutOfRangeException(nameof(spent), "쓴 정성은 0 이상입니다.");
            if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance), "정성은 0 이상입니다.");
            Level = level;
            Spent = spent;
            Balance = balance;
            Next = next;
        }
    }
}
