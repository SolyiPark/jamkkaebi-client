using System;
using System.Collections.Generic;
using System.Globalization;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 내 전시관 조회(GET /api/exhibition) 응답에서 홈이 쓰는 부분: 보유 도깨비와 놓인 도깨비의 자리, 보유 건물과 놓인 건물의 기준 칸·좌우 방향,
    /// 받침대로 놓을 수 있는 유물과 놓인 받침대의 자리·좌우 방향, 그리고 서버의 날짜·시각과 내 닉네임.
    /// </summary>
    /// <remarks>
    /// 숨긴 도깨비도 주인의 홈에는 놓인 것으로 읽는다. 숨김은 친구에게 보이지 않게 할 뿐 배치를 유지하기 때문이다.
    /// 서버 좌표는 차지하는 칸의 왼쪽 위 칸 기준이고 격자 칸으로 그대로 쓴다. 다른 크기의 격자로 줄이거나 보정하지 않는다.
    /// </remarks>
    public sealed class ExhibitionServerSnapshot
    {
        // 서버 시각으로 받는 글의 형식. 초와 소수 초, 시간대 표시는 없어도 된다.
        private static readonly string[] FullTimeFormats =
            { "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd'T'HH:mmK" };

        /// <summary>보유한 도깨비 전부. 놓이지 않은 것도 들어 있다.</summary>
        public IReadOnlyList<ExhibitionPlaceable> Spirits { get; }

        /// <summary>놓인 도깨비의 relicId와 자리.</summary>
        public IReadOnlyDictionary<int, Vector2Int> SpiritCells { get; }

        /// <summary>보유한 건물 전부. 놓이지 않은 것도 들어 있다. 응답의 레벨은 읽지 않는다.</summary>
        public IReadOnlyList<ExhibitionPlaceable> Buildings { get; }

        /// <summary>놓인 건물의 buildingId와 기준 칸(차지하는 2×2의 왼쪽 위 칸).</summary>
        public IReadOnlyDictionary<int, Vector2Int> BuildingAnchors { get; }

        /// <summary>놓인 건물 가운데 좌우로 뒤집어 놓은 것의 buildingId. 방향이 없는 응답(옛 서버)이면 비어 있다.</summary>
        public IReadOnlyCollection<int> FlippedBuildings => _flippedBuildings;

        private readonly HashSet<int> _flippedBuildings;

        /// <summary>이 건물을 좌우로 뒤집어 놓았는지.</summary>
        public bool IsBuildingFlipped(int buildingId) => _flippedBuildings.Contains(buildingId);

        /// <summary>
        /// 받침대로 놓을 수 있는 유물(복원을 마친 유물) 전부. 놓이지 않은 것도 들어 있다.
        /// 응답에 받침대 목록이 없으면(받침대를 모르는 옛 서버) null이다. 그때 받침대는 서버로 보내지도 불러오지도 않는다.
        /// </summary>
        public IReadOnlyList<ExhibitionPlaceable> Relics { get; }

        /// <summary>놓인 받침대의 relicId와 자리. 받침대 목록이 없는 응답이면 비어 있다.</summary>
        public IReadOnlyDictionary<int, Vector2Int> RelicCells { get; }

        private readonly HashSet<int> _flippedRelics;

        /// <summary>이 유물의 받침대를 좌우로 뒤집어 놓았는지.</summary>
        public bool IsRelicFlipped(int relicId) => _flippedRelics.Contains(relicId);

        /// <summary>서버의 오늘(한국 달력 날짜, 자정). 응답에 없거나 읽지 못했으면 null.</summary>
        public DateTime? Today { get; }

        /// <summary>응답을 만든 순간의 서버 시각(한국 시간). 응답에 없거나 읽지 못했으면 null.</summary>
        public DateTime? Now { get; }

        /// <summary>내 닉네임. 응답에 없으면 null.</summary>
        public string Nickname { get; }

        private ExhibitionServerSnapshot(List<ExhibitionPlaceable> spirits, Dictionary<int, Vector2Int> spiritCells,
            List<ExhibitionPlaceable> buildings, Dictionary<int, Vector2Int> buildingAnchors, HashSet<int> flippedBuildings,
            List<ExhibitionPlaceable> relics, Dictionary<int, Vector2Int> relicCells, HashSet<int> flippedRelics,
            DateTime? today, DateTime? now, string nickname)
        {
            Spirits = spirits.AsReadOnly(); SpiritCells = spiritCells;
            Buildings = buildings.AsReadOnly(); BuildingAnchors = buildingAnchors; _flippedBuildings = flippedBuildings;
            Relics = relics?.AsReadOnly(); RelicCells = relicCells; _flippedRelics = flippedRelics;
            Today = today; Now = now; Nickname = nickname;
        }

        /// <summary>응답의 data를 읽는다.</summary>
        /// <param name="gridSize">홈의 격자 크기. 서버 격자와 같아야 한다.</param>
        /// <exception cref="FormatException">
        /// 격자·보유 목록·좌표가 없거나 형식이 다른 경우, relicId가 겹치는 경우, 좌표가 격자 밖인 경우.
        /// 받침대 목록은 없어도 되지만 있으면 같은 규칙으로 읽는다.
        /// </exception>
        /// <exception cref="InvalidOperationException">서버 격자가 홈 격자와 다른 경우.</exception>
        public static ExhibitionServerSnapshot Parse(JToken data, Vector2Int gridSize)
        {
            var grid = data?["grid"];
            if (grid == null || grid["width"]?.Type != JTokenType.Integer || grid["height"]?.Type != JTokenType.Integer)
                throw new FormatException("서버 격자 응답이 올바르지 않습니다.");
            var size = new Vector2Int((int)grid["width"], (int)grid["height"]);
            if (size != gridSize)
                throw new InvalidOperationException($"격자 불일치: 클라이언트 {gridSize.x}×{gridSize.y}, 서버 {size.x}×{size.y}");
            if (!(data["spirits"] is JArray spiritRows) || !(data["buildings"] is JArray buildingRows))
                throw new FormatException("서버 보유 목록이 없습니다.");

            var spirits = new List<ExhibitionPlaceable>();
            var spiritCells = new Dictionary<int, Vector2Int>();
            var seen = new HashSet<int>();
            foreach (var row in spiritRows)
            {
                if (row["relicId"]?.Type != JTokenType.Integer || row["displayed"]?.Type != JTokenType.Boolean)
                    throw new FormatException("서버 도깨비 응답이 올바르지 않습니다.");
                int relicId = (int)row["relicId"];
                if (relicId <= 0 || !seen.Add(relicId)) throw new FormatException("서버 도깨비 ID가 중복되거나 잘못되었습니다.");
                spirits.Add(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, relicId, DisplayName.Clean(Text(row["spiritName"]))));
                if (!(bool)row["displayed"]) continue;
                var cell = Position(row["position"]);
                if (cell.x < 0 || cell.y < 0 || cell.x >= size.x || cell.y >= size.y)
                    throw new FormatException("서버 도깨비 배치가 격자 밖에 있습니다.");
                spiritCells.Add(relicId, cell);
            }

            var buildings = new List<ExhibitionPlaceable>();
            var buildingAnchors = new Dictionary<int, Vector2Int>();
            var flippedBuildings = new HashSet<int>();
            var seenBuildings = new HashSet<int>();
            foreach (var row in buildingRows)
            {
                if (row["buildingId"]?.Type != JTokenType.Integer || row["displayed"]?.Type != JTokenType.Boolean)
                    throw new FormatException("서버 건물 응답이 올바르지 않습니다.");
                int buildingId = (int)row["buildingId"];
                if (buildingId <= 0 || !seenBuildings.Add(buildingId)) throw new FormatException("서버 건물 ID가 중복되거나 잘못되었습니다.");
                // 이름이 없으면 식별자(BUILDING:2)가 목록과 안내에 그대로 나온다. 번호를 붙인 이름으로 대신한다.
                string name = DisplayName.Clean(Text(row["name"]));
                buildings.Add(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, buildingId,
                    string.IsNullOrWhiteSpace(name) ? "건물 " + buildingId : name));
                if (!(bool)row["displayed"]) continue;
                var corner = Position(row["position"]);
                // 좌표에 칸 수를 더하지 않는다. 아주 큰 좌표에서 넘쳐 음수가 되면 검사를 지나간다.
                if (corner.x < 0 || corner.y < 0 || corner.x > size.x - ExhibitionPlaceable.BuildingSize
                    || corner.y > size.y - ExhibitionPlaceable.BuildingSize)
                    throw new FormatException("서버 건물 배치가 격자 밖에 있습니다.");
                buildingAnchors.Add(buildingId, corner);
                // 방향은 뒤에 더해진 값이다. 없거나 참·거짓이 아니면 기본 방향으로 읽고 배치까지 거부하지 않는다.
                if (row["flipped"]?.Type == JTokenType.Boolean && (bool)row["flipped"]) flippedBuildings.Add(buildingId);
            }
            List<ExhibitionPlaceable> relics = null;
            var relicCells = new Dictionary<int, Vector2Int>();
            var flippedRelics = new HashSet<int>();
            // 받침대 목록은 뒤에 더해졌다. 없으면(옛 서버) null로 두고, 있으면 도깨비·건물과 같이 따진다.
            JToken relicRows = data["relics"];
            if (relicRows != null && relicRows.Type != JTokenType.Null)
            {
                if (!(relicRows is JArray rows)) throw new FormatException("서버 받침대 목록이 올바르지 않습니다.");
                relics = ReadRelics(rows, size, relicCells, flippedRelics);
            }
            // 날짜·시각·닉네임은 대사와 화면 요약에만 쓴다. 없거나 읽지 못해도 배치까지 거부하지 않는다.
            DateTime? now = KoreanTime(data["now"]);
            DateTime? today = CalendarDate(data["today"]) ?? now?.Date;
            string nickname = Text(data["nickname"]);
            return new ExhibitionServerSnapshot(spirits, spiritCells, buildings, buildingAnchors, flippedBuildings,
                relics, relicCells, flippedRelics, today, now,
                string.IsNullOrWhiteSpace(nickname) ? null : DisplayName.Clean(nickname));
        }

        /// <summary>받침대 목록을 읽는다. 이름은 홈의 유물 이름(<see cref="ExhibitionInventory.RelicOf"/>)을 먼저 쓴다.</summary>
        private static List<ExhibitionPlaceable> ReadRelics(JArray rows, Vector2Int size,
            Dictionary<int, Vector2Int> cells, HashSet<int> flipped)
        {
            var relics = new List<ExhibitionPlaceable>();
            var seen = new HashSet<int>();
            foreach (var row in rows)
            {
                if (row["relicId"]?.Type != JTokenType.Integer || row["displayed"]?.Type != JTokenType.Boolean)
                    throw new FormatException("서버 받침대 응답이 올바르지 않습니다.");
                int relicId = (int)row["relicId"];
                if (relicId <= 0 || !seen.Add(relicId)) throw new FormatException("서버 받침대 ID가 중복되거나 잘못되었습니다.");
                relics.Add(ExhibitionInventory.RelicOf(relicId, DisplayName.Clean(Text(row["realName"]))));
                if (!(bool)row["displayed"]) continue;
                var cell = Position(row["position"]);
                if (cell.x < 0 || cell.y < 0 || cell.x >= size.x || cell.y >= size.y)
                    throw new FormatException("서버 받침대 배치가 격자 밖에 있습니다.");
                cells.Add(relicId, cell);
                // 방향이 없거나 참·거짓이 아니면 기본 방향으로 읽는다(건물과 같다).
                if (row["flipped"]?.Type == JTokenType.Boolean && (bool)row["flipped"]) flipped.Add(relicId);
            }
            return relics;
        }

        /// <summary>
        /// 날짜만 있는 값("2026-11-30")을 적힌 달력 날짜 그대로 읽는다. 시각 읽기(<see cref="KoreanTime"/>)에 넣으면
        /// 한국 자정을 UTC로 바꾸며 하루가 밀리므로 따로 읽는다. 문자열로 오든 날짜 토큰으로 오든 같은 날짜가 나온다.
        /// </summary>
        /// <returns>그 날짜의 자정(<see cref="DateTimeKind.Unspecified"/>). 없거나 날짜가 아니면 null.</returns>
        internal static DateTime? CalendarDate(JToken token)
        {
            DateTime date;
            if (token?.Type == JTokenType.Date)
            {
                // 지금 파서는 날짜만 있는 값을 문자열로 두지만, Date 토큰으로 바뀌어 와도 적힌 날짜를 그대로 쓴다.
                object raw = ((JValue)token).Value;
                date = raw is DateTimeOffset offset ? offset.Date : ((DateTime)raw).Date;
            }
            else if (token?.Type != JTokenType.String || !DateTime.TryParseExact((string)token, "yyyy-MM-dd",
                         CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                return null;
            return DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        }

        /// <summary>서버 시각(오프셋 없는 한국 시간, 또는 오프셋이 있는 시각)을 한국 시간으로 읽는다.</summary>
        /// <returns>한국 시간(<see cref="DateTimeKind.Unspecified"/>). 없거나 시각이 아니면 null.</returns>
        internal static DateTime? KoreanTime(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            // 날짜만 있거나("2026-11-30") 시각만 있는("21:34") 글도 느슨한 읽기는 받아들여 자정이나 기기의 오늘 날짜로 채운다.
            // 그런 값이 게임 시계를 덮어쓰지 않도록 날짜와 시각이 모두 적힌 것만 받는다.
            if (token.Type == JTokenType.String && !DateTime.TryParseExact((string)token, FullTimeFormats,
                    CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _))
                return null;
            try { return GameClock.ToKorea(WorkbenchServerMapper.ParseServerTime(token)); }
            // 달력 끝의 시각은 시간대를 옮기다 범위를 벗어난다. 형식이 다른 값과 똑같이 모르는 값으로 둔다.
            catch (Exception error) when (error is FormatException || error is ArgumentOutOfRangeException) { return null; }
        }

        private static Vector2Int Position(JToken position)
        {
            if (position?["x"]?.Type != JTokenType.Integer || position["y"]?.Type != JTokenType.Integer)
                throw new FormatException("서버 배치 좌표가 없습니다.");
            return new Vector2Int((int)position["x"], (int)position["y"]);
        }

        private static string Text(JToken token) => token?.Type == JTokenType.String ? (string)token : null;
    }
}
