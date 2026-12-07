using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 전시관에 놓을 수 있는 보유 객체 하나. 도깨비·건물·유물이 같은 모양을 쓴다.
    /// Type과 ServerId는 서버 배치 항목의 type·id와 같다.
    /// </summary>
    /// <remarks>
    /// 유물(<see cref="RelicType"/>)은 받침대에 올린 유물이고 ServerId는 복원한 유물의 relicId다. 같은 relicId의 도깨비(SPIRIT)와 따로 놓인다.
    /// 받침대 목록을 주는 서버에만 보낸다(<see cref="ExhibitionLayoutCapture"/>). 옛 서버와 모의 모드에서는 놓은 자리가 Play 세션 동안만 남는다.
    /// </remarks>
    public sealed class ExhibitionPlaceable
    {
        public const string SpiritType = "SPIRIT";
        public const string BuildingType = "BUILDING";
        /// <summary>받침대에 올린 유물. 서버 배치의 RELIC(1×1, 좌우 방향 있음)이다.</summary>
        public const string RelicType = "RELIC";

        /// <summary>서버가 정한 건물 한 변의 칸 수(2×2).</summary>
        public const int BuildingSize = 2;

        /// <summary><see cref="SpiritType"/>, <see cref="BuildingType"/>, <see cref="RelicType"/> 가운데 하나.</summary>
        public string Type { get; }

        /// <summary>도깨비·유물이면 relicId, 건물이면 buildingId.</summary>
        public int ServerId { get; }

        public string DisplayName { get; }

        /// <summary>종류와 서버 ID를 합친 식별자. <see cref="ExhibitionObjectData.Key"/>와 같은 형식이다.</summary>
        public string Key => Type + ":" + ServerId;

        public bool IsSpirit => Type == SpiritType;

        public bool IsBuilding => Type == BuildingType;

        public bool IsRelic => Type == RelicType;

        /// <summary>
        /// 격자에서 차지하는 칸 수. 도깨비·유물은 1×1, 건물은 2×2이고 서버의 배치 검사와 같다.
        /// 기준 칸에서 두 축의 양의 방향으로 펼친다(서버 좌표의 왼쪽 위 칸이 기준 칸이다).
        /// </summary>
        public Vector2Int Footprint => IsBuilding ? new Vector2Int(BuildingSize, BuildingSize) : Vector2Int.one;

        /// <exception cref="ArgumentException">종류가 정해진 값이 아니거나 서버 ID가 1보다 작은 경우.</exception>
        public ExhibitionPlaceable(string type, int serverId, string displayName)
        {
            if (type != SpiritType && type != BuildingType && type != RelicType)
                throw new ArgumentException("지원하지 않는 객체 종류입니다: " + type, nameof(type));
            if (serverId <= 0) throw new ArgumentException("서버 ID는 1부터 시작합니다.", nameof(serverId));
            Type = type; ServerId = serverId;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? Key : displayName;
        }
    }
}
