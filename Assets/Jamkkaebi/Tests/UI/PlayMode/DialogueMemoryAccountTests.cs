using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 셸의 공유 기록(SharedRecords)을 계정을 바꿔 가며 다시 띄워, 도깨비 대화 기억이 계정마다 다른 파일에 남고
    /// 원래 계정으로 돌아오면 되살아나는지 확인한다. 파일 이름을 정하는 실제 경로를 지난다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬 전체가 아니라 공유 기록 컴포넌트만 띄운다. 탭 씬은 서버 모드에서 실제 요청을 보내므로 여기서는 싣지 않는다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 API 클라이언트가 모든 요청에 연결 실패로 답하고, 토큰은 테스트가 지어낸 것이다.
    /// 실제 서버의 로그인·토큰 발급을 대신하지 않는다.</item>
    /// <item>기억은 임시 폴더에 남긴다. 개발자의 플레이 기록을 읽거나 쓰지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class DialogueMemoryAccountTests
    {
        private const string CatalogPath = "Assets/Jamkkaebi/Configuration/CollectionCatalog.asset";
        private const string AccountA = "AAAA1111";
        private const string AccountB = "BBBB2222";

        private string _directory;
        private GameObject _shell;

        [SetUp]
        public void SetUp()
        {
            // 모델이 붙으면 셸이 모델을 올리려 든다. 이 테스트는 기억 파일만 본다.
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _directory = Path.Combine(Application.temporaryCachePath, "npc-account-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            SharedRecords.DialogueMemoryDirectoryOverride = _directory;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return CloseShell();
            SharedRecords.DialogueMemoryDirectoryOverride = null;
            ServerSession.Close();
            if (!string.IsNullOrEmpty(_directory) && Directory.Exists(_directory)) Directory.Delete(_directory, true);
            _directory = null;
        }

        /// <summary>
        /// 계정 A가 남긴 이름 반응과 깨어남 감사가 계정 B에는 보이지 않고, B가 남긴 것도 A에 넘어오지 않으며,
        /// A로 돌아오면 A의 것이 그대로 되살아나는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator Accounts_KeepSeparateMemoryAndOriginalComesBack()
        {
            yield return OpenShell(ServerClient(Token(AccountA)));
            ISpiritDialogueSource dialogue = SharedRecords.Current.Dialogue;
            dialogue.RememberAwakening(2);
            dialogue.RememberNaming(8, "옛이름", "달래", "옛이름", false);
            Assert.That(dialogue.OwesAwakening(2), Is.True);
            Assert.That(dialogue.OwesNaming(8), Is.True, "이름 반응이 남아야 뒤의 확인이 뜻이 있다");
            yield return CloseShell();
            string fileA = AccountFile(AccountA);
            Assert.That(File.Exists(fileA), Is.True, "계정 A의 파일이 생겨야 한다");

            yield return OpenShell(ServerClient(Token(AccountB)));
            dialogue = SharedRecords.Current.Dialogue;
            Assert.That(dialogue.OwesAwakening(2), Is.False, "A의 깨어남 감사가 B에 넘어오면 안 된다");
            Assert.That(dialogue.OwesNaming(8), Is.False, "A가 지어 준 이름의 반응이 B에 넘어오면 안 된다");
            dialogue.RememberAwakening(9);
            yield return CloseShell();
            Assert.That(File.Exists(AccountFile(AccountB)), Is.True, "계정 B의 파일이 생겨야 한다");
            Assert.That(AccountFile(AccountB), Is.Not.EqualTo(fileA));

            yield return OpenShell(ServerClient(Token(AccountA)));
            dialogue = SharedRecords.Current.Dialogue;
            Assert.That(dialogue.OwesAwakening(2), Is.True, "A로 돌아오면 A의 깨어남 감사가 되살아나야 한다");
            Assert.That(dialogue.OwesNaming(8), Is.True, "A로 돌아오면 A의 이름 반응이 되살아나야 한다");
            Assert.That(dialogue.OwesAwakening(9), Is.False, "B의 깨어남 감사가 A에 넘어오면 안 된다");

            Assert.That(File.Exists(Path.Combine(_directory, SharedRecords.DialogueMemoryFileName)), Is.False,
                "서버 모드는 모의 모드의 파일을 만들지 않는다");
        }

        /// <summary>모의 모드의 기억은 기존 파일에 남고, 서버 계정은 그것을 읽지 않으며, 모의 모드로 돌아오면 그대로인지 확인한다.</summary>
        [UnityTest]
        public IEnumerator MockMode_KeepsSharedFileApartFromAccounts()
        {
            yield return OpenShell(null);
            Assert.That(SharedRecords.Current.UsesServer, Is.False);
            SharedRecords.Current.Dialogue.RememberAwakening(2);
            yield return CloseShell();
            string shared = Path.Combine(_directory, SharedRecords.DialogueMemoryFileName);
            Assert.That(File.Exists(shared), Is.True, "모의 모드는 기존 파일 이름을 쓴다");

            yield return OpenShell(ServerClient(Token(AccountA)));
            Assert.That(SharedRecords.Current.Dialogue.OwesAwakening(2), Is.False, "모의 모드의 기록을 계정으로 옮기지 않는다");
            SharedRecords.Current.Dialogue.RememberAwakening(8);
            yield return CloseShell();

            yield return OpenShell(null);
            Assert.That(SharedRecords.Current.Dialogue.OwesAwakening(2), Is.True, "모의 모드의 기록은 그대로 남아 있다");
            Assert.That(SharedRecords.Current.Dialogue.OwesAwakening(8), Is.False, "계정의 기록이 모의 모드에 넘어오면 안 된다");
        }

        /// <summary>
        /// 서버 모드인데 계정을 알 수 없으면(토큰 없음) 켜져 있는 동안만 기억하고 파일을 남기지 않아,
        /// 다시 띄우면 남은 것이 없는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator UnknownAccount_RemembersOnlyWhileRunning()
        {
            yield return OpenShell(ServerClient(null));
            Assert.That(SharedRecords.Current.UsesServer, Is.True);
            SharedRecords.Current.Dialogue.RememberAwakening(2);
            Assert.That(SharedRecords.Current.Dialogue.OwesAwakening(2), Is.True, "켜져 있는 동안에는 기억한다");
            yield return CloseShell();
            Assert.That(Directory.GetFiles(_directory), Is.Empty, "누구 것인지 모르는 기억을 파일에 남기지 않는다");

            yield return OpenShell(ServerClient(null));
            Assert.That(SharedRecords.Current.Dialogue.OwesAwakening(2), Is.False);
        }

        // ---------- 셸 띄우기와 내리기 ----------

        /// <summary>공유 기록 컴포넌트를 띄운다. api가 null이면 모의 모드다(환경에 서버 주소가 없을 때).</summary>
        private IEnumerator OpenShell(JamkkaebiApiClient api)
        {
            // api가 null이면 셸이 평소대로 서버 연결을 찾는다. 환경 변수의 주소나, 에디터에서 로컬 검증 서버가 놓은
            // 개발용 세션 파일이 있으면 서버 모드가 되어 실제 요청을 보내므로 그때는 돌리지 않는다.
            if (api == null && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable)))
                Assert.Ignore("서버 주소가 설정돼 있어 모의 모드의 셸을 띄울 수 없습니다.");
#if UNITY_EDITOR
            if (api == null && File.Exists(ServerConnection.DevSessionPath))
                Assert.Ignore("로컬 검증 서버의 개발용 세션 파일이 있어 모의 모드의 셸을 띄울 수 없습니다.");
#endif
            Assert.That(SharedRecords.Current, Is.Null, "앞의 셸이 내려가 있어야 한다");
            // 셸은 서버 세션에 클라이언트가 있으면 그것을 쓴다. 계정을 바꿔 띄울 때마다 세션의 클라이언트를 갈아 끼운다.
            ServerSession.Open(api);

            _shell = new GameObject("SharedRecords (test)");
            _shell.SetActive(false);
            var records = _shell.AddComponent<SharedRecords>();
            FieldInfo catalog = typeof(SharedRecords).GetField("_collectionCatalog", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(catalog, Is.Not.Null, "SharedRecords의 카탈로그 필드 이름이 바뀌었다");
            catalog.SetValue(records, LoadCatalog());
            _shell.SetActive(true);

            Assert.That(SharedRecords.Current, Is.SameAs(records));
            Assert.That(records.Dialogue, Is.InstanceOf<NpcSpiritDialogueSource>(), "대사 자료를 읽어 실제 대사 경계가 붙어야 한다");
            // 시작할 때의 작업대 조회(서버 모드에서는 연결 실패로 끝난다)가 지나가게 둔다.
            yield return null;
            yield return null;
        }

        private IEnumerator CloseShell()
        {
            if (_shell != null) Object.Destroy(_shell);
            _shell = null;
            yield return null;
            Assert.That(SharedRecords.Current, Is.Null, "셸이 내려가면 공유 기록도 비워진다");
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

        private string AccountFile(string subject) =>
            Path.Combine(_directory, "npc_memory_" + ServerAccount.FileKey(subject) + ".json");

        // ---------- 서버 없는 서버 모드 ----------

        private static JamkkaebiApiClient ServerClient(string accessToken) =>
            new JamkkaebiApiClient("https://example.invalid", accessToken, Offline);

        private static IEnumerator Offline(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            completed(new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
            yield break;
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
