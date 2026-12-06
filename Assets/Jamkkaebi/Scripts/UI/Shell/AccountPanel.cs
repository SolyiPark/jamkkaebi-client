using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 프로필 바의 프로필 그림을 누르면 뜨는 계정 창. 닉네임과 친구 코드, 연속 정화 성공의 최고 기록을 보이고, 친구 코드를 복사하고,
    /// 닉네임과 프로필 도깨비를 바꾼다. 로그아웃은 설정창(<see cref="SettingsPanel"/>)에 있다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>창은 공용 팝업(<see cref="CommonPopup"/>)의 틀·제목 띠·X·버튼 그림으로 짓는다(<see cref="PopupArt"/>). 문구는 초안이다.</item>
    /// <item>씬에 두지 않는다. 셸(<see cref="TabHost"/>)이 붙이고, 창은 처음 열 때 프로필 바가 있는 셸 캔버스 맨 위에 짓는다.
    /// 화면 전체를 덮는 어두운 바탕이 누르기를 받아, 창이 떠 있는 동안 탭 화면과 하단 탭은 눌리지 않는다. 바탕을 누르면 X처럼 닫힌다.</item>
    /// <item>창을 열 때 탭 화면에서 진행 중이던 누르기·끌기를 취소시키고 선택을 비운다. 창의 버튼은 방향키로 옮겨 가지 않는다.
    /// 그래서 창 뒤의 버튼이 이미 잡아 둔 손가락이나 키보드로 눌리지 않는다.</item>
    /// <item>모의 모드와 로그인하지 않은 상태에서는 닉네임·프로필 도깨비 바꾸기를 감춘다.</item>
    /// <item>닉네임과 프로필 도깨비는 서버에 한 번 보내고(<see cref="ProfileEditFlow"/>), 바뀐 값은 서버 세션의 지금 계정에서 읽는다.
    /// 실패하면 사유를 보이고 스스로 다시 보내지 않는다. 답을 기다리는 동안에는 창을 닫을 수 없다.</item>
    /// <item>고를 도깨비는 고르기를 열 때마다 <see cref="AvatarChoices"/>로 다시 읽는다. 읽지 못하면 그렇다고 알리고 모의 목록으로 바꾸지 않는다.</item>
    /// <item>친구 코드와 토큰을 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AccountPanel : MonoBehaviour
    {
        private const string CopiedNotice = "친구 코드를 복사했어요.";
        private const string NicknameSavedNotice = "이름을 바꿨어요.";
        private const string AvatarSavedNotice = "프로필 그림을 바꿨어요.";
        private const string NicknameHint = "새 이름을 적어 주세요.\n2~10자로 지을 수 있어요.";
        private const string NicknameSaving = "이름을 바꾸는 중이에요…";
        private const string AvatarHint = "프로필 그림으로 쓸 도깨비를 골라 주세요.";
        private const string AvatarNone = "아직 깨운 도깨비가 없어요.\n도깨비를 깨우면 여기서 고를 수 있어요.";
        private const string AvatarLoading = "도깨비를 불러오는 중이에요…";
        private const string AvatarLoadFailed = "도깨비 목록을 불러오지 못했어요.\n취소한 뒤 다시 열어 주세요.";
        private const string AvatarSaving = "프로필 그림을 바꾸는 중이에요…";
        private const string AvatarUnreachable = "서버에 연결하지 못했어요.\n잠시 뒤에 다시 시도해 주세요.";
        private const string AvatarRejected = "이 도깨비는 프로필 그림으로 쓸 수 없어요.";
        private const string DefaultAvatarName = "기본";
        private const string Title = "계정";
        private const int AvatarColumns = 5;

        // 틀 안의 자리(시안 px, 틀 왼쪽 위 원점, 아래로 +). 틀 너비는 CommonPopup.Width(984)다.
        // 틀 높이는 단계마다 다르다. 정보 단계는 마지막 줄(최고 연속, 없으면 친구 코드) 아래에 InfoBottom만 남긴다.
        private const float InfoBottom = 92;
        private const float EditHeight = 780;
        private const float ChooseHeight = 880;
        private const float PopupHeight = ChooseHeight;
        // 단계마다 아래 버튼은 틀 아래 끝에서 이만큼 위에 놓인다.
        private const float ButtonFromBottom = 200;
        private const float Inset = 96;
        private const float ContentWidth = CommonPopup.Width - Inset * 2;
        private const float AvatarTop = 200;
        private const float AvatarSize = 240;
        // 동그란 칸의 흰 테두리 두께. 정보 단계의 큰 칸과 고르기 목록의 작은 칸.
        private const float AvatarRing = 10;
        private const float ChoiceRing = 6;
        private const float ChoiceAvatar = 112;
        // 동그란 칸 안의 도깨비: 발 너비를 지름의 이 비율로 맞추고, 발 바닥을 지름의 이 비율 높이에 둔다(머리와 몸통 윗부분만 보이고 발 쪽은 칸 아래로 잘린다).
        private const float PortraitFeetWidth = .52f;
        private const float PortraitFeetY = 1.28f;
        // 실루엣·대체 그림을 칸 안에 넣을 때의 안쪽 여백(지름에 대한 비율).
        private const float FitPadding = .14f;
        private const float NameLeft = Inset + AvatarSize + 40;
        private const float NameWidth = CommonPopup.Width - Inset - NameLeft;
        private const float NameSize = 64;
        // 이름 글자(세종학당체 64)의 기준선부터 한글 윗선까지의 높이와, 기준선부터 버튼 위 끝까지의 간격.
        private const float NameAscent = 50;
        private const float NameButtonGap = 26;
        private const float SmallButtonScale = .62f;
        private const float SmallButtonWidth = CommonPopup.ButtonWidth * SmallButtonScale;
        private const float SmallButtonHeight = CommonPopup.ButtonHeight * SmallButtonScale;
        private const float SmallButtonGap = 20;
        private const float DividerTop = 490;
        private const float RowTop = 530;
        private const float RowHeight = 100;
        private const float ValueLeft = Inset + 230;
        private const float LabelSize = 40;
        // 토스트: 틀 아래에 띄우는 검은 캡슐(촬영 모드 토스트와 같은 모양).
        private const float ToastGap = 40;
        private const float ToastHeight = 96;
        private const float ToastTextSize = 40;
        private const float ToastPadding = 56;
        private const float ToastSeconds = 2.5f;
        private const float ToastFade = .3f;
        private const float ButtonGap = 40;
        private const float MessageTop = 200;
        private const float InputWidth = 760;
        private const float InputHeight = 120;
        private const float InputTop = 400;
        private const float InputRadius = 24;
        private const float GridTop = 280;
        private const float GridHeight = 370;
        private const float CellGap = 18;
        private const float CellHeight = 176;
        private const float CellRadius = 20;

        private static readonly Color Line = new Color32(220, 216, 216, 255);
        private static readonly Color AvatarBack = new Color32(227, 225, 225, 255);
        // 공용 팝업 바탕의 밝은 회색 #f4f3f3. 기본 그림의 바탕이다.
        private static readonly Color PopupBack = new Color32(244, 243, 243, 255);
        // 기본 도깨비 실루엣은 흰 그림이라 밝은 바탕에서 보이도록 회색(#bcbcbc, 입력칸 안내 글자색)으로 칠한다.
        private static readonly Color SilhouetteInk = new Color32(188, 188, 188, 255);
        private static readonly Color PlaceholderInk = new Color32(188, 188, 188, 255); // #bcbcbc(작업대 이름 바꾸기와 같은 색)
        private static readonly Color InputEdge = new Color32(112, 105, 105, 110);
        // 고를 그림 칸: 지금 쓰는 그림은 '하겠다는' 초록을 옅게 깔고, 나머지는 흰 칸이다.
        private static readonly Color Cell = Color.white;
        private static readonly Color CurrentCell = new Color32(206, 232, 225, 255);
        private static readonly Color ToastBack = new Color(0, 0, 0, .8f);

        /// <summary>검증용. 기기의 클립보드에 넣는 대신 이것을 부른다.</summary>
        internal static Action<string> CopyOverride { get; set; }

        private ProfileBar _bar;
        private Func<bool> _blocked;
        private Action _opening;
        // 토큰이 바뀌는 것을 듣고 있는 클라이언트. 세션의 클라이언트가 바뀌면 다시 잇는다.
        private JamkkaebiApiClient _watched;
        private CommonPopup _popup;
        private GameObject _root;
        private GameObject _info;
        private Image _avatarBackdrop;
        private Image _avatarArt;
        private TMP_Text _nickname;
        private TMP_Text _friendCode;
        private GameObject _bestStreakRow;
        private TMP_Text _bestStreak;
        private RectTransform _toast;
        private CanvasGroup _toastGroup;
        private TMP_Text _toastText;
        private float _toastLeft;
        private GameObject _copy;
        private GameObject _rename;
        private GameObject _changeAvatar;
        private GameObject _edit;
        private TMP_InputField _nicknameInput;
        private TMP_Text _editMessage;
        private GameObject _avatars;
        private RectTransform _avatarGrid;
        private TMP_Text _avatarMessage;
        private Button _save;
        private Button _back;
        private readonly ProfileEditFlow _flow = new ProfileEditFlow();
        private readonly List<AvatarChoice> _choices = new List<AvatarChoice>();
        private readonly List<Button> _choiceButtons = new List<Button>();
        // 고를 도깨비를 읽는 조회의 세대. 고르기를 다시 열거나 떠나면 앞 조회의 늦은 응답을 버린다.
        private int _choiceGeneration;
        private bool _choicesLoading;
        private bool _choicesFailed;

        /// <summary>
        /// 프로필 그림으로 고를 도깨비를 읽는 길. 셸이 넣는다. 없거나 null을 돌려주면 프로필 그림 바꾸기를 감춘다.
        /// 받은 목록에 기본 그림은 넣지 않는다(창이 맨 앞에 더한다).
        /// </summary>
        public Func<Action<IReadOnlyList<AvatarChoice>>, Action<string>, IEnumerator> AvatarChoices { get; set; }

        /// <summary>닉네임·프로필 도깨비를 바꾸는 요청의 진행과 실패 사유.</summary>
        public ProfileEditFlow Edit => _flow;

        /// <summary>닉네임이나 프로필 도깨비를 바꾸는 요청의 답을 기다리는 중인지. 그동안에는 창을 닫을 수 없다.</summary>
        public bool Saving => _flow.Busy;

        /// <summary>지금 고를 수 있는 프로필 그림. 맨 앞은 기본 그림이다. 고르기를 열고 목록을 받은 뒤에만 채워진다.</summary>
        public IReadOnlyList<AvatarChoice> ShownChoices => _choices;

        /// <summary>창을 그릴 공용 팝업 그림과 글꼴. 셸이 처음 열기 전에 넣는다. 없으면 단색 상자와 TMP 기본 글꼴로 그린다(테스트).</summary>
        public CommonPopupArt PopupArt { get; set; }

        /// <summary>
        /// 도깨비 번호로 동그란 그림 재료(portrait와 봉인 매개체의 깨어난 배경)를 찾는 길. 셸이 넣는다.
        /// 없거나 그림이 없으면 고르기 목록이 준 그림(<see cref="AvatarChoice.Art"/>)을 칸에 맞춰 넣는다.
        /// </summary>
        public Func<int?, AvatarLook> AvatarLooks { get; set; }

        /// <summary>기본 그림(기본 도깨비 실루엣). 셸이 넣는다. 바탕은 팝업 바탕의 밝은 회색이다.</summary>
        public Sprite DefaultAvatar { get; set; }

        /// <summary>닉네임 입력칸의 글. 검증에서 입력을 흉내 내는 데도 쓴다. 창을 짓기 전에는 null.</summary>
        public string NicknameText
        {
            get => _nicknameInput ? _nicknameInput.text : null;
            set { if (_nicknameInput) _nicknameInput.text = value; }
        }

        /// <summary>창이 떠 있는지.</summary>
        public bool IsOpen => _root && _root.activeSelf;

        /// <summary>지금 보이는 단계.</summary>
        public AccountPanelStep Step { get; private set; }

        /// <summary>지금 그린 값. 창을 열 때와 계정·프로필이 바뀔 때 다시 만든다.</summary>
        public AccountPanelData Shown { get; private set; }

        /// <summary>닉네임·친구 코드 아래에 보이는 알림(복사했음). 없으면 빈 글자.</summary>
        public string Notice { get; private set; } = string.Empty;

        /// <summary>창을 열 프로필 바를 잇는다. 한 번만 부른다.</summary>
        /// <param name="bar">누르면 창을 여는 프로필 바.</param>
        /// <param name="blocked">
        /// 지금 창을 열면 안 되는지. 셸이 탭을 바꾸는 중이거나 탭 이동을 잠근 화면(정화 중·결과·재전송)이거나
        /// 콘텐츠가 상태를 바꾸는 요청(정화 시작 등)의 응답을 기다리는 중이면 true를 준다.
        /// 그런 화면에서 로그아웃으로 씬을 다시 부르면 하던 일이 끊긴다. null이면 늘 열 수 있다.
        /// </param>
        /// <param name="opening">
        /// 창을 열기 직전에 부른다. 셸이 탭 화면에서 진행 중인 누르기·끌기를 취소하는 데 쓴다.
        /// 취소하지 않으면 먼저 누르고 있던 손가락의 끌기와 떼기가 창 뒤의 콘텐츠로 계속 간다.
        /// </param>
        /// <exception cref="ArgumentNullException">bar가 null인 경우.</exception>
        /// <exception cref="InvalidOperationException">이미 이은 경우.</exception>
        public void Initialize(ProfileBar bar, Func<bool> blocked = null, Action opening = null)
        {
            if (!bar) throw new ArgumentNullException(nameof(bar));
            if (_bar) throw new InvalidOperationException("계정 창은 프로필 바 하나에만 잇습니다.");
            _bar = bar;
            _blocked = blocked;
            _opening = opening;
            if (isActiveAndEnabled) Subscribe();
        }

        private void Awake() => _flow.Changed += OnEditChanged;

        private void OnEnable()
        {
            if (_bar) Subscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void OnEditChanged()
        {
            if (IsOpen) Render();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_root) Destroy(_root);
        }

        private void Subscribe()
        {
            Unsubscribe();
            _bar.ProfileClicked += Open;
            if (_bar.source) _bar.source.Changed += OnProfileChanged;
            ServerSession.AccountChanged += Refresh;
            // 계정을 읽을 수 없는 토큰이면 토큰이 지워져도 계정은 그대로(null)라 계정 알림이 오지 않는다. 토큰 알림도 듣는다.
            _watched = ServerSession.Api;
            if (_watched != null) _watched.TokensChanged += Refresh;
        }

        private void Unsubscribe()
        {
            ServerSession.AccountChanged -= Refresh;
            if (_watched != null) _watched.TokensChanged -= Refresh;
            _watched = null;
            if (!_bar) return;
            _bar.ProfileClicked -= Open;
            if (_bar.source) _bar.source.Changed -= OnProfileChanged;
        }

        private void Update()
        {
            // 프로필 바가 없는 화면으로 바뀌면(탭 전환, 화면 전체를 쓰는 콘텐츠) 창도 닫는다.
            // 바꾸는 요청의 답을 기다리는 중이면 끝까지 둔다(Close가 막는다).
            if (IsOpen && _bar && !_bar.isActiveAndEnabled) Close();
            TickToast(Time.unscaledDeltaTime);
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
            Notice = string.Empty;
            HideToast();
            _flow.ClearFailures();
            Show(AccountPanelStep.Info);
        }

        /// <summary>창을 닫는다. 바꾸는 요청의 답을 기다리는 중에는 닫지 않는다.</summary>
        public void Close()
        {
            if (!IsOpen || Saving) return;
            // 고를 도깨비를 읽는 중이었으면 그 늦은 응답을 버린다.
            _choiceGeneration++;
            _choicesLoading = false;
            _root.SetActive(false);
        }

        /// <summary>새 닉네임을 받는 단계로 간다. 입력칸은 지금 닉네임으로 채운다. 바꿀 수 없는 상태면 아무 일도 하지 않는다.</summary>
        public void BeginNicknameEdit()
        {
            if (!IsOpen || Step != AccountPanelStep.Info || !Shown.CanEdit) return;
            _flow.ClearFailures();
            _nicknameInput.text = ServerSession.Account?.Nickname ?? string.Empty;
            Show(AccountPanelStep.EditNickname);
        }

        /// <summary>
        /// 입력한 닉네임을 서버에 한 번 보낸다. 바뀌면 닉네임과 친구 코드를 보이던 단계로 돌아가고, 실패하면 사유를 보이며 머문다.
        /// </summary>
        public void SaveNickname()
        {
            if (!IsOpen || Step != AccountPanelStep.EditNickname || Saving) return;
            // 지금 이름 그대로면 바꿀 것이 없다. 보내지 않고 돌아간다.
            if (NicknameRule.Check(_nicknameInput.text, out string typed) == NicknameFailure.None
                && string.Equals(typed, ServerSession.Account?.Nickname, StringComparison.Ordinal))
            {
                CancelEdit();
                return;
            }
            StartCoroutine(_flow.SubmitNickname(_nicknameInput.text, () => FinishEdit(AccountPanelStep.EditNickname, NicknameSavedNotice)));
        }

        /// <summary>
        /// 프로필 그림으로 쓸 도깨비를 고르는 단계로 가고, 고를 도깨비를 다시 읽는다. 바꿀 수 없는 상태면 아무 일도 하지 않는다.
        /// </summary>
        public void BeginAvatarChoice()
        {
            if (!IsOpen || Step != AccountPanelStep.Info || !Shown.CanEdit || AvatarChoices == null) return;
            int generation = ++_choiceGeneration;
            // 읽는 길이 그 자리에서 답할 수도 있어, 부르기 전에 "읽는 중"으로 둔다.
            _choices.Clear();
            BuildChoiceButtons();
            _choicesLoading = true;
            _choicesFailed = false;
            IEnumerator load = AvatarChoices(
                choices => { if (generation == _choiceGeneration) ShowChoices(choices); },
                error => { if (generation == _choiceGeneration) FailChoices(); });
            _flow.ClearFailures();
            Show(AccountPanelStep.ChooseAvatar);
            if (load == null)
            {
                // 읽어 줄 곳이 지금 없다(셸의 공유 기록이 아직 없음). 눌러도 아무 일이 없는 것처럼 두지 않고 읽지 못했다고 알린다.
                _choiceGeneration++;
                FailChoices();
                return;
            }
            StartCoroutine(load);
        }

        /// <summary>
        /// 고른 그림을 서버에 한 번 보낸다. 바뀌면 닉네임과 친구 코드를 보이던 단계로 돌아가고, 실패하면 사유를 보이며 머문다.
        /// </summary>
        /// <param name="spiritId">도깨비의 유물 번호. null이면 기본 그림.</param>
        public void ChooseAvatar(int? spiritId)
        {
            if (!IsOpen || Step != AccountPanelStep.ChooseAvatar || Saving || _choicesLoading) return;
            // 받은 목록에 있는 것만 보낸다.
            bool listed = false;
            foreach (AvatarChoice choice in _choices) listed |= choice.SpiritId == spiritId;
            if (!listed) return;
            // 지금 쓰는 그림 그대로면 바꿀 것이 없다. 보내지 않고 돌아간다.
            if (ServerSession.Account != null && ServerSession.Account.SpiritId == spiritId)
            {
                CancelEdit();
                return;
            }
            StartCoroutine(_flow.SubmitAvatar(spiritId, () => FinishEdit(AccountPanelStep.ChooseAvatar, AvatarSavedNotice)));
        }

        /// <summary>바꾸기를 그만두고 닉네임과 친구 코드를 보이던 단계로 돌아간다. 답을 기다리는 중에는 돌아가지 않는다.</summary>
        public void CancelEdit()
        {
            if (!IsOpen || Saving || (Step != AccountPanelStep.EditNickname && Step != AccountPanelStep.ChooseAvatar)) return;
            _choiceGeneration++;
            _choicesLoading = false;
            Show(AccountPanelStep.Info);
        }

        private void FinishEdit(AccountPanelStep from, string notice)
        {
            // 답을 기다리는 사이 로그인이 풀려 단계가 바뀌었으면 그대로 둔다.
            if (!IsOpen || Step != from) return;
            Step = AccountPanelStep.Info;
            Notice = notice;
            ShowToast(notice);
            Render();
        }

        private void ShowChoices(IReadOnlyList<AvatarChoice> choices)
        {
            _choicesLoading = false;
            _choicesFailed = false;
            _choices.Clear();
            _choices.Add(new AvatarChoice(null, DefaultAvatarName, null));
            var seen = new HashSet<int>();
            if (choices != null)
                foreach (AvatarChoice choice in choices)
                    if (choice.SpiritId.HasValue && seen.Add(choice.SpiritId.Value)) _choices.Add(choice);
            BuildChoiceButtons();
            Render();
        }

        private void FailChoices()
        {
            _choicesLoading = false;
            _choicesFailed = true;
            Render();
        }

        /// <summary>친구 코드를 기기의 클립보드에 넣는다. 친구 코드를 모르면 아무 일도 하지 않는다.</summary>
        public void CopyFriendCode()
        {
            if (!IsOpen || Step != AccountPanelStep.Info || !Shown.CanCopy) return;
            if (CopyOverride != null) CopyOverride(Shown.FriendCode);
            else GUIUtility.systemCopyBuffer = Shown.FriendCode;
            Notice = CopiedNotice;
            ShowToast(CopiedNotice);
            Render();
        }

        private void OnProfileChanged(ProfileData data) => Refresh();

        private void Refresh()
        {
            if (!IsOpen) return;
            // 바꾸던 사이 바꿀 수 없게 됐으면(로그인이 풀림) 바꾸기를 거둔다. 답을 기다리는 중이면 그 답이 온 뒤에 거둔다.
            if ((Step == AccountPanelStep.EditNickname || Step == AccountPanelStep.ChooseAvatar) && !Saving && !Current().CanEdit)
            {
                _choiceGeneration++;
                _choicesLoading = false;
                Step = AccountPanelStep.Info;
            }
            Render();
        }

        private void Show(AccountPanelStep step)
        {
            Step = step;
            if (step != AccountPanelStep.Info)
            {
                Notice = string.Empty;
                HideToast();
            }
            Render();
        }

        private AccountPanelData Current()
        {
            string nickname = _bar.source ? _bar.source.Current.nickname : _bar.nickname ? _bar.nickname.text : null;
            JamkkaebiApiClient api = ServerSession.Api;
            return AccountPanelData.Create(nickname, ServerSession.Account, api != null && api.Authenticated);
        }

        private void Render()
        {
            Shown = Current();
            bool info = Step == AccountPanelStep.Info;
            bool editing = Step == AccountPanelStep.EditNickname;
            bool choosing = Step == AccountPanelStep.ChooseAvatar;
            // 답이 온 뒤에야 로그인이 풀린 것을 알게 된 경우다. 기다리는 동안 미뤄 둔 것을 지금 거둔다.
            if ((editing || choosing) && !Saving && !Shown.CanEdit)
            {
                _choiceGeneration++;
                _choicesLoading = false;
                Step = AccountPanelStep.Info;
                info = true; editing = false; choosing = false;
            }
            _info.SetActive(info);
            _edit.SetActive(editing);
            _avatars.SetActive(choosing);
            _rename.SetActive(info && Shown.CanEdit);
            _changeAvatar.SetActive(info && Shown.CanEdit && AvatarChoices != null);
            _save.gameObject.SetActive(editing);
            _back.gameObject.SetActive(editing || choosing);
            // 닉네임을 받을 때는 저장·취소가 나란히, 그림을 고를 때는 이름 바꾸기만 한 작은 취소만 가운데에 놓인다.
            float pair = CommonPopup.ButtonWidth * 2 + ButtonGap;
            float backScale = editing ? 1 : SmallButtonScale;
            _back.transform.localScale = new Vector3(backScale, backScale, 1);
            float backLeft = editing ? (CommonPopup.Width + ButtonGap) / 2 : (CommonPopup.Width - SmallButtonWidth) / 2;
            // 틀 높이를 단계에 맞춘다. 틀은 가운데 기준이라 위아래로 같이 줄고 는다. 안의 것은 틀 왼쪽 위 기준이라 그대로다.
            float height = info ? RowTop + RowHeight * (Shown.BestStreakDays.HasValue ? 2 : 1) + InfoBottom
                : editing ? EditHeight : ChooseHeight;
            _popup.Panel.sizeDelta = new Vector2(CommonPopup.Width, height);
            _toast.anchoredPosition = new Vector2(0, -(height / 2 + ToastGap));
            float buttonTop = height - ButtonFromBottom;
            // 작게 줄인 취소는 큰 버튼과 세로 가운데가 같도록 내린다.
            float backTop = editing ? buttonTop : buttonTop + (CommonPopup.ButtonHeight - SmallButtonHeight) / 2;
            ((RectTransform)_back.transform).anchoredPosition = new Vector2(backLeft, -backTop);
            ((RectTransform)_save.transform).anchoredPosition = new Vector2((CommonPopup.Width - pair) / 2, -buttonTop);
            // 답을 기다리는 동안에는 닫을 수 없으니 X도 감춘다.
            _popup.CloseButton.gameObject.SetActive(!Saving);
            _nicknameInput.interactable = !Saving;
            CommonPopup.SetButtonEnabled(_save, !Saving);
            CommonPopup.SetButtonEnabled(_back, !Saving);
            _editMessage.text = Saving ? NicknameSaving
                : _flow.NicknameFailure == NicknameFailure.None ? NicknameHint
                : LoginMessages.ForNickname(_flow.NicknameFailure, _flow.NicknameFailureMessage);
            _avatarMessage.text = AvatarMessage();
            int? current = ServerSession.Account?.SpiritId;
            for (int i = 0; i < _choiceButtons.Count; i++)
            {
                _choiceButtons[i].interactable = !Saving && !_choicesLoading;
                // 지금 쓰는 그림의 칸을 옅은 초록으로 칠한다.
                _choiceButtons[i].targetGraphic.color = _choices[i].SpiritId == current ? CurrentCell : Cell;
            }
            RenderAvatar();
            _nickname.text = Shown.Nickname;
            _friendCode.text = Shown.FriendCode;
            _bestStreakRow.SetActive(Shown.BestStreakDays.HasValue);
            _bestStreak.text = Shown.BestStreak;
            _copy.SetActive(info && Shown.CanCopy);
        }

        /// <summary>지금 계정의 프로필 그림을 창의 큰 동그란 칸에 그린다. 계정이 없으면(모의 모드) 기본 그림이다.</summary>
        private void RenderAvatar() => Paint(_avatarBackdrop, _avatarArt, AvatarSize, ServerSession.Account?.SpiritId, null);

        /// <summary>
        /// 동그란 칸에 그림 하나를 그린다. 도깨비는 portrait를 몸통 크기가 같게 놓고 봉인 매개체의 깨어난 배경을 바탕에 깐다.
        /// 기본 그림(spiritId가 null)은 기본 도깨비 실루엣을 팝업 바탕색 위에 둔다.
        /// </summary>
        /// <param name="fallback">portrait가 없을 때 칸에 맞춰 넣을 그림. 없으면 비운다.</param>
        private void Paint(Image backdrop, Image art, float size, int? spiritId, Sprite fallback)
        {
            AvatarLook look = spiritId.HasValue && AvatarLooks != null ? AvatarLooks(spiritId) : default;
            backdrop.sprite = look.Backdrop;
            backdrop.color = backdrop.sprite ? Color.white : spiritId.HasValue ? AvatarBack : PopupBack;
            RectTransform rect = art.rectTransform;
            if (look.HasPortrait)
            {
                Rect at = WorkbenchHomeView.PortraitRect(look.Portrait, size / 2, size * PortraitFeetY, size * PortraitFeetWidth);
                art.sprite = look.Portrait.sprite;
                art.color = Color.white;
                art.preserveAspect = false;
                rect.pivot = new Vector2(0, 1);
                rect.anchoredPosition = new Vector2(at.x, -at.y);
                rect.sizeDelta = at.size;
            }
            else
            {
                art.sprite = spiritId.HasValue ? fallback : DefaultAvatar;
                art.color = spiritId.HasValue ? Color.white : SilhouetteInk;
                art.preserveAspect = true;
                // 비율을 지키며 줄인 그림은 사각형의 기준점 쪽으로 붙는다. 기준점을 가운데에 두어 칸 가운데에 오게 한다.
                float padding = size * FitPadding;
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(size / 2, -size / 2);
                rect.sizeDelta = new Vector2(size - padding * 2, size - padding * 2);
            }
            art.enabled = art.sprite;
        }

        /// <summary>
        /// 동그란 그림 칸: 흰 테두리 안에 원 모양으로 자르는 칸을 두고, 그 안에 바탕과 그림을 겹친다. 그림은 <see cref="Paint"/>가 채운다.
        /// </summary>
        private static (Image backdrop, Image art) Circle(string name, RectTransform parent, float x, float y, float size, float ring)
        {
            Image edge = Rounded(name, parent, Color.white, x - ring, y - ring, size + ring * 2, size + ring * 2, size / 2 + ring);
            Image clip = Rounded("Clip", edge.rectTransform, Color.white, ring, ring, size, size, size / 2);
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Image backdrop = DesignUI.Fill("Backdrop", clip.rectTransform, null, PopupBack, 0, 0, size, size);
            Image art = DesignUI.Fill("Art", clip.rectTransform, null, Color.white, 0, 0, size, size);
            return (backdrop, art);
        }

        private string AvatarMessage()
        {
            if (Saving) return AvatarSaving;
            if (_choicesLoading) return AvatarLoading;
            if (_choicesFailed) return AvatarLoadFailed;
            if (_flow.AvatarFailure == ProfileEditFailure.Unreachable) return AvatarUnreachable;
            if (_flow.AvatarFailure == ProfileEditFailure.Rejected) return _flow.AvatarFailureMessage ?? AvatarRejected;
            return _choices.Count > 1 ? AvatarHint : AvatarNone;
        }

        /// <summary>고를 그림마다 칸을 다시 짓는다. 한 줄에 <see cref="AvatarColumns"/>개씩 위에서부터 채우고, 넘치면 위아래로 넘긴다.</summary>
        private void BuildChoiceButtons()
        {
            foreach (Button button in _choiceButtons)
            {
                if (!button) continue;
                // 파괴는 프레임 끝에 일어난다. 그때까지 같은 이름의 새 칸과 섞이거나 눌리지 않게 한다.
                button.gameObject.name = "Removed";
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            _choiceButtons.Clear();
            TMP_FontAsset font = PopupArt ? PopupArt.BodyFont : null;
            float cellWidth = (ContentWidth - CellGap * (AvatarColumns - 1)) / AvatarColumns;
            for (int i = 0; i < _choices.Count; i++)
            {
                AvatarChoice choice = _choices[i];
                int column = i % AvatarColumns, row = i / AvatarColumns;
                string name = "Choice " + (choice.SpiritId.HasValue ? choice.SpiritId.Value.ToString() : "Default");
                int? spiritId = choice.SpiritId;
                Image cell = Rounded(name, _avatarGrid, Cell, column * (cellWidth + CellGap), row * (CellHeight + CellGap),
                    cellWidth, CellHeight, CellRadius);
                Button button = DesignUI.Button(cell, () => ChooseAvatar(spiritId));
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                (Image backdrop, Image art) = Circle("Avatar", cell.rectTransform, (cellWidth - ChoiceAvatar) / 2, 14, ChoiceAvatar,
                    ChoiceRing);
                Paint(backdrop, art, ChoiceAvatar, choice.SpiritId, choice.Art);
                const float captionTop = 14 + ChoiceAvatar + 6;
                TMP_Text caption = Paragraph("Caption", cell.rectTransform, font, choice.Name, 26, CommonPopup.TextInk, 8,
                    captionTop, cellWidth - 16, CellHeight - captionTop - 6);
                caption.fontWeight = FontWeight.SemiBold;
                // 서버가 준 도깨비 이름의 꺾쇠가 서식으로 읽히지 않게 한다.
                caption.richText = false;
                // 긴 이름은 잘라 내지 않고 칸에 들어가도록 글자를 줄인다.
                FitText(caption, 16);
                _choiceButtons.Add(button);
            }
            int rows = (_choices.Count + AvatarColumns - 1) / AvatarColumns;
            _avatarGrid.sizeDelta = new Vector2(ContentWidth, Mathf.Max(GridHeight, rows * (CellHeight + CellGap) - CellGap));
            _avatarGrid.anchoredPosition = Vector2.zero;
        }

        /// <summary>창을 프로필 바가 있는 캔버스의 맨 위에 공용 팝업으로 짓는다. 캔버스를 찾지 못하면 짓지 않는다.</summary>
        private bool Build()
        {
            Canvas canvas = _bar.GetComponentInParent<Canvas>(true);
            if (!canvas)
            {
                Debug.LogError("계정 창을 지을 캔버스를 찾지 못했습니다. 프로필 바가 캔버스 아래에 있는지 확인합니다.", this);
                return false;
            }

            CommonPopupArt art = PopupArt;
            TMP_FontAsset body = art ? art.BodyFont : null;
            TMP_FontAsset nameFont = art ? art.NameFont : null;

            // 공용 팝업: 어두운 바탕(누르면 닫힘), 가운데 틀, 제목 띠, X. 틀은 바탕의 형제라 틀을 누른 것이 닫기로 올라가지 않는다.
            _popup = CommonPopup.Open((RectTransform)canvas.rootCanvas.transform, art, "Account Panel", Title, PopupHeight, Close);
            _root = _popup.Root.gameObject;
            _root.SetActive(false);
            RectTransform panel = _popup.Panel;
            _popup.DimButton.navigation = new Navigation { mode = Navigation.Mode.None };

            // 닉네임과 친구 코드를 보이는 단계.
            RectTransform info = DesignUI.Rect("Info", panel, 0, 0, CommonPopup.Width, PopupHeight);
            _info = info.gameObject;
            (_avatarBackdrop, _avatarArt) = Circle("Avatar", info, Inset, AvatarTop, AvatarSize, AvatarRing);

            // 닉네임과 그 아래 두 버튼을 한 묶음으로 보고, 묶음의 위아래 가운데를 그림 칸의 가운데에 맞춘다.
            // 묶음 위 끝은 이름 글자의 윗선(기준선 - NameAscent), 아래 끝은 버튼 아래 끝이다.
            float groupHeight = NameAscent + NameButtonGap + SmallButtonHeight;
            float nameBaseline = AvatarTop + (AvatarSize - groupHeight) / 2 + NameAscent;
            _nickname = Label("Nickname", info, nameFont, string.Empty, NameSize, CommonPopup.TextInk, NameLeft, nameBaseline,
                NameWidth, TextAlignmentOptions.BaselineLeft);
            // 서버가 준 이름이다. 꺾쇠가 서식으로 읽히지 않게 하고, 허용되는 가장 긴 이름도 잘리지 않게 글자를 줄인다.
            _nickname.richText = false;
            FitText(_nickname, 32);
            float buttonsTop = nameBaseline + NameButtonGap;
            _rename = SmallButton(info, art, "Rename", "이름 바꾸기", CommonPopup.ConfirmInk, NameLeft, buttonsTop,
                BeginNicknameEdit).gameObject;
            // 그림 바꾸기는 단계마다 켜고 끄므로 Info 밖(틀 바로 아래)에 둔다.
            _changeAvatar = SmallButton(panel, art, "Change Avatar", "그림 바꾸기", CommonPopup.ConfirmInk,
                NameLeft + SmallButtonWidth + SmallButtonGap, buttonsTop, BeginAvatarChoice).gameObject;

            DesignUI.Fill("Divider", info, null, Line, Inset, DividerTop, ContentWidth, 3);
            RectTransform codeRow = DesignUI.Rect("Friend Code Row", info, 0, RowTop, CommonPopup.Width, RowHeight);
            Label("Friend Code Caption", codeRow, body, "친구 코드", LabelSize, CommonPopup.TextInk, Inset, RowHeight / 2 + LabelSize * .36f,
                ValueLeft - Inset, TextAlignmentOptions.BaselineLeft);
            _friendCode = Label("Friend Code", info, body, string.Empty, LabelSize, CommonPopup.TextInk, ValueLeft,
                RowTop + RowHeight / 2 + LabelSize * .36f, CommonPopup.Width - Inset - ValueLeft - SmallButtonWidth - 20,
                TextAlignmentOptions.BaselineLeft);
            _friendCode.richText = false;
            _copy = SmallButton(info, art, "Copy", "복사", CommonPopup.HintInk, CommonPopup.Width - Inset - SmallButtonWidth,
                RowTop + (RowHeight - SmallButtonHeight) / 2, CopyFriendCode).gameObject;

            // 최고 기록을 모르면(모의 모드, 서버가 주지 않음) 줄째로 감춘다.
            RectTransform streakRow = DesignUI.Rect("Best Streak Row", info, 0, RowTop + RowHeight, CommonPopup.Width, RowHeight);
            _bestStreakRow = streakRow.gameObject;
            Label("Best Streak Caption", streakRow, body, "최고 연속", LabelSize, CommonPopup.TextInk, Inset,
                RowHeight / 2 + LabelSize * .36f, ValueLeft - Inset, TextAlignmentOptions.BaselineLeft);
            _bestStreak = Label("Best Streak", streakRow, body, string.Empty, LabelSize, CommonPopup.TextInk, ValueLeft,
                RowHeight / 2 + LabelSize * .36f, CommonPopup.Width - Inset - ValueLeft, TextAlignmentOptions.BaselineLeft);

            // 새 닉네임을 받는 단계.
            RectTransform edit = DesignUI.Rect("Edit Nickname", panel, 0, 0, CommonPopup.Width, PopupHeight);
            _edit = edit.gameObject;
            _editMessage = Paragraph("Text", edit, body, string.Empty, 38, CommonPopup.HintInk, Inset, MessageTop, ContentWidth, 160);
            _editMessage.fontWeight = FontWeight.SemiBold;
            _nicknameInput = AddInput(edit, art);

            // 프로필 그림을 고르는 단계. 고를 그림이 많으면 칸들을 위아래로 넘긴다.
            RectTransform avatars = DesignUI.Rect("Choose Avatar", panel, 0, 0, CommonPopup.Width, PopupHeight);
            _avatars = avatars.gameObject;
            _avatarMessage = Paragraph("Text", avatars, body, string.Empty, 34, CommonPopup.HintInk, Inset, MessageTop - 10,
                ContentWidth, 100);
            _avatarMessage.fontWeight = FontWeight.SemiBold;
            _avatarGrid = Scroll(avatars);

            _save = CommonPopup.AddButton(panel, art, "Save Nickname", "저장", CommonPopup.ConfirmInk, 0, 0, SaveNickname);
            _back = CommonPopup.AddButton(panel, art, "Cancel Edit", "취소", CommonPopup.HintInk, 0, 0, CancelEdit);
            BuildToast(body);
            return true;
        }

        /// <summary>틀 아래의 토스트. 누르기를 받지 않고, 자리는 틀 높이에 맞춰 <see cref="Render"/>가 옮긴다.</summary>
        private void BuildToast(TMP_FontAsset font)
        {
            Image toast = UIFactory.Image("Toast", _popup.Root, ToastBack, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            toast.raycastTarget = false;
            if (WorkbenchUI.PillSprite)
            {
                toast.sprite = WorkbenchUI.PillSprite;
                toast.type = Image.Type.Sliced;
                toast.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / (ToastHeight / 2);
            }
            toast.color = ToastBack;
            _toast = toast.rectTransform;
            _toast.pivot = new Vector2(.5f, 1);
            _toast.sizeDelta = new Vector2(ToastPadding * 2, ToastHeight);
            _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;
            _toastText = DesignUI.Text("Text", _toast, font, string.Empty, ToastTextSize, Color.white, 0, 0, 800);
            _toastText.fontWeight = FontWeight.SemiBold;
            _toastText.alignment = TextAlignmentOptions.Center;
            _toastText.richText = false;
            var text = (RectTransform)_toastText.transform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = text.offsetMax = Vector2.zero;
            _toast.gameObject.SetActive(false);
        }

        /// <summary>안내 한 줄을 토스트로 잠깐 띄운다. 글자 너비에 맞춰 캡슐을 늘린다.</summary>
        private void ShowToast(string text)
        {
            if (!_toast || string.IsNullOrEmpty(text)) return;
            // 꺼진 글자는 너비를 재지 못하므로 먼저 켠다.
            _toast.gameObject.SetActive(true);
            _toastText.text = text;
            // 글꼴이 없으면(TMP 기본 글꼴도 없는 테스트) 잴 수 없으니 글자 수로 어림한다.
            float width = _toastText.font ? _toastText.GetPreferredValues(text, 0, 0).x : text.Length * ToastTextSize;
            _toast.sizeDelta = new Vector2(Mathf.Min(DesignUI.Width - 96, width + ToastPadding * 2), ToastHeight);
            _toastLeft = ToastSeconds;
            _toastGroup.alpha = 1;
            _toast.SetAsLastSibling();
        }

        private void HideToast()
        {
            _toastLeft = 0;
            if (_toast) _toast.gameObject.SetActive(false);
        }

        /// <summary>토스트의 남은 시간을 줄이고, 끝나 갈 때 흐리게 해 걷는다.</summary>
        private void TickToast(float delta)
        {
            if (!_toast || !_toast.gameObject.activeSelf) return;
            _toastLeft -= delta;
            _toastGroup.alpha = Mathf.Clamp01(_toastLeft / ToastFade);
            if (_toastLeft <= 0) HideToast();
        }

        /// <summary>검증용. 떠 있는 토스트의 글자. 없으면 null.</summary>
        internal string ToastTextForTests => _toast && _toast.gameObject.activeSelf ? _toastText.text : null;

        /// <summary>그림 칸을 담는 세로로 넘기는 칸. 빈 곳을 끌어도 넘어가도록 투명한 바탕이 누르기를 받는다.</summary>
        private static RectTransform Scroll(RectTransform parent)
        {
            Image viewport = DesignUI.Fill("Grid Viewport", parent, null, Color.clear, Inset, GridTop, ContentWidth, GridHeight);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = DesignUI.Rect("Grid", viewport.rectTransform, 0, 0, ContentWidth, GridHeight);
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60;
            return content;
        }

        /// <summary>새 닉네임 입력칸. 흰 둥근 칸 가운데에 이름처럼 큰 글자로 쓴다.</summary>
        private static TMP_InputField AddInput(RectTransform parent, CommonPopupArt art)
        {
            Image field = Rounded("Input", parent, Color.white, (CommonPopup.Width - InputWidth) / 2, InputTop, InputWidth, InputHeight,
                InputRadius);
            field.raycastTarget = true;
            Outline edge = field.gameObject.AddComponent<Outline>();
            edge.effectColor = InputEdge;
            edge.effectDistance = new Vector2(2, -2);
            // 입력칸은 꺼 둔 채로 글자 칸을 다 연결한 뒤 켠다. 켜질 때 글자 칸이 있어야 커서·선택 표시를 만든다(작업대 이름 바꾸기와 같다).
            field.gameObject.SetActive(false);
            RectTransform area = UIFactory.Rect("Text Area", field.rectTransform, Vector2.zero, Vector2.one);
            area.offsetMin = new Vector2(40, 0);
            area.offsetMax = new Vector2(-40, 0);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_FontAsset font = art ? art.NameFont : null;
            TMP_Text placeholder = FieldText("Placeholder", area, font, "이름", PlaceholderInk);
            TMP_Text text = FieldText("Text", area, font, string.Empty, CommonPopup.TextInk);

            TMP_InputField input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            // 입력한 글의 꺾쇠가 서식으로 읽히지 않게 한다.
            input.richText = false;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이는 NicknameRule이 코드포인트로 센다.
            input.characterLimit = NicknameRule.MaxLength * 2;
            // 방향키로 창 밖의 버튼(하단 탭)으로 옮겨 가지 않게 한다.
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.transition = Selectable.Transition.None;
            field.gameObject.SetActive(true);
            return input;
        }

        private static TMP_Text FieldText(string name, RectTransform area, TMP_FontAsset font, string text, Color color)
        {
            RectTransform rect = UIFactory.Rect(name, area, Vector2.zero, Vector2.one);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = 56;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>모서리가 둥근 직사각형. 알약 그림의 모서리를 radius로 줄여 쓴다.</summary>
        private static Image Rounded(string name, RectTransform parent, Color color, float x, float y, float width, float height,
            float radius)
        {
            Image image = DesignUI.Fill(name, parent, WorkbenchUI.PillSprite, color, x, y, width, height);
            image.color = color;
            if (image.sprite)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = WorkbenchUI.PillRadius / radius;
            }
            return image;
        }

        /// <summary>공용 버튼을 줄여 줄 안에 넣는다. 사각형의 기준점이 왼쪽 위라 (left, top)은 그대로다.</summary>
        private static Button SmallButton(RectTransform parent, CommonPopupArt art, string id, string caption, Color ink, float left,
            float top, Action click)
        {
            Button button = CommonPopup.AddButton(parent, art, id, caption, ink, left, top, click);
            button.transform.localScale = new Vector3(SmallButtonScale, SmallButtonScale, 1);
            return button;
        }

        /// <summary>한 줄 글자. (left, baseline)부터 width 안에 쓰고 넘치면 말줄임한다.</summary>
        private static TMP_Text Label(string name, RectTransform parent, TMP_FontAsset font, string text, float size, Color color,
            float left, float baseline, float width, TextAlignmentOptions alignment)
        {
            TMP_Text label = DesignUI.Text(name, parent, font, text, size, color, left + width / 2, baseline, width);
            label.alignment = alignment;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        /// <summary>여러 줄 글자. 상자 가운데에 줄을 바꿔 가며 쓴다.</summary>
        private static TMP_Text Paragraph(string name, RectTransform parent, TMP_FontAsset font, string text, float size, Color color,
            float left, float top, float width, float height)
        {
            RectTransform rect = DesignUI.Rect(name, parent, left, top, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = 10;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>글이 칸을 넘치면 잘라 내는 대신 <paramref name="smallest"/>까지 글자를 줄이게 한다. 가장 큰 크기는 지금 크기다.</summary>
        private static void FitText(TMP_Text label, float smallest)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = smallest;
            label.enableAutoSizing = true;
        }
    }
}
