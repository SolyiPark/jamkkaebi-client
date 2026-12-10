using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Tests.UI.Support;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 홈이 놓인 도깨비를 대사 쪽에 알리는지 본다: 배치가 자리 잡으면 한 번, 그 뒤 도깨비를 놓거나 회수할 때마다 그때 놓인 것 전부를 알린다.
    /// 대사 쪽은 이 목록으로 놓인 도깨비의 대사를 먼저 만들고, 처음 받은 목록 뒤에 새로 놓인 도깨비의 손님 관람 대사를 먼저 만든다(npc-v0.10.0).
    /// </summary>
    /// <remarks>
    /// 셸 없이 홈만 세운 경우와, 셸의 공유 기록(SharedRecords)을 띄운 모의 모드·서버 모드를 본다. 서버 모드는 바꿔 끼운 전송으로 저장된 배치를 돌려준다.
    /// 대사 쪽은 기록하는 대역이라, 패키지가 그 목록으로 만드는 차례를 바꾸는지는 보지 않는다.
    /// </remarks>
    public sealed class HomePlacedSpiritsReportTests
    {
        private const string CatalogPath = "Assets/Jamkkaebi/Configuration/CollectionCatalog.asset";
        private const string ExhibitionPath = "/api/exhibition";
        private const float Timeout = 10f;

        private GameObject _root;
        private GameObject _shell;
        private ExhibitionGrid _grid;
        private ExhibitionBehaviorPolicy _policy;
        private ExhibitionHousing _housing;
        private RecordingDialogueSource _dialogue;
        private string _directory;
        private bool _sessionOpened;
        private int _demoSpirit;
        private bool _holdExhibition;
        private readonly List<string> _sent = new List<string>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [SetUp]
        public void SetUp()
        {
            _demoSpirit = ExhibitionHousing.DemoSpiritRelicId;
            _sent.Clear();
            _holdExhibition = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_root) Object.Destroy(_root);
            if (_shell) Object.Destroy(_shell);
            if (_grid) Object.Destroy(_grid);
            if (_policy) Object.Destroy(_policy);
            yield return null;
            ExhibitionHousing.DemoSpiritRelicId = _demoSpirit;
            SharedRecords.MockStartsEmptyOverride = null;
            SharedRecords.DialogueMemoryDirectoryOverride = null;
            ExhibitionPendingFile.DirectoryOverride = null;
            if (_sessionOpened) ServerSession.Close();
            _sessionOpened = false;
            if (!string.IsNullOrEmpty(_directory) && Directory.Exists(_directory)) Directory.Delete(_directory, true);
            _directory = null;
        }

        /// <summary>홈을 세운다. 대사 쪽은 홈이 시작하기 전에 넣는다.</summary>
        private IEnumerator BuildHome()
        {
            _grid = ScriptableObject.CreateInstance<ExhibitionGrid>();
            _policy = ScriptableObject.CreateInstance<ExhibitionBehaviorPolicy>();
            JsonUtility.FromJsonOverwrite("{\"_enableAmbientMovement\":false}", _policy);

            _root = new GameObject("Home");
            _root.SetActive(false);
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(_root.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 0, -10);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true;
            var sceneRoot = _root.AddComponent<MirrorSceneRoot>();
            sceneRoot.sceneCamera = camera;
            _root.AddComponent<ExhibitionCameraController>().Configure(camera);
            var surfaceObject = new GameObject("Surface"); surfaceObject.transform.SetParent(_root.transform, false);
            var surface = surfaceObject.AddComponent<ExhibitionSurface>();
            SetField(surface, "_grid", _grid);
            var content = new GameObject("Content"); content.transform.SetParent(surfaceObject.transform, false);
            var intro = _root.AddComponent<ExhibitionIntro>();
            _housing = _root.AddComponent<ExhibitionHousing>();
            SetField(_housing, "_surface", surface);
            SetField(_housing, "_content", content.transform);
            SetField(_housing, "_policy", _policy);
            _dialogue = new RecordingDialogueSource();
            _housing.SetDialogueSource(_dialogue);
            _root.SetActive(true);
            yield return null;
            intro.Complete();
        }

        /// <summary>셸의 공유 기록을 띄운다. api가 null이면 모의 모드다.</summary>
        private IEnumerator OpenShell(JamkkaebiApiClient api)
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            // api가 null이면 셸이 평소대로 서버 연결을 찾는다. 서버 주소나 로컬 검증 서버의 세션 파일이 있으면 모의 모드가 되지 않는다.
            if (api == null && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable)))
                Assert.Ignore("서버 주소가 설정돼 있어 모의 모드의 셸을 띄울 수 없습니다.");
