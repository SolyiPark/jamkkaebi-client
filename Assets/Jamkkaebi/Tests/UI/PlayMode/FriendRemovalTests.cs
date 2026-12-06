using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 친구를 삭제할 때 한 번 더 묻고, 확인한 뒤에만 지우는지 확인한다. 삭제는 방문 화면의 관리 패널이 여는 확인(<c>ConfirmRemoval</c>)에서 시작한다.
    /// 서버 모드는 DELETE /api/friends/{code}를 한 번만 보내고 실패해도 다시 보내지 않는지 본다.
    /// </summary>
    /// <remarks>
    /// 친구 씬만 단독으로 연다(셸 없음). 서버는 없다. 전송을 바꿔 끼운 클라이언트가 로컬 서버가 준 응답 모양(EditMode의 LocalServerFixtures)을 준다.
    /// 토큰은 테스트가 지어낸 것이다. 버튼은 화면 좌표를 거치지 않고 onClick으로 누른다.
    /// </remarks>
    public sealed class FriendRemovalTests
    {
        private const string FriendsScene = "Friends";

        private readonly List<string> _sent = new List<string>();
        private FriendsPresenter _presenter;
        private JToken _friends;
        private ServerApiResult _deleteAnswer;
        // 켜 두면 삭제 요청이 답하지 않는다. 요청이 나가 있는 사이를 흉내 낸다.
        private bool _holdDelete;
        // 켜 두면 친구 전시 조회가 답하지 않는다. 전시를 받는 사이를 흉내 낸다.
        private bool _holdExhibition;
        // 켜 두면 친구 목록 조회와 친구 전시 조회가 실패한다.
        private bool _failFriends;
        private bool _failExhibition;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 서버 없이 돕니다.");
            _sent.Clear();
            _holdDelete = false;
            _holdExhibition = false;
            _failFriends = false;
            _failExhibition = false;
            _deleteAnswer = new ServerApiResult(true, "FRIEND_REMOVED", "친구를 삭제했습니다.", null, 200);
            _friends = Fixture("friends");
            yield return SceneManager.LoadSceneAsync(FriendsScene, LoadSceneMode.Single);
            _presenter = Object.FindFirstObjectByType<FriendsPresenter>();
            Assert.That(_presenter, Is.Not.Null, "친구 씬에 FriendsPresenter가 있어야 한다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MockMode_AsksOnceMoreAndRemovesOnlyAfterConfirming()
        {
            Assert.That(_presenter.UsesServer, Is.False);
            FriendProfile friend = _presenter.State.Friends[0];
            int friends = _presenter.State.Friends.Count;

            Assert.That(_presenter.Buttons.Keys.Any(id => id.StartsWith("Remove_")), Is.False, "목록 줄에는 삭제 버튼이 없다");
            _presenter.ConfirmRemoval(friend);
            Assert.That(Confirmation(), Is.Not.Null, "바로 지우지 않고 한 번 더 묻는다");
            // 팝업 버튼은 방문 관리 패널의 버튼과 같은 340 너비에 40 간격이다.
            var dismiss = (RectTransform)_presenter.Buttons["Dismiss"].transform;
            var confirm = (RectTransform)_presenter.Buttons["Confirm"].transform;
            Assert.That(dismiss.sizeDelta.x, Is.EqualTo(340).Within(.01f));
            Assert.That(confirm.sizeDelta.x, Is.EqualTo(340).Within(.01f));
            Assert.That(confirm.anchoredPosition.x - dismiss.anchoredPosition.x - 340, Is.EqualTo(40).Within(.01f));
            Assert.That(Confirmation().transform.Find("Frame/Close").gameObject.activeSelf, Is.False,
                "'그만두기'와 같은 일을 하는 X는 두지 않는다");
            Assert.That(Confirmation().GetComponentsInChildren<TMP_Text>().Any(text => text.text.Contains(friend.Name)), Is.True);
            Assert.That(_presenter.State.Friends, Has.Member(friend));
            // 팝업의 막은 친구 씬 안에만 그려지므로 셸 탭 줄도 같은 세기로 어둡게 하고 탭 이동을 잠근다.
            var root = _presenter.GetComponent<MirrorSceneRoot>();
            Assert.That(root.ShellDim, Is.EqualTo(CommonPopup.DimAlpha).Within(.001f), "탭 줄도 어둡게 한다");
            Assert.That(root.NavigationLocked, Is.True, "팝업이 떠 있는 동안 탭을 옮기지 않는다");

            Press("Dismiss");
            yield return null;
            Assert.That(Confirmation(), Is.Null);
            Assert.That(root.ShellDim, Is.Zero, "닫으면 탭 줄을 되돌린다");
            Assert.That(root.NavigationLocked, Is.False);
            Assert.That(_presenter.State.Friends.Count, Is.EqualTo(friends), "취소하면 그대로다");

            _presenter.ConfirmRemoval(friend);
            Press("Confirm");
            yield return null;
            Assert.That(Confirmation(), Is.Null);
            Assert.That(_presenter.State.Friends, Has.No.Member(friend));
            Assert.That(_presenter.State.Blocked, Has.No.Member(friend), "삭제는 차단이 아니다");
            Assert.That(_presenter.Buttons.ContainsKey("Profile_" + friend.Code), Is.False);
            Assert.That(_presenter.State.Friends.All(other => _presenter.Buttons.ContainsKey("Profile_" + other.Code)), Is.True);
        }

        [UnityTest]
        public IEnumerator MockMode_ManagePanelRemovesTheFriendAndLeavesTheVisit()
        {
            FriendProfile friend = _presenter.State.Friends[0];
            _presenter.Visit(friend);
            yield return WaitFor(() => _presenter.Page == "Visit", "방문 화면");
            Assert.That(_presenter.Buttons.ContainsKey("VisitRemove"), Is.False, "패널은 ···를 눌러야 열린다");

            Press("VisitMenu");
            Assert.That(_presenter.Buttons.ContainsKey("VisitBlock"), Is.True, "패널에 차단하기가 있다");
            Press("ManageClose");
            yield return null;
            Assert.That(_presenter.Buttons.ContainsKey("VisitRemove"), Is.False, "닫으면 패널 버튼이 사라진다");

            Press("VisitMenu");
            Press("VisitRemove");
            Assert.That(Confirmation(), Is.Not.Null, "패널을 닫고 한 번 더 묻는다");
            Assert.That(_presenter.Buttons.ContainsKey("VisitRemove"), Is.False);
            Assert.That(_presenter.GetComponent<MirrorSceneRoot>().ShellDim, Is.Zero, "방문 중에는 숨은 탭 줄을 다시 띄우지 않는다");
            Press("Confirm");
            yield return null;
            Assert.That(_presenter.State.Friends, Has.No.Member(friend));
            Assert.That(_presenter.Page, Is.EqualTo("Friends"), "지운 친구의 전시관에서 나온다");
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
        }

        [UnityTest]
        public IEnumerator ServerMode_SendsTheDeleteOnceAndReadsTheListAgain()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            string code = FriendsPreviewState.NormalizeCode(friend.Code);
            _sent.Clear();
            // 삭제한 뒤의 목록에는 그 친구가 없다.
            ((JArray)_friends["friends"]).RemoveAt(0);

            _presenter.ConfirmRemoval(friend);
            Assert.That(_sent, Is.Empty, "확인하기 전에는 보내지 않는다");
            Press("Confirm");
            yield return WaitFor(() => _sent.Contains("GET /api/blocks") && _presenter.State.Friends.Count == 2
                && !_presenter.Buttons.ContainsKey("Profile_" + friend.Code), "목록 갱신");
            Assert.That(_presenter.State.Friends.Any(other => FriendsPreviewState.NormalizeCode(other.Code) == code), Is.False);

            Assert.That(_sent.Count(request => request.StartsWith("DELETE ")), Is.EqualTo(1));
            Assert.That(_sent[0], Is.EqualTo("DELETE /api/friends/" + code));
            Assert.That(_sent.Contains("GET /api/friends"), Is.True, "삭제한 뒤 목록을 다시 읽는다");
            Assert.That(_sent.Any(request => request.StartsWith("POST /api/blocks")), Is.False);
            Assert.That(_presenter.Buttons.ContainsKey("Profile_" + friend.Code), Is.False);
        }

        [UnityTest]
        public IEnumerator ServerMode_FailureKeepsTheFriendAndIsNotResent()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            int friends = _presenter.State.Friends.Count;
            _sent.Clear();
            _deleteAnswer = new ServerApiResult(false, "NETWORK_ERROR", "서버에 연결할 수 없어요.");

            _presenter.ConfirmRemoval(friend);
            Press("Confirm");
            for (int i = 0; i < 10; i++) yield return null;

            CollectionAssert.AreEqual(new[] { "DELETE /api/friends/" + FriendsPreviewState.NormalizeCode(friend.Code) }, _sent,
                "실패해도 다시 보내지 않고 목록도 다시 읽지 않는다");
            Assert.That(_presenter.State.Friends.Count, Is.EqualTo(friends));
            Assert.That(Confirmation(), Is.Null);
            Assert.That(_presenter.Buttons.ContainsKey("Profile_" + friend.Code), Is.True);
        }

        [UnityTest]
        public IEnumerator ServerMode_RemovedFriendIsGoneEvenWhenTheListCannotBeReadAgain()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            string code = FriendsPreviewState.NormalizeCode(friend.Code);
            _sent.Clear();
            // 삭제는 됐지만 뒤이은 목록 조회가 실패한다.
            _friends = null;

            _presenter.ConfirmRemoval(friend);
            Press("Confirm");
            yield return WaitFor(() => _sent.Contains("GET /api/friends"), "목록 재조회");
            for (int i = 0; i < 5; i++) yield return null;

            Assert.That(_sent.Count(request => request.StartsWith("DELETE ")), Is.EqualTo(1));
            Assert.That(_presenter.State.Friends.Any(other => FriendsPreviewState.NormalizeCode(other.Code) == code), Is.False,
                "서버가 지웠다고 답한 친구를 남기지 않는다");
            Assert.That(_presenter.State.Friends.Count, Is.EqualTo(2));
            Assert.That(_presenter.Buttons.ContainsKey("Profile_" + friend.Code), Is.False);
        }

        [UnityTest]
        public IEnumerator ServerMode_LeavesTheVisitOfAFriendRemovedMeanwhile()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            _holdDelete = true;
            ((JArray)_friends["friends"]).RemoveAt(0);

            _presenter.ConfirmRemoval(friend);
            Press("Confirm");
            yield return null;
            // 삭제의 답을 기다리는 사이 그 친구의 전시에 들어간다. 전시를 다 받으면 방문 화면으로 넘어간다.
            _presenter.Visit(friend);
            yield return WaitFor(() => _presenter.Page == "Visit", "방문 화면");

            _holdDelete = false;
            yield return WaitFor(() => _presenter.Page == "Friends", "방문 화면에서 나옴");
            Assert.That(_presenter.Buttons.ContainsKey("VisitReward"), Is.False, "친구가 아닌 사람의 보상 버튼을 남기지 않는다");
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
        }

        [UnityTest]
        public IEnumerator ServerMode_DoesNotEnterTheVisitOfAFriendRemovedWhileItLoads()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            _holdDelete = true;
            _holdExhibition = true;
            ((JArray)_friends["friends"]).RemoveAt(0);

            _presenter.ConfirmRemoval(friend);
            Press("Confirm");
            yield return null;
            // 삭제의 답을 기다리는 사이 그 친구의 전시를 받기 시작한다. 받는 동안은 로딩 화면 아래 친구 목록에 머문다.
            _presenter.Visit(friend);
            yield return WaitFor(() => _sent.Any(request => request.EndsWith("/exhibition")), "전시 조회");
            Assert.That(_presenter.Page, Is.EqualTo("Friends"), "전시를 받기 전에는 넘어가지 않는다");

            // 삭제가 먼저 끝나면 받던 방문을 그만둔다. 전시가 뒤늦게 와도 친구가 아닌 사람의 방문 화면으로 넘어가지 않는다.
            _holdDelete = false;
            yield return WaitFor(() => !_presenter.ServerBusy, "삭제 처리");
            _holdExhibition = false;
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.That(_presenter.Page, Is.EqualTo("Friends"));
            Assert.That(_presenter.Buttons.ContainsKey("VisitReward"), Is.False);
        }

        /// <summary>
        /// 첫 친구 목록 조회가 실패하면 '불러오는 중'에 머물지 않고 다시 불러오는 법을 알리고,
        /// 위 탭을 누르면 목록을 다시 조회하는지 확인한다(새로고침 버튼 대신).
        /// </summary>
        [UnityTest]
        public IEnumerator ServerMode_FailedLoadSaysHowToRetryAndATabTapLoadsAgain()
        {
            _failFriends = true;
            _presenter.ConnectServer(new JamkkaebiApiClient("https://example.invalid", Token("5NQ54SE2"), Transport));
            Assert.That(Texts(), Does.Contain("불러오는 중").And.Not.Contain("아직 친구가 없어요"), "첫 응답 전에는 조회 중으로 보인다");
            yield return WaitFor(() => _sent.Contains("GET /api/friends") && !_presenter.ServerBusy, "첫 조회 실패");
            string empty = string.Join("\n", _presenter.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            Assert.That(empty, Does.Contain("불러오지 못했어요").And.Not.Contain("불러오는 중"), "실패하면 불러오는 중 안내를 남기지 않는다");

            _failFriends = false;
            Press("Tab_Friends");
            Assert.That(Texts(), Does.Contain("불러오는 중").And.Not.Contain("불러오지 못했어요"), "다시 조회하는 동안 지난 실패 문구를 남기지 않는다");
            yield return WaitFor(() => _presenter.State.Friends.Count == 3 && !_presenter.ServerBusy, "다시 조회한 친구 목록");
            Assert.That(_sent.Count(request => request == "GET /api/friends"), Is.EqualTo(2), "탭을 누르면 한 번 더 조회한다");
        }

        /// <summary>전시를 받지 못해도 방문 화면에 들어가 ··· 관리 패널에서 친구를 지울 수 있는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator ServerMode_FailedExhibitionStillOffersRemoval()
        {
            yield return Connect();
            FriendProfile friend = _presenter.State.Friends[0];
            _failExhibition = true;
            _presenter.Visit(friend);
            yield return WaitFor(() => _presenter.Page == "Visit", "전시를 못 받아도 방문 화면");
            Assert.That(_presenter.Buttons.ContainsKey("VisitRetry"), Is.True, "가운데에 다시 시도를 둔다");
            Assert.That(!_presenter.Buttons.TryGetValue("VisitReward", out Button reward) || !reward.interactable, Is.True,
                "전시 없이 보상을 받을 수 없다");

            Press("VisitMenu");
            Press("VisitRemove");
            Press("Confirm");
            yield return WaitFor(() => _sent.Any(request => request.StartsWith("DELETE /api/friends/")), "삭제 요청");
            yield return WaitFor(() => _presenter.Page == "Friends", "지운 친구의 전시관에서 나옴");
            yield return WaitFor(() => LoadingOverlay.CurrentStage == LoadingOverlayStage.Hidden, "로딩 화면이 사라짐");
        }

        /// <summary>셸 바가 덮는 높이가 바뀌어도 다시 그리지 않아 떠 있는 확인 팝업과 스크롤 위치가 남는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator InsetChangeKeepsThePopupAndTheScroll()
        {
            var root = _presenter.GetComponent<MirrorSceneRoot>();
            _presenter.Scroll.verticalNormalizedPosition = .5f;
            yield return null;
            float scrolled = _presenter.Scroll.content.anchoredPosition.y;
            float height = _presenter.Scroll.content.sizeDelta.y;
            _presenter.ConfirmRemoval(_presenter.State.Friends[0]);
            GameObject popup = Confirmation();

            root.SetShellInsets(.05f, .1f);
            yield return null;
            Assert.That(Confirmation(), Is.SameAs(popup), "확인 팝업이 그대로다");
            Assert.That(_presenter.Scroll.content.anchoredPosition.y, Is.EqualTo(scrolled).Within(.5f), "스크롤 위치가 그대로다");
            Assert.That(_presenter.Scroll.content.sizeDelta.y, Is.GreaterThan(height), "목록 끝에 늘어난 아래 여백을 더한다");
            Press("Dismiss");
            root.SetShellInsets(0, 0);
        }

        // ---------- 도우미 ----------

        private IEnumerator Connect()
        {
            _presenter.ConnectServer(new JamkkaebiApiClient("https://example.invalid", Token("5NQ54SE2"), Transport));
            yield return WaitFor(() => _presenter.UsesServer && _presenter.State.Friends.Count == 3
                && _presenter.Buttons.ContainsKey("Profile_" + _presenter.State.Friends[0].Code), "서버의 친구 목록");
        }

        private void Press(string id)
        {
            Assert.That(_presenter.Buttons.TryGetValue(id, out Button button), Is.True, id + " 버튼");
            Assert.That(button.interactable, Is.True, id);
            button.onClick.Invoke();
        }

        private GameObject Confirmation()
        {
            foreach (Transform child in _presenter.GetComponentsInChildren<Transform>(false))
                if (child.name == "Confirmation") return child.gameObject;
            return null;
        }

        private string Texts() => string.Join("\n", _presenter.GetComponentsInChildren<TMP_Text>().Select(text => text.text));

        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(method + " " + path);
            yield return null;
            if (method == "DELETE")
            {
                while (_holdDelete) yield return null;
                completed(_deleteAnswer);
                yield break;
            }
            const string friendsPath = "/api/friends/";
            const string exhibitionPath = "/exhibition";
            if (path.StartsWith(friendsPath) && path.EndsWith(exhibitionPath))
            {
                while (_holdExhibition) yield return null;
                if (_failExhibition)
                {
                    completed(new ServerApiResult(false, "NETWORK_ERROR", "전시를 받지 못했습니다."));
                    yield break;
                }
                // 로컬 서버가 준 방문 응답의 주인만 요청한 친구로 바꾼다. 다른 친구의 전시는 방문 화면이 받지 않는다.
                JToken visit = Fixture("visit_a");
                visit["owner"]["friendCode"] = path.Substring(friendsPath.Length, path.Length - friendsPath.Length - exhibitionPath.Length);
                completed(new ServerApiResult(true, "OK", "성공", visit, 200));
                yield break;
            }
            JToken data = path == "/api/friends" ? (_failFriends ? null : _friends?.DeepClone())
                : path == "/api/friend-requests?direction=RECEIVED" ? Fixture("received")
                : path == "/api/friend-requests?direction=SENT" ? Fixture("sent")
                : path == "/api/friends/recommendations" ? Fixture("recommendations")
                : path == "/api/blocks" ? Fixture("blocks")
                : null;
            completed(data != null
                ? new ServerApiResult(true, "OK", "성공", data, 200)
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private static JToken Fixture(string name)
        {
            string path = Path.Combine(Application.dataPath, "Jamkkaebi/Tests/UI/EditMode/LocalServerFixtures", name + ".json");
            ServerApiResult result = ServerApiResult.Parse(File.ReadAllText(path), 200);
            Assert.That(result.Success, Is.True, name);
            return result.Data;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > until) Assert.Fail(what + "을(를) 기다리다 시간이 지났다");
                yield return null;
            }
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
