using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 도감 상세를 열어 신규 표시가 풀릴 때 "본 것"을 서버에 한 번 보내는지 확인한다.
    /// </summary>
    /// <remarks>서버는 없다. 전송을 바꿔 끼운 클라이언트가 보낸 요청을 적는다. 토큰은 테스트가 지어낸 것이다.</remarks>
    public sealed class CollectionViewedReporterTests
    {
        private sealed class Runner : MonoBehaviour { }

        private readonly List<string> _sent = new List<string>();
        private readonly List<string> _logged = new List<string>();
        private CollectionCatalog _catalog;
        private CollectionProgress _progress;
        private CollectionRecorder _recorder;
        private GameObject _shell;
        private Runner _host;
        private bool _fail;

        [SetUp]
        public void SetUp()
        {
            _sent.Clear();
            _logged.Clear();
            _fail = false;
            _catalog = CollectionCatalogData.CreateCatalog();
            _progress = new CollectionProgress(_catalog);
            _recorder = new CollectionRecorder(_progress, WorkbenchRelicSeed.Instance);
            _shell = new GameObject("Shell (test)");
            _host = _shell.AddComponent<Runner>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_shell) Object.Destroy(_shell);
            if (_catalog) Object.Destroy(_catalog);
        }

        [UnityTest]
        public IEnumerator ViewingUnreadRelic_SendsViewedOnceWithServerRelicId()
        {
            using var reporter = Reporter(Client(Token("AAAA1111")));
            _recorder.SyncSpirits(new[] { Spirit(8, true), Spirit(2, false) });

            _progress.MarkViewed(CollectionIdOf(8));
            _progress.MarkViewed(CollectionIdOf(8));
            _progress.MarkViewed(CollectionIdOf(2));
            yield return null;

            CollectionAssert.AreEqual(new[] { "PUT /api/codex/relics/8/viewed" }, _sent);
            Assert.That(_logged, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Failure_IsLoggedAndNeitherResentNorTurnedBackToUnread()
        {
            using var reporter = Reporter(Client(Token("AAAA1111")));
            _fail = true;
            _recorder.RegisterCompleted(7, alreadySeen: false);

            _progress.MarkViewed(CollectionIdOf(7));
            yield return null;
            yield return null;

            Assert.That(_sent, Has.Count.EqualTo(1));
            Assert.That(_logged, Has.Count.EqualTo(1));
            Assert.That(_logged[0], Does.Contain("W002"));
            Assert.That(_progress.IsUnread(CollectionIdOf(7)), Is.False);
        }

        [UnityTest]
        public IEnumerator SignedOut_SendsNothing()
        {
            using var reporter = Reporter(Client(null));
            _recorder.RegisterCompleted(7, alreadySeen: false);

            _progress.MarkViewed(CollectionIdOf(7));
            yield return null;

            Assert.That(_sent, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Disposed_SendsNothing()
        {
            Reporter(Client(Token("AAAA1111"))).Dispose();
            _recorder.RegisterCompleted(7, alreadySeen: false);

            _progress.MarkViewed(CollectionIdOf(7));
            yield return null;

            Assert.That(_sent, Is.Empty);
        }

        private CollectionViewedReporter Reporter(JamkkaebiApiClient client) =>
            new CollectionViewedReporter(_progress, WorkbenchRelicSeed.Instance, client, _host, _logged.Add);

        private JamkkaebiApiClient Client(string token) => new JamkkaebiApiClient("https://example.invalid", token, Transport);

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(method + " " + path);
            yield return null;
            completed(_fail
                ? new ServerApiResult(false, "W002", "아직 완료하지 않은 유물입니다.", null, 400)
                : new ServerApiResult(true, "S000", "성공", new JObject { ["codexUnread"] = false }, 200));
        }

        private static WorkbenchSpirit Spirit(int relicId, bool? codexUnread) =>
            new WorkbenchSpirit(relicId, "도깨비" + relicId, Jamkkaebi.Scripts.Gameplay.Data.Clarity.Clear, 0, codexUnread);

        private static string CollectionIdOf(int relicId)
        {
            Assert.That(WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info), Is.True);
            return info.CollectionId;
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
