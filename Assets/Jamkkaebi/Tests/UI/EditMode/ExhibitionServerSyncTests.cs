using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Step = Jamkkaebi.Scripts.UI.Exhibition.ExhibitionSyncSchedule.Step;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 배치를 서버와 맞추는 판단과 변환을 확인한다: 응답 읽기, 보낼 때 정하기, 막힌 칸, 보낼 묶음.
    /// 실제 HTTP 왕복은 여기서 다루지 않는다.
    /// </summary>
    public sealed class ExhibitionServerSyncTests
    {
        private static readonly Vector2Int Grid = new Vector2Int(7, 7);

        private static JObject Response() => JObject.Parse(@"{
            'grid':{'width':7,'height':7},
            'spirits':[
                {'relicId':2,'spiritName':'달빛','displayed':true,'hidden':false,'position':{'x':1,'y':1}},
                {'relicId':8,'displayed':true,'hidden':true,'position':{'x':4,'y':4}},
                {'relicId':9,'spiritName':'새벽','displayed':false,'hidden':false}],
            'buildings':[
                {'buildingId':1,'name':'석굴암','level':2,'displayed':true,'position':{'x':5,'y':0}},
                {'buildingId':2,'displayed':false}],
            'today':'2026-11-28','now':'2026-11-28T21:00:00','nickname':'발굴자','recentVisitDates':['2026-11-28']}");

        // ---------- 응답 읽기 ----------

        [Test]
        public void SnapshotReadsOwnedSpiritsPlacedCellsAndBuildingFootprints()
        {
            var snapshot = ExhibitionServerSnapshot.Parse(Response(), Grid);

            Assert.That(snapshot.Spirits, Has.Count.EqualTo(3));
            Assert.That(snapshot.Spirits[0].DisplayName, Is.EqualTo("달빛"));
            Assert.That(snapshot.Spirits[1].DisplayName, Is.EqualTo("SPIRIT:8"), "이름이 없으면 키로 대신한다");
            Assert.That(snapshot.SpiritCells, Has.Count.EqualTo(2));
            Assert.That(snapshot.SpiritCells[2], Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(snapshot.SpiritCells[8], Is.EqualTo(new Vector2Int(4, 4)), "숨긴 도깨비도 주인의 홈에는 놓여 있다");
            Assert.That(snapshot.SpiritCells.ContainsKey(9), Is.False);
            Assert.That(snapshot.Buildings, Has.Count.EqualTo(2), "놓지 않은 건물도 보유 목록에 있다");
            Assert.That(snapshot.Buildings[0].IsBuilding, Is.True);
            Assert.That(snapshot.Buildings[0].DisplayName, Is.EqualTo("석굴암"));
            Assert.That(snapshot.Buildings[1].DisplayName, Is.EqualTo("건물 2"), "이름이 없으면 화면에 식별자가 나오지 않게 번호를 붙인 이름으로 대신한다");
            Assert.That(snapshot.BuildingAnchors, Has.Count.EqualTo(1));
            Assert.That(snapshot.BuildingAnchors[1], Is.EqualTo(new Vector2Int(5, 0)));
        }

        [Test]
        public void SnapshotReadsBuildingFacingAndTreatsAMissingOneAsDefault()
        {
            Assert.That(ExhibitionServerSnapshot.Parse(Response(), Grid).FlippedBuildings, Is.Empty, "방향이 없는 응답(옛 서버)");

            var response = Response();
            response["buildings"][0]["flipped"] = true;
            response["buildings"][1]["flipped"] = true;
            var snapshot = ExhibitionServerSnapshot.Parse(response, Grid);
            Assert.That(snapshot.IsBuildingFlipped(1), Is.True);
            Assert.That(snapshot.IsBuildingFlipped(2), Is.False, "놓이지 않은 건물의 방향은 읽지 않는다");
            Assert.That(ExhibitionServerSync.SignatureOf(snapshot), Is.EqualTo("2@1,1;8@4,4;|B:1@5,0f;"));

            response["buildings"][0]["flipped"] = "yes";
            Assert.That(ExhibitionServerSnapshot.Parse(response, Grid).IsBuildingFlipped(1), Is.False, "참·거짓이 아니면 기본 방향으로 읽는다");
        }

        /// <summary>받침대 목록(relics)을 주는 서버의 응답. 2번 받침대는 (0,6)에 뒤집혀 놓여 있고 9번은 놓이지 않았다.</summary>
        private static JObject WithPedestals()
        {
            var response = Response();
            response["relics"] = JArray.Parse(@"[
                {'relicId':2,'era':'삼국','realName':'금동대향로','displayed':true,'position':{'x':0,'y':6},'flipped':true},
                {'relicId':9,'era':'조선','realName':'묘작도','displayed':false}]");
            return response;
        }

        [Test]
        public void SnapshotReadsPedestalsOnlyWhenTheServerSendsThem()
        {
            var old = ExhibitionServerSnapshot.Parse(Response(), Grid);
            Assert.That(old.Relics, Is.Null, "받침대를 모르는 옛 서버");
            Assert.That(old.RelicCells, Is.Empty);

            var snapshot = ExhibitionServerSnapshot.Parse(WithPedestals(), Grid);
            Assert.That(snapshot.Relics, Has.Count.EqualTo(2), "놓지 않은 받침대도 보유 목록에 있다");
            Assert.That(snapshot.Relics[0].Key, Is.EqualTo("RELIC:2"), "같은 relicId의 도깨비(SPIRIT:2)와 따로 센다");
            Assert.That(snapshot.RelicCells, Has.Count.EqualTo(1));
            Assert.That(snapshot.RelicCells[2], Is.EqualTo(new Vector2Int(0, 6)));
            Assert.That(snapshot.IsRelicFlipped(2), Is.True);
            Assert.That(snapshot.IsRelicFlipped(9), Is.False);
            Assert.That(ExhibitionServerSync.SignatureOf(snapshot), Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;|R:2@0,6f;"));
        }

        [TestCase("3")]
        [TestCase("[{'relicId':2}]")]
        [TestCase("[{'relicId':0,'displayed':false}]")]
        [TestCase("[{'relicId':2,'displayed':false},{'relicId':2,'displayed':false}]")]
        [TestCase("[{'relicId':2,'displayed':true}]")]
        [TestCase("[{'relicId':2,'displayed':true,'position':{'x':7,'y':0}}]")]
        public void SnapshotRejectsMalformedPedestals(string relics)
        {
            var response = Response();
            response["relics"] = JToken.Parse(relics);
            Assert.Throws<FormatException>(() => ExhibitionServerSnapshot.Parse(response, Grid));
        }

        [Test]
        public void SnapshotRejectsAnotherGridInsteadOfShrinkingIt()
        {
            var response = Response(); response["grid"]["width"] = 20; response["grid"]["height"] = 20;
            Assert.Throws<InvalidOperationException>(() => ExhibitionServerSnapshot.Parse(response, Grid));
        }

        [TestCase("{}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[{'relicId':2}],'buildings':[]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[{'relicId':2,'displayed':true}],'buildings':[]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[{'relicId':2,'displayed':true,'position':{'x':7,'y':0}}],'buildings':[]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[{'relicId':2,'displayed':false},{'relicId':2,'displayed':false}],'buildings':[]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'displayed':true,'position':{'x':6,'y':0}}]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'displayed':true,'position':{'x':2147483647,'y':0}}]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'displayed':true,'position':{'x':0,'y':2147483646}}]}")]
        [TestCase("{'grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'displayed':false},{'buildingId':1,'displayed':false}]}")]
        public void SnapshotRejectsMalformedResponses(string json)
        {
            Assert.Throws<FormatException>(() => ExhibitionServerSnapshot.Parse(JObject.Parse(json), Grid));
        }

        [Test]
        public void SnapshotRejectsMissingData()
        {
            Assert.Throws<FormatException>(() => ExhibitionServerSnapshot.Parse(null, Grid));
        }

        // ---------- 서버 날짜·시각·닉네임 읽기 ----------

        [Test]
        public void SnapshotReadsServerDateTimeAndNicknameAsKoreanTime()
        {
            var snapshot = ExhibitionServerSnapshot.Parse(Response(), Grid);

            Assert.That(snapshot.Today, Is.EqualTo(new DateTime(2026, 11, 28)));
            Assert.That(snapshot.Now, Is.EqualTo(new DateTime(2026, 11, 28, 21, 0, 0)), "한국 시간 그대로다. UTC로 바꾸지 않는다");
            Assert.That(snapshot.Now.Value.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            Assert.That(snapshot.Nickname, Is.EqualTo("발굴자"));
        }

        [Test]
        public void CalendarDateIsTheSameWhetherItArrivesAsTextOrAsADateToken()
        {
            // 서버 응답이 오는 길이다. JObject.Parse는 시각이 붙은 값만 Date 토큰으로 바꾸고 날짜만 있는 값은 문자열로 둔다.
            // 파서 설정이 바뀌어 Date 토큰으로 와도 같은 날짜여야 하므로 아래에서 두 형태를 모두 본다.
            JToken parsed = JObject.Parse("{'today':'2026-11-30'}")["today"];
            var expected = new DateTime(2026, 11, 30);

            Assert.That(ExhibitionServerSnapshot.CalendarDate(parsed), Is.EqualTo(expected));
            Assert.That(ExhibitionServerSnapshot.CalendarDate(new JValue("2026-11-30")), Is.EqualTo(expected));
            Assert.That(ExhibitionServerSnapshot.CalendarDate(new JValue(new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc))),
                Is.EqualTo(expected), "시각으로 읽어 한국 시간으로 옮기면 하루가 밀린다. 적힌 날짜 그대로 읽는다");
            Assert.That(ExhibitionServerSnapshot.CalendarDate(
                    new JValue(new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.FromHours(9)))), Is.EqualTo(expected));
            Assert.That(ExhibitionServerSnapshot.CalendarDate(parsed).Value.Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        [TestCase("'어제'")]
        [TestCase("'2026-13-40'")]
        [TestCase("20261130")]
        [TestCase("null")]
        public void CalendarDateIsUnknownForValuesThatAreNotADate(string value)
        {
            Assert.That(ExhibitionServerSnapshot.CalendarDate(JObject.Parse("{'today':" + value + "}")["today"]), Is.Null);
            Assert.That(ExhibitionServerSnapshot.CalendarDate(null), Is.Null);
        }

        [Test]
        public void KoreanTimeKeepsTheInstantWhenTheServerSendsAnOffset()
        {
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("2026-11-30T21:34:10")),
                Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10)));
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("2026-11-30T20:00:00+00:00")),
                Is.EqualTo(new DateTime(2026, 12, 1, 5, 0, 0)));
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("방금")), Is.Null);
            Assert.That(ExhibitionServerSnapshot.KoreanTime(null), Is.Null);
        }

        [TestCase("2026-11-30")]
        [TestCase("2026-11")]
        [TestCase("21:34:10")]
        [TestCase("11/30/2026 21:34:10")]
        [TestCase("2026-11-30 21:34:10")]
        [TestCase("")]
        public void TimeWithoutBothDateAndTimeIsUnknown(string now)
        {
            // 느슨하게 읽으면 자정이나 기기의 오늘 날짜로 채워져 유효한 시각처럼 보이는 값들이다.
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue(now)), Is.Null);
            Assert.That(ExhibitionServerSnapshot.KoreanTime(JObject.Parse("{'now':'" + now + "'}")["now"]), Is.Null);
        }

        [Test]
        public void TimeMayOmitSecondsOrCarryFractionsAndAnOffset()
        {
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("2026-11-30T21:34")),
                Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 0)));
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("2026-11-30T21:34:10.123456")),
                Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10).AddTicks(1234560)));
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue("2026-11-30T12:34:10Z")),
                Is.EqualTo(new DateTime(2026, 11, 30, 21, 34, 10)));
        }

        [TestCase("0001-01-01T00:00:00")]
        [TestCase("9999-12-31T23:59:59Z")]
        public void TimeAtTheEdgeOfTheCalendarIsUnknownAndDoesNotRejectTheLayout(string now)
        {
            // 시간대를 옮기면 DateTime 범위를 벗어나는 값이다. 서버 응답이 오는 길(JObject.Parse)과 문자열 둘 다 본다.
            var response = JObject.Parse(Response().ToString());
            response["now"] = JObject.Parse("{'now':'" + now + "'}")["now"];
            Assert.That(ExhibitionServerSnapshot.KoreanTime(response["now"]), Is.Null);
            Assert.That(ExhibitionServerSnapshot.KoreanTime(new JValue(now)), Is.Null);

            var snapshot = ExhibitionServerSnapshot.Parse(response, Grid);

            Assert.That(snapshot.Now, Is.Null);
            Assert.That(snapshot.SpiritCells, Has.Count.EqualTo(2), "시각 하나 때문에 배치까지 거부하지 않는다");
            Assert.That(snapshot.Today, Is.EqualTo(new DateTime(2026, 11, 28)), "today는 따로 읽는다");
        }

        [Test]
        public void SnapshotWithoutClockFieldsStillReadsTheLayout()
        {
            var response = Response();
            response.Remove("today"); response.Remove("now"); response.Remove("nickname");

            var snapshot = ExhibitionServerSnapshot.Parse(response, Grid);

            Assert.That(snapshot.SpiritCells, Has.Count.EqualTo(2), "날짜가 없다고 배치까지 거부하지 않는다");
            Assert.That(snapshot.Today, Is.Null);
            Assert.That(snapshot.Now, Is.Null);
            Assert.That(snapshot.Nickname, Is.Null);
        }

        [Test]
        public void SnapshotFallsBackToTheDateOfNowAndCleansTheNickname()
        {
            var response = Response();
            response["today"] = "언젠가";
            response["now"] = "2026-11-30T00:10:00";
            response["nickname"] = " <b>달\n토끼</b> ";

            var snapshot = ExhibitionServerSnapshot.Parse(response, Grid);

            Assert.That(snapshot.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(snapshot.Nickname, Is.EqualTo("b달 토끼/b"), "꺾쇠와 줄바꿈은 다른 이름과 같은 규칙으로 걷어 낸다");

            response["nickname"] = "   ";
            Assert.That(ExhibitionServerSnapshot.Parse(response, Grid).Nickname, Is.Null, "빈 닉네임은 없는 것으로 읽는다");
        }

        // ---------- 보낼 때 정하기 ----------

        [Test]
        public void ScheduleLoadsFirstThenWaitsAFullIntervalBetweenDecisions()
        {
            var schedule = new ExhibitionSyncSchedule(10, 180);
            Assert.That(schedule.Tick(9, true, "a"), Is.EqualTo(Step.Wait));
            Assert.That(schedule.Tick(10, true, "a"), Is.EqualTo(Step.Load), "첫 차례에는 서버 배치부터 불러온다");
            Assert.That(schedule.Tick(11, true, "a"), Is.EqualTo(Step.Wait));
            Assert.That(schedule.Tick(189.9f, true, "a"), Is.EqualTo(Step.Wait));
            Assert.That(schedule.Tick(190, true, "a"), Is.EqualTo(Step.Load), "불러오지 못했으면 다음 차례에 다시 불러온다");
        }

        [Test]
        public void ScheduleNeverSendsBeforeTheServerLayoutIsLoaded()
        {
            var schedule = new ExhibitionSyncSchedule(0, 180);
            for (int i = 0; i < 5; i++)
                Assert.That(schedule.Tick(i * 180, true, "changed-" + i), Is.EqualTo(Step.Load));
            Assert.That(schedule.Loaded, Is.False);
        }

        [Test]
        public void ScheduleSendsOnlyWhenTheLayoutDiffersFromTheLastSyncedOne()
        {
            var schedule = new ExhibitionSyncSchedule(0, 180);
            schedule.Tick(0, true, "a");
            schedule.MarkLoaded("a");
            Assert.That(schedule.Tick(180, true, "a"), Is.EqualTo(Step.Skip), "불러온 그대로면 보내지 않는다");
            Assert.That(schedule.Tick(360, true, "b"), Is.EqualTo(Step.Send));
            // 저장에 실패하면 맞춘 것으로 치지 않는다. 다음 차례에 그때의 배치를 보낸다.
            Assert.That(schedule.Tick(361, true, "b"), Is.EqualTo(Step.Wait), "그 자리에서 다시 보내지 않는다");
            Assert.That(schedule.Tick(540, true, "c"), Is.EqualTo(Step.Send));
            schedule.MarkSent("c");
            Assert.That(schedule.Tick(720, true, "c"), Is.EqualTo(Step.Skip));
            Assert.That(schedule.Tick(900, true, "a"), Is.EqualTo(Step.Send), "예전 배치로 돌아가도 마지막에 맞춘 것과 다르면 보낸다");
        }

        [Test]
        public void ScheduleSkipsTheTurnWithoutInternet()
        {
            var schedule = new ExhibitionSyncSchedule(0, 180);
            Assert.That(schedule.Tick(0, false, "a"), Is.EqualTo(Step.Skip));
            Assert.That(schedule.Tick(1, true, "a"), Is.EqualTo(Step.Wait), "연결이 돌아와도 다음 차례까지 기다린다");
            Assert.That(schedule.Tick(180, true, "a"), Is.EqualTo(Step.Load));
            schedule.MarkLoaded("a");
            Assert.That(schedule.Tick(360, false, "b"), Is.EqualTo(Step.Skip));
            Assert.That(schedule.Tick(540, true, "b"), Is.EqualTo(Step.Send));
        }

        [Test]
        public void ScheduleDefaultsToThreeMinutesAndRejectsBadIntervals()
        {
            Assert.That(ExhibitionSyncSchedule.DefaultIntervalSeconds, Is.EqualTo(180f));
            var schedule = new ExhibitionSyncSchedule(0);
            schedule.Tick(0, true, "a");
            Assert.That(schedule.Tick(179, true, "a"), Is.EqualTo(Step.Wait));
            Assert.That(schedule.Tick(180, true, "a"), Is.EqualTo(Step.Load));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ExhibitionSyncSchedule(0, 0));
        }

        // ---------- 막힌 칸 ----------

        [Test]
        public void BlockedCellsRefusePlacementAndWalking()
        {
            var grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            try
            {
                var layout = new HousingLayout(grid);
                layout.TryAddWalker(new Vector2Int(4, 0), out var walker);
                layout.SetBlockedCells(new[] { new Vector2Int(5, 0), new Vector2Int(5, 1) });

                Assert.That(layout.IsBlocked(new Vector2Int(5, 0)), Is.True);
                Assert.That(layout.IsWalkable(new Vector2Int(5, 0)), Is.False);
                Assert.That(layout.CanPlace(new Vector2Int(5, 0), Vector2Int.one), Is.False);
                Assert.That(layout.CanPlace(new Vector2Int(4, 1), new Vector2Int(2, 1)), Is.False, "발자국 일부만 걸쳐도 놓을 수 없다");
                Assert.That(layout.CanAddWalker(new Vector2Int(5, 1)), Is.False);
                Assert.That(layout.TryReserveTraversal(walker.Id, new Vector2Int(4, 0), new Vector2Int(5, 0)), Is.False);
                Assert.That(layout.TryMoveWalker(walker.Id, new Vector2Int(5, 1)), Is.False);

                // 통째로 바꾼다. 자기 목록에서 걸러 넘겨도 된다.
                layout.SetBlockedCells(new[] { new Vector2Int(0, 0) });
                Assert.That(layout.IsWalkable(new Vector2Int(5, 0)), Is.True);
                Assert.That(layout.IsBlocked(new Vector2Int(0, 0)), Is.True);
                layout.SetBlockedCells(Array.Empty<Vector2Int>());
                Assert.That(layout.IsBlocked(new Vector2Int(0, 0)), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(grid); }
        }

        // ---------- 하우징을 세워 확인하는 것 ----------

        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionHousing _housing;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private void BuildHousing()
        {
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _root = new GameObject("Home");
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true;
            _root.AddComponent<MirrorSceneRoot>().sceneCamera = camera;
            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            var surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);
            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", surface);
            SetField(_housing, "_content", content.transform);
            typeof(ExhibitionHousing).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_housing, null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root) UnityEngine.Object.DestroyImmediate(_root);
            if (_grid) UnityEngine.Object.DestroyImmediate(_grid);
            _sent.Clear(); _responses.Clear();
        }

        private static ExhibitionPlaceable Spirit(int relicId) =>
            new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, relicId, "도깨비 " + relicId);

        [Test]
        public void HomeStartsEmptyAndTracksWhichOwnedSpiritsArePlaced()
        {
            BuildHousing();
            Assert.That(_housing.Layout.Placements, Is.Empty, "임시 전시대 없이 시작한다");
            Assert.That(_housing.Wanderers, Is.Empty);
            Assert.That(_housing.ArrangeSpiritOptions(), Is.Empty, "보유 도깨비가 없으면 놓을 것이 없다");

            _housing.Inventory.Set(new[] { Spirit(2), Spirit(8) });
            _housing.TryAddSpirit(Spirit(2), new Vector2Int(1, 1));
            Assert.That(_housing.IsSpiritPlaced(2), Is.True);
            Assert.That(_housing.IsSpiritPlaced(8), Is.False, "아직 놓지 않은 도깨비는 놓이지 않은 채로 남는다");
        }

        [Test]
        public void HousingWithoutAServerAddressDoesNotSync()
        {
            BuildHousing();
            Assert.That(_housing.ServerSync, Is.Null, "셸의 서버 클라이언트가 없으면(모의 모드) 붙이지 않는다");
        }

        [Test]
        public void SpiritIsPlacedOnTheNearestFreeCellWhenItsSavedCellIsTaken()
        {
            BuildHousing();
            _housing.Layout.TryPlace("stand", new Vector2Int(2, 2), Vector2Int.one, out _);
            _housing.Layout.SetBlockedCells(new[] { new Vector2Int(2, 1), new Vector2Int(1, 2) });

            Assert.That(_housing.TryAddSpiritNear(Spirit(2), new Vector2Int(2, 2)), Is.True);
            var cell = _housing.FindWanderer(2).PlacementCell;
            Assert.That(cell, Is.Not.EqualTo(new Vector2Int(2, 2)));
            Assert.That(Mathf.Abs(cell.x - 2) + Mathf.Abs(cell.y - 2), Is.EqualTo(1), "한 칸 떨어진 빈칸에 선다");
            Assert.That(_housing.Layout.IsBlocked(cell), Is.False);

            Assert.That(_housing.TryAddSpiritNear(Spirit(2), new Vector2Int(6, 6)), Is.False, "같은 정령은 다시 놓이지 않는다");
            Assert.That(_housing.TryAddSpiritNear(Spirit(8), new Vector2Int(6, 6)), Is.True);
            Assert.That(_housing.FindWanderer(8).PlacementCell, Is.EqualTo(new Vector2Int(6, 6)), "빈칸이면 그 칸에 선다");
        }

        [Test]
        public void SignatureIsStableForTheSameLayoutAndChangesWhenASpiritMoves()
        {
            BuildHousing();
            _housing.TryAddSpirit(Spirit(8), new Vector2Int(4, 4));
            _housing.TryAddSpirit(Spirit(2), new Vector2Int(1, 1));

            string signature = ExhibitionServerSync.SignatureOf(_housing.Wanderers);
            Assert.That(signature, Is.EqualTo("2@1,1;8@4,4;"), "놓은 순서와 무관하게 정령 순으로 적는다");
            Assert.That(ExhibitionServerSync.SignatureOf(_housing.Wanderers), Is.EqualTo(signature));

            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            Assert.That(ExhibitionServerSync.SignatureOf(_housing.Wanderers), Is.EqualTo("2@0,3;8@4,4;"));
            Assert.That(ExhibitionServerSync.SignatureOf(Array.Empty<DokkaebiWanderer>()), Is.Empty);
        }

        [Test]
        public void SavedLayoutIsRestoredEvenWhileEditingIsLocked()
        {
            BuildHousing();
            var policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            try
            {
                JsonUtility.FromJsonOverwrite("{\"_allowLayoutEditing\":false}", policy);
                SetField(_housing, "_policy", policy);
                Assert.That(_housing.CanEdit, Is.False);

                Assert.That(_housing.TryAddSpirit(Spirit(2), new Vector2Int(1, 1)), Is.False, "플레이어의 놓기는 잠긴다");
                Assert.That(_housing.TryAddSpiritNear(Spirit(2), new Vector2Int(1, 1)), Is.True,
                    "복원이 막히면 그 도깨비가 다음 송신에서 회수로 나간다");
                Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)));
            }
            finally { UnityEngine.Object.DestroyImmediate(policy); }
        }

        [Test]
        public void SyncedBaselineIsTheServerCellsSoAdjustedPlacementsAreSentNext()
        {
            BuildHousing();
            var snapshot = ExhibitionServerSnapshot.Parse(Response(), Grid);
            // 조회가 끝나기 전에 2번의 서버 자리에 다른 도깨비를 놓아, 2번이 옆 칸으로 보정되게 한다.
            _housing.TryAddSpirit(Spirit(9), new Vector2Int(1, 1));
            foreach (var spirit in snapshot.Spirits)
                if (snapshot.SpiritCells.TryGetValue(spirit.ServerId, out var cell)) _housing.TryAddSpiritNear(spirit, cell);

            string server = ExhibitionServerSync.SignatureOf(snapshot.SpiritCells);
            string local = ExhibitionServerSync.SignatureOf(_housing.Wanderers);
            Assert.That(server, Is.EqualTo("2@1,1;8@4,4;"), "서버 좌표의 요약은 홈 배치 요약과 같은 형식이다");
            Assert.That(local, Is.Not.EqualTo(server), "보정된 홈 배치는 서버와 다르다");

            var schedule = new ExhibitionSyncSchedule(0, 180);
            schedule.Tick(0, true, local);
            schedule.MarkLoaded(server);
            Assert.That(schedule.Tick(180, true, local), Is.EqualTo(Step.Send),
                "도깨비가 더 움직이지 않아도 보정으로 생긴 차이를 보낸다");

            // 보정 없이 서버 그대로 세웠다면 보낼 것이 없다.
            var same = new ExhibitionSyncSchedule(0, 180);
            same.Tick(0, true, server);
            same.MarkLoaded(server);
            Assert.That(same.Tick(180, true, server), Is.EqualTo(Step.Skip));
            Assert.That(ExhibitionServerSync.SignatureOf(new Dictionary<int, Vector2Int>()), Is.Empty);
        }

        [Test]
        public void SpiritOnANewlyBlockedCellIsMovedOutAndCanWalkAgain()
        {
            BuildHousing();
            // 조회가 끝나기 전에 놓은 도깨비. 5,0은 되살릴 건물이 설 자리다.
            _housing.TryAddSpirit(Spirit(9), new Vector2Int(5, 0));
            _housing.TryAddSpirit(Spirit(2), new Vector2Int(3, 3));
            var stuck = _housing.FindWanderer(9);
            // 건물을 되살릴 때 하우징이 잠깐 막는 칸을 여기서는 직접 막는다.
            _housing.Layout.SetBlockedCells(new[]
                { new Vector2Int(5, 0), new Vector2Int(6, 0), new Vector2Int(5, 1), new Vector2Int(6, 1) });
            Assert.That(_housing.Layout.TryReserveTraversal(stuck.WalkerId, new Vector2Int(5, 0), new Vector2Int(4, 0)), Is.False,
                "막힌 칸에서는 걸어 나갈 수 없다");

            Assert.That(_housing.MoveSpiritsOffBlockedCells(), Is.EqualTo(1));

            Assert.That(stuck.PlacementCell, Is.EqualTo(new Vector2Int(4, 0)), "가장 가까운 빈칸으로 옮긴다");
            Assert.That(stuck.CurrentCell, Is.EqualTo(stuck.TargetCell));
            Assert.That(_housing.Layout.IsBlocked(stuck.PlacementCell), Is.False);
            Assert.That(_housing.Layout.TryReserveTraversal(stuck.WalkerId, new Vector2Int(4, 0), new Vector2Int(3, 0)), Is.True,
                "옮긴 뒤에는 다시 걸을 수 있다");
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(3, 3)), "막히지 않은 도깨비는 그대로다");
            Assert.That(_housing.MoveSpiritsOffBlockedCells(), Is.Zero);
        }

        [Test]
        public void SentPackageCarriesPlacedSpiritsDropsRecalledOnesAndKeepsServerBuildings()
        {
            BuildHousing();
            _housing.TryAddSpirit(Spirit(2), new Vector2Int(0, 3));
            _housing.TryAddSpirit(Spirit(9), new Vector2Int(3, 5));
            var owned = new[] { 2, 8, 9 };
            var noBindings = new Dictionary<string, int>();

            var draft = ExhibitionLayoutCapture.Capture(_housing, noBindings, owned);
            var items = (JArray)ExhibitionLayoutPackage.Build(draft, Response())["items"];

            var sent = new List<string>();
            foreach (var item in items) sent.Add($"{item["type"]}:{item["id"]}@{item["x"]},{item["y"]}");
            Assert.That(sent, Is.EquivalentTo(new[] { "SPIRIT:2@0,3", "SPIRIT:9@3,5", "BUILDING:1@5,0" }),
                "놓인 도깨비는 지금 자리로, 서버의 건물은 그대로, 홈에 없는 8번은 회수로 빠진다");

            // 서버 ID와 묶이지 않은 고정 배치물이 있으면 송신 전에 거부된다(기존 계약). 홈은 이제 그런 배치물 없이 시작한다.
            _housing.Layout.TryPlace("unbound", new Vector2Int(2, 2), Vector2Int.one, out _);
            var withUnbound = ExhibitionLayoutCapture.Capture(_housing, noBindings, owned);
            Assert.Throws<InvalidOperationException>(() => ExhibitionLayoutPackage.Build(withUnbound, Response()));
        }

        [Test]
        public void LoadedSnapshotCellsAreWhereSpiritsAndBuildingsStand()
        {
            BuildHousing();
            var snapshot = ExhibitionServerSnapshot.Parse(Response(), Grid);
            foreach (var building in snapshot.Buildings)
                if (snapshot.BuildingAnchors.TryGetValue(building.ServerId, out var anchor)) _housing.TryRestoreBuilding(building, anchor);
            foreach (var spirit in snapshot.Spirits)
                if (snapshot.SpiritCells.TryGetValue(spirit.ServerId, out var cell)) _housing.TryAddSpiritNear(spirit, cell);

            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(_housing.FindWanderer(8).PlacementCell, Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(_housing.FindWanderer(9), Is.Null, "놓이지 않은 정령은 세우지 않는다");
            Assert.That(_housing.TryAddSpirit(Spirit(9), new Vector2Int(5, 0)), Is.False, "서버의 건물 자리에는 놓을 수 없다");
            // 불러온 그대로를 다시 묶으면 서버 배치와 같다.
            var draft = ExhibitionLayoutCapture.Capture(_housing, new Dictionary<string, int> { ["BUILDING:1"] = 1, ["BUILDING:2"] = 2 },
                new[] { 2, 8, 9 });
            Assert.That(((JArray)ExhibitionLayoutPackage.Build(draft, Response())["items"]), Has.Count.EqualTo(3));
        }

        // ---------- 전송 경계를 바꿔 끼워 돌리는 불러오기·보내기 (실제 HTTP가 아니다) ----------

        private readonly List<(string method, string path, JObject body)> _sent = new List<(string, string, JObject)>();
        private readonly Queue<ServerApiResult> _responses = new Queue<ServerApiResult>();
        private Action _whileWaiting;

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add((method, path, body));
            // 요청이 나가 있는 동안 일어나는 일(앱이 뒤로 내려감 등)을 테스트가 끼워 넣는다.
            _whileWaiting?.Invoke();
            completed(_responses.Dequeue());
            yield break;
        }

        private static ServerApiResult Ok(JToken data) => new ServerApiResult(true, "OK", "성공", data, 200);
        private static ServerApiResult Error() => new ServerApiResult(false, "E500", "서버 오류", status: 500);

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private ExhibitionServerSync BuildSync()
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport), () => true);
            return sync;
        }

        private ExhibitionServerSync BuildLoadedSync()
        {
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            Drain(sync.Load());
            Assert.That(sync.Loaded, Is.True);
            return sync;
        }

        private static List<string> Items(JObject body)
        {
            var items = new List<string>();
            foreach (var item in (JArray)body["items"]) items.Add($"{item["type"]}:{item["id"]}@{item["x"]},{item["y"]}");
            return items;
        }

        [Test]
        public void LoadPlacesSavedSpiritsAndBuildings()
        {
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(_sent[0].method, Is.EqualTo("GET"));
            Assert.That(_sent[0].path, Is.EqualTo("/api/exhibition"));
            Assert.That(sync.Loaded, Is.True);
            Assert.That(sync.LastError, Is.Null);
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(_housing.FindWanderer(8).PlacementCell, Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(_housing.FindWanderer(9), Is.Null);
            var building = _housing.FindBuilding(1);
            Assert.That(building, Is.Not.Null, "서버에 놓여 있던 건물을 홈에 세운다");
            Assert.That(building.Cell, Is.EqualTo(new Vector2Int(5, 0)));
            Assert.That(building.DisplayName, Is.EqualTo("석굴암"));
            Assert.That(_housing.FindBuilding(2), Is.Null, "놓이지 않은 건물은 세우지 않는다");
            Assert.That(_housing.Layout.CanAddWalker(new Vector2Int(6, 1)), Is.False, "건물이 차지한 칸에는 도깨비가 서지 못한다");
            Assert.That(_housing.Layout.IsBlocked(new Vector2Int(6, 1)), Is.False, "보이지 않는 막힌 칸은 더 쓰지 않는다");
            Assert.That(_housing.Inventory.Find("BUILDING:2"), Is.Not.Null, "보유 건물이 고르는 목록에 들어간다");
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"));
        }

        [Test]
        public void LoadStandsABuildingInItsSavedFacingAndFlippingItIsSent()
        {
            var sync = BuildSync();
            var flipped = Response(); flipped["buildings"][0]["flipped"] = true;
            _responses.Enqueue(Ok(flipped));

            Drain(sync.Load());

            Assert.That(_housing.FindBuilding(1).Flipped, Is.True, "서버에 저장된 방향으로 세운다");
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0f;"));
            Assert.That(sync.HasUnsentChanges, Is.False);

            Assert.That(_housing.TryFlipBuilding(1), Is.True);
            Assert.That(sync.HasUnsentChanges, Is.True, "방향만 달라져도 보낼 것이 있다");
            _responses.Enqueue(Ok(flipped));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            JObject building = null;
            foreach (JObject item in (JArray)_sent[2].body["items"]) if ((string)item["type"] == "BUILDING") building = item;
            Assert.That((bool)building["flipped"], Is.False, "홈의 방향을 보낸다");
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"));
            Assert.That(sync.HasUnsentChanges, Is.False);
        }

        [Test]
        public void LoadStandsServerPedestalsAndMovingOneIsSent()
        {
            var sync = BuildSync();
            _responses.Enqueue(Ok(WithPedestals()));

            Drain(sync.Load());

            var relic = _housing.FindRelic(2);
            Assert.That(relic, Is.Not.Null, "서버에 놓여 있던 받침대를 홈에 세운다");
            Assert.That(relic.Cell, Is.EqualTo(new Vector2Int(0, 6)));
            Assert.That(relic.Flipped, Is.True, "서버에 저장된 방향으로 세운다");
            Assert.That(_housing.FindRelic(9), Is.Null, "놓이지 않은 받침대는 세우지 않는다");
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;|R:2@0,6f;"));
            Assert.That(sync.HasUnsentChanges, Is.False);

            Assert.That(_housing.ArrangeMove(relic.PlacementId, new Vector2Int(6, 6), false), Is.True);
            Assert.That(sync.HasUnsentChanges, Is.True);
            _responses.Enqueue(Ok(WithPedestals()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@1,1", "SPIRIT:8@4,4", "BUILDING:1@5,0", "RELIC:2@6,6" }),
                "놓지 않은 9번 받침대는 회수로 빠진다");
            JObject sent = null;
            foreach (JObject item in (JArray)_sent[2].body["items"]) if ((string)item["type"] == "RELIC") sent = item;
            Assert.That((bool)sent["flipped"], Is.False, "홈의 방향을 보낸다");
            Assert.That(sync.HasUnsentChanges, Is.False);
        }

        [Test]
        public void PedestalsStayOnTheDeviceWhenTheServerDoesNotKnowThem()
        {
            // 받침대를 모르는 옛 서버(relics 없음)
            var sync = BuildLoadedSync();
            Assert.That(_housing.ArrangePlace(ExhibitionInventory.RelicOf(5, null), new Vector2Int(0, 6), false), Is.True);
            Assert.That(sync.HasUnsentChanges, Is.False, "보낼 수 없는 받침대 때문에 저장을 되풀이하지 않는다");

            Assert.That(_housing.TryAddSpirit(Spirit(9), new Vector2Int(6, 6)), Is.True);
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@1,1", "SPIRIT:8@4,4", "SPIRIT:9@6,6", "BUILDING:1@5,0" }),
                "받침대는 싣지 않는다");
            Assert.That(sync.HasUnsentChanges, Is.False);
            Assert.That(_housing.FindRelic(5), Is.Not.Null, "기기에는 그대로 둔다");
        }

        [Test]
        public void PedestalOfARelicTheServerDoesNotOwnYetIsNotSent()
        {
            var sync = BuildSync();
            _responses.Enqueue(Ok(WithPedestals()));
            Drain(sync.Load());

            // 5번은 서버 받침대 목록에 없다. 보내면 보내기 전 검증에 걸려 배치 전체가 막힌다.
            Assert.That(_housing.ArrangePlace(ExhibitionInventory.RelicOf(5, null), new Vector2Int(6, 6), false), Is.True);

            Assert.That(sync.HasUnsentChanges, Is.False);
        }

        [Test]
        public void LoadMovesASpiritPlacedEarlyOffTheBuildingSite()
        {
            var sync = BuildSync();
            // 조회가 끝나기 전에 9번을 건물이 설 자리에 놓았다.
            Assert.That(_housing.TryAddSpirit(Spirit(9), new Vector2Int(6, 1)), Is.True);
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(5, 0)));
            var cell = _housing.FindWanderer(9).PlacementCell;
            Assert.That(cell.x < 5 || cell.y > 1, Is.True, "도깨비가 건물 자리 밖으로 옮겨졌다: " + cell);
        }

        [Test]
        public void BuildingThatCouldNotBeRestoredGoesOutAsRecalledOnTheNextSave()
        {
            var sync = BuildSync();
            // 서버의 1번 건물 자리(5,0)에 다른 건물이 먼저 서 있어 1번을 세우지 못하는 경우.
            Assert.That(_housing.TryAddBuilding(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 2, "불국사"), new Vector2Int(5, 0)), Is.True);
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(sync.Loaded, Is.True);
            Assert.That(_housing.FindBuilding(1), Is.Null, "겹쳐서 세우지 못했다");
            Assert.That(sync.HasUnsentChanges, Is.True, "기준은 서버의 자리라 홈과 다르다");
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@1,1", "SPIRIT:8@4,4", "BUILDING:2@5,0" }),
                "세우지 못한 1번은 회수로 빠진다");
        }

        [Test]
        public void BuildingsCanBePlacedOnlyAfterTheServerLayoutIsLoaded()
        {
            var sync = BuildSync();
            // 게임에서는 하우징이 서버 주소가 있을 때 붙인다. 여기서는 직접 이어 준다.
            typeof(ExhibitionHousing).GetProperty(nameof(ExhibitionHousing.ServerSync)).SetValue(_housing, sync);
            int changed = 0;
            sync.StateChanged += () => changed++;
            var owned = new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, 2, "불국사");

            _responses.Enqueue(Error());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Load());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.That(changed, Is.EqualTo(1), "실패도 알려 목록이 안내를 바꾸게 한다");
            Assert.That(_housing.TryAddBuilding(owned, new Vector2Int(5, 0)), Is.False, "불러오지 못한 동안에는 놓지 못한다");
            var relic = ExhibitionInventory.RelicOf(4, "유물 4");
            _housing.Inventory.Set(new[] { owned, relic });
            Assert.That(_housing.ArrangeMessage(true), Is.EqualTo("건물 목록을 불러오지 못했습니다."));
            // 유물도 서버의 건물 자리를 차지할 수 있어 불러오기 전에는 놓지 못한다.
            Assert.That(_housing.ArrangeOptions(false), Is.Empty);
            Assert.That(_housing.ArrangeMessage(false), Is.EqualTo("홈 배치를 불러오지 못했습니다."));
            Assert.That(_housing.ArrangePlace(relic, new Vector2Int(5, 0), false), Is.False, "건물이 설 자리를 먼저 차지하지 못한다");
            Assert.That(_housing.BeginPlacement(relic), Is.False);

            _responses.Enqueue(Ok(Response()));
            Drain(sync.Load());

            Assert.That(changed, Is.EqualTo(2));
            Assert.That(_housing.FindBuilding(1)?.Cell, Is.EqualTo(new Vector2Int(5, 0)), "서버의 건물이 제자리에 섰다");
            Assert.That(_housing.ArrangeOptions(true).ConvertAll(option => option.Key), Does.Contain("BUILDING:2"));
            Assert.That(_housing.TryAddBuilding(owned, new Vector2Int(5, 0)), Is.False, "이제는 겹치는 자리라 거부된다");
            Assert.That(_housing.TryAddBuilding(owned, new Vector2Int(2, 5)), Is.True);
            Assert.That(_housing.ArrangeOptions(false).ConvertAll(option => option.Key), Does.Contain(relic.Key));
            Assert.That(_housing.ArrangePlace(relic, new Vector2Int(0, 0), false), Is.True, "불러온 뒤에는 유물을 놓는다");
        }

        [Test]
        public void FailedOrMismatchedLoadLeavesTheHomeUnloadedSoNothingIsSent()
        {
            var sync = BuildSync();
            _responses.Enqueue(Error());
            Drain(sync.Load());
            Assert.That(sync.Loaded, Is.False);
            Assert.That(sync.LastError, Is.Not.Null);
            Assert.That(_housing.Wanderers, Is.Empty, "실패해도 모의 배치를 만들지 않는다");

            var otherGrid = Response(); otherGrid["grid"]["width"] = 20; otherGrid["grid"]["height"] = 20;
            _responses.Enqueue(Ok(otherGrid));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Load());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.That(sync.Loaded, Is.False, "격자가 다르면 불러오지 않는다");
            Assert.That(_housing.Wanderers, Is.Empty);
            Assert.That(_sent.FindAll(request => request.method == "PUT"), Is.Empty);
        }

        [Test]
        public void SendReadsTheServerFirstThenPutsTheCurrentLayoutOnce()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            var after = Response(); after["spirits"][0]["position"] = new JObject { ["x"] = 0, ["y"] = 3 };
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(after));

            Drain(sync.Send());

            Assert.That(_sent, Has.Count.EqualTo(3), "불러오기 1번, 저장용 조회 1번, 저장 1번");
            Assert.That(_sent[1].method, Is.EqualTo("GET"));
            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            Assert.That(_sent[2].path, Is.EqualTo("/api/exhibition/layout"));
            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@0,3", "SPIRIT:8@4,4", "BUILDING:1@5,0" }));
            Assert.That(sync.LastError, Is.Null);
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@0,3;8@4,4;|B:1@5,0;"), "서버가 돌려준 자리가 새 기준이다");
        }

        // ---------- 차례를 기다리지 않는 송신(앱이 뒤로 내려갈 때) ----------

        [Test]
        public void UnsentChangesExistOnlyAfterLoadingWhenTheLayoutDiffers()
        {
            var sync = BuildSync();
            Assert.That(sync.HasUnsentChanges, Is.False, "서버 배치를 불러오기 전에는 보내지 않는다");

            _responses.Enqueue(Ok(Response()));
            Drain(sync.Load());
            Assert.That(sync.HasUnsentChanges, Is.False, "불러온 그대로면 보낼 것이 없다");

            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            Assert.That(sync.HasUnsentChanges, Is.True);

            var after = Response(); after["spirits"][0]["position"] = new JObject { ["x"] = 0, ["y"] = 3 };
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(after));
            Drain(sync.Send());
            Assert.That(sync.HasUnsentChanges, Is.False, "보낸 뒤에는 다시 보내지 않는다");
        }

        [Test]
        public void UnsentChangesAreNotSentWithoutInternet()
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            bool online = true;
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport), () => online);
            _responses.Enqueue(Ok(Response()));
            Drain(sync.Load());
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));

            online = false;
            Assert.That(sync.HasUnsentChanges, Is.False, "연결이 없으면 보내지 않는다");
            Assert.That(sync.Flush(), Is.False);
            online = true;
            Assert.That(sync.HasUnsentChanges, Is.True);
        }

        [Test]
        public void FlushBeforeConfigureOrLoadDoesNothing()
        {
            BuildHousing();
            var bare = _root.AddComponent<ExhibitionServerSync>();
            Assert.That(bare.Flush(), Is.False, "설정 전");
            UnityEngine.Object.DestroyImmediate(bare);

            _sent.Clear(); _responses.Clear();
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport), () => true);
            Assert.That(sync.Flush(), Is.False, "불러오기 전");
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void SendPutsTheHomeBuildingCellEvenWhenAnotherDeviceMovedIt()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            // 다른 기기에서 건물을 0,0으로 옮겼다. 도깨비와 마찬가지로 홈의 자리를 보낸다.
            var moved = Response(); moved["buildings"][0]["position"] = new JObject { ["x"] = 0, ["y"] = 0 };
            _responses.Enqueue(Ok(moved));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(_sent, Has.Count.EqualTo(3), "거부되지 않고 저장까지 간다");
            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@0,3", "SPIRIT:8@4,4", "BUILDING:1@5,0" }));
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(5, 0)), "저장용 조회는 홈의 건물을 옮기지 않는다");
            Assert.That(sync.LastError, Is.Null, "저장은 성공했다. 응답을 못 읽은 것은 실패가 아니다");
            Assert.That(sync.SyncedSignature, Is.EqualTo(ExhibitionServerSync.SignatureOf(_housing)));
        }

        [Test]
        public void SendCarriesPlacedMovedAndRecalledBuildings()
        {
            var sync = BuildLoadedSync();
            // 놓지 않았던 2번 건물을 놓고, 1번 건물을 회수한다.
            Assert.That(_housing.TryAddBuilding(_housing.Inventory.Find("BUILDING:2"), new Vector2Int(2, 5)), Is.True);
            _housing.ExecuteAction(_housing.FindBuilding(1).PlacementId, HousingAction.Recall);
            Assert.That(_housing.FindBuilding(1), Is.Null);
            Assert.That(sync.HasUnsentChanges, Is.True, "건물만 달라져도 보낼 것이 있다");
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Send());

            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[2].body), Is.EquivalentTo(new[] { "SPIRIT:2@1,1", "SPIRIT:8@4,4", "BUILDING:2@2,5" }),
                "회수한 건물은 목록에서 빠지고 놓은 건물은 왼쪽 위 칸으로 나간다");
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:2@2,5;"));
            Assert.That(sync.HasUnsentChanges, Is.False);
        }

        [Test]
        public void ReloadingOwnedListsAddsANewBuildingWithoutTouchingTheLayoutOrSaving()
        {
            var sync = BuildLoadedSync();
            Assert.That(_housing.Inventory.Find("BUILDING:3"), Is.Null);
            // 그 사이 건물을 하나 더 받았고, 다른 기기에서 1번 건물과 2번 도깨비를 옮겼다.
            var later = Response();
            ((JArray)later["buildings"]).Add(new JObject { ["buildingId"] = 3, ["name"] = "경복궁", ["level"] = 1, ["displayed"] = false });
            later["buildings"][0]["position"] = new JObject { ["x"] = 0, ["y"] = 5 };
            later["spirits"][0]["position"] = new JObject { ["x"] = 6, ["y"] = 6 };
            _responses.Enqueue(Ok(later));

            Drain(sync.ReloadOwned());

            Assert.That(_sent, Has.Count.EqualTo(2), "조회 한 번뿐이고 저장하지 않는다");
            Assert.That(_sent[1].method, Is.EqualTo("GET"));
            Assert.That(_housing.Inventory.Find("BUILDING:3")?.DisplayName, Is.EqualTo("경복궁"));
            Assert.That(_housing.ArrangeOptions(true).ConvertAll(option => option.Key), Does.Contain("BUILDING:3"));
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(5, 0)), "홈의 건물 자리는 그대로다");
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"), "맞춘 기준도 그대로다");

            _responses.Enqueue(Error());
            Drain(sync.ReloadOwned());
            Assert.That(_housing.Inventory.Find("BUILDING:3"), Is.Not.Null, "실패해도 앞의 목록을 둔다");
            Assert.That(sync.LastError, Is.Null, "목록을 못 읽은 것을 배치 실패로 적지 않는다");
        }

        [Test]
        public void OwnedListsAreNotReloadedBeforeTheServerLayoutIsLoaded()
        {
            var sync = BuildSync();
            Assert.That(sync.RefreshOwned(), Is.False);
            Assert.That(_sent, Is.Empty);
        }

        [Test]
        public void FailedSaveIsNotRetriedAndKeepsTheOldBaseline()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Error());

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Send());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;

            Assert.That(_sent, Has.Count.EqualTo(3), "실패해도 그 자리에서 다시 보내지 않는다");
            Assert.That(sync.LastError, Is.Not.Null);
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"), "맞춘 것으로 치지 않아 다음 차례에 다시 판단한다");
        }

        [Test]
        public void SaveIsAbandonedBeforeThePutWhenTheServerGridNoLongerMatches()
        {
            var sync = BuildLoadedSync();
            var otherGrid = Response(); otherGrid["grid"]["width"] = 20; otherGrid["grid"]["height"] = 20;
            _responses.Enqueue(Ok(otherGrid));

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Send());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;

            Assert.That(_sent, Has.Count.EqualTo(2), "조회까지만 하고 저장은 보내지 않는다");
            Assert.That(sync.LastError, Is.Not.Null);
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)), "홈은 그대로다");
        }

        // ---------- 전시관 응답으로 게임 시계 맞추기 ----------

        private TimeSpan _uptime;

        private static JObject ResponseAt(string today, string now, string nickname)
        {
            var response = Response();
            response["today"] = today; response["now"] = now; response["nickname"] = nickname;
            return response;
        }

        private ExhibitionServerSync BuildSyncWithClock(out GameClock clock)
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            _uptime = TimeSpan.FromSeconds(50);
            // 기기 시계는 서버보다 이틀 늦다. 맞춘 뒤에는 쓰이지 않아야 한다.
            clock = new GameClock(() => new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc), () => _uptime);
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport), () => true, clock: clock);
            return sync;
        }

        private static string AccountToken(string subject)
        {
            string Encode(string text) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return Encode("{\"alg\":\"HS256\"}") + "." + Encode("{\"sub\":\"" + subject + "\"}") + ".signature";
        }

        /// <summary>
        /// 셸의 공용 클라이언트로 받은 전시관 응답의 닉네임이 서버 세션의 지금 계정에 들어가고 시계가 같은 값을 보는지,
        /// 요청을 보낸 뒤 계정이 바뀌었으면 그 응답의 닉네임을 새 계정에 넣지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void SessionClientNicknameGoesThroughTheSessionAndSkipsAnAccountChangedMidRequest()
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            _uptime = TimeSpan.FromSeconds(50);
            var clock = new GameClock(() => new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc), () => _uptime);
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", AccountToken("AAAA1111"), Transport);
            ServerSession.Open(client);
            try
            {
                var sync = _root.AddComponent<ExhibitionServerSync>();
                sync.Configure(_housing, client, () => true, clock: clock);

                _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:00:00", "달토끼")));
                Drain(sync.Load());
                Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
                Assert.That(clock.Nickname, Is.EqualTo("달토끼"));

                // 닉네임이 빠진 응답은 세션의 닉네임을 지우지 않고, 시계도 세션의 값을 그대로 본다.
                _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:01:00", null)));
                Drain(sync.RefreshClock());
                Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
                Assert.That(clock.Nickname, Is.EqualTo("달토끼"));

                // 요청을 내보낸 뒤 응답이 오기 전에 같은 클라이언트의 토큰이 다른 계정의 것으로 바뀐다.
                _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:02:00", "별토끼")));
                IEnumerator request = sync.RefreshClock();
                Assert.That(request.MoveNext(), Is.True);
                client.SetTokens(AccountToken("BBBB2222"), null);
                Drain((IEnumerator)request.Current);
                while (request.MoveNext()) { }

                Assert.That(ServerSession.Account.FriendCode, Is.EqualTo("BBBB2222"));
                Assert.That(ServerSession.Account.Nickname, Is.Null, "앞 계정의 응답에 실린 닉네임을 새 계정에 넣지 않는다");
                Assert.That(clock.Nickname, Is.Null, "시계도 앞 계정의 닉네임이 아니라 지금 계정의 값을 본다");
            }
            finally
            {
                ServerSession.Close();
            }
        }

        [Test]
        public void LoadSetsTheGameClockFromTheServerResponse()
        {
            var sync = BuildSyncWithClock(out var clock);
            Assert.That(clock.Synced, Is.False);
            Assert.That(clock.Today, Is.EqualTo(new DateTime(2026, 11, 28)), "받기 전에는 기기 시계의 한국 날짜다");
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T23:50:00", "달토끼")));

            Drain(sync.Load());

            Assert.That(clock.Synced, Is.True);
            Assert.That(clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 23, 50, 0)));
            Assert.That(clock.Nickname, Is.EqualTo("달토끼"));

            _uptime += TimeSpan.FromMinutes(15);
            Assert.That(clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)), "받은 뒤 자정을 넘기면 날짜가 넘어간다");
        }

        [Test]
        public void SendRefreshesTheGameClockFromBothTheReadAndTheSaveResponse()
        {
            var sync = BuildSyncWithClock(out var clock);
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:00:00", "달토끼")));
            Drain(sync.Load());
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));

            // 저장이 실패해도 저장용 조회가 알려 준 시각은 반영된다.
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:03:00", "달토끼")));
            _responses.Enqueue(Error());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Send());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 10, 3, 0)));

            // 저장이 성공하면 저장 응답의 값이 마지막이다. 닉네임을 바꿨으면 함께 바뀐다.
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:06:00", "달토끼")));
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:06:01", "별토끼")));
            Drain(sync.Send());
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 10, 6, 1)));
            Assert.That(clock.Nickname, Is.EqualTo("별토끼"));
        }

        [Test]
        public void ResponseWithoutServerTimeLeavesTheGameClockAsItWas()
        {
            var sync = BuildSyncWithClock(out var clock);
            var noTime = Response(); noTime.Remove("now");
            _responses.Enqueue(Ok(noTime));

            Drain(sync.Load());

            Assert.That(sync.Loaded, Is.True, "배치는 불러온다");
            Assert.That(clock.Synced, Is.False, "시각이 없는 응답으로는 시계를 맞추지 않는다");

            // 날짜만 적힌 now는 자정으로 읽지 않는다. 앞서 맞춘 시계를 덮어쓰지 않는다.
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T10:00:00", "달토끼")));
            Drain(sync.Load());
            _responses.Enqueue(Ok(ResponseAt("2026-12-05", "2026-12-05", "달토끼")));
            Drain(sync.Load());
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 10, 0, 0)));
            Assert.That(clock.Today, Is.EqualTo(new DateTime(2026, 11, 30)));

            _responses.Enqueue(Error());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Drain(sync.Load());
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 11, 30, 10, 0, 0)), "실패한 조회도 시계를 건드리지 않는다");
        }

        [Test]
        public void AnswerThatCrossedASuspendIsNotUsedForTheClockAndTheTimeIsAskedAgain()
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            _uptime = TimeSpan.FromSeconds(50);
            var clock = new GameClock(() => new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc), () => _uptime);
            // 셸이 하는 것처럼, 요청을 내보낼 때마다 게임 시계의 표시를 붙인다.
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport) { MarkSend = clock.MarkRequest };
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, client, () => true, clock: clock);

            // 조회를 보낸 뒤 앱이 뒤로 내려갔다 돌아왔고, 그 뒤에야 밤 10시에 만든 응답이 처리된다.
            _whileWaiting = () =>
            {
                clock.Suspend();
                _uptime += TimeSpan.FromHours(8);
                clock.Resume();
            };
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T22:00:00", "달토끼")));
            try { Drain(sync.Load()); }
            finally { _whileWaiting = null; }

            Assert.That(sync.Loaded, Is.True, "배치는 그 응답으로 불러온다");
            Assert.That(clock.Synced, Is.False, "묵은 시각으로는 시계를 맞추지 않는다");

            // 돌아온 뒤에 새로 물은 응답으로 시각만 맞춘다.
            _responses.Enqueue(Ok(ResponseAt("2026-12-01", "2026-12-01T06:00:00", "달토끼")));
            Drain(sync.RefreshClock());

            Assert.That(clock.Synced, Is.True);
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)));
            Assert.That(clock.Today, Is.EqualTo(new DateTime(2026, 12, 1)));
            Assert.That(_sent, Has.Count.EqualTo(2));
            Assert.That(_sent[1].method, Is.EqualTo("GET"), "시각을 다시 묻는 것은 조회다. 저장을 다시 보내지 않는다");
        }

        [Test]
        public void SaveAnswerThatSyncsTheClockCancelsTheExtraQuery()
        {
            BuildHousing();
            _sent.Clear(); _responses.Clear();
            _uptime = TimeSpan.FromSeconds(50);
            var clock = new GameClock(() => new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc), () => _uptime);
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport) { MarkSend = clock.MarkRequest };
            var sync = _root.AddComponent<ExhibitionServerSync>();
            sync.Configure(_housing, client, () => true, clock: clock);
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T21:00:00", "달토끼")));
            Drain(sync.Load());
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));

            // 저장용 조회만 앱이 뒤로 내려간 구간에 걸쳤다. 그 뒤에 나간 저장의 응답은 새것이다.
            int requests = 0;
            _whileWaiting = () =>
            {
                if (requests++ > 0) return;
                clock.Suspend();
                _uptime += TimeSpan.FromHours(8);
                clock.Resume();
            };
            _responses.Enqueue(Ok(ResponseAt("2026-11-30", "2026-11-30T22:00:00", "달토끼")));
            _responses.Enqueue(Ok(ResponseAt("2026-12-01", "2026-12-01T06:00:00", "달토끼")));
            try { Drain(sync.Send()); }
            finally { _whileWaiting = null; }

            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 0)), "저장 응답의 시각으로 맞춘다");
            var missed = typeof(ExhibitionServerSync).GetField("_clockMissed",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(missed.GetValue(sync), Is.False, "이미 맞췄으므로 시각을 다시 묻지 않는다");
        }

        [Test]
        public void ClockQueryCutOffByDisableIsAskedAgain()
        {
            var sync = BuildSyncWithClock(out var clock);
            System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var missed = typeof(ExhibitionServerSync).GetField("_clockMissed", hidden);

            // 시각을 새로 묻는 조회가 나가 있는 동안 컴포넌트가 꺼졌다. 늦은 응답은 버려진다.
            _whileWaiting = () => typeof(ExhibitionServerSync).GetMethod("OnDisable", hidden).Invoke(sync, null);
            _responses.Enqueue(Ok(ResponseAt("2026-12-01", "2026-12-01T06:00:00", "달토끼")));
            try { Drain(sync.RefreshClock()); }
            finally { _whileWaiting = null; }

            Assert.That(clock.Synced, Is.False, "꺼진 뒤에 온 응답은 쓰지 않는다");
            Assert.That(missed.GetValue(sync), Is.True, "답을 받지 못했으므로 다시 켜지면 한 번 더 묻는다");

            _responses.Enqueue(Ok(ResponseAt("2026-12-01", "2026-12-01T06:00:05", "달토끼")));
            Drain(sync.RefreshClock());
            Assert.That(clock.Now, Is.EqualTo(new DateTime(2026, 12, 1, 6, 0, 5)));
            Assert.That(missed.GetValue(sync), Is.False);
        }

        [Test]
        public void SyncWithoutAGameClockStillLoads()
        {
            var sync = BuildLoadedSync();
            Assert.That(sync.LastError, Is.Null);
        }
    }
}
