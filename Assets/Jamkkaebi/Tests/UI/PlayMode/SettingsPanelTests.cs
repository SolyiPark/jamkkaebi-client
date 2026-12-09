using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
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
    /// 프로필 바의 설정 버튼을 누르면 설정창이 뜨는지, 탭과 켜기/끄기·음량이 설정에 쓰이는지, UID를 복사하는지,
    /// 로그아웃이 확인을 한 번 묻고 서버의 답과 상관없이 토큰을 지운 뒤 로딩 씬을 다시 부르는지,
    /// 탈퇴가 안내만 하는지, 추가 파일 줄이 기기 판정대로 받기·지우기를 보이는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>셸 씬 전체가 아니라 캔버스·프로필 바·설정창만 임시 씬에 띄운다. 그림 묶음 없이(단색 상자) 짓는다.</item>
    /// <item>서버는 없다. 전송을 바꿔 끼운 클라이언트가 답하고 토큰은 테스트가 지어낸 것이다. 실제 서버의 로그아웃을 대신하지 않는다.</item>
    /// <item>설정은 메모리에 두고, 로딩 씬·클립보드·모델 받기 선택은 기기의 것을 건드리지 않는다. 모델은 실제로 받지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class SettingsPanelTests
    {
        private const string Account = "AAAA1111";
        private const string LogoutPath = "/api/auth/logout";

        private readonly List<string> _sent = new List<string>();
        private readonly HashSet<string> _held = new HashSet<string>();
        private bool _offline;
        private int _reloads;
        private string _copied;
        private ModelDownloadChoice? _savedChoice;
        private string _modelPath;
        private float _volumeBefore;
        private int _frameRateBefore;
        private MemoryPreferenceStore _store;
        private GameSettings _settings;
        private Scene _scene;
        private Canvas _canvas;
        private ProfileBar _bar;
        private SettingsPanel _panel;

        [SetUp]
        public void SetUp()
        {
            ServerSession.Close();
            _sent.Clear();
            _held.Clear();
            _offline = false;
            _reloads = 0;
            _copied = null;
            _savedChoice = null;
            _modelPath = null;
            _volumeBefore = AudioListener.volume;
            _frameRateBefore = Application.targetFrameRate;
            _store = new MemoryPreferenceStore();
            _settings = new GameSettings(_store);
            GameSettings.UseForTests(_settings);
            SettingsPanel.ReloadOverride = () => _reloads++;
            SettingsPanel.CopyOverride = value => _copied = value;
            SettingsPanel.VerdictOverride = () => NpcDeviceSlmVerdict.UnsupportedPlatform;
            ModelDownloadOffer.ChoiceWriter = choice => _savedChoice = choice;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _held.Clear();
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            SettingsPanel.ReloadOverride = null;
            SettingsPanel.CopyOverride = null;
            SettingsPanel.VerdictOverride = null;
            SettingsPanel.SituationOverride = null;
            SettingsPanel.ModelPathOverride = null;
            ModelDownloadOffer.ChoiceWriter = null;
            GameSettings.UseForTests(null);
            AudioListener.volume = _volumeBefore;
            Application.targetFrameRate = _frameRateBefore;
            ServerSession.Close();
            if (!string.IsNullOrEmpty(_modelPath))
            {
                File.Delete(_modelPath);
                File.Delete(ModelDownloadJob.PartPathOf(_modelPath));
            }
        }

        [UnityTest]
        public IEnumerator SettingsButton_OpensTheGeneralTab_AndTheTabsSwitch()
        {
            yield return OpenShell();
            Assert.That(_panel.IsOpen, Is.False);

            _bar.ClickProfile();
            Assert.That(_panel.IsOpen, Is.False, "프로필 그림은 설정창을 열지 않는다");

            _bar.Click();
            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(_panel.Tab, Is.EqualTo(SettingsTab.General));
            Assert.That(Shown("Design/Panel/General"), Is.True);
            Assert.That(Shown("Design/Panel/Credits"), Is.False);
            Assert.That(Text("Design/Panel/General/Content/Version/Value"), Is.EqualTo(Application.version));

            Press("Design/Panel/Tab Credits");
            Assert.That(_panel.Tab, Is.EqualTo(SettingsTab.Credits));
            Assert.That(Shown("Design/Panel/General"), Is.False);
            Assert.That(Shown("Design/Panel/Credits"), Is.True);
            Assert.That(Text("Design/Panel/Credits/Content/Text"), Is.EqualTo(SettingsPanel.PlaceholderCredits),
                "그림 묶음이 없으면 임시 글을 보인다");

            // 닫았다 다시 열면 일반 탭부터 보인다.
            Press("Design/Panel/Close");
            Assert.That(_panel.IsOpen, Is.False);
            _bar.Click();
            Assert.That(_panel.Tab, Is.EqualTo(SettingsTab.General));

            // 판을 누른 것은 바탕의 닫기로 올라가지 않고, 바탕을 누르면 닫힌다.
            Assert.That(Find("Design/Panel").GetComponent<Image>().raycastTarget, Is.True);
            Press("Shade");
            Assert.That(_panel.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Switches_WriteTheSettingsAndApplyThem()
        {
            yield return OpenShell();
            _bar.Click();
            const string content = "Design/Panel/General/Content/";

            Press(content + "Music/Switch");
            Press(content + "Effects/Switch");
            Assert.That(_settings.Music, Is.False);
            Assert.That(_settings.Effects, Is.False);
            Assert.That(_store.GetInt(GameSettings.MusicKey, 1), Is.EqualTo(0), "기기에 남긴다");

            Press(content + "Vibration/Switch");
            Assert.That(_settings.Vibration, Is.False);
            Assert.That(Haptics.Pulse(), Is.False, "진동을 끄면 떨지 않는다");

            Press(content + "Power Save/Switch");
            Assert.That(_settings.PowerSave, Is.True);
            Assert.That(Application.targetFrameRate, Is.EqualTo(GameSettings.PowerSaveFrameRate), "절전 모드는 바로 적용한다");
            Press(content + "Power Save/Switch");
            Assert.That(Application.targetFrameRate, Is.EqualTo(GameSettings.NormalFrameRate));

            Press(content + "Ai Dialogue/Switch");
            Press(content + "Wifi Only/Switch");
            Assert.That(_settings.AiDialogue, Is.False);
            Assert.That(_settings.ModelWifiOnly, Is.False);

            // 켜진 것은 칠한 색으로, 꺼진 것은 흐린 색으로 그린다.
            Assert.That(Find(content + "Music/Switch").GetComponent<Image>().color, Is.Not.EqualTo(CommonPopup.ConfirmInk));
            Press(content + "Music/Switch");
            Assert.That(_settings.Music, Is.True);
            Assert.That(Find(content + "Music/Switch").GetComponent<Image>().color, Is.EqualTo(CommonPopup.ConfirmInk));

            // 소리 줄마다 음량 슬라이더와 오른쪽의 켜기/끄기가 있다. 음량 글은 두지 않는다.
            Assert.That(Text(content + "Master/Label"), Is.EqualTo("전체"));
            Assert.That(Find(content + "Master").transform.Find("Value"), Is.Null);
            Slider master = Find(content + "Master/Slider").GetComponent<Slider>();
            Assert.That(master.value, Is.EqualTo(1f));
            master.value = .5f;
            Assert.That(_settings.MasterVolume, Is.EqualTo(.5f).Within(.001f));
            Assert.That(AudioListener.volume, Is.EqualTo(.5f).Within(.001f), "전체 음량은 바로 적용한다");
            Press(content + "Master/Switch");
            Assert.That(_settings.Master, Is.False);
            Assert.That(AudioListener.volume, Is.EqualTo(0f), "전체를 끄면 소리가 나지 않는다");
            Assert.That(master.value, Is.EqualTo(.5f).Within(.001f), "끄더라도 음량은 그대로 보인다");
            Assert.That(Find(content + "Master/Slider/Fill Area/Fill").GetComponent<Image>().color,
                Is.Not.EqualTo(CommonPopup.ConfirmInk), "꺼진 소리의 채움은 흐리게 칠한다");

            Find(content + "Music/Slider").GetComponent<Slider>().value = .3f;
            Find(content + "Effects/Slider").GetComponent<Slider>().value = .6f;
            Assert.That(_settings.MusicVolume, Is.EqualTo(.3f).Within(.001f));
            Assert.That(_settings.EffectsVolume, Is.EqualTo(.6f).Within(.001f));
            Assert.That(_store.GetFloat(GameSettings.MusicVolumeKey, 1f), Is.EqualTo(.3f).Within(.001f), "기기에 남긴다");
        }

        [UnityTest]
        public IEnumerator MockMode_HidesTheAccountActions()
        {
            yield return OpenShell();
            _bar.Click();
            const string content = "Design/Panel/General/Content/";

            Assert.That(Text(content + "Uid/Value"), Is.EqualTo(AccountPanelData.NoFriendCode));
            Assert.That(Shown(content + "Uid/Copy"), Is.False);
            Assert.That(Shown(content + "Account Buttons"), Is.False, "모의 모드에서는 로그아웃·탈퇴를 감춘다");
            Assert.That(Shown(content + "Signed Out"), Is.True);

            // 감춘 버튼의 동작을 직접 불러도 아무 일도 하지 않는다.
            _panel.CopyUid();
            _panel.AskSignOut();
            _panel.AskWithdraw();
            Assert.That(_copied, Is.Null);
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.None));
        }

        [UnityTest]
        public IEnumerator CopyUid_PutsTheFriendCodeOnTheClipboard()
        {
            ServerSession.Open(ServerClient());
            yield return OpenShell();
            _bar.Click();
            const string content = "Design/Panel/General/Content/";

            Assert.That(Text(content + "Uid/Value"), Is.EqualTo(Account), "UID는 친구 코드다");
            Press(content + "Uid/Copy");
            Assert.That(_copied, Is.EqualTo(Account));
            Assert.That(_panel.Notice, Is.Not.Empty);
            Assert.That(_panel.ToastTextForTests, Is.EqualTo(_panel.Notice), "알림은 판 아래 토스트로 띄운다");
            Assert.That(_canvas.transform.Find("Settings Panel/Design/Panel/Notice"), Is.Null, "판에는 알림 글을 쓰지 않는다");

            _panel.Close();
            _bar.Click();
            Assert.That(_panel.Notice, Is.Empty, "다시 열면 앞의 알림은 남지 않는다");
            Assert.That(_panel.ToastTextForTests, Is.Null, "다시 열면 토스트도 걷힌다");
        }

        [UnityTest]
        public IEnumerator SignOut_AsksOnceThenClearsTheTokensAndReloads()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            yield return OpenShell();
            _bar.Click();
            const string buttons = "Design/Panel/General/Content/Account Buttons/";

            Press(buttons + "Sign Out");
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.SignOut));
            Assert.That(_sent, Is.Empty, "묻기만 하고 아직 보내지 않는다");
            Assert.That(Shown("Dialog/Frame/Close"), Is.False, "'취소'와 같은 일을 하는 X는 두지 않는다");

            // 취소하면 아무 일도 없다.
            Press("Dialog/Frame/Cancel");
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.None));
            Assert.That(_sent, Is.Empty);
            Assert.That(client.Authenticated, Is.True);

            // 응답이 올 때까지 창은 닫히지 않고 버튼도 없다.
            _held.Add(LogoutPath);
            Press(buttons + "Sign Out");
            Press("Dialog/Frame/Confirm");
            yield return WaitFor(() => _sent.Contains(LogoutPath), "로그아웃 송신");
            Assert.That(_panel.SigningOut, Is.True);
            Assert.That(Find("Dialog/Frame").transform.Find("Confirm"), Is.Null);
            Assert.That(Shown("Dialog/Frame/Close"), Is.False, "로그아웃하는 중에는 닫기를 감춘다");
            _panel.Close();
            _panel.CancelDialog();
            Assert.That(_panel.IsOpen, Is.True, "로그아웃하는 중에는 닫지 않는다");
            Assert.That(_panel.SigningOut, Is.True);
            Assert.That(_reloads, Is.EqualTo(0));

            _held.Remove(LogoutPath);
            yield return WaitFor(() => _reloads == 1, "로딩 씬 다시 부르기");

            Assert.That(client.Authenticated, Is.False);
            Assert.That(ServerSession.Account, Is.Null);
            Assert.That(ServerSession.Api, Is.SameAs(client), "세션의 클라이언트는 그대로 두고 토큰만 지운다");
            Assert.That(_sent.FindAll(path => path == LogoutPath).Count, Is.EqualTo(1));
            Assert.That(_panel.IsOpen, Is.False);
            Assert.That(_panel.SigningOut, Is.False);
        }

        [UnityTest]
        public IEnumerator SignOut_ClearsTheTokensAndReloadsEvenWhenTheServerCannotBeReached()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            yield return OpenShell();
            _offline = true;
            _bar.Click();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("NETWORK_ERROR"));

            _panel.AskSignOut();
            _panel.ConfirmSignOut();
            yield return WaitFor(() => _reloads == 1, "로딩 씬 다시 부르기");

            Assert.That(client.Authenticated, Is.False, "서버에 닿지 못해도 기기의 토큰은 지운다");
            Assert.That(_sent.FindAll(path => path == LogoutPath).Count, Is.EqualTo(1), "실패했다고 다시 보내지 않는다");
        }

        [UnityTest]
        public IEnumerator SignOut_WaitsForTheDialogueModelToUnloadBeforeReloading()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            yield return OpenShell();
            // 기기 안 대사 모델이 아직 붙어 있는 것처럼 둔다. 모델은 하던 생성이 끝난 뒤에 지워진다.
            GameObject host = NpcModelHost.Ensure();
            var model = new GameObject("NpcLLM");
            model.transform.SetParent(host.transform, false);
            try
            {
                _bar.Click();
                _panel.AskSignOut();
                _panel.ConfirmSignOut();
                yield return WaitFor(() => !client.Authenticated, "토큰 지움");
                for (int i = 0; i < 10; i++) yield return null;
                Assert.That(_reloads, Is.EqualTo(0), "모델이 내려가기 전에는 씬을 다시 부르지 않는다");
                Assert.That(_panel.SigningOut, Is.True, "그동안 '로그아웃하는 중' 창을 그대로 둔다");

                UnityEngine.Object.Destroy(model);
                yield return WaitFor(() => _reloads == 1, "모델이 내려간 뒤 로딩 씬 다시 부르기");
            }
            finally
            {
                UnityEngine.Object.Destroy(host);
            }
        }

        [UnityTest]
        public IEnumerator SignOut_ThatFoundANewLoginDoesNotReload()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            yield return OpenShell();
            _bar.Click();
            _panel.AskSignOut();

            // 로그아웃 응답을 기다리는 사이 다른 로그인이 들어왔다.
            _held.Add(LogoutPath);
            _panel.ConfirmSignOut();
            yield return WaitFor(() => _sent.Contains(LogoutPath), "로그아웃 송신");
            client.SetTokens(Token("BBBB2222"), "refresh-next");
            _held.Remove(LogoutPath);
            yield return WaitFor(() => _panel.Dialog == SettingsDialog.None, "확인 팝업이 닫힘");

            Assert.That(client.Authenticated, Is.True, "새 로그인의 토큰은 지우지 않는다");
            Assert.That(_reloads, Is.EqualTo(0), "로그아웃되지 않았으니 씬을 다시 부르지 않는다");
            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(Text("Design/Panel/General/Content/Uid/Value"), Is.EqualTo("BBBB2222"));
        }

        [UnityTest]
        public IEnumerator TokensLostWhileAsking_WithdrawsTheQuestion()
        {
            JamkkaebiApiClient client = ServerClient();
            ServerSession.Open(client);
            yield return OpenShell();
            _bar.Click();
            _panel.AskSignOut();
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.SignOut));

            // 서버가 토큰을 거절해 지워졌다. 지울 것이 없으니 물음을 거두고 로그아웃을 감춘다.
            client.SetTokens(null, null);

            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.None));
            Transform dialog = _canvas.transform.Find("Settings Panel/Dialog");
            Assert.That(dialog == null || !dialog.gameObject.activeSelf, Is.True, "물음 팝업을 거둔다");
            Assert.That(Shown("Design/Panel/General/Content/Account Buttons"), Is.False);
            Assert.That(_reloads, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Withdraw_OnlyWarns_WithTheButtonOff()
        {
            ServerSession.Open(ServerClient());
            yield return OpenShell();
            _bar.Click();

            Press("Design/Panel/General/Content/Account Buttons/Withdraw");
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.Withdraw));
            Assert.That(Find("Dialog/Frame/Confirm").GetComponent<Button>().interactable, Is.False,
                "서버에 탈퇴 API가 없어 누를 수 없다");
            Assert.That(Text("Dialog/Frame/Message"), Does.Contain("되돌릴 수 없어요"));
            Assert.That(Shown("Dialog/Frame/Close"), Is.True, "취소 버튼이 없으면 X로 닫는다");

            Press("Dialog/Frame/Close");
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.None));
            Assert.That(_sent, Is.Empty, "아무것도 보내지 않는다");
        }

        [UnityTest]
        public IEnumerator ModelRow_FollowsTheDeviceVerdict()
        {
            yield return OpenShell();
            const string row = "Design/Panel/General/Content/Model/";

            _bar.Click();
            Assert.That(_panel.Model.Status, Is.EqualTo(NpcModelStatus.Unavailable));
            Assert.That(Shown(row + "Action"), Is.False, "쓸 수 없는 기기에서는 받기·지우기를 보이지 않는다");

            // 모델 파일만 없는 기기. Wi-Fi에서만 받기가 켜져 있는데 모바일 데이터다.
            SettingsPanel.VerdictOverride = () => NpcDeviceSlmVerdict.ModelMissing;
            SettingsPanel.SituationOverride = () => new ModelDownloadSituation
            {
                Verdict = NpcDeviceSlmVerdict.ModelMissing,
                Choice = ModelDownloadChoice.Accepted,
                Online = true,
                MobileData = true,
                WifiOnly = true
            };
            _panel.Close();

            // AI 대화를 껐으면 받기를 보이지 않고, 불러도 받지 않는다.
            GameSettings.Current.SetAiDialogue(false);
            _bar.Click();
            Assert.That(_panel.Model.Status, Is.EqualTo(NpcModelStatus.Unavailable));
            Assert.That(Shown(row + "Action"), Is.False);
            _panel.StartModelDownload();
            Assert.That(ModelDownloader.Current, Is.Null, "AI 대화를 끄면 받지 않는다");
            GameSettings.Current.SetAiDialogue(true);
            _panel.Close();

            _bar.Click();
            Assert.That(_panel.Model.Status, Is.EqualTo(NpcModelStatus.Missing));
            Assert.That(Text(row + "Action/Caption"), Is.EqualTo("받기"));
            Press(row + "Action");
            Assert.That(_panel.Notice, Is.EqualTo(SettingsModelRow.BlockedNotice(ModelDownloadStep.WaitForWifi)));
            Assert.That(_panel.ToastTextForTests, Is.EqualTo(_panel.Notice), "받지 못하는 이유도 토스트로 띄운다");
            Assert.That(ModelDownloader.Current, Is.Null, "받지 않는다");
            Assert.That(_savedChoice, Is.Null, "받기로 했다고 남기지 않는다");

            // 받아 둔 기기. 지우기를 물은 뒤 지운다.
            _modelPath = Path.Combine(Application.temporaryCachePath, "settings-model-" + Guid.NewGuid().ToString("N") + ".gguf");
            File.WriteAllText(_modelPath, "model");
            File.WriteAllText(ModelDownloadJob.PartPathOf(_modelPath), "part");
            SettingsPanel.ModelPathOverride = _modelPath;
            SettingsPanel.VerdictOverride = () => File.Exists(_modelPath) ? NpcDeviceSlmVerdict.Ready : NpcDeviceSlmVerdict.ModelMissing;
            _panel.Close();
            _bar.Click();
            Assert.That(_panel.Model.Status, Is.EqualTo(NpcModelStatus.Ready));
            Assert.That(Text(row + "Action/Caption"), Is.EqualTo("지우기"));

            Press(row + "Action");
            Assert.That(_panel.Dialog, Is.EqualTo(SettingsDialog.DeleteModel));
            Assert.That(File.Exists(_modelPath), Is.True, "묻기만 하고 아직 지우지 않는다");
            Press("Dialog/Frame/Confirm");

            Assert.That(File.Exists(_modelPath), Is.False);
            Assert.That(File.Exists(ModelDownloadJob.PartPathOf(_modelPath)), Is.False, "받다 만 파일도 지운다");
            Assert.That(_savedChoice, Is.EqualTo(ModelDownloadChoice.NeverAsk), "앱을 켤 때 다시 묻지 않는다");
            Assert.That(_panel.Model.Status, Is.EqualTo(NpcModelStatus.Missing));
            Assert.That(Text(row + "Action/Caption"), Is.EqualTo("받기"));
        }

        [UnityTest]
        public IEnumerator HidingTheBar_ClosesThePanel()
        {
            yield return OpenShell();
            _bar.Click();
            Assert.That(_panel.IsOpen, Is.True);

            _bar.gameObject.SetActive(false);
            yield return null;

            Assert.That(_panel.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator BlockedScreen_DoesNotOpenThePanel()
        {
            bool blocked = true;
            int cancelled = 0;
            yield return OpenShell(() => blocked, () => cancelled++);

            _bar.Click();
            Assert.That(_panel.IsOpen, Is.False);
            Assert.That(cancelled, Is.EqualTo(0), "열지 않을 때는 탭 화면의 입력을 건드리지 않는다");

            blocked = false;
            _bar.Click();
            Assert.That(_panel.IsOpen, Is.True);
            Assert.That(cancelled, Is.EqualTo(1), "탭 화면에서 진행 중인 누르기를 취소시킨다");

            // 창의 버튼은 방향키로 창 밖으로 옮겨 가지 않는다.
            foreach (Selectable selectable in Find("Design").GetComponentsInChildren<Selectable>(true))
                Assert.That(selectable.navigation.mode, Is.EqualTo(Navigation.Mode.None), selectable.name);
        }

        // ---------- 셸의 일부 띄우기 ----------

        /// <summary>임시 씬에 캔버스와 프로필 바를 만들고 설정창을 잇는다. 창은 셸이 하듯 다른 객체에 붙인다.</summary>
        private IEnumerator OpenShell(Func<bool> blocked = null, Action opening = null)
        {
            _scene = SceneManager.CreateScene("SettingsPanel-" + Guid.NewGuid().ToString("N"));
            var canvasObject = new GameObject("App UI (test)", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, _scene);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var barObject = new GameObject("Home Profile", typeof(RectTransform), typeof(Image));
            barObject.transform.SetParent(_canvas.transform, false);
            barObject.SetActive(false);
            _bar = barObject.AddComponent<ProfileBar>();
            _bar.nickname = NewText("Nickname", barObject.transform);
            _bar.avatar = new GameObject("Avatar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _bar.avatar.transform.SetParent(barObject.transform, false);
            _bar.settings = new GameObject("Settings", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            _bar.settings.transform.SetParent(barObject.transform, false);
            barObject.SetActive(true);

            var host = new GameObject("Tab Host (test)");
            SceneManager.MoveGameObjectToScene(host, _scene);
            _panel = host.AddComponent<SettingsPanel>();
            _panel.Initialize(_bar, null, blocked, opening);
            yield return null;
        }

        private static TMP_Text NewText(string name, Transform parent)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            return text;
        }

        private GameObject Find(string path)
        {
            Transform found = _canvas.transform.Find("Settings Panel/" + path);
            Assert.That(found, Is.Not.Null, "설정창에 " + path + "가 없다");
            return found.gameObject;
        }

        private string Text(string path) => Find(path).GetComponent<TMP_Text>().text;

        private bool Shown(string path) => Find(path).activeInHierarchy;

        /// <summary>화면의 버튼을 누른다. 보이지 않거나 꺼진 버튼은 누르지 못한다.</summary>
        private void Press(string path)
        {
            GameObject target = Find(path);
            Assert.That(target.activeInHierarchy, Is.True, path + " 버튼이 보이지 않는다");
            Button button = target.GetComponent<Button>();
            Assert.That(button.interactable, Is.True, path + " 버튼이 꺼져 있다");
            button.onClick.Invoke();
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            for (int i = 0; i < 300 && !condition(); i++) yield return null;
            Assert.That(condition(), Is.True, "일어나지 않았습니다: " + what);
        }

        // ---------- 서버 없는 서버 모드 ----------

        private JamkkaebiApiClient ServerClient()
        {
            var client = new JamkkaebiApiClient("https://example.invalid", Token(Account), Transport);
            client.SetTokens(Token(Account), "refresh-0");
            return client;
        }

        /// <summary>로그아웃에 성공으로 답한다. 붙잡아 둔 경로는 풀어 줄 때까지 답하지 않고, 서버가 꺼진 것으로 두면 연결 실패로 답한다.</summary>
        private IEnumerator Transport(string method, string path, JObject body, bool authenticated, Action<ServerApiResult> completed)
        {
            _sent.Add(path);
            while (_held.Contains(path)) yield return null;
            completed(_offline
                ? new ServerApiResult(false, "NETWORK_ERROR", "테스트에는 서버가 없습니다.")
                : new ServerApiResult(true, "OK", "성공", status: 200));
        }

        private static string Token(string subject) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url("{\"sub\":\"" + subject + "\",\"exp\":4102444800}") + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
