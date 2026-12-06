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
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 프로필 바의 프로필 그림을 누르면 계정 창이 뜨는지, 창이 닉네임과 친구 코드를 보이고 복사하는지 확인한다.
    /// 로그아웃은 설정창으로 옮겼다(<see cref="SettingsPanelTests"/>).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬 전체가 아니라 캔버스·프로필 바·계정 창만 임시 씬에 띄운다. 탭 화면과 겹쳐 눌리는지는 에디터 Play로 본다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다.</item>
    /// <item>클립보드는 기기의 것을 건드리지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AccountPanelTests
    {
        private const string Account = "AAAA1111";
        private readonly List<string> _sent = new List<string>();
        private string _copied;
        private Scene _scene;
        private Canvas _canvas;
        private ProfileBar _bar;
        private ProfileDataSource _source;
        private AccountPanel _panel;
        // 테스트가 만든 그림(씬에 넣어 둔 프로필 바탕, 매개체 타일 대신). 끝나면 지운다.
        private readonly List<Sprite> _sprites = new List<Sprite>();
        private Sprite _sceneBackdrop;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _copied = null;
            AccountPanel.CopyOverride = value => _copied = value;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            AccountPanel.CopyOverride = null;
            ServerSession.Close();
            foreach (Sprite sprite in _sprites)
            {
                UnityEngine.Object.Destroy(sprite.texture);
                UnityEngine.Object.Destroy(sprite);
            }
            _sprites.Clear();
            _sceneBackdrop = null;
        }

        [UnityTest]
        public IEnumerator ClickingTheProfilePicture_OpensThePanelWithTheNicknameAndFriendCode()
        {
            ServerSession.Open(ServerClient());
            yield return OpenShell("달토끼");
            Assert.That(_panel.IsOpen, Is.False);
            Assert.That(_bar.GetComponent<Image>().raycastTarget, Is.True, "바가 누르기를 받아 아래 탭 화면으로 보내지 않는다");

            // 바 바탕이나 설정 버튼을 눌러서는 열리지 않는다. 프로필 그림만 연다(설정 버튼은 설정창).
            ExecuteEvents.Execute(_bar.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
            Assert.That(_panel.IsOpen, Is.False, "바 바탕을 누른 것으로는 열지 않는다");
            ExecuteEvents.Execute(_bar.settings.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
            Assert.That(_panel.IsOpen, Is.False, "설정 버튼을 누른 것으로는 열지 않는다");

            // 화면의 누르기가 가는 길(IPointerClickHandler)로 프로필 그림 위의 버튼을 누른다.
            Assert.That(_bar.ProfileButton, Is.Not.Null, "프로필 그림 위에 버튼을 놓는다");
            ExecuteEvents.Execute(_bar.ProfileButton.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
            // 버튼은 그림 틀의 형제로 같은 자리·크기를 따라, 바의 너비가 바뀌어도 그림 자리만 덮는다.
            var hit = (RectTransform)_bar.ProfileButton.transform;
            var frame = _bar.avatar.transform.parent != _bar.transform
                ? (RectTransform)_bar.avatar.transform.parent : _bar.avatar.rectTransform;
            Assert.That(hit.parent, Is.SameAs(frame.parent));
            Assert.That(hit.anchorMin, Is.EqualTo(frame.anchorMin));
            Assert.That(hit.anchorMax, Is.EqualTo(frame.anchorMax));
            Assert.That(hit.rect.size, Is.EqualTo(frame.rect.size));

            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
            Assert.That(Label("Frame/Info/Nickname"), Is.EqualTo("달토끼"));
            Assert.That(Label("Frame/Info/Friend Code"), Is.EqualTo(Account));
            Assert.That(Shown("Frame/Info/Copy"), Is.True);
            Assert.That(Shown("Frame/Close"), Is.True);
            Assert.That(Shown("Frame/Info/Best Streak Row"), Is.False, "연속 기록을 모르면 최고 기록 줄을 감춘다");
            Assert.That(_sent, Is.Empty, "창을 여는 것만으로는 서버에 보내지 않는다");

            // 연속 기록을 알게 되면 떠 있는 창에 최고 기록이 보인다.
            ServerSession.ObserveSuccessStreak(ServerSession.Api, Account, new SuccessStreak(2, 7, true));
            Assert.That(Shown("Frame/Info/Best Streak Row"), Is.True);
            Assert.That(Label("Frame/Info/Best Streak Row/Best Streak"), Is.EqualTo("7일"));

            // 프로필이 바뀌면 떠 있는 창도 따라 바뀐다.
            _source.SetProfile(new ProfileData { nickname = "별토끼", consecutiveDays = 3 });
            Assert.That(Label("Frame/Info/Nickname"), Is.EqualTo("별토끼"));

            Press("Frame/Close");
            Assert.That(_panel.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator PressingTheFrame_DoesNotCloseThePanel_ButTheDimDoes()
        {
            ServerSession.Open(ServerClient());
            yield return OpenShell("달토끼");
            _bar.ClickProfile();

            // 창의 빈 곳을 누른 것은 어느 버튼으로도 가지 않는다(바탕의 닫기로 올라가지 않는다).
            GameObject sheet = Find("Frame");
            Assert.That(sheet.GetComponent<Image>().raycastTarget, Is.True, "창이 누르기를 받아 아래로 새지 않는다");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(sheet), Is.Null);
            Assert.That(_panel.IsOpen, Is.True);

            Press("Dim");
            Assert.That(_panel.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Copy_PutsTheFriendCodeOnTheClipboard()
        {
            ServerSession.Open(ServerClient());
            yield return OpenShell("달토끼");
            _bar.ClickProfile();

            Press("Frame/Info/Copy");

            Assert.That(_copied, Is.EqualTo(Account));
            Assert.That(_panel.Notice, Is.Not.Empty);
            Assert.That(_panel.ToastTextForTests, Is.EqualTo(_panel.Notice), "안내는 토스트로 띄운다");

            // 다시 열면 앞의 알림은 남지 않는다.
            _panel.Close();
            _bar.ClickProfile();
            Assert.That(_panel.Notice, Is.Empty);
        }

        [UnityTest]
        public IEnumerator MockMode_HidesCopy()
        {
            yield return OpenShell("닉네임");
            _bar.ClickProfile();

            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(Label("Frame/Info/Nickname"), Is.EqualTo("닉네임"));
            Assert.That(Label("Frame/Info/Friend Code"), Is.EqualTo(AccountPanelData.NoFriendCode));
            Assert.That(Shown("Frame/Info/Copy"), Is.False);

            // 감춘 버튼의 동작을 직접 불러도 아무 일도 하지 않는다.
            _panel.CopyFriendCode();
            Assert.That(_copied, Is.Null);
            Assert.That(_panel.Step, Is.EqualTo(AccountPanelStep.Info));
        }

        [UnityTest]
        public IEnumerator HidingTheBar_ClosesThePanel()
        {
            yield return OpenShell("닉네임");
            _bar.ClickProfile();
            Assert.That(_panel.IsOpen, Is.True);

            // 프로필 바가 없는 탭으로 바뀌었다.
            _bar.gameObject.SetActive(false);
            yield return null;

            Assert.That(_panel.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator BlockedScreen_DoesNotOpenThePanel()
        {
            bool blocked = true;
            yield return OpenShell("닉네임", () => blocked);

            // 탭 이동을 잠근 화면(정화 중)에서는 눌러도 뜨지 않는다.
            _bar.ClickProfile();
            Assert.That(_panel.IsOpen, Is.False);

            blocked = false;
            _bar.ClickProfile();
            Assert.That(_panel.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator Opening_CancelsContentInputAndClearsTheSelection()
        {
            int cancelled = 0;
            bool blocked = true;
            yield return OpenShell("닉네임", () => blocked, () => cancelled++);

            // 창 뒤의 버튼(하단 탭)이 선택돼 있었다.
            var eventSystemObject = new GameObject("EventSystem (test)", typeof(EventSystem));
            SceneManager.MoveGameObjectToScene(eventSystemObject, _scene);
            var behind = new GameObject("Tab Button", typeof(RectTransform), typeof(Image), typeof(Button));
            behind.transform.SetParent(_canvas.transform, false);
            yield return null;
            EventSystem.current.SetSelectedGameObject(behind);

            _bar.ClickProfile();
            Assert.That(cancelled, Is.EqualTo(0), "열지 않을 때는 탭 화면의 입력을 건드리지 않는다");

            blocked = false;
            _bar.ClickProfile();
            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(cancelled, Is.EqualTo(1), "탭 화면에서 진행 중인 누르기를 취소시킨다");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null, "창 뒤의 버튼을 선택된 채로 두지 않는다");

            // 창의 버튼은 방향키로 창 밖으로 옮겨 가지 않는다.
            foreach (Button button in Find("Frame").transform.parent.GetComponentsInChildren<Button>(true))
                Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None), button.name);

            _bar.ClickProfile();
            Assert.That(cancelled, Is.EqualTo(1), "이미 떠 있으면 다시 취소시키지 않는다");
        }

        /// <summary>오늘 아직 성공하지 않았으면 프로필 바의 연속 일수가 흐려지고, 성공하면 원래 글자색으로 돌아오는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator ProfileBar_DimsTheStreakUntilTodayIsDone()
        {
            yield return OpenShell("달토끼");
            Color original = _bar.streak.color;

            _source.SetProfile(new ProfileData { nickname = "달토끼", consecutiveDays = 3, succeededToday = false });
            Assert.That(_bar.streak.text, Is.EqualTo("3"), "불꽃 그림 옆이라 숫자만 쓴다");
            Assert.That(_bar.streak.color.a, Is.EqualTo(original.a * ProfileBar.PendingAlpha).Within(0.001f));

            _source.SetProfile(new ProfileData { nickname = "달토끼", consecutiveDays = 4, succeededToday = true });
            Assert.That(_bar.streak.text, Is.EqualTo("4"));
            Assert.That(_bar.streak.color, Is.EqualTo(original));
        }

        /// <summary>가진 정성을 알면 프로필 바의 정성 칸에 숫자로 그리고(음수는 0), 모르면 그 글자를 끄는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator ProfileBar_ShowsTheBalanceOnlyWhenKnown()
        {
            yield return OpenShell("달토끼");
            Assert.That(_bar.jeongseong.gameObject.activeSelf, Is.False, "모르는 동안에는 그리지 않는다");

            _source.SetProfile(new ProfileData { nickname = "달토끼", JeongseongKnown = true, Jeongseong = 12500 });
            Assert.That(_bar.jeongseong.gameObject.activeSelf, Is.True);
            // 다섯 자리부터는 천 단위 k로 줄인다(ProfileBar.FormatJeongseong).
            Assert.That(_bar.jeongseong.text, Is.EqualTo("12.5k"));

            _source.SetProfile(new ProfileData { nickname = "달토끼", JeongseongKnown = true, Jeongseong = -3 });
            Assert.That(_bar.jeongseong.text, Is.EqualTo("0"));

            // 로그아웃 등으로 모르게 되면 앞 계정의 잔액을 남기지 않는다.
            _source.SetProfile(new ProfileData { nickname = "닉네임" });
            Assert.That(_bar.jeongseong.gameObject.activeSelf, Is.False);
        }

        /// <summary>프로필 그림 뒤에 프로필 값의 바탕(고른 도깨비의 매개체 타일)을 깔고, 값에 없으면 씬의 바탕으로 돌아가는지 확인한다.</summary>
        [UnityTest]
        public IEnumerator ProfileBar_ShowsTheAvatarBackdrop()
        {
            yield return OpenShell("달토끼");
            Assert.That(_bar.avatarBackdrop.sprite, Is.SameAs(_sceneBackdrop), "바탕을 모르면 씬의 바탕을 둔다");

            Sprite tile = NewSprite();
            _source.SetProfile(new ProfileData { nickname = "달토끼", avatarBackdrop = tile });
            Assert.That(_bar.avatarBackdrop.sprite, Is.SameAs(tile));

            _source.SetProfile(new ProfileData { nickname = "달토끼" });
            Assert.That(_bar.avatarBackdrop.sprite, Is.SameAs(_sceneBackdrop), "계정이 바뀌어 바탕이 없어지면 씬의 바탕으로 돌아간다");
        }

        // ---------- 셸의 일부 띄우기 ----------

        /// <summary>임시 씬에 캔버스와 프로필 바를 만들고 계정 창을 잇는다. 창은 셸이 하듯 다른 객체에 붙인다.</summary>
        private IEnumerator OpenShell(string nickname, Func<bool> blocked = null, Action opening = null)
        {
            _scene = SceneManager.CreateScene("AccountPanel-" + Guid.NewGuid().ToString("N"));
            var canvasObject = new GameObject("App UI (test)", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, _scene);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var sourceObject = new GameObject("Profile Data (test)");
            SceneManager.MoveGameObjectToScene(sourceObject, _scene);
            _source = sourceObject.AddComponent<ProfileDataSource>();
            _source.SetProfile(new ProfileData { nickname = nickname, consecutiveDays = 12 });

            var barObject = new GameObject("Home Profile", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(_canvas.transform, false);
            barObject.GetComponent<Image>().raycastTarget = false;   // 셸 씬과 같게 꺼 둔다
            barObject.SetActive(false);
            _bar = barObject.AddComponent<ProfileBar>();
            _bar.source = _source;
            _bar.nickname = NewText("Nickname", barObject.transform);
            _bar.streak = NewText("Streak", barObject.transform);
            _bar.jeongseong = NewText("Jeongseong", barObject.transform);
            _bar.avatar = new GameObject("Avatar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _bar.avatar.transform.SetParent(barObject.transform, false);
            // 씬처럼 프로필 그림 뒤에 기본 바탕(시안의 안개 타일 자리)을 넣어 둔다.
            if (!_sceneBackdrop) _sceneBackdrop = NewSprite();
            _bar.avatarBackdrop = new GameObject("Avatar Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _bar.avatarBackdrop.transform.SetParent(barObject.transform, false);
            _bar.avatarBackdrop.sprite = _sceneBackdrop;
            _bar.settings = new GameObject("Settings", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            _bar.settings.transform.SetParent(barObject.transform, false);
            barObject.SetActive(true);

            var host = new GameObject("Tab Host (test)");
            SceneManager.MoveGameObjectToScene(host, _scene);
            _panel = host.AddComponent<AccountPanel>();
            _panel.Initialize(_bar, blocked, opening);
            yield return null;
        }

        private Sprite NewSprite()
        {
            var texture = new Texture2D(2, 2);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            _sprites.Add(sprite);
            return sprite;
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

        /// <summary>화면의 버튼을 누른다. 보이지 않는 버튼은 누르지 못한다.</summary>
        private void Press(string path)
        {
            GameObject target = Find(path);
            Assert.That(target.activeInHierarchy, Is.True, path + " 버튼이 보이지 않는다");
            target.GetComponent<Button>().onClick.Invoke();
        }

        // ---------- 서버 없는 서버 모드 ----------

        private JamkkaebiApiClient ServerClient()
        {
            var client = new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport);
            client.SetTokens(Token(Account), "refresh-0");
            return client;
        }

        /// <summary>어떤 요청에도 성공으로 답한다. 보낸 경로를 적어 둔다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            completed(new ServerApiResult(true, "OK", "성공", status: 200));
            yield break;
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
