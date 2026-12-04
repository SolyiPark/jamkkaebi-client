using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 셸의 공유 기록(SharedRecords)을 씬째로 내렸다 다시 띄워도 서버 세션이 같은 API 클라이언트와 계정을 내주는지,
    /// 셸이 프로필 응답으로 프로필 바의 값과 게임 시계의 닉네임을 채우는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬 전체가 아니라 공유 기록 컴포넌트와 프로필 바의 값 컴포넌트만 임시 씬에 띄운다. 탭 씬은 서버 모드에서 실제 요청을 보낸다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 프로필 요청에만 답하고 나머지는 연결 실패로 답한다. 토큰은 테스트가 지어낸 것이다.
    /// 실제 서버의 로그인·프로필 응답을 대신하지 않는다.</item>
    /// <item>대화 기억은 임시 폴더에 남긴다.</item>
    /// </list>
    /// </remarks>
    public sealed class ServerSessionShellTests
    {
        private const string CatalogPath = "Assets/Jamkkaebi/Configuration/CollectionCatalog.asset";
        private const string Account = "AAAA1111";

        private readonly List<string> _sent = new List<string>();
        private JObject _profile;
        private string _directory;
        private Scene _scene;
        private ProfileDataSource _profileSource;

        [SetUp]
        public void SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _directory = Path.Combine(Application.temporaryCachePath, "server-session-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            SharedRecords.DialogueMemoryDirectoryOverride = _directory;
            ServerSession.Close();
            _sent.Clear();
            _profile = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return CloseShell();
            SharedRecords.DialogueMemoryDirectoryOverride = null;
            SharedRecords.ClockOverride = null;
            ServerSession.Close();
            if (!string.IsNullOrEmpty(_directory) && Directory.Exists(_directory)) Directory.Delete(_directory, true);
            _directory = null;
        }

        /// <summary>
        /// 셸의 씬을 내리고 새 씬에 다시 띄워도 공유 클라이언트가 같은 객체이고 토큰과 계정이 남아 있는지,
        /// 다시 뜬 셸이 응답을 기다리지 않고 세션이 아는 닉네임을 그리는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ReloadedShell_GetsTheSameClientAndAccount()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            _profile = Profile("달토끼");

            yield return OpenShell();
            Assert.That(SharedRecords.Current.Api, Is.SameAs(client), "세션에 있는 클라이언트를 쓴다");
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("달토끼"));
            yield return CloseShell();

            Assert.That(ServerSession.Api, Is.SameAs(client), "셸이 내려가도 세션은 남는다");
            Assert.That(client.Authenticated, Is.True);
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));

            // 다시 뜬 셸의 프로필 요청에는 답하지 않는다. 그래도 세션이 아는 값이 그려져야 한다.
            _profile = null;
            int sentBefore = _sent.Count;
            yield return OpenShell();

            Assert.That(SharedRecords.Current.Api, Is.SameAs(client), "다시 띄운 셸도 같은 클라이언트를 쓴다");
            Assert.That(SharedRecords.Current.UsesServer, Is.True);
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("달토끼"));
            Assert.That(SharedRecords.Current.GameClock.Nickname, Is.EqualTo("달토끼"));
            Assert.That(_sent.GetRange(sentBefore, _sent.Count - sentBefore), Does.Contain("/api/users/me"),
                "다시 뜬 셸도 프로필을 새로 묻는다");
        }

        /// <summary>
        /// 셸이 뜬 뒤 프로필 응답으로 프로필 바의 닉네임과 게임 시계의 닉네임이 채워지고, 연속 일수와 기본 그림은 그대로인지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator Shell_FillsTheProfileBarFromTheServer()
        {
            ServerSession.Open(ServerClient());
            _profile = Profile("달토끼");

            yield return OpenShell();

            Assert.That(_sent.FindAll(path => path == "/api/users/me").Count, Is.EqualTo(1), "프로필은 한 번 묻는다");
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("달토끼"));
            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(12), "연속 일수는 건드리지 않는다");
            Assert.That(_profileSource.Current.avatar == null, Is.True, "고른 도깨비가 없으면 기본 그림을 둔다");
            Assert.That(SharedRecords.Current.GameClock.Nickname, Is.EqualTo("달토끼"), "대사가 부르는 이름도 같은 값이다");

            // 다른 응답(전시관)이 새 닉네임을 알리면 프로필 바와 게임 시계가 함께 바뀐다.
            ServerSession.ObserveNickname(SharedRecords.Current.Api, Account, "별토끼");
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("별토끼"));
            Assert.That(SharedRecords.Current.GameClock.Nickname, Is.EqualTo("별토끼"));

            // 토큰이 지워지면(로그아웃, 토큰 폐기) 앞 계정의 닉네임을 남기지 않고 씬의 값으로 되돌린다.
            SharedRecords.Current.Api.SetTokens(null, null);
            Assert.That(ServerSession.Account, Is.Null);
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("닉네임"));
            Assert.That(SharedRecords.Current.GameClock.Nickname, Is.Null);
        }

        /// <summary>
        /// 프로필 응답의 연속 기록이 프로필 바에 들어가고, 게임 일자가 바뀌면 프로필을 한 번만 다시 물어 그날의 값으로 바뀌는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator SuccessStreak_FillsTheBarAndIsAskedAgainWhenTheDayChanges()
        {
            // 한국 시간 2026-12-03 19:00.
            DateTime utc = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            SharedRecords.ClockOverride = () => utc;
            ServerSession.Open(ServerClient());
            _profile = Profile("달토끼", Streak(3, 7, true));

            yield return OpenShell();
            yield return null;

            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(3));
            Assert.That(_profileSource.Current.succeededToday, Is.True);
            Assert.That(ProfileRequests(), Is.EqualTo(1), "같은 날에는 다시 묻지 않는다");

            // 정산 응답이 알린 값은 바로 그려진다.
            ServerSession.ObserveSuccessStreak(SharedRecords.Current.Api, Account, new SuccessStreak(4, 7, true));
            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(4));

            // 자정을 넘긴다. 서버는 그날 기준으로 "오늘은 아직"을 준다.
            _profile = Profile("달토끼", Streak(4, 7, false));
            utc = utc.AddHours(6);
            yield return null;
            yield return null;

            Assert.That(ProfileRequests(), Is.EqualTo(2), "날이 바뀌면 한 번 다시 묻는다");
            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(4));
            Assert.That(_profileSource.Current.succeededToday, Is.False);

            yield return null;
            Assert.That(ProfileRequests(), Is.EqualTo(2), "같은 날에 또 묻지 않는다");
        }

        /// <summary>연속 기록을 주지 않는 서버에는 날이 바뀌어도 프로필을 다시 묻지 않는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator DayChange_WithoutAStreakDoesNotAskAgain()
        {
            DateTime utc = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
            SharedRecords.ClockOverride = () => utc;
            ServerSession.Open(ServerClient());
            _profile = Profile("달토끼");

            yield return OpenShell();
            utc = utc.AddDays(1);
            yield return null;
            yield return null;

            Assert.That(ProfileRequests(), Is.EqualTo(1));
            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(12), "씬의 값을 그대로 둔다");
        }

        /// <summary>
        /// 첫 프로필 응답이 날이 바뀐 뒤에 늦게 와도(어제 기준의 값) 그 뒤에 오늘의 값을 한 번 다시 묻는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator LateFirstProfile_IsAskedAgainForTheNewDay()
        {
            DateTime utc = new DateTime(2026, 12, 3, 14, 59, 0, DateTimeKind.Utc);   // 한국 시간 23:59
            SharedRecords.ClockOverride = () => utc;
            ServerSession.Open(ServerClient());
            // 첫 조회는 답을 받지 못한 채로 둔다(연결 실패로 끝남). 그사이 날이 바뀐다.
            yield return OpenShell();
            utc = utc.AddMinutes(5);
            yield return null;
            yield return null;
            Assert.That(ProfileRequests(), Is.EqualTo(1), "연속 기록을 모르는 동안에는 다시 묻지 않는다");

            // 어제 기준의 응답이 늦게 들어온 것과 같다.
            _profile = Profile("달토끼", Streak(3, 7, false));
            ServerSession.ApplyProfile(Profile("달토끼", Streak(3, 7, true)));
            yield return null;
            yield return null;

            Assert.That(ProfileRequests(), Is.EqualTo(2), "기록을 알게 되면 바뀐 날짜로 한 번 다시 묻는다");
            Assert.That(_profileSource.Current.succeededToday, Is.False);
            yield return null;
            Assert.That(ProfileRequests(), Is.EqualTo(2));
        }

        /// <summary>
        /// 프로필 응답의 잔액이 프로필 바의 값에 들어가고, 정성이 바뀌는 응답을 받았다는 알림마다 셸이 프로필을 한 번 다시 물어 새 잔액으로 바꾸는지,
        /// 다시 묻기가 실패하면 앞의 값이 남는지, 로그아웃하면 잔액을 남기지 않는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator Jeongseong_FillsTheBarAndIsAskedAgainAfterItChanges()
        {
            ServerSession.Open(ServerClient());
            _profile = Profile("달토끼");
            _profile["jeongseong"] = 40;

            yield return OpenShell();
            yield return null;

            Assert.That(_profileSource.Current.jeongseongKnown, Is.True);
            Assert.That(_profileSource.Current.jeongseong, Is.EqualTo(40));
            Assert.That(ProfileRequests(), Is.EqualTo(1));

            // 정산·상자·방문 보상 응답을 받았다. 서버의 잔액이 바뀌었다.
            _profile["jeongseong"] = 52;
            Assert.That(ServerSession.MarkProfileStale(SharedRecords.Current.Api), Is.True);
            yield return null;

            Assert.That(ProfileRequests(), Is.EqualTo(2), "알림마다 한 번 다시 묻는다");
            Assert.That(_profileSource.Current.jeongseong, Is.EqualTo(52));

            // 다시 묻기가 실패하면 앞의 값이 남고 다시 보내지 않는다.
            JObject kept = _profile;
            _profile = null;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("프로필을 조회하지 못했습니다"));
            ServerSession.MarkProfileStale(SharedRecords.Current.Api);
            yield return null;
            yield return null;
            Assert.That(ProfileRequests(), Is.EqualTo(3));
            Assert.That(_profileSource.Current.jeongseong, Is.EqualTo(52));
            _profile = kept;

            SharedRecords.Current.Api.SetTokens(null, null);
            Assert.That(_profileSource.Current.jeongseongKnown, Is.False, "앞 계정의 잔액을 남기지 않는다");
        }

        /// <summary>잔액을 주지 않는 서버(옛 응답)면 프로필 바가 잔액을 모르는 것으로 두는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator Jeongseong_IsUnknownWhenTheServerDoesNotSendIt()
        {
            ServerSession.Open(ServerClient());
            _profile = Profile("달토끼");

            yield return OpenShell();
            yield return null;

            Assert.That(_profileSource.Current.nickname, Is.EqualTo("달토끼"));
            Assert.That(_profileSource.Current.jeongseongKnown, Is.False);
        }

        private int ProfileRequests() => _sent.FindAll(path => path == "/api/users/me").Count;

        /// <summary>프로필을 받지 못하면 모의 값으로 바꾸지 않고 씬의 글자를 그대로 두는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator ProfileFailure_KeepsTheSceneValues()
        {
            ServerSession.Open(ServerClient());

            yield return OpenShell();

            Assert.That(_sent.FindAll(path => path == "/api/users/me").Count, Is.EqualTo(1), "실패했다고 다시 묻지 않는다");
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("닉네임"));
            Assert.That(SharedRecords.Current.GameClock.Nickname, Is.Null);
            Assert.That(ServerSession.Account.FriendCode, Is.EqualTo(Account), "계정은 토큰에서 읽은 그대로다");
        }

        /// <summary>모의 모드의 셸은 세션에 아무것도 넣지 않고 프로필 바의 더미 값을 그대로 두는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator MockShell_LeavesTheSessionEmptyAndTheDummyProfile()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable)))
                Assert.Ignore("서버 주소가 설정돼 있어 모의 모드의 셸을 띄울 수 없습니다.");
