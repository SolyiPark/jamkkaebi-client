using System;
using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ServerContractTests
    {
        /// <summary>친구 코드가 서버의 허용 문자 집합과 일치하는지 검증합니다.</summary>
        [TestCase(" H2 RX-9KTA ", true)]
        [TestCase("H2RX0KTA", false)]
        [TestCase("H2RX1KTA", false)]
        [TestCase("H2RXIKTA", false)]
        [TestCase("H2RXLKTA", false)]
        [TestCase("H2RXOKTA", false)]
        public void FriendCodeUsesServerAlphabet(string code, bool valid)
        { Assert.AreEqual(valid, FriendsPreviewState.IsValidCode(code)); }

        /// <summary>API 오류와 선택적인 data 필드를 구분하고 잘못된 응답을 거부하는지 검증합니다.</summary>
        [Test]
        public void EnvelopeSeparatesErrorsFromOptionalData()
        {
            var error = ServerApiResult.Parse("{\"success\":false,\"code\":\"F008\",\"message\":\"친구가 아닙니다\"}", 403);
            Assert.IsFalse(error.Success); Assert.IsNull(error.Data); Assert.AreEqual("F008", error.Code);
            var empty = ServerApiResult.Parse("{\"success\":true,\"code\":\"BLOCK_REMOVED\"}", 200);
            Assert.IsTrue(empty.Success); Assert.IsNull(empty.Data);
            Assert.Throws<FormatException>(() => ServerApiResult.Parse("{\"success\":true,\"code\":\"OK\"}", 500));
            Assert.Throws<FormatException>(() => ServerApiResult.Parse("{\"friends\":[]}", 200));
        }
        /// <summary>미저장 전시의 생략 필드와 소유자 코드 정규화를 검증합니다.</summary>
        [Test]
        public void EmptySnapshotOmitsGridAndCaptureTimeAndCodeIsNormalized()
        {
            var snapshot = ServerExhibitionBackend.ParseSnapshot(JObject.Parse("{\"owner\":{\"friendCode\":\"H2RX9KTA\"},\"spirits\":[],\"buildings\":[],\"giftState\":\"DONE_TODAY\",\"visitRewardAvailable\":false}"));
            var session = new ExhibitionVisitSession();
            Assert.IsTrue(session.Complete(session.Begin("h2rx-9kta"), snapshot));
            Assert.IsFalse(snapshot.HasGrid); Assert.IsNull(snapshot.CapturedAt); Assert.IsFalse(snapshot.VisitRewardAvailable);
            Assert.AreEqual("DONE_TODAY", snapshot.GiftState);
        }

        /// <summary>불완전한 행만 경고와 함께 제외하고 나머지 배치와 7×7 좌표를 유지합니다.</summary>
        [Test]
        public void SnapshotSkipsMalformedRowsWithoutDiscardingOtherObjects()
        {
            var payload = SnapshotPayload();
            ((JArray)payload["spirits"]).Add(new JObject { ["relicId"] = 3 });
            ((JArray)payload["buildings"]).Add(JValue.CreateNull());
            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            Assert.AreEqual(2, snapshot.Placements.Count);
            Assert.AreEqual(2, snapshot.ParseWarnings.Count);
            var scene = new ExhibitionVisitScene(snapshot);
            Assert.AreEqual(2, scene.Objects.Count);
            Assert.AreEqual(2, scene.Warnings.Count);
            Assert.IsFalse(scene.Objects.Any(obj => obj.Unknown));
            Assert.AreEqual(new UnityEngine.Vector2Int(2, 4), snapshot.Placements[0].Anchor);
        }

        /// <summary>문자열 이름만 선택하고 사용할 이름이 없는 행을 제외해도 다른 정상 배치는 보존합니다.</summary>
        [TestCase("{}", "\"정상 유물명\"", "정상 유물명")]
        [TestCase("[]", "\"정상 유물명\"", "정상 유물명")]
        [TestCase("123", "\"정상 유물명\"", "정상 유물명")]
        [TestCase("true", "\"정상 유물명\"", "정상 유물명")]
        [TestCase("null", "\"정상 유물명\"", "정상 유물명")]
        [TestCase("{}", "[]", null)]
        [TestCase("null", "123", null)]
        [TestCase("\"말발굽\"", "\"정상 유물명\"", "말발굽")]
        [TestCase("\"말발굽\"", "{}", "말발굽")]
        public void SnapshotSelectsOnlyStringNamesAndPreservesOtherPlacements(string spiritNameJson, string realNameJson, string expectedName)
        {
            var payload = SnapshotPayload();
            var spirits = (JArray)payload["spirits"];
            var normalSpirit = (JObject)spirits[0].DeepClone();
            normalSpirit["relicId"] = 2; normalSpirit["spiritName"] = "정상 도깨비";
            spirits.Add(normalSpirit);
            spirits[0]["spiritName"] = JToken.Parse(spiritNameJson);
            spirits[0]["realName"] = JToken.Parse(realNameJson);

            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            Assert.AreEqual(expectedName == null ? 2 : 3, snapshot.Placements.Count);
            Assert.AreEqual(expectedName == null ? 1 : 0, snapshot.ParseWarnings.Count);
            Assert.AreEqual("정상 도깨비", snapshot.Placements.Single(row => !row.IsBuilding && row.Id == 2).Name);
            Assert.AreEqual("석굴암", snapshot.Placements.Single(row => row.IsBuilding && row.Id == 1).Name);
            if (expectedName == null) Assert.IsFalse(snapshot.Placements.Any(row => !row.IsBuilding && row.Id == 8));
            else Assert.AreEqual(expectedName, snapshot.Placements.Single(row => !row.IsBuilding && row.Id == 8).Name);
        }

        /// <summary>개별 행 오류와 달리 격자·소유자·배열 등 최상위 계약 오류는 패키지 전체를 거부합니다.</summary>
        [Test]
        public void SnapshotRejectsMalformedTopLevelFields()
        {
            var payload = SnapshotPayload();
            payload["grid"]["width"] = "7";
            Assert.Throws<FormatException>(() => ServerExhibitionBackend.ParseSnapshot(payload));
            payload = SnapshotPayload(); payload["spirits"] = new JObject();
            Assert.Throws<FormatException>(() => ServerExhibitionBackend.ParseSnapshot(payload));
            payload = SnapshotPayload(); payload["visitRewardAvailable"] = "true";
            Assert.Throws<FormatException>(() => ServerExhibitionBackend.ParseSnapshot(payload));
            payload = SnapshotPayload(); payload.Remove("grid");
            // 개별 행이 모두 손상돼도 원래 배치 목록이 있었다면 최상위 격자를 요구합니다.
            payload["spirits"] = new JArray(new JObject()); payload["buildings"] = new JArray();
            Assert.Throws<FormatException>(() => ServerExhibitionBackend.ParseSnapshot(payload));
        }

        /// <summary>JSON 파서가 만든 날짜 토큰과 날짜 문자열 모두 동일한 한국 시간 형식으로 표시합니다.</summary>
        [TestCase("2026-11-05T01:30:00Z", "2026-11-05 10:30")]
        [TestCase("2026-11-05T10:30:00+09:00", "2026-11-05 10:30")]
        [TestCase("2026-11-05T10:30:00", "2026-11-05 10:30")]
        [TestCase("잘못된 시각", null)]
        [TestCase("0001-01-01T00:00:00", null)]
        [TestCase("9999-12-31T23:59:59Z", null)]
        public void SnapshotCaptureTimeHasStableDisplayFormat(string capturedAt, string expected)
        {
            var payload = SnapshotPayload(); payload["capturedAt"] = capturedAt;
            Assert.AreEqual(expected, ServerExhibitionBackend.ParseSnapshot(payload).CapturedAt);
            var parsed = JObject.Parse(payload.ToString());
            Assert.AreEqual(expected, ServerExhibitionBackend.ParseSnapshot(parsed).CapturedAt);
        }

        /// <summary>건물의 좌우 방향은 참일 때만 뒤집힘으로 읽고, 값이 없는 옛 스냅샷이나 참·거짓이 아닌 값은 기본 방향입니다.</summary>
        [TestCase("true", true)]
        [TestCase("false", false)]
        [TestCase(null, false)]
        [TestCase("null", false)]
        [TestCase("\"true\"", false)]
        [TestCase("1", false)]
        public void SnapshotReadsBuildingFlipOnlyFromBooleanTrue(string flippedJson, bool expected)
        {
            var payload = SnapshotPayload();
            if (flippedJson != null) payload["buildings"][0]["flipped"] = JToken.Parse(flippedJson);
            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            Assert.AreEqual(0, snapshot.ParseWarnings.Count);
            Assert.AreEqual(expected, snapshot.Placements.Single(row => row.IsBuilding).Flipped);
            Assert.IsFalse(snapshot.Placements.Single(row => !row.IsBuilding).Flipped);
        }

        /// <summary>건물의 레벨은 읽지 않으므로 레벨이 없거나 숫자가 아니어도 그 건물을 그립니다.</summary>
        [TestCase(null)]
        [TestCase("\"2\"")]
        public void SnapshotKeepsBuildingsWithoutUsableLevel(string levelJson)
        {
            var payload = SnapshotPayload();
            if (levelJson == null) ((JObject)payload["buildings"][0]).Remove("level");
            else payload["buildings"][0]["level"] = JToken.Parse(levelJson);
            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            Assert.AreEqual(0, snapshot.ParseWarnings.Count);
            Assert.AreEqual("석굴암", snapshot.Placements.Single(row => row.IsBuilding).Name);
        }

        /// <summary>
        /// 받침대(relics)는 같은 relicId의 도깨비와 따로 1×1 RELIC 배치로 읽고, 손상된 행만 경고와 함께 뺍니다.
        /// relics가 없는 옛 응답에는 받침대가 없고, 목록이 배열이 아니면 응답 전체를 거부합니다.
        /// </summary>
        [Test]
        public void SnapshotReadsPedestalsAndSkipsMalformedRows()
        {
            Assert.IsFalse(ServerExhibitionBackend.ParseSnapshot(SnapshotPayload()).Placements.Any(row => row.IsRelic));

            var payload = SnapshotPayload();
            payload["relics"] = JArray.Parse(@"[
                {'relicId': 5, 'era': '고려', 'realName': '상감 청자 매병', 'position': {'x': 6, 'y': 6}, 'flipped': true},
                {'relicId': 8, 'position': {'x': 0, 'y': 6}, 'flipped': 'yes'},
                {'relicId': 9},
                null]");
            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);
            var relics = snapshot.Placements.Where(row => row.IsRelic).ToList();
            Assert.AreEqual(2, relics.Count);
            Assert.AreEqual("RELIC:5", relics[0].Key);
            Assert.AreEqual("상감 청자 매병", relics[0].Name);
            Assert.AreEqual(new UnityEngine.Vector2Int(6, 6), relics[0].Anchor);
            Assert.AreEqual(UnityEngine.Vector2Int.one, relics[0].Size);
            Assert.IsTrue(relics[0].Flipped);
            Assert.IsFalse(relics[1].Flipped, "참·거짓이 아니면 기본 방향");
            Assert.IsFalse(string.IsNullOrEmpty(relics[1].Name), "이름이 없으면 홈의 유물 이름을 쓴다");
            Assert.IsTrue(snapshot.Placements.Any(row => row.IsSpirit && row.Id == 8), "같은 relicId의 도깨비와 따로 읽는다");
            Assert.AreEqual(2, snapshot.ParseWarnings.Count);

            payload["relics"] = 3;
            Assert.Throws<FormatException>(() => ServerExhibitionBackend.ParseSnapshot(payload));
        }

        /// <summary>서버의 최소 정상 전시 응답을 검사마다 독립적으로 만듭니다.</summary>
        /// <summary>손님(나)의 방문 기록이 없는 응답(옛 서버)도 전시를 그대로 읽고, 방문 기록은 모르는 값으로 둡니다.</summary>
        [Test]
        public void SnapshotWithoutTheVisitorsRecordKeepsTheExhibitionAndAnUnknownVisitor()
        {
            var snapshot = ServerExhibitionBackend.ParseSnapshot(SnapshotPayload());

            Assert.AreEqual(2, snapshot.Placements.Count);
            Assert.AreSame(Jamkkaebi.Scripts.Gameplay.Npc.Dialogue.SpiritVisitor.Unknown, snapshot.Visitor);
        }

        /// <summary>
        /// 방문 기록은 도깨비의 손님 인사에만 쓰므로 형식이 달라도 전시를 거부하지 않습니다. 날짜가 하나라도 잘못되면 방문한 날들 전체를
        /// 모르는 값으로 두어 방문 횟수를 줄여 세지 않고, 방문한 날 수는 0 이상의 정수만, 닉네임은 비지 않은 문자열만 읽습니다.
        /// </summary>
        [TestCase("['2026-12-08', '2026-12-01']", "2", "'도토리'", 2, 2, "도토리")]
        [TestCase("['2026-12-08', '어제']", "2", "'도토리'", -1, 2, "도토리")]
        [TestCase("['2026-12-08', 20261201]", "2", "'도토리'", -1, 2, "도토리")]
        [TestCase("'2026-12-08'", "2", "'도토리'", -1, 2, "도토리")]
        [TestCase("[]", "0", "'도토리'", 0, 0, "도토리")]
        [TestCase("null", "-1", "'  '", -1, -1, null)]
        [TestCase("null", "'2'", "7", -1, -1, null)]
        [TestCase("null", "2.5", "null", -1, -1, null)]
        [TestCase("null", "3000000000", "'<b>도토리</b>'", -1, -1, "b도토리/b")]
        [TestCase("null", "9223372036854775808", "null", -1, -1, null)]
        [TestCase("null", "-3", "null", -1, -1, null)]
        public void SnapshotReadsTheVisitorsRecordLeniently(string datesJson, string daysJson, string nicknameJson,
            int expectedDates, int expectedDays, string expectedNickname)
        {
            var payload = SnapshotPayload();
            payload["recentVisitDates"] = JToken.Parse(datesJson);
            payload["recentVisitDays"] = JToken.Parse(daysJson);
            payload["visitorNickname"] = JToken.Parse(nicknameJson);

            var snapshot = ServerExhibitionBackend.ParseSnapshot(payload);

            Assert.AreEqual(2, snapshot.Placements.Count, "방문 기록이 잘못돼도 전시는 그대로다");
            Assert.AreEqual(0, snapshot.ParseWarnings.Count);
            var visitor = snapshot.Visitor;
            if (expectedDates < 0) Assert.IsNull(visitor.VisitDates);
            else Assert.AreEqual(expectedDates, visitor.VisitDates.Count);
            Assert.AreEqual(expectedDays < 0 ? (int?)null : expectedDays, visitor.RecentVisitDays);
            Assert.AreEqual(expectedNickname, visitor.Nickname);
        }

        private static JObject SnapshotPayload() => JObject.Parse(@"{
            'owner': {'friendCode': 'H2RX9KTA'},
            'spirits': [{'relicId': 8, 'spiritName': '말발굽', 'position': {'x': 2, 'y': 4}, 'awakeningStage': 'AWAKENED'}],
            'buildings': [{'buildingId': 1, 'name': '석굴암', 'position': {'x': 1, 'y': 1}, 'level': 2}],
            'grid': {'width': 7, 'height': 7}, 'giftState': 'AVAILABLE', 'visitRewardAvailable': true
        }");
    }
}
