using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 서버에 보내지 못한 채 남긴 홈의 배치. 남긴 때와 격자 크기, 도깨비·건물·받침대마다의 기준 칸, 건물과 받침대의 좌우 방향을 담는다.
    /// </summary>
    /// <remarks>
    /// 서버의 전시관 응답·요청에는 변경 시각이 없어 서버 배치와 어느 쪽이 새것인지 비교하지 못한다.
    /// 그래서 남긴 것을 최근으로 보되, 남긴 지 <see cref="Lifetime"/>이 넘은 것은 쓰지 않는다.
    /// 계정을 알아볼 값(친구 코드, 토큰)은 담지 않는다.
    /// </remarks>
    public sealed class ExhibitionPendingLayout
    {
        /// <summary>파일 형식의 판. 다른 판은 읽지 않는다.</summary>
        public const int Version = 1;

        /// <summary>남긴 배치를 쓰는 기한. 하루.</summary>
        public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

        private const string TimeFormat = "yyyy-MM-ddTHH:mm:ss";

        /// <summary>남긴 때. 게임 시계의 한국 시간이다.</summary>
        public DateTime SavedAt { get; }

        /// <summary>남길 때의 홈 격자 크기. 지금 격자와 다르면 쓰지 않는다.</summary>
        public Vector2Int GridSize { get; }

        /// <summary>놓여 있던 도깨비의 기준 칸(relicId → 칸).</summary>
        public IReadOnlyDictionary<int, Vector2Int> Cells { get; }

        /// <summary>
        /// 놓여 있던 건물의 기준 칸(buildingId → 차지하는 2×2의 왼쪽 위 칸). 건물을 적지 않은 파일(건물 배치가 생기기 전에 남긴 것)이면 null이고,
        /// 그때는 건물 자리를 모르는 것이므로 서버의 건물 배치를 그대로 쓴다. 빈 목록은 건물을 모두 회수한 배치다.
        /// </summary>
        public IReadOnlyDictionary<int, Vector2Int> BuildingCells { get; }

        /// <summary>
        /// 놓여 있던 건물 가운데 좌우로 뒤집어 놓은 것의 buildingId. <see cref="BuildingCells"/>에 없는 건물은 들어 있지 않다.
        /// 건물을 적지 않은 파일이면 비어 있다.
        /// </summary>
        public IReadOnlyCollection<int> FlippedBuildings => _flipped;

        private readonly HashSet<int> _flipped = new HashSet<int>();

        /// <summary>이 건물을 좌우로 뒤집어 놓았는지.</summary>
        public bool IsBuildingFlipped(int buildingId) => _flipped.Contains(buildingId);

        /// <summary>
        /// 놓여 있던 받침대의 자리(relicId → 칸). 받침대를 적지 않은 파일(받침대를 서버와 맞추기 전에 남긴 것)이면 null이고,
        /// 그때는 서버의 받침대 배치를 그대로 쓴다. 빈 목록은 받침대를 모두 회수한 배치다.
        /// </summary>
        public IReadOnlyDictionary<int, Vector2Int> RelicCells { get; }

        private readonly HashSet<int> _flippedRelics = new HashSet<int>();

        /// <summary>이 유물의 받침대를 좌우로 뒤집어 놓았는지.</summary>
        public bool IsRelicFlipped(int relicId) => _flippedRelics.Contains(relicId);

        /// <param name="buildingCells">건물의 기준 칸. 모르면 null.</param>
        /// <param name="flippedBuildings">좌우로 뒤집어 놓은 건물. buildingCells에 없는 것은 버린다.</param>
        /// <param name="relicCells">받침대의 자리. 모르면 null.</param>
        /// <param name="flippedRelics">좌우로 뒤집어 놓은 받침대. relicCells에 없는 것은 버린다.</param>
        /// <exception cref="ArgumentNullException">cells가 null인 경우.</exception>
        public ExhibitionPendingLayout(DateTime savedAt, Vector2Int gridSize, IReadOnlyDictionary<int, Vector2Int> cells,
            IReadOnlyDictionary<int, Vector2Int> buildingCells = null, IEnumerable<int> flippedBuildings = null,
            IReadOnlyDictionary<int, Vector2Int> relicCells = null, IEnumerable<int> flippedRelics = null)
        {
            if (buildingCells != null && flippedBuildings != null)
                foreach (int id in flippedBuildings)
                    if (buildingCells.ContainsKey(id)) _flipped.Add(id);
            if (relicCells != null && flippedRelics != null)
                foreach (int id in flippedRelics)
                    if (relicCells.ContainsKey(id)) _flippedRelics.Add(id);
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            SavedAt = savedAt;
            GridSize = gridSize;
            Cells = Copy(cells);
            BuildingCells = buildingCells == null ? null : Copy(buildingCells);
            RelicCells = relicCells == null ? null : Copy(relicCells);
        }

        private static Dictionary<int, Vector2Int> Copy(IReadOnlyDictionary<int, Vector2Int> cells)
        {
            var copy = new Dictionary<int, Vector2Int>();
            foreach (var pair in cells) copy[pair.Key] = pair.Value;
            return copy;
        }

        /// <summary>지금 홈에 놓인 도깨비·건물·받침대의 배치를 담는다.</summary>
        /// <param name="buildings">놓인 건물. null이면 건물 자리를 모르는 것으로 남긴다.</param>
        /// <param name="relics">놓인 받침대. null이면 받침대 자리를 모르는 것으로 남긴다(받침대를 모르는 옛 서버).</param>
        /// <exception cref="ArgumentNullException">wanderers가 null인 경우.</exception>
        public static ExhibitionPendingLayout Capture(DateTime savedAt, Vector2Int gridSize, IEnumerable<DokkaebiWanderer> wanderers,
            IEnumerable<ExhibitionBuilding> buildings = null, IEnumerable<ExhibitionRelic> relics = null)
        {
            if (wanderers == null) throw new ArgumentNullException(nameof(wanderers));
            var cells = new Dictionary<int, Vector2Int>();
            foreach (var wanderer in wanderers)
                if (wanderer) cells[wanderer.RelicId] = wanderer.PlacementCell;
            Dictionary<int, Vector2Int> buildingCells = null;
            var flipped = new List<int>();
            if (buildings != null)
            {
                buildingCells = new Dictionary<int, Vector2Int>();
                foreach (var building in buildings)
                {
                    if (!building) continue;
                    buildingCells[building.BuildingId] = building.Cell;
                    if (building.Flipped) flipped.Add(building.BuildingId);
                }
            }
            Dictionary<int, Vector2Int> relicCells = null;
            var flippedRelics = new List<int>();
            if (relics != null)
            {
                relicCells = new Dictionary<int, Vector2Int>();
                foreach (var relic in relics)
                {
                    if (!relic) continue;
                    relicCells[relic.RelicId] = relic.Cell;
                    if (relic.Flipped) flippedRelics.Add(relic.RelicId);
                }
            }
            return new ExhibitionPendingLayout(savedAt, gridSize, cells, buildingCells, flipped, relicCells, flippedRelics);
        }

        /// <summary>
        /// 남긴 지 하루 안인지. 남긴 때가 지금보다 하루 넘게 앞서 있어도(시계가 어긋난 채 남김) 쓰지 않는다.
        /// </summary>
        /// <param name="now">게임 시계의 지금(한국 시간).</param>
        public bool IsFresh(DateTime now) => (now - SavedAt).Duration() <= Lifetime;

        /// <summary>파일에 쓸 글.</summary>
        public string ToJson()
        {
            var spirits = new JArray();
            var ids = new List<int>(Cells.Keys);
            ids.Sort();
            foreach (int id in ids)
                spirits.Add(new JObject { ["relicId"] = id, ["x"] = Cells[id].x, ["y"] = Cells[id].y });
            var root = new JObject
            {
                ["version"] = Version,
                ["savedAt"] = SavedAt.ToString(TimeFormat, CultureInfo.InvariantCulture),
                ["grid"] = new JObject { ["width"] = GridSize.x, ["height"] = GridSize.y },
                ["spirits"] = spirits
            };
            // 건물은 뒤에 더한 항목이다. 판을 올리지 않아, 건물이 없던 때의 파일도 그대로 읽는다.
            if (BuildingCells != null)
            {
                var buildings = new JArray();
                var buildingIds = new List<int>(BuildingCells.Keys);
                buildingIds.Sort();
                foreach (int id in buildingIds)
                {
                    var row = new JObject { ["buildingId"] = id, ["x"] = BuildingCells[id].x, ["y"] = BuildingCells[id].y };
                    // 방향도 뒤에 더한 항목이다. 뒤집은 건물에만 적어, 방향이 없던 때의 파일과 같은 글이 나온다.
                    if (_flipped.Contains(id)) row["flipped"] = true;
                    buildings.Add(row);
                }
                root["buildings"] = buildings;
            }
            // 받침대도 뒤에 더한 항목이다. 판을 올리지 않고, 받침대를 모를 때는 적지 않는다.
            if (RelicCells != null)
            {
                var relics = new JArray();
                var relicIds = new List<int>(RelicCells.Keys);
                relicIds.Sort();
                foreach (int id in relicIds)
                {
                    var row = new JObject { ["relicId"] = id, ["x"] = RelicCells[id].x, ["y"] = RelicCells[id].y };
                    if (_flippedRelics.Contains(id)) row["flipped"] = true;
                    relics.Add(row);
                }
                root["relics"] = relics;
            }
            return root.ToString(Formatting.None);
        }

        /// <summary>파일의 글을 읽는다.</summary>
        /// <exception cref="FormatException">글이 깨졌거나 판이 다르거나, 칸이 격자 밖이거나 같은 도깨비·건물·받침대가 두 번 적힌 경우.</exception>
        public static ExhibitionPendingLayout Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("남긴 배치가 비어 있습니다.");
            JObject root;
            try
            {
                // 날짜 모양의 글을 날짜형으로 바꿔 읽지 않게 한다. 남긴 때는 정해 둔 형식의 글로만 받는다.
                root = JsonConvert.DeserializeObject<JObject>(json, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
            }
            catch (JsonException error) { throw new FormatException("남긴 배치를 읽지 못했습니다.", error); }
            if (root == null) throw new FormatException("남긴 배치가 비어 있습니다.");

            if (Int(root["version"], "version") != Version) throw new FormatException("남긴 배치의 형식 판이 다릅니다.");
            JToken saved = root["savedAt"];
            if (saved == null || saved.Type != JTokenType.String
                || !DateTime.TryParseExact((string)saved, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime savedAt))
                throw new FormatException("남긴 때를 읽지 못했습니다.");
            if (!(root["grid"] is JObject grid)) throw new FormatException("격자 크기가 없습니다.");
            var size = new Vector2Int(Int(grid["width"], "grid.width"), Int(grid["height"], "grid.height"));
            if (size.x <= 0 || size.y <= 0) throw new FormatException("격자 크기가 올바르지 않습니다.");
            if (!(root["spirits"] is JArray spirits)) throw new FormatException("도깨비 목록이 없습니다.");

            var cells = new Dictionary<int, Vector2Int>();
            foreach (JToken spirit in spirits)
            {
                if (!(spirit is JObject row)) throw new FormatException("도깨비 항목이 올바르지 않습니다.");
                int id = Int(row["relicId"], "relicId");
                var cell = new Vector2Int(Int(row["x"], "x"), Int(row["y"], "y"));
                if (cell.x < 0 || cell.y < 0 || cell.x >= size.x || cell.y >= size.y) throw new FormatException("격자 밖의 칸이 적혀 있습니다.");
                if (cells.ContainsKey(id)) throw new FormatException("같은 도깨비가 두 번 적혀 있습니다.");
                cells[id] = cell;
            }

            Dictionary<int, Vector2Int> buildingCells = null;
            var flipped = new List<int>();
            JToken buildingRows = root["buildings"];
            if (buildingRows != null)
            {
                if (!(buildingRows is JArray buildings)) throw new FormatException("건물 목록이 올바르지 않습니다.");
                buildingCells = new Dictionary<int, Vector2Int>();
                foreach (JToken building in buildings)
                {
                    if (!(building is JObject row)) throw new FormatException("건물 항목이 올바르지 않습니다.");
                    int id = Int(row["buildingId"], "buildingId");
                    var cell = new Vector2Int(Int(row["x"], "x"), Int(row["y"], "y"));
                    // 건물은 기준 칸에서 2×2를 차지한다. 그 칸이 모두 격자 안이어야 한다.
                    if (cell.x < 0 || cell.y < 0 || cell.x > size.x - ExhibitionPlaceable.BuildingSize
                        || cell.y > size.y - ExhibitionPlaceable.BuildingSize)
                        throw new FormatException("격자 밖의 건물 칸이 적혀 있습니다.");
                    if (buildingCells.ContainsKey(id)) throw new FormatException("같은 건물이 두 번 적혀 있습니다.");
                    buildingCells[id] = cell;
                    JToken flip = row["flipped"];
                    if (flip == null) continue;
                    if (flip.Type != JTokenType.Boolean) throw new FormatException("건물의 방향 값이 올바르지 않습니다.");
                    if ((bool)flip) flipped.Add(id);
                }
            }
            Dictionary<int, Vector2Int> relicCells = null;
            var flippedRelics = new List<int>();
            JToken relicRows = root["relics"];
            if (relicRows != null)
            {
                if (!(relicRows is JArray relics)) throw new FormatException("받침대 목록이 올바르지 않습니다.");
                relicCells = new Dictionary<int, Vector2Int>();
                foreach (JToken relic in relics)
                {
                    if (!(relic is JObject row)) throw new FormatException("받침대 항목이 올바르지 않습니다.");
                    int id = Int(row["relicId"], "relicId");
                    var cell = new Vector2Int(Int(row["x"], "x"), Int(row["y"], "y"));
                    if (cell.x < 0 || cell.y < 0 || cell.x >= size.x || cell.y >= size.y) throw new FormatException("격자 밖의 받침대 칸이 적혀 있습니다.");
                    if (relicCells.ContainsKey(id)) throw new FormatException("같은 받침대가 두 번 적혀 있습니다.");
                    relicCells[id] = cell;
                    JToken flip = row["flipped"];
                    if (flip == null) continue;
                    if (flip.Type != JTokenType.Boolean) throw new FormatException("받침대의 방향 값이 올바르지 않습니다.");
                    if ((bool)flip) flippedRelics.Add(id);
                }
            }
            return new ExhibitionPendingLayout(savedAt, size, cells, buildingCells, flipped, relicCells, flippedRelics);
        }

        private static int Int(JToken token, string name)
        {
            if (token == null || token.Type != JTokenType.Integer) throw new FormatException($"{name} 값이 정수가 아닙니다.");
            // long으로 바꾸면 그 범위도 넘는 수에서 OverflowException이 난다. 글로 읽어 범위를 넘는 수를 모두 걸러 낸다.
            if (!int.TryParse(token.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                throw new FormatException($"{name} 값이 너무 큽니다.");
            return value;
        }
    }
}
