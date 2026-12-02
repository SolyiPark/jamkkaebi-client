using System;
using System.Collections;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 정화 결과를 보고한 화면(부른 쪽 코루틴)이 응답 전에 꺼져도, 꺼지지 않는 쪽에서 도는 전송이 정산 응답의 연속 기록을 서버 세션에 알리는지 확인한다.
    /// </summary>
    /// <remarks>서버는 없다. 전송을 바꿔 끼운 클라이언트가 테스트가 풀어 줄 때 답한다. 토큰은 테스트가 지어낸 것이다.</remarks>
    public sealed class ServerWorkbenchBackendLifetimeTests
    {
        private const string Account = "AAAA1111";

        private const string StartJson = @"{
            'sessionToken':'tok','expiresAt':'2026-11-27T10:30:00','entryRoute':'FIRST','phase':'UNSEAL','difficulty':'NORMAL',
            'sealMedium':'ROOT',
            'board':{'seed':42,'width':7,'height':8,'threatCount':6,'reinforcedOnShape':2,'reinforcedOnField':1,
                     'helperCount':1,'bonusJeongseongCount':2,'shapeCount':3,'shapeCellTotal':12,'tapBudget':19,'scoutLimit':3},
            'rewardMultiplier':1.2,'perfectBonusEligible':false}";

        private const string SettlementJson = @"{
            'result':'SUCCESS','perfect':false,'relic':{'relicId':3},'status':'IN_PROGRESS','revealed':'FORM','clarity':'CLEAR',
            'next':{'action':'NEXT_PHASE','phase':'RECALL','remainingPhases':['RECALL','GUARD']},
            'successStreak':{'days':4,'bestDays':9,'succeededToday':true}}";

        private sealed class Runner : MonoBehaviour { }

        private GameObject _shell;
        private GameObject _screen;
        private bool _holding;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _holding = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (_shell) Object.Destroy(_shell);
            if (_screen) Object.Destroy(_screen);
            ServerSession.Close();
        }

        [UnityTest]
        public IEnumerator Report_TellsTheSessionEvenWhenTheCallerWasDisabled()
        {
            _shell = new GameObject("Shell (test)");
            _screen = new GameObject("Workbench screen (test)");
            Runner host = _shell.AddComponent<Runner>();
            Runner screen = _screen.AddComponent<Runner>();
            var client = new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport);
            ServerSession.Open(client);
            var backend = new ServerWorkbenchBackend(client, host);

            PurificationSession session = null;
            yield return backend.StartPurification(3, null, value => session = value, error => Assert.Fail(error));
            Assert.That(session, Is.Not.Null);

            _holding = true;
            bool completed = false;
            screen.StartCoroutine(backend.ReportPurification(session.SessionToken,
                new PlayReport(PlayResult.Success, null, 8, 1, 20, 1), _ => completed = true, error => Assert.Fail(error)));
            yield return null;

            // 응답 전에 화면이 꺼진다. 화면의 코루틴은 멈추지만 전송은 셸에서 계속 돈다.
            _screen.SetActive(false);
            _holding = false;
            yield return null;
            yield return null;

            Assert.That(completed, Is.False, "꺼진 화면의 콜백은 불리지 않는다");
            Assert.That(ServerSession.Account.SuccessStreak, Is.EqualTo(new SuccessStreak(4, 9, true)));
        }

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            while (_holding) yield return null;
            string data = path == "/api/purifications" ? StartJson : SettlementJson;
            completed(ServerApiResult.Parse(
                "{\"success\":true,\"code\":\"S000\",\"message\":\"성공\",\"data\":" + data.Replace('\'', '"') + "}", 200));
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
