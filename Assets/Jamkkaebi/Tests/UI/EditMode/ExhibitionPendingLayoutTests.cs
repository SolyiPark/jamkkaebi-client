using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 보내지 못한 홈 배치를 기기 파일에 남기고 다음 실행에 되살려 보내는 흐름을 확인한다.
    /// 파일은 테스트마다 만드는 임시 폴더에 두고, 전송은 API 클라이언트의 전송 경계를 바꿔 끼운 것이다(실제 HTTP가 아니다).
    /// </summary>
    public sealed class ExhibitionPendingLayoutTests
    {
        private static readonly Vector2Int Grid = new Vector2Int(7, 7);
        // 서버 응답의 지금. 남긴 때는 이것과 견준다.
        private static readonly DateTime ServerNow = new DateTime(2026, 11, 28, 21, 0, 0);

        private static JObject Response() => JObject.Parse(@"{
            'grid':{'width':7,'height':7},
            'spirits':[
                {'relicId':2,'spiritName':'달빛','displayed':true,'hidden':false,'position':{'x':1,'y':1}},
                {'relicId':8,'displayed':true,'hidden':true,'position':{'x':4,'y':4}},
                {'relicId':9,'spiritName':'새벽','displayed':false,'hidden':false}],
            'buildings':[{'buildingId':1,'displayed':true,'position':{'x':5,'y':0}}],
            'today':'2026-11-28','now':'2026-11-28T21:00:00','nickname':'발굴자'}");

        private readonly List<(string method, string path, JObject body)> _sent = new List<(string, string, JObject)>();
        private readonly Queue<ServerApiResult> _responses = new Queue<ServerApiResult>();
        private Action<string> _whileWaiting;
        private string _directory;
        private ExhibitionPendingFile _file;
        private GameObject _root;
        private ExhibitionGrid _grid;
        private ExhibitionHousing _housing;
        private GameClock _clock;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "jamkkaebi-pending-" + Guid.NewGuid().ToString("N"));
            _file = new ExhibitionPendingFile(Path.Combine(_directory, "exhibition_pending_test.json"));
            _sent.Clear(); _responses.Clear(); _whileWaiting = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root) UnityEngine.Object.DestroyImmediate(_root);
            if (_grid) UnityEngine.Object.DestroyImmediate(_grid);
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add((method, path, body));
            _whileWaiting?.Invoke(method);
            completed(_responses.Dequeue());
            yield break;
        }

        private static ServerApiResult Ok(JToken data) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static void Drain(IEnumerator routine)
        {
            while (routine.MoveNext())
                if (routine.Current is IEnumerator inner) Drain(inner);
        }

        private int Puts => _sent.FindAll(request => request.method == "PUT").Count;

        private static List<string> Items(JObject body)
        {
            var items = new List<string>();
            foreach (var item in (JArray)body["items"]) items.Add($"{item["type"]}:{item["id"]}@{item["x"]},{item["y"]}");
            return items;
        }

        /// <param name="clock">false면 게임 시계 없이 세운다. 그때 남긴 때와 기한은 기기 시계에 기댄다.</param>
        private ExhibitionServerSync BuildSync(bool online = true, bool clock = true)
        {
            if (!_grid) _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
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

            // 기기 시계는 서버보다 이틀 늦다. 남긴 지 하루가 넘었는지는 서버 응답으로 맞춘 시계로 재야 한다.
            var gameClock = clock
                ? new GameClock(() => new DateTime(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc), () => TimeSpan.FromSeconds(50))
                : null;
            _clock = gameClock;
            var sync = _root.AddComponent<ExhibitionServerSync>();
            var client = new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport);
            // 셸처럼 요청을 내보낼 때의 시계 표시를 붙인다. 시계가 묵은 응답을 가려내는 데 쓴다.
            if (gameClock != null) client.MarkSend = gameClock.MarkRequest;
            sync.Configure(_housing, client, () => online, clock: gameClock, pending: _file);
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

        private static ExhibitionPendingLayout Layout(DateTime savedAt, params (int id, int x, int y)[] spirits)
        {
            var cells = new Dictionary<int, Vector2Int>();
            foreach (var (id, x, y) in spirits) cells[id] = new Vector2Int(x, y);
            return new ExhibitionPendingLayout(savedAt, Grid, cells);
        }

        private static JObject Saved(params (int id, int x, int y)[] spirits)
        {
            var response = Response();
            foreach (JObject spirit in (JArray)response["spirits"])
            {
                spirit["displayed"] = false; spirit.Remove("position");
                foreach (var (id, x, y) in spirits)
                    if ((int)spirit["relicId"] == id) { spirit["displayed"] = true; spirit["position"] = new JObject { ["x"] = x, ["y"] = y }; }
            }
            return response;
        }

        // ---------- 남기는 글 ----------

        [Test]
        public void LayoutSurvivesARoundTripThroughItsText()
        {
            var layout = Layout(new DateTime(2026, 11, 28, 20, 30, 15), (8, 4, 4), (2, 0, 3));

            var read = ExhibitionPendingLayout.Parse(layout.ToJson());

            Assert.That(read.SavedAt, Is.EqualTo(layout.SavedAt));
            Assert.That(read.GridSize, Is.EqualTo(Grid));
            Assert.That(read.Cells, Has.Count.EqualTo(2));
            Assert.That(read.Cells[2], Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(read.Cells[8], Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(layout.ToJson(), Does.Not.Contain("access").And.Not.Contain("token"), "계정을 알아볼 값은 담지 않는다");
            Assert.That(read.BuildingCells, Is.Null, "건물을 적지 않은 글이면 건물 자리를 모른다");
            Assert.That(layout.ToJson(), Does.Not.Contain("buildings"));
        }

        [Test]
        public void BuildingCellsSurviveTheRoundTripAndAnEmptyListMeansAllRecalled()
        {
            var spirits = new Dictionary<int, Vector2Int> { [2] = new Vector2Int(0, 3) };
            var buildings = new Dictionary<int, Vector2Int> { [3] = new Vector2Int(5, 5), [1] = new Vector2Int(0, 0) };
            var layout = new ExhibitionPendingLayout(ServerNow, Grid, spirits, buildings);
            buildings[1] = new Vector2Int(4, 4);

            var read = ExhibitionPendingLayout.Parse(layout.ToJson());

            Assert.That(read.Cells[2], Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(read.BuildingCells, Has.Count.EqualTo(2));
            Assert.That(read.BuildingCells[1], Is.EqualTo(Vector2Int.zero), "받은 목록을 복사해 둔다");
            Assert.That(read.BuildingCells[3], Is.EqualTo(new Vector2Int(5, 5)), "2×2가 격자 끝에 닿는 칸까지 받는다");

            var none = ExhibitionPendingLayout.Parse(
                new ExhibitionPendingLayout(ServerNow, Grid, spirits, new Dictionary<int, Vector2Int>()).ToJson());
            Assert.That(none.BuildingCells, Is.Not.Null.And.Empty, "빈 목록은 모르는 것이 아니라 모두 회수한 것이다");
        }

        [Test]
        public void BuildingFacingSurvivesTheRoundTripAndOldFilesReadAsDefault()
        {
            var spirits = new Dictionary<int, Vector2Int>();
            var buildings = new Dictionary<int, Vector2Int> { [3] = new Vector2Int(5, 5), [1] = new Vector2Int(0, 0) };
            var layout = new ExhibitionPendingLayout(ServerNow, Grid, spirits, buildings, new[] { 3, 9 });

            var read = ExhibitionPendingLayout.Parse(layout.ToJson());

            Assert.That(read.IsBuildingFlipped(3), Is.True);
            Assert.That(read.IsBuildingFlipped(1), Is.False);
            Assert.That(read.FlippedBuildings, Is.EquivalentTo(new[] { 3 }), "놓이지 않은 건물의 방향은 담지 않는다");

            // 방향이 생기기 전에 남긴 파일: 건물 항목에 flipped가 없다.
            var old = new ExhibitionPendingLayout(ServerNow, Grid, spirits, buildings);
            Assert.That(old.ToJson(), Does.Not.Contain("flipped"), "뒤집은 건물이 없으면 방향이 없던 때와 같은 글이다");
            Assert.That(ExhibitionPendingLayout.Parse(old.ToJson()).FlippedBuildings, Is.Empty);

            string broken = layout.ToJson().Replace("\"flipped\":true", "\"flipped\":\"yes\"");
            Assert.That(broken, Does.Contain("yes"));
            Assert.Throws<FormatException>(() => ExhibitionPendingLayout.Parse(broken));
        }

        [Test]
        public void PedestalCellsSurviveTheRoundTripAndOldFilesDoNotKnowThem()
        {
            var spirits = new Dictionary<int, Vector2Int>();
            var relics = new Dictionary<int, Vector2Int> { [5] = new Vector2Int(6, 6), [2] = new Vector2Int(0, 0) };
            var layout = new ExhibitionPendingLayout(ServerNow, Grid, spirits, relicCells: relics, flippedRelics: new[] { 5, 9 });

            var read = ExhibitionPendingLayout.Parse(layout.ToJson());

            Assert.That(read.RelicCells, Has.Count.EqualTo(2));
            Assert.That(read.RelicCells[5], Is.EqualTo(new Vector2Int(6, 6)), "1×1이라 격자 끝 칸까지 받는다");
            Assert.That(read.IsRelicFlipped(5), Is.True);
            Assert.That(read.IsRelicFlipped(2), Is.False);
            Assert.That(read.IsRelicFlipped(9), Is.False, "놓이지 않은 받침대의 방향은 담지 않는다");
            Assert.That(read.BuildingCells, Is.Null);

            Assert.That(Layout(ServerNow).ToJson(), Does.Not.Contain("relics"), "받침대를 모르면 적지 않는다");
            Assert.That(ExhibitionPendingLayout.Parse(Layout(ServerNow).ToJson()).RelicCells, Is.Null, "받침대가 생기기 전에 남긴 파일");
            var none = ExhibitionPendingLayout.Parse(
                new ExhibitionPendingLayout(ServerNow, Grid, spirits, relicCells: new Dictionary<int, Vector2Int>()).ToJson());
            Assert.That(none.RelicCells, Is.Not.Null.And.Empty, "빈 목록은 모두 회수한 것이다");
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{'version':2,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[]}")]
        [TestCase("{'version':1,'savedAt':'어제','grid':{'width':7,'height':7},'spirits':[]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':0,'height':7},'spirits':[]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7}}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[{'relicId':2,'x':7,'y':0}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[{'relicId':2,'x':1,'y':1},{'relicId':2,'x':2,'y':2}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[{'relicId':'2','x':1,'y':1}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[{'relicId':4294967296,'x':1,'y':1}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[{'relicId':9223372036854775808,'x':1,'y':1}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'buildings':{}}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'buildings':[3]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'x':6,'y':0}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'x':0,'y':-1}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'buildings':[{'buildingId':1,'x':0,'y':0},{'buildingId':1,'x':3,'y':3}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'relics':{}}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'relics':[5]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'relics':[{'relicId':5,'x':7,'y':0}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'relics':[{'relicId':5,'x':0,'y':0},{'relicId':5,'x':1,'y':1}]}")]
        [TestCase("{'version':1,'savedAt':'2026-11-28T20:00:00','grid':{'width':7,'height':7},'spirits':[],'relics':[{'relicId':5,'x':0,'y':0,'flipped':'yes'}]}")]
        public void BrokenTextIsRejected(string text)
        {
            Assert.Throws<FormatException>(() => ExhibitionPendingLayout.Parse(text));
        }

        [Test]
        public void LayoutIsFreshForOneDayEitherWay()
        {
            var layout = Layout(ServerNow);
            Assert.That(layout.IsFresh(ServerNow), Is.True);
            Assert.That(layout.IsFresh(ServerNow.AddDays(1)), Is.True);
            Assert.That(layout.IsFresh(ServerNow.AddDays(1).AddSeconds(1)), Is.False, "하루가 넘으면 쓰지 않는다");
            Assert.That(layout.IsFresh(ServerNow.AddDays(-1).AddSeconds(-1)), Is.False, "남긴 때가 하루 넘게 앞서 있어도 쓰지 않는다");
        }

        // ---------- 기기 파일 ----------

        [Test]
        public void FileWritesReadsOverwritesAndDeletes()
        {
            Assert.That(_file.TryRead(out _), Is.False, "남긴 것이 없다");
            _file.Delete();

            Assert.That(_file.Write(Layout(ServerNow, (2, 1, 1))), Is.True);
            Assert.That(_file.Write(Layout(ServerNow, (2, 0, 3))), Is.True, "덮어쓴다");
            Assert.That(_file.TryRead(out var read), Is.True);
            Assert.That(read.Cells[2], Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1), "임시 파일을 남기지 않는다");

            _file.Delete();
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void BrokenFileIsDeletedWhenRead()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, "exhibition_pending_test.json"), "{ 깨진 글");
            LogAssert.ignoreFailingMessages = true;
            try { Assert.That(_file.TryRead(out _), Is.False); }
            finally { LogAssert.ignoreFailingMessages = false; }
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void FileNameIsKeyedByAccountAndAbsentWithoutOne()
        {
            string Token(string subject)
            {
                string Encode(string text) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
                return Encode("{\"alg\":\"HS256\"}") + "." + Encode("{\"sub\":\"" + subject + "\"}") + ".signature";
            }
            string first = ExhibitionPendingFile.FileNameFor(new JamkkaebiApiClient("http://127.0.0.1:1", Token("AAAA1111"), Transport));
            string second = ExhibitionPendingFile.FileNameFor(new JamkkaebiApiClient("http://127.0.0.1:1", Token("BBBB2222"), Transport));

            Assert.That(first, Does.Match("^exhibition_pending_[0-9a-f]{16}\\.json$"));
            Assert.That(first, Does.Not.Contain("AAAA1111"), "친구 코드가 파일 이름에 드러나지 않는다");
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(ExhibitionPendingFile.FileNameFor(new JamkkaebiApiClient("http://127.0.0.1:1", "access", Transport)), Is.Null);
            Assert.That(ExhibitionPendingFile.FileNameFor(null), Is.Null);
            Assert.That(ExhibitionPendingFile.For(new JamkkaebiApiClient("http://127.0.0.1:1", Token("AAAA1111"), Transport)), Is.Null,
                "편집 모드에서는 파일을 두지 않는다");
        }

        // ---------- 남기기 ----------

        [Test]
        public void KeepingWritesOnlyALoadedLayoutThatDiffersFromTheServer()
        {
            var sync = BuildSync();
            sync.KeepPending();
            Assert.That(_file.Exists, Is.False, "서버 배치를 불러오기 전에는 남기지 않는다");

            _responses.Enqueue(Ok(Response()));
            Drain(sync.Load());
            sync.KeepPending();
            Assert.That(_file.Exists, Is.False, "서버와 같으면 남기지 않는다");

            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            sync.KeepPending();
            Assert.That(_file.TryRead(out var kept), Is.True);
            Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(kept.Cells[8], Is.EqualTo(new Vector2Int(4, 4)));
            Assert.That(kept.SavedAt, Is.EqualTo(ServerNow), "남긴 때는 서버 응답으로 맞춘 게임 시계다");

            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(1, 1));
            sync.KeepPending();
            Assert.That(_file.Exists, Is.False, "되돌려 서버와 같아졌으면 남긴 것을 지운다");
        }

        [Test]
        public void KeepingDoesNotTouchAFileLeftByAnEarlierRunBeforeLoading()
        {
            _file.Write(Layout(ServerNow.AddHours(-1), (2, 0, 3)));
            var sync = BuildSync();

            sync.KeepPending();

            Assert.That(_file.TryRead(out var kept), Is.True);
            Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(0, 3)));
        }

        [Test]
        public void SuccessfulSendDeletesWhatWasKeptAndAFailedOneLeavesIt()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            sync.KeepPending();

            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));
            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Send()); }
            finally { LogAssert.ignoreFailingMessages = false; }
            Assert.That(_file.Exists, Is.True, "보내지 못했으면 둔다");

            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (8, 4, 4))));
            Drain(sync.Send());
            Assert.That(sync.LastError, Is.Null);
            Assert.That(_file.Exists, Is.False, "보낸 뒤에 지운다");
        }

        [Test]
        public void LayoutKeptWhileASendIsOutSurvivesThatSendWhenItIsNewer()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            // 저장(PUT)이 나가 있는 사이에 배치가 또 바뀌고 앱이 뒤로 내려가 남겼다.
            _whileWaiting = method =>
            {
                if (method != "PUT") return;
                _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 5));
                sync.KeepPending();
            };
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (8, 4, 4))));

            Drain(sync.Send());

            Assert.That(_file.TryRead(out var kept), Is.True, "보낸 것보다 새로운 배치는 지우지 않는다");
            Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(0, 5)));
        }

        [Test]
        public void LayoutPutBackWhileASendIsOutIsStillKept()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            // 옮긴 배치의 저장(PUT)이 나가 있는 사이에 서버와 맞춘 자리로 되돌리고 앱이 뒤로 내려갔다.
            _whileWaiting = method =>
            {
                if (method != "PUT") return;
                _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(1, 1));
                sync.KeepPending();
                Assert.That(_file.Exists, Is.True, "저장이 나가 있는 동안에는 맞춘 것과 같아도 남긴다");
            };
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (8, 4, 4))));

            Drain(sync.Send());

            Assert.That(_file.TryRead(out var kept), Is.True, "서버는 옮긴 배치가 됐고 되돌린 배치는 아직 보내지 못했다");
            Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(sync.HasUnsentChanges, Is.True);
        }

        [Test]
        public void LayoutPutBackStaysKeptWhenTheOutcomeOfTheSendIsUnknown()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            _whileWaiting = method =>
            {
                if (method != "PUT") return;
                _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(1, 1));
                sync.KeepPending();
            };
            _responses.Enqueue(Ok(Response()));
            // 서버는 옮긴 배치를 저장했을 수도 있는데 응답을 받지 못했다.
            _responses.Enqueue(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));
            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Send()); }
            finally { LogAssert.ignoreFailingMessages = false; }
            _whileWaiting = null;

            Assert.That(sync.SyncedSignature, Is.Null, "서버가 무엇을 갖고 있는지 모른다");
            sync.KeepPending();
            Assert.That(_file.TryRead(out var kept), Is.True, "앞 기준과 같아도 지우지 않는다");
            Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(sync.HasUnsentChanges, Is.True, "다음 차례가 다시 보낸다");

            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            Drain(sync.Send());
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"));
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void UnreadableReplyToThePutAlsoClearsTheSyncedLayout()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            _responses.Enqueue(Ok(Response()));
            // 서버는 200으로 답했지만 본문을 읽지 못했다. 저장됐을 수 있다.
            _responses.Enqueue(new ServerApiResult(false, "INVALID_RESPONSE", "서버 응답을 읽을 수 없어요.", status: 200));
            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Send()); }
            finally { LogAssert.ignoreFailingMessages = false; }

            Assert.That(sync.SyncedSignature, Is.Null);
        }

        [Test]
        public void FailureBeforeThePutLeavesTheSyncedLayoutAsItWas()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            _responses.Enqueue(new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요."));
            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Send()); }
            finally { LogAssert.ignoreFailingMessages = false; }

            Assert.That(Puts, Is.EqualTo(0));
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0;"), "저장을 내보내지 않았으면 서버는 그대로다");
        }

        [Test]
        public void LayoutKeptBeforeTheDraftIsCapturedIsReplacedByWhatIsSent()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            _whileWaiting = method =>
            {
                if (method == "GET")
                {
                    // 저장용 조회를 기다리는 사이에 남기고, 조회가 끝나기 전에 배치가 또 바뀌었다. 보내는 것은 바뀐 배치다.
                    sync.KeepPending();
                    _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 4));
                }
                else
                {
                    Assert.That(_file.TryRead(out var kept), Is.True);
                    Assert.That(kept.Cells[2], Is.EqualTo(new Vector2Int(0, 4)), "보내는 배치로 다시 남긴다");
                    // 저장이 나가 있는 사이에 배치가 한 번 더 바뀌었지만 남기지는 않았다.
                    _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 5));
                }
            };
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 4), (8, 4, 4))));

            Drain(sync.Send());

            Assert.That(_file.Exists, Is.False, "보낸 것보다 오래됐거나 같은 파일은 보낸 뒤에 지운다");
        }

        [Test]
        public void LayoutRejectedBeforeSendingIsDiscarded()
        {
            var sync = BuildLoadedSync();
            _housing.FindWanderer(2).TryMoveAnchor(new Vector2Int(0, 3));
            sync.KeepPending();
            // 저장용 조회의 격자가 홈과 다르면 보내기 전 검증에 걸린다.
            var otherGrid = Response(); otherGrid["grid"]["width"] = 20; otherGrid["grid"]["height"] = 20;
            _responses.Enqueue(Ok(otherGrid));

            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Send()); }
            finally { LogAssert.ignoreFailingMessages = false; }

            Assert.That(Puts, Is.EqualTo(0));
            Assert.That(sync.LastError, Does.Contain("LAYOUT_REJECTED"));
            Assert.That(_file.Exists, Is.False, "검증에 걸린 배치는 버린다");
        }

        // ---------- 다음 실행에 되살리기 ----------

        [Test]
        public void NextRunStandsTheKeptLayoutOnTheServerLayoutAndSendsItAtOnce()
        {
            // 2번은 옮겼고, 8번은 회수했고, 9번은 새로 놓았다. 77번은 이제 갖고 있지 않다.
            _file.Write(Layout(ServerNow.AddHours(-23), (2, 0, 3), (9, 6, 6), (77, 3, 3)));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (9, 6, 6))));

            Drain(sync.Load());

            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(_housing.FindWanderer(9).PlacementCell, Is.EqualTo(new Vector2Int(6, 6)));
            Assert.That(_housing.FindWanderer(8), Is.Null, "남긴 배치에 없는 도깨비는 세우지 않는다");
            Assert.That(_housing.FindWanderer(77), Is.Null, "서버가 모르는 도깨비는 세우지 않는다");
            Assert.That(_sent, Has.Count.EqualTo(3), "불러오기 1번, 저장용 조회 1번, 저장 1번");
            Assert.That(_sent[2].method, Is.EqualTo("PUT"));
            var items = Items(_sent[2].body);
            Assert.That(items, Does.Contain("SPIRIT:2@0,3").And.Contain("SPIRIT:9@6,6"));
            Assert.That(items, Has.None.StartsWith("SPIRIT:8@").And.None.StartsWith("SPIRIT:77@"));
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@0,3;9@6,6;|B:1@5,0;"), "건물을 적지 않은 옛 파일이면 건물은 서버의 자리를 쓴다");
            Assert.That(_file.Exists, Is.False, "보낸 뒤에 지운다");
        }

        [Test]
        public void KeepingABuildingChangeWritesItsCellAndTheNextRunRestoresAndSendsIt()
        {
            var sync = BuildLoadedSync();
            // 건물만 옮긴다. 도깨비는 그대로다.
            int id = _housing.FindBuilding(1).PlacementId;
            _housing.ExecuteAction(id, HousingAction.Move);
            _housing.SelectCell(new Vector2Int(3, 1));
            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(2, 0)));

            sync.KeepPending();

            Assert.That(_file.TryRead(out var kept), Is.True, "건물만 달라져도 남긴다");
            Assert.That(kept.BuildingCells[1], Is.EqualTo(new Vector2Int(2, 0)));

            // 다음 실행. 서버는 아직 옛 자리(5,0)를 갖고 있다.
            UnityEngine.Object.DestroyImmediate(_root);
            sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            var saved = Response(); saved["buildings"][0]["position"] = new JObject { ["x"] = 2, ["y"] = 0 };
            _responses.Enqueue(Ok(saved));

            Drain(sync.Load());

            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(2, 0)), "남긴 자리에 세운다");
            Assert.That(_sent[_sent.Count - 1].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[_sent.Count - 1].body), Does.Contain("BUILDING:1@2,0"));
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@2,0;"));
            Assert.That(_file.Exists, Is.False, "보낸 뒤에 지운다");
        }

        [Test]
        public void KeepingAFlipWritesItAndTheNextRunRestoresAndSendsTheFacing()
        {
            var sync = BuildLoadedSync();
            // 건물을 뒤집기만 한다. 자리는 그대로다.
            Assert.That(_housing.TryFlipBuilding(1), Is.True);

            sync.KeepPending();

            Assert.That(_file.TryRead(out var kept), Is.True, "방향만 달라져도 남긴다");
            Assert.That(kept.IsBuildingFlipped(1), Is.True);

            // 다음 실행. 서버는 아직 기본 방향을 갖고 있다.
            UnityEngine.Object.DestroyImmediate(_root);
            sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            var saved = Response(); saved["buildings"][0]["flipped"] = true;
            _responses.Enqueue(Ok(saved));

            Drain(sync.Load());

            Assert.That(_housing.FindBuilding(1).Flipped, Is.True, "남긴 방향으로 세운다");
            Assert.That(_sent[_sent.Count - 1].method, Is.EqualTo("PUT"));
            JObject building = null;
            foreach (JObject item in (JArray)_sent[_sent.Count - 1].body["items"]) if ((string)item["type"] == "BUILDING") building = item;
            Assert.That((bool)building["flipped"], Is.True);
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;|B:1@5,0f;"));
            Assert.That(_file.Exists, Is.False, "보낸 뒤에 지운다");
        }

        [Test]
        public void KeptBuildingTheServerNoLongerKnowsIsNotRestoredOrSent()
        {
            var spirits = new Dictionary<int, Vector2Int> { [2] = new Vector2Int(1, 1), [8] = new Vector2Int(4, 4) };
            var buildings = new Dictionary<int, Vector2Int> { [1] = new Vector2Int(2, 0), [7] = new Vector2Int(0, 4) };
            _file.Write(new ExhibitionPendingLayout(ServerNow.AddHours(-1), Grid, spirits, buildings));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Load());

            Assert.That(_housing.FindBuilding(1).Cell, Is.EqualTo(new Vector2Int(2, 0)));
            Assert.That(_housing.FindBuilding(7), Is.Null, "서버의 보유 목록에 없는 건물은 세우지 않는다");
            Assert.That(_sent[_sent.Count - 1].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[_sent.Count - 1].body), Has.None.StartsWith("BUILDING:7"));
        }

        /// <summary>받침대 목록(relics)을 주는 서버의 응답. 5번 받침대가 (0,6)에 놓여 있다.</summary>
        private static JObject WithPedestals()
        {
            var response = Response();
            response["relics"] = JArray.Parse(@"[{'relicId':5,'realName':'상감 청자 매병','displayed':true,'position':{'x':0,'y':6}}]");
            return response;
        }

        [Test]
        public void KeepingAPedestalMoveWritesItAndTheNextRunRestoresAndSendsIt()
        {
            var sync = BuildSync();
            _responses.Enqueue(Ok(WithPedestals()));
            Drain(sync.Load());
            var relic = _housing.FindRelic(5);
            Assert.That(_housing.ArrangeMove(relic.PlacementId, new Vector2Int(6, 6), true), Is.True);

            sync.KeepPending();

            Assert.That(_file.TryRead(out var kept), Is.True);
            Assert.That(kept.RelicCells[5], Is.EqualTo(new Vector2Int(6, 6)));
            Assert.That(kept.IsRelicFlipped(5), Is.True);

            // 다음 실행. 서버에는 아직 앞 자리가 있다.
            UnityEngine.Object.DestroyImmediate(_root);
            sync = BuildSync();
            _responses.Enqueue(Ok(WithPedestals()));
            _responses.Enqueue(Ok(WithPedestals()));
            _responses.Enqueue(Ok(null));

            Drain(sync.Load());

            Assert.That(_housing.FindRelic(5).Cell, Is.EqualTo(new Vector2Int(6, 6)), "남긴 자리에 세운다");
            Assert.That(_housing.FindRelic(5).Flipped, Is.True);
            Assert.That(_sent[_sent.Count - 1].method, Is.EqualTo("PUT"));
            Assert.That(Items(_sent[_sent.Count - 1].body), Does.Contain("RELIC:5@6,6"));
            Assert.That(_file.Exists, Is.False, "보낸 뒤에 지운다");
        }

        [Test]
        public void KeptPedestalIsNotRestoredForAServerThatDoesNotKnowPedestals()
        {
            var spirits = new Dictionary<int, Vector2Int> { [2] = new Vector2Int(1, 1), [8] = new Vector2Int(4, 4) };
            var relics = new Dictionary<int, Vector2Int> { [5] = new Vector2Int(6, 6) };
            _file.Write(new ExhibitionPendingLayout(ServerNow.AddHours(-1), Grid, spirits, relicCells: relics));
            var sync = BuildSync();
            // 옛 서버(relics 없음). 남긴 도깨비 자리가 서버와 같아 보낼 것이 없다.
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_housing.FindRelic(5), Is.Null, "서버가 받침대를 모르면 남긴 받침대를 세우지 않는다");
            Assert.That(Puts, Is.EqualTo(0));
        }

        [Test]
        public void KeptLayoutWithNoBuildingsRecallsTheServerBuilding()
        {
            var spirits = new Dictionary<int, Vector2Int> { [2] = new Vector2Int(1, 1), [8] = new Vector2Int(4, 4) };
            _file.Write(new ExhibitionPendingLayout(ServerNow.AddHours(-1), Grid, spirits, new Dictionary<int, Vector2Int>()));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            var saved = Response(); saved["buildings"][0]["displayed"] = false; ((JObject)saved["buildings"][0]).Remove("position");
            _responses.Enqueue(Ok(saved));

            Drain(sync.Load());

            Assert.That(_housing.Buildings, Is.Empty, "남긴 배치에서 회수한 건물은 세우지 않는다");
            Assert.That(Items(_sent[_sent.Count - 1].body), Has.None.StartsWith("BUILDING:"));
            Assert.That(sync.SyncedSignature, Is.EqualTo("2@1,1;8@4,4;"));
        }

        [Test]
        public void KeptLayoutOlderThanADayByTheServerClockIsDiscarded()
        {
            // 기기 시계(26일)로는 미래지만 서버 시각(28일 21시)으로는 하루가 넘었다.
            _file.Write(Layout(ServerNow.AddDays(-1).AddMinutes(-1), (2, 0, 3)));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)), "서버 배치 그대로다");
            Assert.That(_housing.FindWanderer(8), Is.Not.Null);
            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void FreshnessUsesTheServerTimeOfTheResponseEvenWhenTheClockRefusesIt()
        {
            _file.Write(Layout(ServerNow.AddHours(-1), (2, 0, 3), (8, 4, 4)));
            // 기기 시계는 서버보다 이틀 늦다. 시계가 이 응답을 받지 않아도(시계 없이 세운 경우와 같다) 서버 시각으로 잰다.
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            var sync = BuildSync(clock: false);
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (8, 4, 4))));

            Drain(sync.Load());

            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(Puts, Is.EqualTo(1));
            Assert.That(_file.Exists, Is.False);
        }

        private static JObject ResponseAt(DateTime now)
        {
            var response = Response();
            response["today"] = now.ToString("yyyy-MM-dd");
            response["now"] = now.ToString("yyyy-MM-ddTHH:mm:ss");
            return response;
        }

        /// <summary>요청이 나가 있는 사이에 앱이 뒤로 내려갔다 돌아온 것처럼 만들어, 시계가 그 응답을 받지 않게 한다.</summary>
        private void SuspendDuring(Func<int, bool> which)
        {
            int gets = 0;
            _whileWaiting = method =>
            {
                if (method != "GET" || !which(gets++)) return;
                _clock.Suspend();
                _clock.Resume();
            };
        }

        [Test]
        public void LoadAsksAgainWhenTheClockRefusesTheResponseAndJudgesByTheNewTime()
        {
            // 남긴 지 23시간째의 응답을 기다리는 사이 앱이 뒤에 2시간 있었다. 돌아온 지금은 25시간째다.
            _file.Write(Layout(ServerNow.AddHours(-23), (2, 0, 3), (8, 4, 4)));
            var sync = BuildSync();
            SuspendDuring(index => index == 0);
            _responses.Enqueue(Ok(ResponseAt(ServerNow)));
            _responses.Enqueue(Ok(ResponseAt(ServerNow.AddHours(2))));

            Drain(sync.Load());

            Assert.That(_sent, Has.Count.EqualTo(2), "한 번 더 물었고 남긴 배치는 보내지 않았다");
            Assert.That(sync.Loaded, Is.True);
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)), "하루가 넘어 서버 배치 그대로다");
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void LoadDoesNotFinishWhileTheClockKeepsRefusingAndLeavesTheKeptLayout()
        {
            _file.Write(Layout(ServerNow.AddHours(-1), (2, 0, 3), (8, 4, 4)));
            var sync = BuildSync();
            SuspendDuring(index => true);
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));

            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Load()); }
            finally { LogAssert.ignoreFailingMessages = false; }

            Assert.That(_sent, Has.Count.EqualTo(2));
            Assert.That(sync.Loaded, Is.False, "다음 차례에 다시 불러온다");
            Assert.That(sync.LastError, Is.Not.Null);
            Assert.That(_housing.Wanderers, Is.Empty);
            Assert.That(_file.Exists, Is.True);

            // 다음 차례에는 시계가 응답을 받아 남긴 배치를 되살려 보낸다.
            _whileWaiting = null;
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Saved((2, 0, 3), (8, 4, 4))));
            Drain(sync.Load());
            Assert.That(sync.Loaded, Is.True);
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void LoadWithoutAKeptLayoutDoesNotAskAgainWhenTheClockRefuses()
        {
            var sync = BuildSync();
            SuspendDuring(index => true);
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(sync.Loaded, Is.True);
        }

        [Test]
        public void KeptLayoutForAnotherGridIsDiscarded()
        {
            _file.Write(new ExhibitionPendingLayout(ServerNow, new Vector2Int(20, 20),
                new Dictionary<int, Vector2Int> { [2] = new Vector2Int(0, 3) }));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void KeptLayoutEqualToTheServerIsDeletedWithoutSending()
        {
            _file.Write(Layout(ServerNow.AddMinutes(-5), (2, 1, 1), (8, 4, 4)));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_sent, Has.Count.EqualTo(1), "앞 실행의 저장이 닿아 있었으면 다시 보내지 않는다");
            Assert.That(_file.Exists, Is.False);
        }

        [Test]
        public void KeptLayoutStaysWhenItsSendFailsAndWhenThereIsNoInternet()
        {
            _file.Write(Layout(ServerNow.AddMinutes(-5), (2, 0, 3), (8, 4, 4)));
            var sync = BuildSync();
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(Ok(Response()));
            _responses.Enqueue(new ServerApiResult(false, "E500", "서버 오류", status: 500));

            LogAssert.ignoreFailingMessages = true;
            try { Drain(sync.Load()); }
            finally { LogAssert.ignoreFailingMessages = false; }

            Assert.That(Puts, Is.EqualTo(1), "그 자리에서 다시 보내지 않는다");
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(0, 3)), "홈은 남긴 배치로 서 있다");
            Assert.That(sync.HasUnsentChanges, Is.True, "다음 차례가 다시 보낸다");
            Assert.That(_file.Exists, Is.True, "다음 실행도 다시 쓸 수 있게 둔다");
        }

        [Test]
        public void KeptLayoutIsStoodButNotSentWithoutInternet()
        {
            _file.Write(Layout(ServerNow.AddMinutes(-5), (2, 0, 3), (8, 4, 4)));
            var sync = BuildSync(online: false);
            _responses.Enqueue(Ok(Response()));

            Drain(sync.Load());

            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(_housing.FindWanderer(2).PlacementCell, Is.EqualTo(new Vector2Int(0, 3)));
            Assert.That(_file.Exists, Is.True);
        }
    }
}
