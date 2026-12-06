using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 계정 창에서 닉네임과 프로필 도깨비를 바꾸는 화면 흐름을 확인한다. 바꾸기 버튼이 언제 보이는지, 요청을 한 번만 보내는지,
    /// 답을 기다리는 동안 창이 닫히지 않는지, 실패 사유를 보이고 머무는지, 고를 도깨비를 열 때마다 다시 읽는지를 본다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬 전체가 아니라 캔버스·프로필 바·계정 창만 임시 씬에 띄운다. 프로필 바의 닉네임은 테스트가 넣은 값이라
    /// 바뀐 닉네임은 서버 세션의 지금 계정에서 확인한다(셸에서는 공유 기록이 세션을 프로필 바로 옮긴다).</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다. 고를 도깨비도 테스트가 준다.</item>
    /// </list>
    /// </remarks>
    public sealed class AccountPanelEditTests
    {
        private const string Account = "AAAA1111";

        private readonly List<string> _sent = new List<string>();
        private readonly List<JObject> _bodies = new List<JObject>();
        private readonly Dictionary<string, Queue<ServerApiResult>> _responses = new Dictionary<string, Queue<ServerApiResult>>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private readonly List<Action<IReadOnlyList<AvatarChoice>>> _loaded = new List<Action<IReadOnlyList<AvatarChoice>>>();
        private readonly List<Action<string>> _failed = new List<Action<string>>();
        private JamkkaebiApiClient _client;
        private Scene _scene;
        private Canvas _canvas;
        private ProfileBar _bar;
        private AccountPanel _panel;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _bodies.Clear();
            _responses.Clear();
            _held.Clear();
            _loaded.Clear();
            _failed.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _held.Clear();
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            ServerSession.Close();
        }

        [UnityTest]
        public IEnumerator SignedIn_ShowsTheEditButtons_AndMockModeHidesThem()
        {
            SignIn("달토끼", 2);
            yield return OpenShell();
            _bar.ClickProfile();

            Assert.That(Shown("Frame/Info/Rename"), Is.True);
            Assert.That(Shown("Frame/Change Avatar"), Is.True);
            Assert.That(Shown("Frame/Edit Nickname"), Is.False);
            Assert.That(Shown("Frame/Choose Avatar"), Is.False);
            Assert.That(Shown("Frame/Save Nickname"), Is.False);
            Assert.That(Shown("Frame/Cancel Edit"), Is.False);

            // 고를 도깨비를 읽을 길이 없으면 프로필 그림 바꾸기만 감춘다.
            _panel.Close();
            _panel.AvatarChoices = null;
            _bar.ClickProfile();
            Assert.That(Shown("Frame/Info/Rename"), Is.True);
            Assert.That(Shown("Frame/Change Avatar"), Is.False);
            _panel.BeginAvatarChoice();
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));

            // 로그인이 풀리면(모의 모드와 같은 상태) 둘 다 감추고, 직접 불러도 아무 일도 하지 않는다.
            _panel.Close();
            _panel.AvatarChoices = Loader;
            _client.SetTokens(null, null);
            _bar.ClickProfile();
            Assert.That(Shown("Frame/Info/Rename"), Is.False);
            Assert.That(Shown("Frame/Change Avatar"), Is.False);
            _panel.BeginNicknameEdit();
            _panel.BeginAvatarChoice();
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(_loaded, Is.Empty);
            Assert.That(_sent, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Rename_SendsOnceAndReturnsWithTheNewName()
        {
            SignIn("달토끼", 2);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile("별토끼", 2)));
            yield return OpenShell();
            _bar.ClickProfile();

            Press("Frame/Info/Rename");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.EditNickname));
            Assert.That(_panel.NicknameText, Is.EqualTo("달토끼"), "입력칸은 지금 이름으로 채운다");
            Assert.That(Shown("Frame/Info"), Is.False);
            Assert.That(Shown("Frame/Close"), Is.True, "공용 팝업의 X는 바꾸는 중에도 남아 창을 닫는다");
            Assert.That(_sent, Is.Empty);

            _panel.NicknameText = "  별토끼 ";
            Press("Frame/Save Nickname");
            yield return WaitFor(() => _panel.Step == AccountPanelStep.Info, "닉네임을 바꾸고 돌아옴");

            Assert.That(_sent, Is.EqualTo(new[] { ProfileEditFlow.NicknamePath }));
            Assert.That((string)_bodies[0]["nickname"], Is.EqualTo("별토끼"));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(_panel.Notice, Is.Not.Empty);
            Assert.That(_panel.ToastTextForTests, Is.EqualTo(_panel.Notice), "안내는 토스트로 띄운다");
            Assert.That(Shown("Frame/Close"), Is.True);
        }

        [UnityTest]
        public IEnumerator Rename_ToTheSameNameSendsNothing()
        {
            SignIn("달토끼", 2);
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Info/Rename");

            _panel.NicknameText = " 달토끼";
            Press("Frame/Save Nickname");

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(_sent, Is.Empty);
            Assert.That(_panel.Notice, Is.Empty, "바꾸지 않았으면 바꿨다고 알리지 않는다");
        }

        [UnityTest]
        public IEnumerator Saving_CannotBeClosedOrSentTwice()
        {
            SignIn("달토끼", 2);
            _held.Add(ProfileEditFlow.NicknamePath);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile("별토끼", 2)));
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Info/Rename");
            _panel.NicknameText = "별토끼";
            Press("Frame/Save Nickname");
            yield return null;

            Assert.That(_panel.Saving, Is.True);
            Assert.That(Find("Frame/Save Nickname").GetComponent<Button>().interactable, Is.False);
            Assert.That(Find("Frame/Cancel Edit").GetComponent<Button>().interactable, Is.False);
            Assert.That(Find("Frame/Edit Nickname/Input").GetComponent<TMP_InputField>().interactable, Is.False);
            Assert.That(Shown("Frame/Close"), Is.False, "답을 기다리는 동안에는 X도 감춘다");

            // 바탕을 누르거나, 취소하거나, 프로필 바가 사라져도 답이 올 때까지 창을 둔다.
            Press("Dim");
            _panel.CancelEdit();
            _panel.SaveNickname();
            _bar.gameObject.SetActive(false);
            yield return null;
            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.EditNickname));
            Assert.That(_sent.Count, Is.EqualTo(1));
            _bar.gameObject.SetActive(true);

            _held.Clear();
            yield return WaitFor(() => !_panel.Saving, "닉네임 응답");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("별토끼"));
            Assert.That(_sent.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Rename_RejectedStaysWithTheReasonAndDoesNotResend()
        {
            SignIn("달토끼", 2);
            Answer(ProfileEditFlow.NicknamePath, ServerApiResult.Parse(
                "{\"success\":false,\"code\":\"C001\",\"message\":\"잘못된 입력입니다.\"," +
                "\"errors\":[{\"field\":\"nickname\",\"reason\":\"사용할 수 없는 단어가 들어 있습니다.\"}]}", 400));
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Info/Rename");
            string hint = Label("Frame/Edit Nickname/Text");

            // 규칙에 걸리는 이름은 보내지 않고 사유를 보인다.
            _panel.NicknameText = "가";
            Press("Frame/Save Nickname");
            Assert.That(_sent, Is.Empty);
            Assert.That(_panel.Edit.NicknameFailure, Is.EqualTo(NicknameFailure.TooShort));
            Assert.That(Label("Frame/Edit Nickname/Text"), Is.Not.EqualTo(hint));

            _panel.NicknameText = "나쁜말";
            Press("Frame/Save Nickname");
            yield return WaitFor(() => _panel.Edit.NicknameFailure == NicknameFailure.Rejected, "닉네임 거절");

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.EditNickname));
            Assert.That(Label("Frame/Edit Nickname/Text"), Is.EqualTo("사용할 수 없는 단어가 들어 있습니다."));
            Assert.That(_panel.NicknameText, Is.EqualTo("나쁜말"), "적던 이름을 지우지 않는다");
            Assert.That(ServerSession.Account.Nickname, Is.EqualTo("달토끼"));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_sent.Count, Is.EqualTo(1), "실패했다고 스스로 다시 보내지 않는다");

            // 취소하고 다시 열면 앞의 사유는 남지 않는다.
            Press("Frame/Cancel Edit");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Press("Frame/Info/Rename");
            Assert.That(Label("Frame/Edit Nickname/Text"), Is.EqualTo(hint));
            Assert.That(_panel.NicknameText, Is.EqualTo("달토끼"));
        }

        [UnityTest]
        public IEnumerator Avatar_ListsDefaultAndOwnedSpirits_AndSendsThePickOnce()
        {
            SignIn("달토끼", 2);
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile("달토끼", 5)));
            yield return OpenShell();
            _bar.ClickProfile();

            Press("Frame/Change Avatar");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.ChooseAvatar));
            Assert.That(_loaded.Count, Is.EqualTo(1), "고르기를 열 때 도깨비를 읽는다");
            Assert.That(_panel.ShownChoices, Is.Empty, "읽기 전에는 고를 것을 보이지 않는다");
            string loading = Label("Frame/Choose Avatar/Text");
            // 읽는 중에 직접 불러도 보내지 않는다.
            _panel.ChooseAvatar(5);
            Assert.That(_sent, Is.Empty);

            _loaded[0](new[] { new AvatarChoice(2, "향산이", null), new AvatarChoice(5, "말발굽", null), new AvatarChoice(5, "겹친 것", null) });
            yield return null;
            Assert.That(_panel.ShownChoices.Count, Is.EqualTo(3), "기본 그림이 맨 앞에 붙고 같은 도깨비는 한 번만 보인다");
            Assert.That(_panel.ShownChoices[0].SpiritId, Is.Null);
            Assert.That(Label("Frame/Choose Avatar/Text"), Is.Not.EqualTo(loading));
            Assert.That(Label("Frame/Choose Avatar/Grid Viewport/Grid/Choice 5/Caption"), Is.EqualTo("말발굽"));
            Color current = Find("Frame/Choose Avatar/Grid Viewport/Grid/Choice 2").GetComponent<Image>().color;
            Assert.That(Find("Frame/Choose Avatar/Grid Viewport/Grid/Choice 5").GetComponent<Image>().color, Is.Not.EqualTo(current), "지금 쓰는 그림만 밝게 칠한다");
            Assert.That(Find("Frame/Choose Avatar/Grid Viewport/Grid/Choice Default").GetComponent<Image>().color, Is.Not.EqualTo(current));

            // 목록에 없는 도깨비는 보내지 않는다.
            _panel.ChooseAvatar(9);
            Assert.That(_sent, Is.Empty);

            Press("Frame/Choose Avatar/Grid Viewport/Grid/Choice 5");
            yield return WaitFor(() => _panel.Step == AccountPanelStep.Info, "프로필 그림을 바꾸고 돌아옴");

            Assert.That(_sent, Is.EqualTo(new[] { ProfileEditFlow.AvatarPath }));
            Assert.That((int)_bodies[0]["spiritId"], Is.EqualTo(5));
            Assert.That(ServerSession.Account.SpiritId, Is.EqualTo(5));
            Assert.That(_panel.Notice, Is.Not.Empty);
        }

        [UnityTest]
        public IEnumerator Avatar_DefaultIsSentAsNull_AndTheCurrentPickSendsNothing()
        {
            SignIn("달토끼", 2);
            Answer(ProfileEditFlow.AvatarPath, Ok(Profile("달토끼", null)));
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Change Avatar");
            _loaded[0](new[] { new AvatarChoice(2, "향산이", null) });
            yield return null;

            // 지금 쓰는 그림을 고르면 보내지 않고 돌아간다.
            Press("Frame/Choose Avatar/Grid Viewport/Grid/Choice 2");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(_sent, Is.Empty);
            Assert.That(_panel.Notice, Is.Empty);

            Press("Frame/Change Avatar");
            Assert.That(_loaded.Count, Is.EqualTo(2), "고르기를 열 때마다 다시 읽는다");
            _loaded[1](new[] { new AvatarChoice(2, "향산이", null) });
            yield return null;
            Press("Frame/Choose Avatar/Grid Viewport/Grid/Choice Default");
            yield return WaitFor(() => _panel.Step == AccountPanelStep.Info, "기본 그림으로 바꾸고 돌아옴");

            Assert.That(_bodies[0]["spiritId"].Type, Is.EqualTo(JTokenType.Null));
            Assert.That(ServerSession.Account.SpiritId, Is.Null);
        }

        [UnityTest]
        public IEnumerator Avatar_RejectedStaysWithTheReason()
        {
            SignIn("달토끼", null);
            Answer(ProfileEditFlow.AvatarPath, new ServerApiResult(false, "U002", "아직 깨우지 않은 도깨비는 아바타로 쓸 수 없습니다.", status: 409));
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Change Avatar");
            _loaded[0](new[] { new AvatarChoice(7, "새 도깨비", null) });
            yield return null;

            Press("Frame/Choose Avatar/Grid Viewport/Grid/Choice 7");
            yield return WaitFor(() => _panel.Edit.AvatarFailure == ProfileEditFailure.Rejected, "프로필 그림 거절");

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.ChooseAvatar));
            Assert.That(Label("Frame/Choose Avatar/Text"), Is.EqualTo("아직 깨우지 않은 도깨비는 아바타로 쓸 수 없습니다."));
            Assert.That(ServerSession.Account.SpiritId, Is.Null);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(_sent.Count, Is.EqualTo(1));
            Assert.That(Find("Frame/Choose Avatar/Grid Viewport/Grid/Choice 7").GetComponent<Button>().interactable, Is.True, "다시 고를 수 있다");
        }

        [UnityTest]
        public IEnumerator Avatar_LoadFailureSaysSo_AndLateAnswersAreDropped()
        {
            SignIn("달토끼", 2);
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Change Avatar");
            string loading = Label("Frame/Choose Avatar/Text");

            _failed[0]("연결 실패");
            yield return null;
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.ChooseAvatar));
            Assert.That(Label("Frame/Choose Avatar/Text"), Is.Not.EqualTo(loading));
            Assert.That(_panel.ShownChoices, Is.Empty, "읽지 못했으면 기본 그림도 지어내지 않는다");
            _panel.ChooseAvatar(null);
            Assert.That(_sent, Is.Empty);

            // 취소한 뒤에 온 앞 조회의 답은 버린다.
            Press("Frame/Cancel Edit");
            Press("Frame/Change Avatar");
            Press("Frame/Cancel Edit");
            _loaded[1](new[] { new AvatarChoice(5, "말발굽", null) });
            yield return null;
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(_panel.ShownChoices, Is.Empty);

            // 창을 닫은 뒤에 온 답도 버린다.
            Press("Frame/Change Avatar");
            Press("Dim");
            Assert.That(_panel.IsOpen, Is.False);
            _loaded[2](new[] { new AvatarChoice(5, "말발굽", null) });
            Assert.That(_panel.ShownChoices, Is.Empty);
        }

        [UnityTest]
        public IEnumerator LongNames_ShrinkInsteadOfBeingCut()
        {
            SignIn("가나다라마바사아자차", 2);
            yield return OpenShell();
            _bar.ClickProfile();
            TMP_Text nickname = Find("Frame/Info/Nickname").GetComponent<TMP_Text>();
            Assert.That(nickname.enableAutoSizing, Is.True);
            Assert.That(nickname.fontSizeMin, Is.LessThan(nickname.fontSizeMax));
            Assert.That(nickname.richText, Is.False, "서버가 준 이름의 꺾쇠를 서식으로 읽지 않는다");

            Press("Frame/Change Avatar");
            _loaded[0](new[] { new AvatarChoice(5, "아주 긴 이름을 가진 도깨비", null) });
            yield return null;
            TMP_Text caption = Find("Frame/Choose Avatar/Grid Viewport/Grid/Choice 5/Caption").GetComponent<TMP_Text>();
            Assert.That(caption.enableAutoSizing, Is.True);
            Assert.That(caption.fontSizeMin, Is.LessThan(caption.fontSizeMax));
        }

        [UnityTest]
        public IEnumerator Avatar_WithNowhereToReadFromSaysSo()
        {
            SignIn("달토끼", 2);
            yield return OpenShell();
            // 셸의 공유 기록이 없을 때처럼 읽는 길이 아무것도 돌려주지 않는다.
            _panel.AvatarChoices = (loaded, failed) => null;
            _bar.ClickProfile();
            Press("Frame/Change Avatar");
            yield return null;

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.ChooseAvatar), "눌러도 아무 일이 없는 것처럼 두지 않는다");
            Assert.That(_panel.ShownChoices, Is.Empty);
            _panel.ChooseAvatar(null);
            Assert.That(_sent, Is.Empty);

            Press("Frame/Cancel Edit");
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
        }

        [UnityTest]
        public IEnumerator TokensLostWhileEditing_WithdrawsTheEdit()
        {
            SignIn("달토끼", 2);
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Info/Rename");

            _client.SetTokens(null, null);

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info), "바꿀 계정이 없어지면 바꾸기를 거둔다");
            Assert.That(Shown("Frame/Info/Rename"), Is.False);
            Assert.That(Shown("Frame/Edit Nickname"), Is.False);
        }

        [UnityTest]
        public IEnumerator TokensLostWhileSaving_WithdrawsTheEditWhenTheAnswerComes()
        {
            SignIn("달토끼", 2);
            _held.Add(ProfileEditFlow.NicknamePath);
            Answer(ProfileEditFlow.NicknamePath, Ok(Profile("별토끼", 2)));
            yield return OpenShell();
            _bar.ClickProfile();
            Press("Frame/Info/Rename");
            _panel.NicknameText = "별토끼";
            Press("Frame/Save Nickname");
            yield return null;

            _client.SetTokens(null, null);
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.EditNickname), "답을 기다리는 동안에는 그대로 둔다");
            _held.Clear();
            yield return WaitFor(() => !_panel.Saving, "닉네임 응답");

            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(ServerSession.Account, Is.Null, "비운 계정을 늦은 응답으로 다시 채우지 않는다");
            Assert.That(_panel.Notice, Is.Empty, "바꿨다고 알리지 않는다");
        }

        // ---------- 셸의 일부 띄우기 ----------

        private void SignIn(string nickname, int? spiritId)
        {
            _client = new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport);
            _client.SetTokens(Token(Account), "refresh-0");
            ServerSession.Open(_client);
            ServerSession.ApplyProfile(Profile(nickname, spiritId));
        }

        /// <summary>임시 씬에 캔버스와 프로필 바를 만들고 계정 창을 잇는다. 고를 도깨비는 테스트가 답한다.</summary>
        private IEnumerator OpenShell()
        {
            _scene = SceneManager.CreateScene("AccountPanelEdit-" + Guid.NewGuid().ToString("N"));
            var canvasObject = new GameObject("App UI (test)", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, _scene);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var barObject = new GameObject("Home Profile", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(_canvas.transform, false);
            barObject.SetActive(false);
            _bar = barObject.AddComponent<ProfileBar>();
            _bar.nickname = NewText("Nickname", barObject.transform);
            _bar.streak = NewText("Consecutive days", barObject.transform);
            _bar.avatar = new GameObject("Avatar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _bar.avatar.transform.SetParent(barObject.transform, false);
            barObject.SetActive(true);

            var host = new GameObject("Tab Host (test)");
            SceneManager.MoveGameObjectToScene(host, _scene);
            _panel = host.AddComponent<AccountPanel>();
            _panel.Initialize(_bar);
            _panel.AvatarChoices = Loader;
            yield return null;
        }

        /// <summary>고를 도깨비를 읽는 길. 답은 테스트가 받아 둔 콜백으로 나중에 준다.</summary>
        private IEnumerator Loader(Action<IReadOnlyList<AvatarChoice>> loaded, Action<string> failed)
        {
            _loaded.Add(loaded);
            _failed.Add(failed);
            return Nothing();
        }

        private static IEnumerator Nothing()
        {
            yield break;
        }

        private static TMP_Text NewText(string name, Transform parent)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            return text;
        }

        private GameObject Find(string path)
        {
            Transform found = _canvas.transform.Find("Account Panel/" + path);
            Assert.That(found, Is.Not.Null, "계정 창에 " + path + "가 없다");
            return found.gameObject;
        }

        private string Label(string path) => Find(path).GetComponent<TMP_Text>().text;

        private bool Shown(string path) => Find(path).activeInHierarchy;

        /// <summary>화면의 버튼을 누른다. 보이지 않거나 꺼 둔 버튼은 누르지 못한다(꺼 둔 버튼은 눌러도 아무 일도 없다).</summary>
        private void Press(string path)
        {
            GameObject target = Find(path);
            Assert.That(target.activeInHierarchy, Is.True, path + " 버튼이 보이지 않는다");
            var button = target.GetComponent<Button>();
            if (button.interactable) button.onClick.Invoke();
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            for (int i = 0; i < 300 && !condition(); i++) yield return null;
            Assert.That(condition(), Is.True, "일어나지 않았습니다: " + what);
        }

        // ---------- 서버 없는 서버 모드 ----------

        private void Answer(string path, ServerApiResult result)
        {
            if (!_responses.TryGetValue(path, out Queue<ServerApiResult> queue)) _responses[path] = queue = new Queue<ServerApiResult>();
            queue.Enqueue(result);
        }

        /// <summary>경로마다 줄 세워 둔 응답을 차례로 준다. 줄이 비었으면 연결 실패다. 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않는다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            _bodies.Add(body);
            while (_held.Contains(path)) yield return null;
            completed(_responses.TryGetValue(path, out Queue<ServerApiResult> queue) && queue.Count > 0
                ? queue.Dequeue()
                : new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다."));
        }

        private static ServerApiResult Ok(JToken data) => new ServerApiResult(true, "OK", "성공", data, 200);

        private static JObject Profile(string nickname, int? spiritId) => new JObject
        {
            ["friendCode"] = Account,
            ["nickname"] = nickname,
            ["spiritId"] = spiritId.HasValue ? new JValue(spiritId.Value) : JValue.CreateNull()
        };

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
