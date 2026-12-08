using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Friends
{
    public sealed class ServerExhibitionBackend : IExhibitionBackend
    {
        private readonly JamkkaebiApiClient _client;
        /// <summary>친구 전시 조회와 방문 보상에 사용할 인증 API 클라이언트를 지정합니다.</summary>
        public ServerExhibitionBackend(JamkkaebiApiClient client) { _client = client; }
        /// <summary>대상 친구의 전시 스냅샷을 조회하고 성공 또는 오류 콜백으로 전달합니다.</summary>
        public IEnumerator GetExhibition(string friendCode, Action<ExhibitionSnapshot> completed, Action<string> failed)
        {
            return _client.Send("GET", "/api/friends/" + FriendsServerMapper.CodePath(friendCode) + "/exhibition", null, result =>
            {
                if (!result.Success) { failed(result.Code + ": " + result.Message); return; }
                ExhibitionSnapshot snapshot;
                try { snapshot = ParseSnapshot(result.Data); }
                catch (Exception) { failed("전시 스냅샷 형식이 올바르지 않아요."); return; }
                completed(snapshot);
            });
        }
        /// <summary>전시 조회와 분리한 방문 보상 명령으로 수령 결과를 전달합니다.</summary>
        public IEnumerator ClaimVisitReward(string friendCode, Action<int> completed, Action<string> failed)
        {
            return _client.Send("POST", "/api/friends/" + FriendsServerMapper.CodePath(friendCode) + "/visit-reward", null, result =>
            {
                if (!result.Success) { failed(result.Code + ": " + result.Message); return; }
                if (result.Data?["jeongseongGained"]?.Type != JTokenType.Integer || result.Data?["visitRewardClaimed"]?.Type != JTokenType.Boolean)
                { failed("방문 보상 응답 형식이 올바르지 않아요."); return; }
                // 방문 보상은 정성을 준다. 잔액은 프로필에서만 오므로 받은 양을 더하지 않고 다시 조회하게 한다.
                ServerSession.MarkProfileStale(_client);
                completed((int)result.Data["jeongseongGained"]);
            });
        }
        /// <summary>친구 공개 전시 응답을 배치 목록과 보상 상태로 변환하고 손상된 개별 행은 경고와 함께 제외합니다.</summary>
        public static ExhibitionSnapshot ParseSnapshot(JToken data)
        {
            if (data is not JObject payload || payload["owner"] is not JObject owner)
                throw new FormatException("잘못된 스냅샷입니다.");
            string code = owner["friendCode"]?.Type == JTokenType.String ? (string)owner["friendCode"] : null;
            if (!FriendsPreviewState.IsValidCode(code) || payload["spirits"] is not JArray spirits || payload["buildings"] is not JArray buildings ||
                payload["giftState"]?.Type != JTokenType.String || payload["visitRewardAvailable"]?.Type != JTokenType.Boolean)
                throw new FormatException("잘못된 스냅샷입니다.");
            var rows = new List<SnapshotPlacement>();
            var warnings = new List<string>();
            ReadRows(spirits, false, rows, warnings);
            ReadRows(buildings, true, rows, warnings);
            // 받침대 목록은 뒤에 더해졌다. 없으면(옛 서버·옛 스냅샷) 받침대가 없는 전시로 읽는다.
            int relicCount = 0;
            JToken relicRows = payload["relics"];
            if (relicRows != null && relicRows.Type != JTokenType.Null)
            {
                if (relicRows is not JArray relics) throw new FormatException("잘못된 스냅샷입니다.");
                ReadRelics(relics, rows, warnings);
                relicCount = relics.Count;
            }
            bool hasGrid = payload["grid"] is JObject;
            if (!hasGrid && (spirits.Count != 0 || buildings.Count != 0 || relicCount != 0))
                throw new FormatException("배치가 있는 전시에는 격자 정보가 필요합니다.");
            if (payload["grid"] != null && payload["grid"].Type != JTokenType.Null && !hasGrid)
                throw new FormatException("잘못된 전시 격자입니다.");
            if (hasGrid && (payload["grid"]["width"]?.Type != JTokenType.Integer || payload["grid"]["height"]?.Type != JTokenType.Integer))
                throw new FormatException("잘못된 전시 격자입니다.");
            return new ExhibitionSnapshot(FriendsPreviewState.NormalizeCode(code), rows, hasGrid,
                hasGrid ? (int)payload["grid"]["width"] : 0, hasGrid ? (int)payload["grid"]["height"] : 0,
                FormatCapturedAt(payload["capturedAt"]), (string)payload["giftState"], (bool)payload["visitRewardAvailable"], warnings,
                ReadVisitor(payload));
        }

        /// <summary>
        /// 손님(나)의 방문 기록(visitorNickname·recentVisitDates·recentVisitDays)을 읽는다. 도깨비의 손님 인사에만 쓰는 값이라
        /// 없거나 형식이 달라도 전시를 거부하지 않고 그 값만 모르는 값으로 둔다.
        /// </summary>
        /// <remarks>
        /// 방문한 날들 가운데 하나라도 날짜가 아니면 목록 전체를 모르는 값으로 둔다. 일부만 세면 방문 횟수가 줄어 단골을 처음 온 친구로 맞는다.
        /// 그때 도깨비는 방문한 날 수(recentVisitDays)로 알아본다.
        /// </remarks>
        internal static SpiritVisitor ReadVisitor(JObject payload)
        {
            JToken nicknameToken = payload["visitorNickname"];
            string nickname = nicknameToken?.Type == JTokenType.String ? (string)nicknameToken : null;
            // 내 전시관 응답의 닉네임과 같이 다듬는다. 비었으면 다듬지 않고 모르는 값으로 둔다(다듬으면 '?'가 된다).
            nickname = string.IsNullOrWhiteSpace(nickname) ? null : DisplayName.Clean(nickname);
            List<DateTime> dates = null;
            if (payload["recentVisitDates"] is JArray rows)
            {
                dates = new List<DateTime>(rows.Count);
                foreach (JToken row in rows)
                {
                    DateTime? date = ExhibitionServerSnapshot.CalendarDate(row);
                    if (!date.HasValue) { dates = null; break; }
                    dates.Add(date.Value);
                }
            }
            JToken daysToken = payload["recentVisitDays"];
            int? days = null;
            // long 범위를 넘는 정수도 Integer로 오므로 형변환하지 않고 글자로 읽는다. 음수·범위 밖은 모르는 값으로 둔다.
            if (daysToken is JValue { Type: JTokenType.Integer } daysValue &&
                int.TryParse(daysValue.ToString(CultureInfo.InvariantCulture), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                days = value;
            return nickname == null && dates == null && days == null
                ? SpiritVisitor.Unknown
                : new SpiritVisitor(nickname, dates, days);
        }
        /// <summary>객체별 필수 필드를 검사해 정상 행만 추가하며 최상위 패키지 오류와 구분합니다.</summary>
        private static void ReadRows(JArray source, bool isBuilding, List<SnapshotPlacement> rows, List<string> warnings)
        {
            foreach (var token in source)
            {
                if (token is not JObject row || row["position"] is not JObject position ||
                    row[isBuilding ? "buildingId" : "relicId"]?.Type != JTokenType.Integer ||
                    position["x"]?.Type != JTokenType.Integer || position["y"]?.Type != JTokenType.Integer ||
                    (isBuilding && row["name"]?.Type != JTokenType.String) ||
                    (!isBuilding && row["spiritName"]?.Type != JTokenType.String && row["realName"]?.Type != JTokenType.String))
                {
                    warnings.Add("필수 정보가 없는 배치는 표시하지 않았어요.");
                    continue;
                }
                try
                {
                    string name = isBuilding ? (string)row["name"] :
                        row["spiritName"]?.Type == JTokenType.String ? (string)row["spiritName"] : (string)row["realName"];
                    rows.Add(new SnapshotPlacement(isBuilding, (int)row[isBuilding ? "buildingId" : "relicId"],
                        DisplayName.Clean(name),
                        new Vector2Int((int)position["x"], (int)position["y"]),
                        // 현재 서버(2026-11-15 이후)는 각성 단계를 보내지 않습니다. 없으면 단계 없음(null)으로 두고 행은 유지합니다.
                        isBuilding ? "AWAKENED" : row["awakeningStage"]?.Type == JTokenType.String ? (string)row["awakeningStage"] : null,
                        // 건물의 좌우 방향. 값이 없거나(옛 스냅샷) 참·거짓이 아니면 기본 방향이다. 레벨은 읽지 않는다.
                        isBuilding && row["flipped"]?.Type == JTokenType.Boolean && (bool)row["flipped"]));
                }
                catch (OverflowException) { warnings.Add("값의 범위를 벗어난 배치는 표시하지 않았어요."); }
            }
        }
        /// <summary>받침대 행을 읽는다. 도깨비·건물과 같이 손상된 행은 경고와 함께 빼고 나머지는 그린다.</summary>
        private static void ReadRelics(JArray source, List<SnapshotPlacement> rows, List<string> warnings)
        {
            foreach (var token in source)
            {
                if (token is not JObject row || row["position"] is not JObject position ||
                    row["relicId"]?.Type != JTokenType.Integer ||
                    position["x"]?.Type != JTokenType.Integer || position["y"]?.Type != JTokenType.Integer)
                {
                    warnings.Add("필수 정보가 없는 배치는 표시하지 않았어요.");
                    continue;
                }
                try
                {
                    int relicId = (int)row["relicId"];
                    // 이름은 응답의 실제 유물 이름이다. 없으면 홈의 유물 이름을 쓴다. 잘못된 ID는 방문 화면이 경고와 함께 뺀다.
                    string name = row["realName"]?.Type == JTokenType.String ? (string)row["realName"]
                        : relicId > 0 ? ExhibitionInventory.RelicOf(relicId, null).DisplayName : null;
                    rows.Add(SnapshotPlacement.Relic(relicId, DisplayName.Clean(name),
                        new Vector2Int((int)position["x"], (int)position["y"]),
                        // 방향이 없거나 참·거짓이 아니면 기본 방향이다(건물과 같다).
                        row["flipped"]?.Type == JTokenType.Boolean && (bool)row["flipped"]));
                }
                catch (OverflowException) { warnings.Add("값의 범위를 벗어난 배치는 표시하지 않았어요."); }
            }
        }

        /// <summary>문자열과 JSON 날짜 토큰을 한국 시간의 일관된 표시 형식으로 바꾸고 잘못된 값은 생략합니다.</summary>
        private static string FormatCapturedAt(JToken token)
        {
            try { return FormatValidCapturedAt(token); }
            catch (ArgumentException) { return null; }
        }

        /// <summary>표현 가능한 날짜를 정규화하며 시간대 변환이 날짜 범위를 벗어나면 호출 측에서 생략합니다.</summary>
        private static string FormatValidCapturedAt(JToken token)
        {
            DateTimeOffset value;
            if (token?.Type == JTokenType.Date)
            {
                object raw = ((JValue)token).Value;
                if (raw is DateTimeOffset offset) value = offset;
                else
                {
                    var date = (DateTime)raw;
                    value = date.Kind == DateTimeKind.Unspecified ? new DateTimeOffset(date, TimeSpan.FromHours(9)) : new DateTimeOffset(date);
                }
            }
            else
            {
                if (token?.Type != JTokenType.String || !DateTime.TryParse((string)token, CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out var date)) return null;
                // 오프셋 없는 서버 로컬 시각은 기기의 시간대에 따라 이동시키지 않습니다.
                if (date.Kind == DateTimeKind.Unspecified) value = new DateTimeOffset(date, TimeSpan.FromHours(9));
                else if (!DateTimeOffset.TryParse((string)token, CultureInfo.InvariantCulture, DateTimeStyles.None, out value)) return null;
            }
            return value.ToOffset(TimeSpan.FromHours(9)).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
