using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.Gameplay.Diagnostics;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 프로필 바의 설정(톱니바퀴)을 누르면 뜨는 설정창. 설정 탭(사운드·게임·AI 도깨비·계정·정보)과 크레딧 탭이 있다. 판 위에 따로 제목은 두지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>판은 작업대 도깨비 상세의 정보 패널 그림을 세로로 늘려 쓰고, 버튼·닫기·글꼴·확인 팝업은 공용 팝업(<see cref="CommonPopup"/>)을 쓴다.
    /// 그림은 <see cref="SettingsPanelArt"/>이고, 없으면 단색 상자와 TMP 기본 글꼴로 그린다.</item>
    /// <item>씬에 두지 않는다. 셸(<see cref="TabHost"/>)이 붙이고, 창은 처음 열 때 프로필 바가 있는 셸 캔버스 맨 위에 짓는다.
    /// 화면 전체를 덮는 바탕이 누르기를 받아, 창이 떠 있는 동안 탭 화면과 하단 탭은 눌리지 않는다. 바탕을 누르면 닫힌다.</item>
    /// <item>창을 열 때 탭 화면에서 진행 중이던 누르기·끌기를 취소시키고 선택을 비운다. 창의 버튼은 방향키로 옮겨 가지 않는다.</item>
    /// <item>설정값은 <see cref="GameSettings"/>에 바로 쓰고 적용한다(기기에 남는다). AI 대화는 다음에 앱을 켤 때부터 적용된다.</item>
    /// <item>추가 파일(대사 모델)은 셸의 스위치(<see cref="SharedRecords.DeviceSlmSwitch"/>)가 켜져 있고 조건을 채운 기기에서만 받고 지울 수 있다.
    /// 받기는 로딩 화면과 같은 판정(<see cref="ModelDownloadOffer.Decide"/>)을 거치고, 받은 모델은 다음에 앱을 켤 때부터 쓴다.</item>
    /// <item>UID는 친구 코드다(서버는 친구 코드로 계정을 가린다). 친구 코드와 토큰을 기록하지 않는다.</item>
    /// <item>로그아웃은 한 번 확인을 묻는다. 서버의 답과 상관없이 기기의 토큰을 지운 뒤 로딩 씬을 다시 불러온다.
    /// 그 계정의 기기 파일(대화 기억)은 지우지 않는다. 로그아웃하는 동안에는 창을 닫을 수 없다.</item>
    /// <item>탈퇴는 서버에 탈퇴 API가 없어 안내만 하고 탈퇴 버튼을 꺼 둔다(서버 수정 요청 3차 19번).</item>
    /// <item>모의 모드와 로그인하지 않은 상태에서는 UID 복사·로그아웃·탈퇴를 감춘다.</item>
    /// </list>
    /// </remarks>
    public sealed class SettingsPanel : MonoBehaviour
    {
        /// <summary>로그아웃한 뒤 다시 불러오는 씬. 빌드의 첫 씬이다.</summary>
        public const string LoadingScenePath = "Assets/Jamkkaebi/Scenes/Loading.unity";

        /// <summary>판 너비. 도깨비 정보 패널 그림의 너비 그대로다.</summary>
        public const float PanelWidth = 909;

        /// <summary>판 높이. 그림을 세로로 늘린다.</summary>
        public const float PanelHeight = 2000;

        /// <summary>크레딧 글이 비어 있을 때 보이는 임시 글.</summary>
        public const string PlaceholderCredits =
            "잠깨비\n\n" +
            "기획\n기획 담당 이름\n\n" +
            "클라이언트 개발\n클라이언트 담당 이름\n\n" +
            "서버 개발\n서버 담당 이름\n\n" +
            "그래픽\n그래픽 담당 이름\n\n" +
            "사용한 글꼴\nPretendard · 국립박물관문화재단클래식 · 세종학당체\n\n" +
            "사용한 기술\nUnity · LLMUnity · Kanana\n\n" +
            "고마운 분들\n도움 주신 분들 이름\n\n" +
            "(임시 글입니다. 크레딧이 정해지면 바꿉니다.)";

        private const string CopiedNotice = "UID를 복사했어요.";
        private const string SignOutTitle = "로그아웃";
        // 확인 창 문장: 본문과 그 아래 작은 안내(CommonPopup.AddMessage).
        private const string SignOutQuestion = "로그아웃할까요?";
        private const string SignOutHint = "다시 로그인하면 이어서 할 수 있어요.";
        private const string SigningOutMessage = "로그아웃하는 중이에요…";
        private const string WithdrawTitle = "탈퇴";
        private const string WithdrawWarning = "탈퇴하면 유물·도깨비·홈·친구가 모두 지워지고\n되돌릴 수 없어요.";
        private const string WithdrawNotReady = "탈퇴는 아직 준비 중이에요.";
        private const string DeleteModelTitle = "추가 파일 지우기";
        private const string DeleteModelQuestion = "받아 둔 추가 파일(약 1.5GB)을 지울까요?";
        private const string DeleteModelHint = "다음에 앱을 켤 때부터 기본 대사만 써요.";
        private const string ModelDeletedNotice = "추가 파일을 지웠어요.";
        private const string ModelDeleteFailedNotice = "추가 파일을 지우지 못했어요.";
        private const string ModelStartedNotice = "추가 파일을 받기 시작했어요. 다음에 앱을 켤 때부터 써요.";
        private const string SignedOutHint = "로그인하지 않아 계정 기능을 쓸 수 없어요.";

        // 판의 자리(시안 px, 판 왼쪽 위 원점).
        private const float PanelTop = 200;
        // 닫기는 스크린샷 모드의 둥근 X와 같은 모양이다. 판 그림이 보이는 오른쪽 위 모서리(판 위 끝에서 47px 아래, 오른쪽 끝)에서
        // 조금 안쪽에 원의 가운데를 두어, 원이 판 모서리에 걸쳐 오른쪽 위 대각선으로 튀어나온다.
        private const float CloseSize = 96;
        private const float CloseIcon = 44;
        private const float CloseCenterX = PanelWidth - 28;
        private const float CloseCenterY = 72;
        private const float TabTop = 128;
        private const float TabWidth = 280;
        private const float TabHeight = 76;
        private const float TabGap = 20;
        private const float TabTextSize = 41;
        private const float TabRadius = 18;
        private const float BodyLeft = 60;
        private const float BodyTop = 234;
        private const float BodyWidth = PanelWidth - BodyLeft * 2;
        private const float BodyBottom = 140;
        // 판 아래 끝과 토스트 사이.
        private const float ToastGap = 40;

        // 설정 탭의 줄.
        private const float RowInset = 20;
        private const float SectionGap = 34;
        private const float SectionHeight = 82;
        private const float SectionSize = 38;
        private const float RowHeight = 116;
        private const float RowWithHintHeight = 156;
        private const float LabelSize = 42;
        private const float HintSize = 28;
        private const float HintLineStep = 38;
        private const float SwitchWidth = 132;
        private const float SwitchHeight = 66;
        private const float KnobSize = 54;
        private const float SliderLeft = 200;
        private const float SliderSwitchGap = 36;
        private const float SliderHeight = 64;
        private const float SliderTrack = 22;
        private const float SmallButtonScale = .62f;
        private const float WideButtonGap = 40;
        private const float CreditsSize = 41;

        // 확인 팝업.

        private static readonly Color Shade = new Color(0, 0, 0, CommonPopup.DimAlpha);
        private static readonly Color PanelFallback = new Color32(244, 243, 243, 255);
        private static readonly Color Line = new Color32(220, 216, 216, 255);
        private static readonly Color SwitchOff = new Color32(207, 202, 202, 255);
        private static readonly Color SliderMuted = new Color32(160, 154, 154, 255);
        private static readonly Color TabOff = new Color32(230, 227, 227, 255);

        /// <summary>검증용. 로딩 씬을 다시 불러오는 대신 이것을 부른다.</summary>
        internal static Action ReloadOverride { get; set; }

        /// <summary>검증용. 기기의 클립보드에 넣는 대신 이것을 부른다.</summary>
        internal static Action<string> CopyOverride { get; set; }

        /// <summary>검증용. 기기에서 읽는 대신 이 판정으로 추가 파일 줄을 그린다.</summary>
        internal static Func<NpcDeviceSlmVerdict> VerdictOverride { get; set; }

        /// <summary>검증용. 받기를 눌렀을 때 기기에서 읽는 대신 이 상황으로 판정한다.</summary>
        internal static Func<ModelDownloadSituation> SituationOverride { get; set; }

        /// <summary>검증용. 지울 모델 파일의 경로.</summary>
        internal static string ModelPathOverride { get; set; }

        private ProfileBar _bar;
        private Func<bool> _blocked;
        private Action _opening;
        private JamkkaebiApiClient _watched;
        private SettingsPanelArt _art;
        private GameObject _root;
        private RectTransform _panel;
        private CommonPopup _dialogPopup;
        private Image _generalTab;
        private Image _creditsTab;
        private TMP_Text _generalTabLabel;
        private TMP_Text _creditsTabLabel;
        private ScrollRect _general;
        private ScrollRect _credits;
        private PanelToast _toast;
        private TMP_Text _modelLine;
        private Button _modelAction;
        private TMP_Text _modelActionLabel;
        private TMP_Text _uid;
        private GameObject _copy;
        private GameObject _accountButtons;
        private GameObject _signedOutHint;
        private float _nextModelRefresh;
        private readonly List<(Image track, RectTransform knob, Func<bool> value)> _switches =
            new List<(Image, RectTransform, Func<bool>)>();
        private readonly List<(Slider slider, Image fill, Func<float> volume, Func<bool> on)> _sliders =
            new List<(Slider, Image, Func<float>, Func<bool>)>();

        /// <summary>창이 떠 있는지.</summary>
        public bool IsOpen => _root && _root.activeSelf;

        /// <summary>지금 보이는 탭.</summary>
        public SettingsTab Tab { get; private set; }

        /// <summary>떠 있는 확인 팝업.</summary>
        public SettingsDialog Dialog { get; private set; }

        /// <summary>로그아웃하는 중인지. 그동안에는 창을 닫을 수 없다.</summary>
        public bool SigningOut => Dialog == SettingsDialog.SigningOut;

        /// <summary>지금 그린 계정 값. 창을 열 때와 계정·프로필이 바뀔 때 다시 만든다.</summary>
        public AccountPanelData Shown { get; private set; }

        /// <summary>지금 그린 추가 파일 줄.</summary>
        public SettingsModelRow Model { get; private set; }

        /// <summary>마지막 알림. 판에 글로 쓰지 않고 판 아래 토스트로 잠깐 띄운다. 없으면 빈 글자.</summary>
        public string Notice { get; private set; } = string.Empty;

        /// <summary>
        /// 창을 열 프로필 바와 그림을 잇는다. 한 번만 부른다.
        /// </summary>
        /// <param name="bar">설정 버튼을 누르면 창을 여는 프로필 바.</param>
        /// <param name="art">그림·글꼴·크레딧. null이면 단색 상자와 TMP 기본 글꼴로 그린다.</param>
        /// <param name="blocked">
        /// 지금 창을 열면 안 되는지. 셸이 탭을 바꾸는 중이거나 탭 이동을 잠근 화면이거나 상태를 바꾸는 요청의 응답을 기다리는 중이면 true를 준다.
        /// 그런 화면에서 로그아웃으로 씬을 다시 부르면 하던 일이 끊긴다. null이면 늘 열 수 있다.
        /// </param>
        /// <param name="opening">창을 열기 직전에 부른다. 셸이 탭 화면에서 진행 중인 누르기·끌기를 취소하는 데 쓴다.</param>
        /// <exception cref="ArgumentNullException">bar가 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">이미 이은 경우.</exception>
        public void Initialize(ProfileBar bar, SettingsPanelArt art, Func<bool> blocked = null, Action opening = null)
        {
            if (!bar) throw new ArgumentNullException(nameof(bar));
            if (_bar) throw new InvalidOperationException("설정창은 프로필 바 하나에만 잇습니다.");
            _bar = bar;
            _art = art;
            _blocked = blocked;
            _opening = opening;
            if (isActiveAndEnabled) Subscribe();
        }

        private void OnEnable()
        {
            if (_bar) Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            GameSettings.Current.Save();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_root) Destroy(_root);
        }

        private void Subscribe()
        {
            Unsubscribe();
            _bar.Clicked += Open;
            if (_bar.source) _bar.source.Changed += OnProfileChanged;
            ServerSession.AccountChanged += Refresh;
            GameSettings.Current.Changed += Refresh;
            // 계정을 읽을 수 없는 토큰이면 토큰이 지워져도 계정 알림이 오지 않는다. 토큰 알림도 듣는다.
            _watched = ServerSession.Api;
            if (_watched != null) _watched.TokensChanged += Refresh;
        }

        private void Unsubscribe()
        {
            ServerSession.AccountChanged -= Refresh;
            GameSettings.Current.Changed -= Refresh;
            if (_watched != null) _watched.TokensChanged -= Refresh;
            _watched = null;
            if (!_bar) return;
            _bar.Clicked -= Open;
            if (_bar.source) _bar.source.Changed -= OnProfileChanged;
        }

        private void Update()
        {
            if (!IsOpen) return;
            // 프로필 바가 없는 화면으로 바뀌면 창도 닫는다. 로그아웃하는 중이면 끝까지 둔다(Close가 막는다).
            if (_bar && !_bar.isActiveAndEnabled)
            {
                Close();
                return;
            }
            // 받는 중이면 진행률을 가끔 다시 그린다.
            if (Model.Status == NpcModelStatus.Downloading && Time.unscaledTime >= _nextModelRefresh)
            {
                _nextModelRefresh = Time.unscaledTime + .5f;
                Render();
            }
            _toast?.Tick(Time.unscaledDeltaTime);
        }

        /// <summary>창을 연다. 이미 떠 있거나 지금 열면 안 되는 화면이면 아무 일도 하지 않는다.</summary>
        public void Open()
        {
            if (!_bar || IsOpen || (_blocked != null && _blocked())) return;
            if (!_root && !Build()) return;
            // 셸이 뜬 뒤 세션의 클라이언트가 바뀌었으면 새 클라이언트의 토큰 알림을 듣는다.
            if (!ReferenceEquals(_watched, ServerSession.Api)) Subscribe();
            _opening?.Invoke();
            // 창 뒤의 버튼(하단 탭)이 선택된 채 남아 있으면 키보드의 Submit이 그 버튼을 누른다.
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            SoundManager.Play(SoundEffect.PopupOpen);
            Notice = string.Empty;
            _toast?.Hide();
            ShowTab(SettingsTab.General);
        }

        /// <summary>창을 닫는다. 로그아웃하는 중에는 닫지 않는다. 떠 있는 확인 팝업도 함께 닫는다.</summary>
        public void Close()
        {
            if (!IsOpen || SigningOut) return;
            CloseDialog();
            _root.SetActive(false);
            // 끄는 동안 미뤄 둔 음량을 저장한다.
            GameSettings.Current.Save();
        }

        // 창을 닫지 않고 앱이 뒤로 가거나 꺼져도 음량을 잃지 않게 저장한다.
        private void OnApplicationPause(bool paused)
        {
            if (paused) GameSettings.Current.Save();
        }

        /// <summary>탭을 바꾼다. 바꾼 탭은 맨 위부터 보인다.</summary>
        public void ShowTab(SettingsTab tab)
        {
            if (!IsOpen) return;
            Tab = tab;
            ScrollRect shown = tab == SettingsTab.General ? _general : _credits;
            shown.verticalNormalizedPosition = 1;
            shown.velocity = Vector2.zero;
            Render();
        }

        /// <summary>UID(친구 코드)를 기기의 클립보드에 넣는다. 친구 코드를 모르면 아무 일도 하지 않는다.</summary>
        public void CopyUid()
        {
            if (!IsOpen || Dialog != SettingsDialog.None || !Shown.CanCopy) return;
            if (CopyOverride != null) CopyOverride(Shown.FriendCode);
            else GUIUtility.systemCopyBuffer = Shown.FriendCode;
            Tell(CopiedNotice);
            Render();
        }

        /// <summary>로그아웃할지 묻는다. 로그아웃할 수 없는 상태면 아무 일도 하지 않는다.</summary>
        public void AskSignOut()
        {
            if (!IsOpen || Dialog != SettingsDialog.None || !Shown.CanSignOut) return;
            OpenDialog(SettingsDialog.SignOut, SignOutTitle, SignOutQuestion, SignOutHint, SignOutTitle, true, ConfirmSignOut);
        }

        /// <summary>
        /// 물음에 "로그아웃"으로 답한다. 서버에 알리고, 답과 상관없이 기기의 토큰을 지운 뒤 로딩 씬을 다시 불러온다.
        /// </summary>
        public void ConfirmSignOut()
        {
            if (!IsOpen || Dialog != SettingsDialog.SignOut) return;
            JamkkaebiApiClient api = ServerSession.Api;
            if (api == null || !api.Authenticated)
            {
                // 묻는 사이 토큰이 사라졌다(서버가 토큰을 거절함). 지울 것이 없고, 로그인 화면으로는 SessionExpiryWatcher가 돌려보낸다.
                CloseDialog();
                Render();
                return;
            }
            CloseDialog();
            OpenDialog(SettingsDialog.SigningOut, SignOutTitle, SigningOutMessage, null, null, false, null);
            StartCoroutine(SignOut(api));
        }

        private IEnumerator SignOut(JamkkaebiApiClient api)
        {
            ServerApiResult result = null;
            yield return api.SignOut(value => result = value);
            if (api.Authenticated)
            {
                // 기다리는 사이 다른 로그인으로 바뀌어 로그아웃을 보내지 않았다. 그 로그인은 그대로 두고 씬도 다시 부르지 않는다.
                CloseDialog();
                Render();
                yield break;
            }
            if (result != null && !result.Success)
                Debug.LogWarning($"[Settings] 서버에 로그아웃을 알리지 못했습니다({result.Code}). 기기의 토큰은 지웠습니다.");

            // 씬을 다시 부르기 전에 대사를 멈추고 기기 안 모델이 다 내려가길 기다린다. 대사를 만드는 중에 셸과 함께 모델을 지우면
            // 앱이 꺼질 수 있다(NpcModelHost). 그동안 "로그아웃하는 중이에요…" 창을 그대로 둔다.
            if (SharedRecords.Current) SharedRecords.Current.ReleaseDialogue();
            float since = Time.realtimeSinceStartup;
            while (NpcModelHost.StillUnloading(since)) yield return null;

            CloseDialog();
            _root.SetActive(false);
            if (ReloadOverride != null) ReloadOverride();
            else SceneManager.LoadScene(LoadingScenePath, LoadSceneMode.Single);
        }

        /// <summary>탈퇴를 안내한다. 서버에 탈퇴 API가 생기기 전까지 탈퇴 버튼은 꺼져 있다.</summary>
        public void AskWithdraw()
        {
            if (!IsOpen || Dialog != SettingsDialog.None || !Shown.CanSignOut) return;
            // 서버 탈퇴 API(수정 요청 3차 19번)가 생기면 여기서 확인을 받아 보낸다.
            OpenDialog(SettingsDialog.Withdraw, WithdrawTitle, WithdrawWarning, WithdrawNotReady, WithdrawTitle, false,
                () => { });
        }

        /// <summary>확인 팝업을 닫는다(취소). 로그아웃하는 중에는 닫지 않는다.</summary>
        public void CancelDialog()
        {
            if (Dialog == SettingsDialog.None || SigningOut) return;
            CloseDialog();
            Render();
        }

        /// <summary>
        /// 추가 파일(대사 모델)을 받기 시작한다. 로딩 화면과 같은 판정을 거쳐, 공간·인터넷·Wi-Fi 조건이 맞지 않으면 이유를 알리고 받지 않는다.
        /// </summary>
        public void StartModelDownload()
        {
            if (!IsOpen || Dialog != SettingsDialog.None || Model.Status != NpcModelStatus.Missing) return;
            // AI 대화를 껐으면 받지 않는다(로딩 화면과 같은 조건). 줄도 받기 버튼을 보이지 않는다.
            if (!GameSettings.Current.AiDialogue) return;
            ModelDownloadSituation situation = SituationOverride != null ? SituationOverride() : ReadSituation();
            ModelDownloadStep step = ModelDownloadOffer.Decide(situation);
            string blocked = SettingsModelRow.BlockedNotice(step);
            if (blocked != null)
            {
                Tell(blocked);
                Render();
                return;
            }
            // 받기로 했다고 남긴다. 다 받기 전에 앱을 껐다 켜면 로딩 화면이 묻지 않고 이어 받는다.
            ModelDownloadOffer.SaveChoice(ModelDownloadChoice.Accepted);
            ModelDownloader.Begin(new ModelDownloadJob(NpcDeviceSlm.ModelUrl, ModelPath(), NpcDeviceSlm.ModelSizeBytes,
                UnityWebRequestModelTransport.FollowingSettings()));
            Tell(ModelStartedNotice);
            Render();
        }

        /// <summary>받아 둔 추가 파일을 지울지 묻는다.</summary>
        public void AskDeleteModel()
        {
            if (!IsOpen || Dialog != SettingsDialog.None || Model.Status != NpcModelStatus.Ready) return;
            OpenDialog(SettingsDialog.DeleteModel, DeleteModelTitle, DeleteModelQuestion, DeleteModelHint, "지우기", true, ConfirmDeleteModel);
        }

        /// <summary>
        /// 물음에 "지우기"로 답한다. 모델 파일과 받다 만 파일을 지우고, 앱을 켤 때 다시 묻지 않게 한다(다시 받기는 설정창에서 한다).
        /// 이번 실행에서 이미 올린 모델은 앱을 끌 때까지 그대로 쓴다.
        /// </summary>
        public void ConfirmDeleteModel()
        {
            if (!IsOpen || Dialog != SettingsDialog.DeleteModel) return;
            CloseDialog();
            string path = ModelPath();
            try
            {
                if (File.Exists(path)) File.Delete(path);
                string part = ModelDownloadJob.PartPathOf(path);
                if (File.Exists(part)) File.Delete(part);
                ModelDownloadOffer.SaveChoice(ModelDownloadChoice.NeverAsk);
                Tell(ModelDeletedNotice);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Settings] 대사 모델 파일을 지우지 못했습니다. " + error.Message);
                Tell(ModelDeleteFailedNotice);
            }
            Render();
        }

        private void PressModelAction()
        {
            if (Model.Status == NpcModelStatus.Ready) AskDeleteModel();
            else StartModelDownload();
        }

        private static string ModelPath() =>
            string.IsNullOrEmpty(ModelPathOverride) ? NpcDeviceSlm.ModelFilePath() : ModelPathOverride;

        private static NpcDeviceSlmVerdict ReadVerdict()
        {
            if (VerdictOverride != null) return VerdictOverride();
            bool enabled = SharedRecords.Current && SharedRecords.Current.DeviceSlmSwitch;
            return NpcDeviceSlm.Decide(NpcDeviceSlm.Read(enabled));
        }

        private static ModelDownloadSituation ReadSituation()
        {
            string path = ModelPath();
            NetworkReachability reach = Application.internetReachability;
            return new ModelDownloadSituation
            {
                Verdict = ReadVerdict(),
                // 설정창에서 받기를 누른 것은 받기로 고른 것과 같다.
                Choice = ModelDownloadChoice.Accepted,
                FreeBytes = DeviceStorage.FreeBytes(Path.GetDirectoryName(path)),
                PartBytes = ModelDownloadJob.PartBytesOf(path),
                Online = reach != NetworkReachability.NotReachable,
                MobileData = reach == NetworkReachability.ReachableViaCarrierDataNetwork,
                WifiOnly = GameSettings.Current.ModelWifiOnly
            };
        }

        private void OnProfileChanged(ProfileData data) => Refresh();

        private void Refresh()
        {
            if (!IsOpen) return;
            // 묻는 사이 로그아웃·탈퇴할 수 없게 됐으면(토큰이 사라짐) 물음을 거둔다.
            if ((Dialog == SettingsDialog.SignOut || Dialog == SettingsDialog.Withdraw) && !CurrentAccount().CanSignOut)
                CloseDialog();
            Render();
        }

        private AccountPanelData CurrentAccount()
        {
            string nickname = _bar.source ? _bar.source.Current.nickname : _bar.nickname ? _bar.nickname.text : null;
            JamkkaebiApiClient api = ServerSession.Api;
            return AccountPanelData.Create(nickname, ServerSession.Account, api != null && api.Authenticated);
        }

        private void Render()
        {
            if (!_root) return;
            Shown = CurrentAccount();
            ModelDownloader downloader = ModelDownloader.Current;
            Model = SettingsModelRow.Create(ReadVerdict(), downloader ? downloader.Job : null, GameSettings.Current.AiDialogue);
            GameSettings settings = GameSettings.Current;

            bool general = Tab == SettingsTab.General;
            _general.gameObject.SetActive(general);
            _credits.gameObject.SetActive(!general);
            PaintTab(_generalTab, _generalTabLabel, general);
            PaintTab(_creditsTab, _creditsTabLabel, !general);

            foreach ((Image track, RectTransform knob, Func<bool> value) in _switches)
            {
                bool on = value();
                track.color = on ? CommonPopup.ConfirmInk : SwitchOff;
                float x = on ? SwitchWidth - KnobSize - (SwitchHeight - KnobSize) / 2 : (SwitchHeight - KnobSize) / 2;
                knob.anchoredPosition = new Vector2(x, -(SwitchHeight - KnobSize) / 2);
            }
            foreach ((Slider slider, Image fill, Func<float> volume, Func<bool> on) in _sliders)
            {
                slider.SetValueWithoutNotify(volume());
                // 꺼진 소리는 음량을 그대로 두되 채움을 흐리게 칠해 소리가 나지 않음을 보인다.
                fill.color = on() ? CommonPopup.ConfirmInk : SliderMuted;
            }

            _modelLine.text = Model.Line;
            _modelAction.gameObject.SetActive(Model.Action != null);
            _modelActionLabel.text = Model.Action ?? string.Empty;

            _uid.text = Shown.FriendCode;
            _copy.SetActive(Shown.CanCopy);
            _accountButtons.SetActive(Shown.CanSignOut);
            _signedOutHint.SetActive(!Shown.CanSignOut);
        }

        /// <summary>알림을 남기고 판 아래 토스트로 띄운다.</summary>
        private void Tell(string notice)
        {
            Notice = notice;
            _toast?.Show(notice);
        }

        /// <summary>검증용. 떠 있는 토스트의 글자. 없으면 null.</summary>
        internal string ToastTextForTests => _toast?.ShownText;

        private static void PaintTab(Image tab, TMP_Text label, bool selected)
        {
            tab.color = selected ? CommonPopup.HintInk : TabOff;
            label.color = selected ? Color.white : CommonPopup.HintInk;
        }

        /// <summary>
        /// 공용 팝업의 문장형 확인 창을 띄운다. message는 본문, hint는 그 아래 작은 안내다(<see cref="CommonPopup.AddMessage"/>).
        /// confirm이 null이면 버튼 없이 문장만 둔다(로그아웃하는 중). cancellable이면 '취소'가 X를 대신한다.
        /// </summary>
        private void OpenDialog(SettingsDialog dialog, string title, string message, string hint, string confirm, bool cancellable,
            Action confirmed)
        {
            CommonPopupArt popupArt = _art ? _art.Popup : null;
            Dialog = dialog;
            Notice = string.Empty;
            _toast?.Hide();
            // 로그아웃하는 동안에는 닫을 수 없다. 닫기와 바깥 누르기가 아무 일도 하지 않는다.
            _dialogPopup = CommonPopup.Open((RectTransform)_root.transform, popupArt, "Dialog", title, CommonPopup.MessageHeight,
                CancelDialog,
                closeOnDim: dialog != SettingsDialog.SigningOut);
            // X는 닫을 다른 버튼이 없을 때만 둔다. '취소'가 있으면 같은 일이라 두지 않고, 로그아웃하는 중에는 닫을 수 없다.
            _dialogPopup.CloseButton.gameObject.SetActive(confirm != null && !cancellable);
            RectTransform panel = _dialogPopup.Panel;
            TMP_Text body = CommonPopup.AddMessage(panel, popupArt, message, hint);
            float buttonTop = CommonPopup.ButtonTopBelow(body);
            if (confirm == null)
            {
                // 버튼이 없으면 버튼 자리를 빼고 문장 아래에 같은 여백만 둔다.
                _dialogPopup.SetHeight(buttonTop + CommonPopup.MessageBottomMargin);
                return;
            }
            _dialogPopup.SetHeight(CommonPopup.HeightForButtonTop(buttonTop));
            // 그만두는 버튼이 왼쪽, 하겠다는 버튼이 오른쪽이다(공용 팝업의 다른 확인 창과 같은 순서).
            float left = CommonPopup.ButtonRowLeft(cancellable ? 2 : 1);
            if (cancellable)
            {
                ButtonSound.Attach(CommonPopup.AddButton(panel, popupArt, "Cancel", "취소", CommonPopup.HintInk, left, buttonTop,
                    CancelDialog), SoundEffect.UiBack);
                left += CommonPopup.ButtonWidth + CommonPopup.ButtonGap;
            }
            Button confirmButton = CommonPopup.AddButton(panel, popupArt, "Confirm", confirm, CommonPopup.ConfirmInk, left,
                buttonTop, confirmed);
            // 탈퇴 API가 없어 누를 수 없다. 닫기(X)와 바깥 누르기로 닫는다.
            if (dialog == SettingsDialog.Withdraw) CommonPopup.SetButtonEnabled(confirmButton, false);
        }

        private void CloseDialog()
        {
            Dialog = SettingsDialog.None;
            if (_dialogPopup != null && _dialogPopup.Root)
            {
                // 파괴는 프레임 끝에 일어난다. 그때까지 같은 이름의 새 팝업과 섞이지 않게 한다.
                _dialogPopup.Root.name = "Removed Dialog";
                _dialogPopup.Destroy();
            }
            _dialogPopup = null;
        }

        /// <summary>창을 프로필 바가 있는 캔버스의 맨 위에 짓는다. 캔버스를 찾지 못하면 짓지 않는다.</summary>
        private bool Build()
        {
            Canvas canvas = _bar.GetComponentInParent<Canvas>(true);
            if (!canvas)
            {
                Debug.LogError("설정창을 지을 캔버스를 찾지 못했습니다. 프로필 바가 캔버스 아래에 있는지 확인합니다.", this);
                return false;
            }
            CommonPopupArt popupArt = _art ? _art.Popup : null;
            TMP_FontAsset titleFont = popupArt ? popupArt.TitleFont : null;
            TMP_FontAsset bodyFont = popupArt ? popupArt.BodyFont : null;

            RectTransform root = UIFactory.Rect("Settings Panel", canvas.rootCanvas.transform, Vector2.zero, Vector2.one);
            _root = root.gameObject;
            _root.SetActive(false);
            // 바탕: 화면 전체를 덮어 아래의 누르기를 막는다. 바탕을 누르면 닫힌다.
            Image shade = UIFactory.Image("Shade", root, Shade, Vector2.zero, Vector2.one);
            Button dismiss = DesignUI.Button(shade, Close);
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(dismiss, SoundEffect.PopupClose);

            // 시안(1080×2400) 크기의 층을 가운데에 두고 그 안에 판을 놓는다. 판은 바탕의 형제라 판을 누른 것이 바탕의 닫기로 올라가지 않는다.
            RectTransform design = UIFactory.Rect("Design", root, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            design.sizeDelta = new Vector2(DesignUI.Width, DesignUI.Height);
            Sprite panelSprite = _art ? _art.Panel : null;
            Image panel = DesignUI.Fill("Panel", design, panelSprite, PanelFallback, (DesignUI.Width - PanelWidth) / 2,
                PanelTop, PanelWidth, PanelHeight);
            if (panelSprite) panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;
            _panel = panel.rectTransform;
            // 창을 켤 때마다 판이 미니게임 팝업과 같은 팝 연출로 나타난다.
            PopIn.Attach(_panel);


            float tabsLeft = (PanelWidth - (TabWidth * 2 + TabGap)) / 2;
            _generalTab = TabButton("Tab General", "설정", bodyFont, tabsLeft, () => ShowTab(SettingsTab.General),
                out _generalTabLabel);
            _creditsTab = TabButton("Tab Credits", "크레딧", bodyFont, tabsLeft + TabWidth + TabGap,
                () => ShowTab(SettingsTab.Credits), out _creditsTabLabel);

            float bodyHeight = PanelHeight - BodyTop - BodyBottom;
            _general = Scroll("General", bodyHeight, out RectTransform general);
            BuildGeneral(general, popupArt, titleFont, bodyFont);
            _credits = Scroll("Credits", bodyHeight, out RectTransform credits);
            BuildCredits(credits, bodyFont);

            BuildClose(popupArt);

            // 알림은 판에 쓰지 않고 판 아래 가운데에 토스트로 띄운다.
            _toast = new PanelToast(design, bodyFont);
            _toast.Rect.anchoredPosition = new Vector2(0, DesignUI.Height / 2 - (PanelTop + PanelHeight + ToastGap));
            return true;
        }

        /// <summary>
        /// 닫기 버튼: 흰 원 위에 공용 팝업의 X를 판 글자색(회색)으로 칠한다. 판 밖으로 튀어나오므로 판의 다른 것보다 뒤에 지어 맨 위에 그린다.
        /// </summary>
        private void BuildClose(CommonPopupArt popupArt)
        {
            Image circle = DesignUI.Fill("Close", _panel, WorkbenchUI.PillSprite, Color.white, CloseCenterX - CloseSize / 2,
                CloseCenterY - CloseSize / 2, CloseSize, CloseSize);
            circle.type = Image.Type.Sliced;
            circle.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (CloseSize / 2);
            circle.color = Color.white;
            Sprite xSprite = popupArt ? popupArt.Close : null;
            Image x = DesignUI.Fill("X", circle.rectTransform, xSprite, CommonPopup.HintInk, (CloseSize - CloseIcon) / 2,
                (CloseSize - CloseIcon) / 2, CloseIcon, CloseIcon);
            x.color = CommonPopup.HintInk;
            x.raycastTarget = false;
            if (!xSprite)
            {
                // 그림 묶음이 없으면(테스트) 글자 X로 대신한다.
                x.color = Color.clear;
                DesignUI.Text("Label", circle.rectTransform, null, "X", 44, CommonPopup.HintInk, CloseSize / 2, CloseSize * .68f,
                    CloseSize).raycastTarget = false;
            }
            Button close = DesignUI.Button(circle, Close);
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            ButtonSound.Attach(close, SoundEffect.PopupClose);
        }

        private Image TabButton(string name, string caption, TMP_FontAsset font, float left, Action click, out TMP_Text label)
        {
            Image tab = DesignUI.Fill(name, _panel, WorkbenchUI.PillSprite, TabOff, left, TabTop, TabWidth, TabHeight);
            tab.type = Image.Type.Sliced;
            // 알약 그림의 모서리를 줄여 모서리가 둥근 직사각형으로 쓴다.
            tab.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / TabRadius;
            Button button = DesignUI.Button(tab, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            label = DesignUI.Text("Caption", tab.rectTransform, font, caption, TabTextSize, CommonPopup.HintInk, TabWidth / 2,
                TabHeight / 2 + TabTextSize * .36f, TabWidth);
            label.fontWeight = FontWeight.SemiBold;
            return tab;
        }

        /// <summary>판 안의 세로로 넘기는 칸. 내용은 content에 시안 좌표로 놓고, 다 놓은 뒤 content의 높이를 정한다.</summary>
        private ScrollRect Scroll(string name, float height, out RectTransform content)
        {
            // 빈 곳을 끌어도 넘어가도록 투명한 바탕이 누르기를 받는다.
            Image viewport = DesignUI.Fill(name, _panel, null, Color.clear, BodyLeft, BodyTop, BodyWidth, height);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = DesignUI.Rect("Content", viewport.rectTransform, 0, 0, BodyWidth, height);
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60;
            return scroll;
        }

        private void BuildGeneral(RectTransform content, CommonPopupArt popupArt, TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            GameSettings settings = GameSettings.Current;
            float y = 0;

            y = Section(content, "Sound", "사운드", bodyFont, y, true);
            y = SoundRow(content, "Master", "전체", bodyFont, y, () => settings.MasterVolume, settings.SetMasterVolume,
                () => settings.Master, settings.SetMaster);
            y = SoundRow(content, "Music", "배경음", bodyFont, y, () => settings.MusicVolume, settings.SetMusicVolume,
                () => settings.Music, settings.SetMusic);
            y = SoundRow(content, "Effects", "효과음", bodyFont, y, () => settings.EffectsVolume, settings.SetEffectsVolume,
                () => settings.Effects, settings.SetEffects);

            y = Section(content, "Game", "게임", bodyFont, y, false);
            y = SwitchRow(content, "Vibration", "진동", null, bodyFont, y, () => settings.Vibration, settings.SetVibration);
            y = SwitchRow(content, "Power Save", "절전 모드", "30fps 제한", bodyFont, y,
                () => settings.PowerSave, settings.SetPowerSave);

            y = Section(content, "Ai", "AI 도깨비", bodyFont, y, false);
            y = SwitchRow(content, "Ai Dialogue", "AI 대화", "끄면 기본 대사만 나와요.\n게임을 한 번 껐다 켜야 적용돼요.", bodyFont, y,
                () => settings.AiDialogue, settings.SetAiDialogue);
            y = SwitchRow(content, "Wifi Only", "Wi-Fi에서만 받기", "추가 파일을 Wi-Fi 환경에서만 다운로드해요.", bodyFont, y,
                () => settings.ModelWifiOnly, settings.SetModelWifiOnly);
            y = ModelRow(content, popupArt, bodyFont, y);

            y = Section(content, "Account", "계정", bodyFont, y, false);
            y = UidRow(content, popupArt, bodyFont, y);
            y = AccountButtons(content, popupArt, bodyFont, y);

            y = Section(content, "Info", "정보", bodyFont, y, false);
            RectTransform version = DesignUI.Rect("Version", content, 0, y, BodyWidth, RowHeight);
            Label("Label", version, bodyFont, "버전", LabelSize, CommonPopup.TextInk, RowInset, RowHeight / 2 + LabelSize * .36f,
                300, TextAlignmentOptions.BaselineLeft);
            Label("Value", version, bodyFont, Application.version, LabelSize, CommonPopup.HintInk, BodyWidth - RowInset - 400,
                RowHeight / 2 + LabelSize * .36f, 400, TextAlignmentOptions.BaselineRight);
            y += RowHeight;

            // 개발 빌드에서만 보이는 구역. 출시 빌드에는 구역 자체가 없다.
            if (DevMode.Available)
            {
                y = Section(content, DevSectionName, "개발", bodyFont, y, false);
                y = SwitchRow(content, "Debug Overlay", "디버그 표시", "로딩과 대사의 기록을 화면에 띄워요.\n꺼도 기록 파일은 계속 남아요.",
                    bodyFont, y, () => settings.DebugOverlay, settings.SetDebugOverlay);
                y = ResetLinesRow(content, popupArt, bodyFont, y);
                y = LogFileRow(content, bodyFont, y);
            }

            content.sizeDelta = new Vector2(BodyWidth, y + RowInset);
        }

        /// <summary>개발 구역의 오브젝트 이름(테스트가 찾는다).</summary>
        public const string DevSectionName = "Dev";

        /// <summary>미리 만든 대사를 비우기로 해 두었을 때의 안내 글.</summary>
        public const string ResetPendingLine = "다음에 앱을 켤 때 비워요.";

        /// <summary>미리 만든 대사를 비우기 전의 안내 글.</summary>
        public const string ResetIdleLine = "모델은 두고 미리 만든 대사만 지워요.";

        private TMP_Text _resetLine;

        /// <summary>검증용. 미리 만든 대사가 있는 폴더를 바꾼다. 비우면 기기의 저장 폴더다.</summary>
        internal static string LinesDirectoryOverride { get; set; }

        private static string LinesDirectory() =>
            string.IsNullOrEmpty(LinesDirectoryOverride) ? Application.persistentDataPath : LinesDirectoryOverride;

        private float ResetLinesRow(RectTransform content, CommonPopupArt popupArt, TMP_FontAsset font, float y)
        {
            RectTransform row = DesignUI.Rect("Reset Lines", content, 0, y, BodyWidth, RowWithHintHeight);
            Label("Label", row, font, "미리 만든 대사", LabelSize, CommonPopup.TextInk, RowInset, 62, 520,
                TextAlignmentOptions.BaselineLeft);
            float buttonWidth = CommonPopup.ButtonWidth * SmallButtonScale;
            _resetLine = Label("Line", row, font, PrefetchedLinesReset.Pending(LinesDirectory()) ? ResetPendingLine : ResetIdleLine,
                HintSize, CommonPopup.HintInk, RowInset, 112, BodyWidth - RowInset * 3 - buttonWidth,
                TextAlignmentOptions.BaselineLeft);
            SmallButton(row, popupArt, "Action", "비우기", CommonPopup.HintInk, BodyWidth - RowInset - buttonWidth,
                (RowWithHintHeight - CommonPopup.ButtonHeight * SmallButtonScale) / 2, PressResetLines);
            return y + RowWithHintHeight;
        }

        /// <summary>미리 만든 대사를 다음 실행 때 비우게 한다. 화면의 버튼이 부르고, 테스트도 이것으로 누른다.</summary>
        public void PressResetLines()
        {
            bool requested = PrefetchedLinesReset.Request(LinesDirectory());
            if (_resetLine) _resetLine.text = requested ? ResetPendingLine : "표시를 남기지 못했어요.";
        }

        private float LogFileRow(RectTransform content, TMP_FontAsset font, float y)
        {
            RectTransform row = DesignUI.Rect("Log File", content, 0, y, BodyWidth, RowWithHintHeight);
            Label("Label", row, font, "기록 파일", LabelSize, CommonPopup.TextInk, RowInset, 62, 520,
                TextAlignmentOptions.BaselineLeft);
            // 폴더는 길어 줄에 들어가지 않는다. 이름만 보이고, 폴더는 앱의 저장 폴더(persistentDataPath)다.
            string path = DevLog.FilePath;
            TMP_Text line = Label("Line", row, font, path != null ? Path.GetFileName(path) : "파일에 남기지 않는 중", HintSize,
                CommonPopup.HintInk, RowInset, 112, BodyWidth - RowInset * 2, TextAlignmentOptions.BaselineLeft);
            line.richText = false;
            return y + RowWithHintHeight;
        }

        private float Section(RectTransform content, string id, string title, TMP_FontAsset font, float y, bool first)
        {
            if (!first) y += SectionGap;
            RectTransform section = DesignUI.Rect(id, content, 0, y, BodyWidth, SectionHeight);
            TMP_Text label = Label("Title", section, font, title, SectionSize, CommonPopup.HintInk, RowInset, 52, 600,
                TextAlignmentOptions.BaselineLeft);
            label.fontWeight = FontWeight.Bold;
            DesignUI.Fill("Line", section, null, Line, RowInset, SectionHeight - 10, BodyWidth - RowInset * 2, 3);
            return y + SectionHeight;
        }

        private float SwitchRow(RectTransform content, string id, string caption, string hint, TMP_FontAsset font, float y,
            Func<bool> value, Action<bool> set)
        {
            // 설명은 줄마다 따로 놓는다(한 줄 글은 넘치면 말줄임이 되므로). 둘째 줄부터 그만큼 줄이 길어진다.
            string[] hintLines = hint?.Split('\n');
            float height = hint == null ? RowHeight : RowWithHintHeight + (hintLines.Length - 1) * HintLineStep;
            RectTransform row = DesignUI.Rect(id, content, 0, y, BodyWidth, height);
            float labelBaseline = hint == null ? height / 2 + LabelSize * .36f : 62;
            Label("Label", row, font, caption, LabelSize, CommonPopup.TextInk, RowInset, labelBaseline, 520,
                TextAlignmentOptions.BaselineLeft);
            for (int i = 0; hintLines != null && i < hintLines.Length; i++)
                Label(i == 0 ? "Hint" : $"Hint {i + 1}", row, font, hintLines[i], HintSize, CommonPopup.HintInk, RowInset,
                    112 + i * HintLineStep, BodyWidth - RowInset * 3 - SwitchWidth, TextAlignmentOptions.BaselineLeft);

            AddSwitch(row, hint == null ? (height - SwitchHeight) / 2 : 30, value, set);
            return y + height;
        }

        /// <summary>줄 오른쪽 끝에 켜기/끄기 스위치를 놓는다. 색과 손잡이 자리는 <see cref="Refresh"/>가 값에 맞춘다.</summary>
        private void AddSwitch(RectTransform row, float top, Func<bool> value, Action<bool> set)
        {
            Image track = DesignUI.Fill("Switch", row, WorkbenchUI.PillSprite, SwitchOff, BodyWidth - RowInset - SwitchWidth,
                top, SwitchWidth, SwitchHeight);
            track.type = Image.Type.Sliced;
            Button button = DesignUI.Button(track, () => set(!value()));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Image knob = DesignUI.Fill("Knob", track.rectTransform, WorkbenchUI.PillSprite, Color.white, 0, 0, KnobSize, KnobSize);
            knob.type = Image.Type.Sliced;
            knob.color = Color.white;
            _switches.Add((track, knob.rectTransform, value));
        }

        /// <summary>소리 한 줄: 이름, 음량 슬라이더, 오른쪽 끝의 켜기/끄기 스위치.</summary>
        private float SoundRow(RectTransform content, string id, string caption, TMP_FontAsset font, float y,
            Func<float> volume, Action<float> setVolume, Func<bool> on, Action<bool> setOn)
        {
            RectTransform row = DesignUI.Rect(id, content, 0, y, BodyWidth, RowHeight);
            float baseline = RowHeight / 2 + LabelSize * .36f;
            Label("Label", row, font, caption, LabelSize, CommonPopup.TextInk, RowInset, baseline, SliderLeft - RowInset,
                TextAlignmentOptions.BaselineLeft);

            float width = BodyWidth - RowInset - SwitchWidth - SliderSwitchGap - SliderLeft;
            RectTransform area = DesignUI.Rect("Slider", row, SliderLeft, (RowHeight - SliderHeight) / 2, width, SliderHeight);
            // 바탕 줄: 누르기를 받아 바탕을 눌러도 손잡이가 그 자리로 온다.
            Image track = DesignUI.Fill("Track", area, WorkbenchUI.PillSprite, SwitchOff, 0, (SliderHeight - SliderTrack) / 2,
                width, SliderTrack);
            track.type = Image.Type.Sliced;
            // 모서리 반지름을 줄 높이의 반으로 맞춰야 양 끝이 반원이 된다. 그대로 두면 가로 반지름만 커서 끝이 뾰족해진다.
            track.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (SliderTrack / 2);
            track.color = SwitchOff;
            track.raycastTarget = true;
            RectTransform fillArea = DesignUI.Rect("Fill Area", area, 0, (SliderHeight - SliderTrack) / 2, width, SliderTrack);
            Image fill = UIFactory.Image("Fill", fillArea, CommonPopup.ConfirmInk, Vector2.zero, Vector2.one);
            fill.sprite = WorkbenchUI.PillSprite;
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = track.pixelsPerUnitMultiplier;
            // 손잡이는 양 끝에서 반지름만큼 안쪽까지만 움직여 줄 밖으로 나가지 않는다.
            RectTransform handleArea = DesignUI.Rect("Handle Area", area, KnobSize / 2, 0, width - KnobSize, SliderHeight);
            Image handle = UIFactory.Image("Handle", handleArea, Color.white, Vector2.zero, Vector2.one);
            handle.sprite = WorkbenchUI.PillSprite;
            handle.type = Image.Type.Sliced;
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(KnobSize, 0);
            handle.rectTransform.offsetMin = new Vector2(handle.rectTransform.offsetMin.x, (SliderHeight - KnobSize) / 2);
            handle.rectTransform.offsetMax = new Vector2(handle.rectTransform.offsetMax.x, -(SliderHeight - KnobSize) / 2);
            Outline edge = handle.gameObject.AddComponent<Outline>();
            edge.effectColor = SwitchOff;
            edge.effectDistance = new Vector2(2, -2);

            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.SetValueWithoutNotify(volume());
            slider.onValueChanged.AddListener(value => setVolume(value));
            _sliders.Add((slider, fill, volume, on));

            AddSwitch(row, (RowHeight - SwitchHeight) / 2, on, setOn);
            return y + RowHeight;
        }

        private float ModelRow(RectTransform content, CommonPopupArt popupArt, TMP_FontAsset font, float y)
        {
            RectTransform row = DesignUI.Rect("Model", content, 0, y, BodyWidth, RowWithHintHeight);
            Label("Label", row, font, "추가 파일", LabelSize, CommonPopup.TextInk, RowInset, 62, 400,
                TextAlignmentOptions.BaselineLeft);
            float buttonWidth = CommonPopup.ButtonWidth * SmallButtonScale;
            _modelLine = Label("Line", row, font, string.Empty, HintSize, CommonPopup.HintInk, RowInset, 112,
                BodyWidth - RowInset * 3 - buttonWidth, TextAlignmentOptions.BaselineLeft);
            _modelAction = SmallButton(row, popupArt, "Action", string.Empty, CommonPopup.ConfirmInk,
                BodyWidth - RowInset - buttonWidth, (RowWithHintHeight - CommonPopup.ButtonHeight * SmallButtonScale) / 2,
                PressModelAction);
            _modelActionLabel = _modelAction.GetComponentInChildren<TMP_Text>(true);
            return y + RowWithHintHeight;
        }

        private float UidRow(RectTransform content, CommonPopupArt popupArt, TMP_FontAsset font, float y)
        {
            RectTransform row = DesignUI.Rect("Uid", content, 0, y, BodyWidth, RowHeight);
            float baseline = RowHeight / 2 + LabelSize * .36f;
            Label("Label", row, font, "UID", LabelSize, CommonPopup.TextInk, RowInset, baseline, 140,
                TextAlignmentOptions.BaselineLeft);
            float buttonWidth = CommonPopup.ButtonWidth * SmallButtonScale;
            _uid = Label("Value", row, font, string.Empty, 40, CommonPopup.TextInk, 170, baseline,
                BodyWidth - 170 - RowInset * 2 - buttonWidth, TextAlignmentOptions.BaselineLeft);
            // 서버가 준 값이다. 꺾쇠가 들어 있어도 서식으로 해석하지 않는다.
            _uid.richText = false;
            _copy = SmallButton(row, popupArt, "Copy", "복사", CommonPopup.HintInk, BodyWidth - RowInset - buttonWidth,
                (RowHeight - CommonPopup.ButtonHeight * SmallButtonScale) / 2, CopyUid).gameObject;
            return y + RowHeight;
        }

        private float AccountButtons(RectTransform content, CommonPopupArt popupArt, TMP_FontAsset font, float y)
        {
            // 다른 줄의 버튼(비우기·복사)과 같은 작은 버튼 크기로, 두 개를 가운데에 나란히 둔다.
            float buttonWidth = CommonPopup.ButtonWidth * SmallButtonScale;
            float buttonHeight = CommonPopup.ButtonHeight * SmallButtonScale;
            float height = buttonHeight + 40;
            RectTransform buttons = DesignUI.Rect("Account Buttons", content, 0, y, BodyWidth, height);
            _accountButtons = buttons.gameObject;
            float left = (BodyWidth - buttonWidth * 2 - WideButtonGap) / 2;
            NoNavigation(SmallButton(buttons, popupArt, "Sign Out", "로그아웃", CommonPopup.TextInk, left, 20, AskSignOut));
            NoNavigation(SmallButton(buttons, popupArt, "Withdraw", "탈퇴", CommonPopup.HintInk,
                left + buttonWidth + WideButtonGap, 20, AskWithdraw));

            RectTransform hint = DesignUI.Rect("Signed Out", content, 0, y, BodyWidth, height);
            _signedOutHint = hint.gameObject;
            Label("Text", hint, font, SignedOutHint, HintSize + 2, CommonPopup.HintInk, RowInset, height / 2 + 12,
                BodyWidth - RowInset * 2, TextAlignmentOptions.BaselineLeft);
            return y + height;
        }

        private void BuildCredits(RectTransform content, TMP_FontAsset font)
        {
            string text = _art && !string.IsNullOrWhiteSpace(_art.Credits) ? _art.Credits : PlaceholderCredits;
            float width = BodyWidth - RowInset * 2;
            RectTransform rect = DesignUI.Rect("Text", content, RowInset, 40, width, 10);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = CreditsSize;
            label.color = CommonPopup.TextInk;
            label.alignment = TextAlignmentOptions.Top;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = 12;
            label.raycastTarget = false;
            // 글꼴이 없으면(TMP 기본 글꼴도 없는 테스트 환경) 잴 수 없으니 줄 수로 어림한다.
            float height = label.font
                ? Mathf.Ceil(label.GetPreferredValues(text, width, 0).y)
                : text.Split('\n').Length * (CreditsSize + label.lineSpacing);
            rect.sizeDelta = new Vector2(width, height);
            content.sizeDelta = new Vector2(BodyWidth, height + 120);
        }

        private static Button SmallButton(RectTransform parent, CommonPopupArt popupArt, string id, string caption, Color ink,
            float left, float top, Action click)
        {
            Button button = CommonPopup.AddButton(parent, popupArt, id, caption, ink, left, top, click);
            // 공용 버튼을 줄여 줄 안에 넣는다. 사각형의 기준점이 왼쪽 위라 (left, top)은 그대로다.
            button.transform.localScale = new Vector3(SmallButtonScale, SmallButtonScale, 1);
            return button;
        }

        private static void NoNavigation(Button button) => button.navigation = new Navigation { mode = Navigation.Mode.None };

        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size, Color color,
            float left, float baseline, float width, TextAlignmentOptions alignment)
        {
            TMP_Text label = DesignUI.Text(name, parent, font, text, size, color, left + width / 2, baseline, width);
            label.alignment = alignment;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }
    }
}
