using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 건물 상세 조회(GET /api/buildings/{buildingId}) 응답에서 건물 상세 화면이 쓰는 부분: 이름, 획득일, 이야기.
    /// </summary>
    /// <remarks>
    /// 응답의 레벨·최대 레벨·시대의 결정 잔액·다음 레벨 정보는 읽지 않는다. 건물 강화는 기획에서 뺐다.
    /// 전시 여부도 읽지 않는다. 이 화면은 놓인 건물을 눌러야 열린다.
    /// </remarks>
    public sealed class BuildingDetail
    {
        public int BuildingId { get; }

        /// <summary>건물 이름. 응답에 없으면 null.</summary>
        public string Name { get; }

        /// <summary>건물에 얽힌 이야기. 응답에 없으면 null.</summary>
        public string Story { get; }

        /// <summary>건물을 받은 때(한국 시간). 응답에 없거나 읽지 못했으면 null.</summary>
        public DateTime? AcquiredAt { get; }

        /// <exception cref="ArgumentOutOfRangeException">buildingId가 1보다 작은 경우.</exception>
        public BuildingDetail(int buildingId, string name, string story, DateTime? acquiredAt)
        {
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId), "buildingId는 1부터 시작합니다.");
            BuildingId = buildingId;
            Name = string.IsNullOrWhiteSpace(name) ? null : name;
            Story = string.IsNullOrWhiteSpace(story) ? null : story;
            AcquiredAt = acquiredAt;
        }

        /// <summary>응답의 data를 읽는다. 이름·이야기·획득일은 없어도 받아들이고 모르는 값으로 둔다.</summary>
        /// <param name="buildingId">조회한 건물. 응답의 buildingId가 이것과 달라야 할 이유가 없다.</param>
        /// <exception cref="FormatException">buildingId가 없거나 조회한 건물과 다른 경우.</exception>
        public static BuildingDetail Parse(JToken data, int buildingId)
        {
            if (data == null || data.Type != JTokenType.Object || data["buildingId"]?.Type != JTokenType.Integer)
                throw new FormatException("건물 상세 응답이 올바르지 않습니다.");
            // 범위를 넘는 수는 정수로 바꾸다 예외가 난다. 긴 정수로 비교해 그런 값도 "다른 건물"로 거른다.
            if ((long)data["buildingId"] != buildingId) throw new FormatException("다른 건물의 상세가 왔습니다.");
            string name = Text(data["name"]);
            return new BuildingDetail(buildingId, string.IsNullOrWhiteSpace(name) ? null : DisplayName.Clean(name), Text(data["story"]),
                ExhibitionServerSnapshot.KoreanTime(data["acquiredAt"]));
        }

        private static string Text(JToken token) => token?.Type == JTokenType.String ? (string)token : null;
    }
}