#if UNITY_EDITOR
            if (File.Exists(ServerConnection.DevSessionPath))
                Assert.Ignore("로컬 검증 서버의 개발용 세션 파일이 있어 모의 모드의 셸을 띄울 수 없습니다.");
#endif
            yield return OpenShell();

            Assert.That(SharedRecords.Current.UsesServer, Is.False);
            Assert.That(ServerSession.Api, Is.Null);
            Assert.That(ServerSession.Account, Is.Null);
            Assert.That(_sent, Is.Empty);
            Assert.That(_profileSource.Current.nickname, Is.EqualTo("닉네임"));
            Assert.That(_profileSource.Current.consecutiveDays, Is.EqualTo(12));
        }

        // ---------- 셸 띄우기와 내리기 ----------

        /// <summary>임시 씬을 만들어 프로필 바의 값 컴포넌트와 공유 기록 컴포넌트를 띄운다. 클라이언트는 서버 세션의 것을 쓴다.</summary>
        private IEnumerator OpenShell()
        {
            Assert.That(SharedRecords.Current, Is.Null, "앞의 셸이 내려가 있어야 한다");
            _scene = SceneManager.CreateScene("ServerSessionShell-" + Guid.NewGuid().ToString("N"));

            var shell = new GameObject("SharedRecords (test)");
            SceneManager.MoveGameObjectToScene(shell, _scene);
            shell.SetActive(false);
            _profileSource = shell.AddComponent<ProfileDataSource>();
            var records = shell.AddComponent<SharedRecords>();
            SetField(records, "_collectionCatalog", LoadCatalog());
            SetField(records, "_profile", _profileSource);
            shell.SetActive(true);

            Assert.That(SharedRecords.Current, Is.SameAs(records));
            // 시작할 때의 프로필·작업대 조회가 지나가게 둔다.
            yield return null;
            yield return null;
        }

        private IEnumerator CloseShell()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            _profileSource = null;
            yield return null;
            Assert.That(SharedRecords.Current, Is.Null, "씬이 내려가면 공유 기록도 비워진다");
        }

        private static void SetField(SharedRecords records, string name, object value)
        {
            FieldInfo field = typeof(SharedRecords).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "SharedRecords의 " + name + " 필드 이름이 바뀌었다");
            field.SetValue(records, value);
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

        // ---------- 서버 없는 서버 모드 ----------

        private JamkkaebiApiClient ServerClient() =>
            new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport);

        /// <summary>프로필 요청에는 준비해 둔 응답으로, 그 밖의 요청과 준비한 응답이 없을 때는 연결 실패로 답한다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            if (path == "/api/users/me" && _profile != null)
                completed(new ServerApiResult(true, "OK", "프로필을 조회했습니다.", _profile, 200));
            else
                completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
            yield break;
        }

        private static JObject Profile(string nickname, JObject streak = null)
        {
            var profile = new JObject
            {
                ["friendCode"] = Account,
                ["nickname"] = nickname,
                ["spiritId"] = JValue.CreateNull()
            };
            if (streak != null) profile["successStreak"] = streak;
            return profile;
        }

        private static JObject Streak(int days, int bestDays, bool succeededToday) => new JObject
        {
            ["days"] = days,
            ["bestDays"] = bestDays,
            ["succeededToday"] = succeededToday
        };

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