#if UNITY_EDITOR
            if (api == null && File.Exists(ServerConnection.DevSessionPath))
                Assert.Ignore("로컬 검증 서버의 개발용 세션 파일이 있어 모의 모드의 셸을 띄울 수 없습니다.");
#endif
            Assert.That(SharedRecords.Current, Is.Null, "앞의 셸이 내려가 있어야 한다");
            // 대화 기억과 보내지 못한 배치를 실제 저장 위치에 남기지 않는다.
            _directory = Path.Combine(Application.temporaryCachePath, "home-placed-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            SharedRecords.DialogueMemoryDirectoryOverride = _directory;
            ExhibitionPendingFile.DirectoryOverride = _directory;
            ServerSession.Open(api);
            _sessionOpened = true;

            _shell = new GameObject("SharedRecords (test)");
            _shell.SetActive(false);
            var records = _shell.AddComponent<SharedRecords>();
            FieldInfo catalog = typeof(SharedRecords).GetField("_collectionCatalog", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(catalog, Is.Not.Null, "SharedRecords의 카탈로그 필드 이름이 바뀌었다");
            catalog.SetValue(records, LoadCatalog());
            _shell.SetActive(true);
            Assert.That(SharedRecords.Current, Is.SameAs(records));
            yield return null;
        }

        private static CollectionCatalog LoadCatalog()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CollectionCatalog>(CatalogPath);
            Assert.That(catalog, Is.Not.Null, CatalogPath + "를 읽지 못했다");
            return catalog;
#else
            Assert.Ignore("에디터에서만 도는 테스트입니다(카탈로그 자산을 경로로 읽는다).");
            return null;
#endif
        }

        /// <summary>저장된 배치 조회에는 도깨비 2를 (1,1)에 둔 배치로, 그 밖의 요청에는 연결 실패로 답한다. 배치 조회는 붙잡아 둘 수 있다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            if (method == "GET" && path == ExhibitionPath)
            {
                while (_holdExhibition) yield return null;
                completed(new ServerApiResult(true, "OK", "성공", JObject.Parse(@"{
                    'grid':{'width':7,'height':7},
                    'spirits':[{'relicId':2,'spiritName':'달빛','displayed':true,'hidden':false,'position':{'x':1,'y':1}}],
                    'buildings':[]}"), 200));
                yield break;
            }
            completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private List<int> Placed() => _housing.Wanderers.Select(wanderer => wanderer.RelicId).ToList();

        private List<int> LastReport()
        {
            Assert.That(_dialogue.PlacedSpirits, Is.Not.Empty, "놓인 도깨비를 알린 적이 없다");
            return _dialogue.PlacedSpirits[_dialogue.PlacedSpirits.Count - 1];
        }

        // ---------- 셸 없이 홈만 ----------

        [UnityTest]
        public IEnumerator HomeTellsTheDialogueWhichSpiritsArePlacedEachTimeTheyChange()
        {
            yield return BuildHome();
            Assert.That(_dialogue.PlacedSpirits, Is.Not.Empty, "셸 없이 홈만 열면 시작할 때 놓인 도깨비를 한 번 알린다");
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
            int started = _dialogue.PlacedSpirits.Count;

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(3, 3)), Is.True);
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(started + 1), "놓을 때마다 알린다");
            Assert.That(LastReport(), Has.Member(2));
            Assert.That(LastReport(), Is.EquivalentTo(Placed()), "그때 놓인 것 전부를 넘긴다");

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 3, "별빛"), new Vector2Int(1, 1)), Is.True);
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
            Assert.That(LastReport(), Is.SupersetOf(new[] { 2, 3 }));

            Assert.That(_housing.ArrangeRecallSpirit(2), Is.True);
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(started + 3), "회수할 때도 알린다");
            Assert.That(LastReport(), Has.No.Member(2));
            Assert.That(LastReport(), Is.EquivalentTo(Placed()));
        }

        [UnityTest]
        public IEnumerator PlacingASpiritThatCannotStandThereTellsNothing()
        {
            yield return BuildHome();
            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(3, 3)), Is.True);
            int before = _dialogue.PlacedSpirits.Count;

            Assert.That(_housing.TryAddSpirit(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, 2, "달빛"), new Vector2Int(1, 1)), Is.False,
                "이미 놓인 도깨비는 다시 놓이지 않는다");
            Assert.That(_housing.ArrangeRecallSpirit(4), Is.False, "놓이지 않은 도깨비는 회수되지 않는다");
            Assert.That(_dialogue.PlacedSpirits.Count, Is.EqualTo(before), "바뀐 것이 없으면 알리지 않는다");
        }

        // ---------- 셸이 있을 때: 배치가 자리 잡은 뒤 처음 알린다 ----------

        /// <summary>
        /// 모의 모드는 보유 목록을 처음 받은 뒤, 그 목록으로 세운 데모 도깨비가 든 목록을 처음 알린다.
        /// 목록을 받기 전에 빈 목록을 먼저 알리면 데모 도깨비가 새로 놓인 것으로 치인다.
        /// </summary>
        [UnityTest]
        public IEnumerator MockHomeTellsOnceTheOwnedListIsReadWithTheDemoSpiritOnIt()
        {
            SharedRecords.MockStartsEmptyOverride = false;
            ExhibitionHousing.DemoSpiritRelicId = ExhibitionHousing.DefaultDemoSpiritRelicId;
            yield return OpenShell(null);
            Assume.That(SharedRecords.Current.UsesServer, Is.False);

            yield return BuildHome();
            yield return WaitFor(() => _housing.Inventory.HasLoaded && _housing.IsSpiritPlaced(ExhibitionHousing.DefaultDemoSpiritRelicId),
                "보유 목록을 받아 데모 도깨비를 세우기");
            yield return null;

            Assert.That(_dialogue.PlacedSpirits, Has.Count.EqualTo(1), "목록을 받기 전에는 알리지 않고, 받은 뒤 한 번 알린다");
            Assert.That(_dialogue.PlacedSpirits[0], Is.EqualTo(new[] { ExhibitionHousing.DefaultDemoSpiritRelicId }),
                "첫 알림에 데모 도깨비가 들어 있다");
        }

        /// <summary>
        /// 서버 모드는 저장된 배치를 되살린 뒤 그 배치를 처음 알린다. 되살리기 전에는(보유 목록 조회가 먼저 끝나도) 알리지 않는다.
        /// 되살리기 전에 빈 목록을 먼저 알리면 되살린 도깨비가 모두 새로 놓인 것으로 치이고, 끝내 불러오지 못하면 아무도 놓이지 않은 것이 된다.
        /// </summary>
        [UnityTest]
        public IEnumerator ServerHomeTellsOnlyAfterTheSavedLayoutIsRestored()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
                Assert.Ignore("네트워크가 없다고 보는 기기에서는 서버 동기화가 배치를 불러오지 않습니다.");
            _holdExhibition = true;
            yield return OpenShell(new JamkkaebiApiClient("https://example.invalid", Token("HOME1111"), Transport));
            Assume.That(SharedRecords.Current.UsesServer, Is.True);

            yield return BuildHome();
            Assert.That(_housing.ServerSync, Is.Not.Null, "서버 모드면 홈이 서버 동기화를 붙인다");
            yield return WaitFor(() => _sent.Contains(ExhibitionPath), "저장된 배치 조회");
            yield return null;
            Assert.That(_housing.ServerSync.Loaded, Is.False);
            Assert.That(_dialogue.PlacedSpirits, Is.Empty, "저장된 배치를 되살리기 전에는 알리지 않는다");

            _holdExhibition = false;
            yield return WaitFor(() => _housing.ServerSync.Loaded, "저장된 배치 되살리기");
            yield return null;
            Assert.That(_housing.IsSpiritPlaced(2), Is.True, "저장된 배치의 도깨비가 섰다");
            Assert.That(_dialogue.PlacedSpirits, Has.Count.EqualTo(1), "되살린 뒤 한 번 알린다(도깨비를 하나씩 세울 때마다가 아니다)");
            Assert.That(_dialogue.PlacedSpirits[0], Has.Member(2), "첫 알림이 되살린 배치다");
            Assert.That(_dialogue.PlacedSpirits[0], Is.EquivalentTo(Placed()));
        }
    }
}
