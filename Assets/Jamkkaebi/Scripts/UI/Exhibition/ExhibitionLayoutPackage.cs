using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    public static class ExhibitionLayoutPackage
    {
        /// <summary>전체 교체 PUT를 위해 관리하지 않는 서버 배치를 보존한다.</summary>
        /// <param name="draft">All managed objects, including unplaced objects to remove from the server layout.</param>
        /// <param name="serverExhibition">
        /// Current grid and owned spirit/building lists, including displayed positions to preserve for unmanaged objects.
        /// 받침대 목록(<c>relics</c>)은 받침대를 아는 서버만 준다. 없으면 받침대(RELIC)는 보유 목록에 없는 것으로 보고 거부한다.
        /// </param>
        /// <returns>An items payload for full replacement, with only placed managed objects and displayed unmanaged objects.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="draft"/> is null.</exception>
        /// <exception cref="FormatException">Required grid, ownership, or position fields are missing or invalid, or server IDs repeat.</exception>
        /// <exception cref="InvalidOperationException">Grids differ or are nonpositive; managed identities are invalid, unsupported, duplicated, or unowned; placed objects are rotated, a spirit is flipped, or objects are not the server's size (spirit 1×1, building 2×2, pedestal 1×1); or final cells overlap or lie outside the grid.</exception>
        /// <remarks>JSON access and conversion errors propagate, including overflow when integers exceed Int32 range.</remarks>
        public static JObject Build(ExhibitionLayoutDraft draft, JToken serverExhibition)
        {
            if (draft == null) throw new ArgumentNullException(nameof(draft));
            var grid = serverExhibition?["grid"];
            if (grid == null || grid["width"]?.Type != JTokenType.Integer || grid["height"]?.Type != JTokenType.Integer)
                throw new FormatException("서버 격자 응답이 올바르지 않습니다.");
            var size = new Vector2Int((int)grid["width"], (int)grid["height"]);
            if (size != draft.GridSize || size.x <= 0 || size.y <= 0)
                throw new InvalidOperationException($"격자 불일치: 클라이언트 {draft.GridSize.x}×{draft.GridSize.y}, 서버 {size.x}×{size.y}");
            var owned = new HashSet<string>();
            var preserved = new Dictionary<string, JObject>();
            ReadOwned(serverExhibition["spirits"], "SPIRIT", "relicId", owned, preserved);
            ReadOwned(serverExhibition["buildings"], "BUILDING", "buildingId", owned, preserved);
            // 받침대는 뒤에 더해진 목록이다. 없는 응답(옛 서버)이면 받침대를 하나도 보유하지 않은 것으로 읽는다.
            var pedestals = serverExhibition["relics"];
            if (pedestals != null && pedestals.Type != JTokenType.Null)
                ReadOwned(pedestals, ExhibitionPlaceable.RelicType, "relicId", owned, preserved);
            var managed = new HashSet<string>();
            var items = new JArray();
            foreach (var obj in draft.Objects)
            {
                if (obj == null || obj.ServerId <= 0) throw new InvalidOperationException("서버 ID가 없는 더미 객체는 저장할 수 없습니다.");
                if (obj.Type != ExhibitionPlaceable.SpiritType && obj.Type != ExhibitionPlaceable.BuildingType
                    && obj.Type != ExhibitionPlaceable.RelicType)
                    throw new InvalidOperationException("지원하지 않는 객체 종류입니다.");
                if (!managed.Add(obj.Key)) throw new InvalidOperationException("동일 서버 객체를 중복 배치할 수 없습니다: " + obj.Key);
                if (!owned.Contains(obj.Key)) throw new InvalidOperationException("보유 목록에 없는 객체입니다: " + obj.Key);
                preserved.Remove(obj.Key);
                if (!obj.Placed) continue;
                if (obj.Footprint != FootprintOf(obj.Type) || obj.QuarterTurns != 0)
                    throw new InvalidOperationException("현재 서버는 도깨비 1×1, 건물 2×2, 받침대 1×1, 회전 0의 배치만 보존할 수 있습니다.");
                // 서버는 건물과 받침대의 좌우 방향만 가진다. 도깨비의 방향은 저장하지 않는다.
                if (obj.Flipped && !HasFacing(obj.Type))
                    throw new InvalidOperationException("좌우 방향은 건물과 받침대에만 저장할 수 있습니다.");
                items.Add(Item(obj.Type, obj.ServerId, obj.Cell, obj.Flipped));
            }
            foreach (var row in preserved.Values) items.Add(row);
            // 서버와 같은 검사다. 좌표는 차지하는 칸의 왼쪽 위 칸이고, 차지하는 칸이 모두 격자 안이며 서로 겹치지 않아야 한다.
            var cells = new HashSet<Vector2Int>();
            foreach (JObject item in items)
            {
                var cell = new Vector2Int((int)item["x"], (int)item["y"]);
                var footprint = FootprintOf((string)item["type"]);
                // 좌표에 칸 수를 더하면 아주 큰 좌표에서 넘쳐 음수가 되어 검사를 지나간다. 격자 쪽에서 뺀 값과 비교한다.
                if (cell.x < 0 || cell.y < 0 || cell.x > size.x - footprint.x || cell.y > size.y - footprint.y)
                    throw new InvalidOperationException("배치가 격자 밖에 있습니다.");
                for (int x = 0; x < footprint.x; x++)
                    for (int y = 0; y < footprint.y; y++)
                        if (!cells.Add(cell + new Vector2Int(x, y)))
                            throw new InvalidOperationException("보존할 서버 배치 또는 다른 객체와 위치가 겹칩니다.");
            }
            return new JObject { ["items"] = items };
        }

        /// <summary>서버가 좌우 방향을 저장하는 종류인지. 건물과 받침대.</summary>
        private static bool HasFacing(string type) =>
            type == ExhibitionPlaceable.BuildingType || type == ExhibitionPlaceable.RelicType;

        /// <summary>서버가 종류마다 정한 칸 수. 도깨비·받침대 1×1, 건물 2×2.</summary>
        private static Vector2Int FootprintOf(string type) => type == ExhibitionPlaceable.BuildingType
            ? new Vector2Int(ExhibitionPlaceable.BuildingSize, ExhibitionPlaceable.BuildingSize) : Vector2Int.one;

        /// <summary>
        /// 서버 배치 PUT에 허용된 필드만 포함한 항목을 만듭니다. 도깨비는 type·id·x·y, 건물과 받침대는 여기에 좌우 방향(flipped)을 더합니다.
        /// </summary>
        private static JObject Item(string type, int id, Vector2Int cell, bool flipped)
        {
            var item = new JObject { ["type"] = type, ["id"] = id, ["x"] = cell.x, ["y"] = cell.y };
            if (HasFacing(type)) item["flipped"] = flipped;
            return item;
        }

        /// <summary>서버 보유 목록을 검증하고 현재 표시 중인 배치를 보존 목록으로 수집합니다.</summary>
        private static void ReadOwned(JToken rows, string type, string idField,
            HashSet<string> owned, Dictionary<string, JObject> preserved)
        {
            if (!(rows is JArray)) throw new FormatException("서버 보유 목록이 없습니다.");
            foreach (var row in rows)
            {
                if (row[idField]?.Type != JTokenType.Integer || row["displayed"]?.Type != JTokenType.Boolean)
                    throw new FormatException("서버 객체 응답이 올바르지 않습니다.");
                int id = (int)row[idField]; string key = type + ":" + id;
                if (id <= 0 || !owned.Add(key)) throw new FormatException("서버 객체 ID가 중복되거나 잘못되었습니다.");
                if (!(bool)row["displayed"]) continue;
                var pos = row["position"];
                if (pos?["x"]?.Type != JTokenType.Integer || pos["y"]?.Type != JTokenType.Integer)
                    throw new FormatException("서버 배치 좌표가 없습니다.");
                // 홈이 다루지 않는 건물·받침대도 서버가 가진 방향 그대로 다시 보낸다. 방향이 없는 응답(옛 서버)은 기본 방향이다.
                bool flipped = row["flipped"]?.Type == JTokenType.Boolean && (bool)row["flipped"];
                preserved.Add(key, Item(type, id, new Vector2Int((int)pos["x"], (int)pos["y"]), flipped));
            }
        }
    }
}
