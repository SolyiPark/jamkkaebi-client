using System;
using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 프로필 바를 누르면 뜨는 계정 창. 닉네임과 친구 코드, 연속 정화 성공의 최고 기록을 보이고, 친구 코드를 복사하고,
    /// 닉네임과 프로필 도깨비를 바꾸고, 로그아웃한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>임시 화면이다.</b> 누르는 동작과 창의 모양은 화면 기획이 정해지면 바꾼다. 문구도 초안이다.</item>
    /// <item>씬에 두지 않는다. 셸(<see cref="TabHost"/>)이 붙이고, 창은 처음 열 때 프로필 바가 있는 셸 캔버스 맨 위에 짓는다.
    /// 화면 전체를 덮는 바탕이 누르기를 받아, 창이 떠 있는 동안 탭 화면과 하단 탭은 눌리지 않는다.</item>
    /// <item>로그아웃은 한 번 확인을 묻는다. 서버의 답과 상관없이 기기의 토큰을 지운 뒤 로딩 씬을 다시 불러온다.
    /// 그 계정의 기기 파일(대화 기억)은 지우지 않는다.</item>
    /// <item>창을 열 때 탭 화면에서 진행 중이던 누르기·끌기를 취소시키고 선택을 비운다. 창의 버튼은 방향키로 옮겨 가지 않는다.
    /// 그래서 창 뒤의 버튼이 이미 잡아 둔 손가락이나 키보드로 눌리지 않는다.</item>
    /// <item>모의 모드와 로그인하지 않은 상태에서는 로그아웃과 닉네임·프로필 도깨비 바꾸기를 감춘다.</item>
    /// <item>닉네임과 프로필 도깨비는 서버에 한 번 보내고(<see cref="ProfileEditFlow"/>), 바뀐 값은 서버 세션의 지금 계정에서 읽는다.
    /// 실패하면 사유를 보이고 스스로 다시 보내지 않는다. 답을 기다리는 동안에는 창을 닫을 수 없다.</item>
    /// <item>고를 도깨비는 고르기를 열 때마다 <see cref="AvatarChoices"/>로 다시 읽는다. 읽지 못하면 그렇다고 알리고 모의 목록으로 바꾸지 않는다.</item>
    /// <item>친구 코드와 토큰을 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AccountPanel : MonoBehaviour
    {
        /// <summary>로그아웃한 뒤 다시 불러오는 씬. 빌드의 첫 씬이다.</summary>
        public const string LoadingScenePath = "Assets/Jamkkaebi/Scenes/Loading.unity";

        private const string SignOutQuestion = "로그아웃할까요?\n다시 로그인하면 이어서 할 수 있어요.";
        private const string SigningOutMessage = "로그아웃하는 중이에요…";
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
        private const int AvatarColumns = 5;

        private static readonly Color Shade = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Sheet = new Color(0.13f, 0.15f, 0.22f, 0.97f);
        private static readonly Color Faint = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color Accent = new Color(1f, 0.93f, 0.72f, 1f);
        private static readonly Color AccentText = new Color(0.15f, 0.13f, 0.1f, 1f);
        private static readonly Color Plain = new Color(1f, 1f, 1f, 0.2f);
        private static readonly Color InputBack = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color InputHint = new Color(0.15f, 0.13f, 0.1f, 0.45f);

        /// <summary>검증용. 로딩 씬을 다시 불러오는 대신 이것을 부른다.</summary>
        internal static Action ReloadOverride { get; set; }

        /// <summary>검증용. 기기의 클립보드에 넣는 대신 이것을 부른다.</summary>
        internal static Action<string> CopyOverride { get; set; }

        private ProfileBar _bar;
        private Func<bool> _blocked;
        private Action _opening;
        // 토큰이 바뀌는 것을 듣고 있는 클라이언트. 세션의 클라이언트가 바뀌면 다시 잇는다.
        private JamkkaebiApiClient _watched;
        private GameObject _root;
        private GameObject _info;
        private GameObject _message;
        private Text _nickname;
        private Text _friendCode;
        private GameObject _bestStreakRow;
        private Text _bestStreak;
        private Text _notice;
        private Text _messageText;
        private GameObject _copy;
        private GameObject _signOut;
        private GameObject _close;
        private GameObject _confirm;
        private GameObject _cancel;
        private GameObject _rename;
        private GameObject _changeAvatar;
        private GameObject _edit;
        private InputField _nicknameInput;
        private Text _editMessage;
        private GameObject _avatars;
        private RectTransform _avatarGrid;
        private Text _avatarMessage;
        private GameObject _save;
        private GameObject _back;
        private Font _font;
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
            _bar.Clicked += Open;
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
            _bar.Clicked -= Open;
            if (_bar.source) _bar.source.Changed -= OnProfileChanged;
        }

        private void Update()
        {
            // 프로필 바가 없는 화면으로 바뀌면(탭 전환, 화면 전체를 쓰는 콘텐츠) 창도 닫는다.
            // 로그아웃하는 중이거나 바꾸는 요청의 답을 기다리는 중이면 끝까지 둔다(Close가 막는다).
            if (IsOpen && _bar && !_bar.isActiveAndEnabled) Close();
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
            _flow.ClearFailures();
            Show(AccountPanelStep.Info);
        }

        /// <summary>창을 닫는다. 로그아웃하는 중이거나 바꾸는 요청의 답을 기다리는 중에는 닫지 않는다.</summary>
        public void Close()
        {
            if (!IsOpen || Step == AccountPanelStep.SigningOut || Saving) return;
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
            Render();
        }

        /// <summary>로그아웃할지 묻는 단계로 간다. 로그아웃할 수 없는 상태면 아무 일도 하지 않는다.</summary>
        public void AskSignOut()
        {
            if (!IsOpen || Step != AccountPanelStep.Info || !Shown.CanSignOut) return;
            Show(AccountPanelStep.Confirm);
        }

        /// <summary>물음에 "취소"로 답한다. 닉네임과 친구 코드를 보이던 단계로 돌아간다.</summary>
        public void CancelSignOut()
        {
            if (!IsOpen || Step != AccountPanelStep.Confirm) return;
            Show(AccountPanelStep.Info);
        }

        /// <summary>
        /// 물음에 "로그아웃"으로 답한다. 서버에 알리고, 답과 상관없이 기기의 토큰을 지운 뒤 로딩 씬을 다시 불러온다.
        /// </summary>
        public void ConfirmSignOut()
        {
            if (!IsOpen || Step != AccountPanelStep.Confirm) return;
            JamkkaebiApiClient api = ServerSession.Api;
            if (api == null || !api.Authenticated)
            {
                // 묻는 사이 토큰이 사라졌다(서버가 토큰을 거절함). 지울 것이 없고, 로그인 화면으로는 SessionExpiryWatcher가 돌려보낸다.
                Show(AccountPanelStep.Info);
                return;
            }

            Show(AccountPanelStep.SigningOut);
            StartCoroutine(SignOut(api));
        }

        private IEnumerator SignOut(JamkkaebiApiClient api)
        {
            ServerApiResult result = null;
            yield return api.SignOut(value => result = value);
            if (api.Authenticated)
            {
                // 기다리는 사이 다른 로그인으로 바뀌어 로그아웃을 보내지 않았다. 그 로그인은 그대로 두고 씬도 다시 부르지 않는다.
                Show(AccountPanelStep.Info);
                yield break;
            }
            if (result != null && !result.Success)
                Debug.LogWarning($"[Account] 서버에 로그아웃을 알리지 못했습니다({result.Code}). 기기의 토큰은 지웠습니다.");

            _root.SetActive(false);
            Step = AccountPanelStep.Info;
            if (ReloadOverride != null) ReloadOverride();
            else SceneManager.LoadScene(LoadingScenePath, LoadSceneMode.Single);
        }

        private void OnProfileChanged(ProfileData data) => Refresh();

        private void Refresh()
        {
            if (!IsOpen) return;
            // 묻는 사이 로그아웃할 수 없게 됐으면(토큰이 사라짐) 물음을 거둔다.
            if (Step == AccountPanelStep.Confirm && !Current().CanSignOut) Step = AccountPanelStep.Info;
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
            if (step != AccountPanelStep.Info) Notice = string.Empty;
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
            _message.SetActive(Step == AccountPanelStep.Confirm || Step == AccountPanelStep.SigningOut);
            _edit.SetActive(editing);
            _avatars.SetActive(choosing);
            _rename.SetActive(info && Shown.CanEdit);
            _changeAvatar.SetActive(info && Shown.CanEdit && AvatarChoices != null);
            _save.SetActive(editing);
            _back.SetActive(editing || choosing);
            _nicknameInput.interactable = !Saving;
            _save.GetComponent<Button>().interactable = !Saving;
            _back.GetComponent<Button>().interactable = !Saving;
            _editMessage.text = Saving ? NicknameSaving
                : _flow.NicknameFailure == NicknameFailure.None ? NicknameHint
                : LoginMessages.ForNickname(_flow.NicknameFailure, _flow.NicknameFailureMessage);
            _avatarMessage.text = AvatarMessage();
            int? current = ServerSession.Account?.SpiritId;
            for (int i = 0; i < _choiceButtons.Count; i++)
            {
                _choiceButtons[i].interactable = !Saving && !_choicesLoading;
                // 지금 쓰는 그림을 밝게 칠한다.
                _choiceButtons[i].targetGraphic.color = _choices[i].SpiritId == current ? Accent : Plain;
            }
            _nickname.text = Shown.Nickname;
            _friendCode.text = Shown.FriendCode;
            _bestStreakRow.SetActive(Shown.BestStreakDays.HasValue);
            _bestStreak.text = Shown.BestStreak;
            _notice.text = Notice;
            _messageText.text = Step == AccountPanelStep.SigningOut ? SigningOutMessage : SignOutQuestion;
            _copy.SetActive(info && Shown.CanCopy);
            _signOut.SetActive(info && Shown.CanSignOut);
            _close.SetActive(info);
            _confirm.SetActive(Step == AccountPanelStep.Confirm);
            _cancel.SetActive(Step == AccountPanelStep.Confirm);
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

        /// <summary>고를 그림마다 버튼을 다시 짓는다. 한 줄에 <see cref="AvatarColumns"/>개씩 위에서부터 채운다.</summary>
        private void BuildChoiceButtons()
        {
            foreach (Button button in _choiceButtons)
            {
                if (!button) continue;
                // 파괴는 프레임 끝에 일어난다. 그때까지 같은 이름의 새 버튼과 섞이거나 눌리지 않게 한다.
                button.gameObject.name = "Removed";
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            _choiceButtons.Clear();
            int rows = Mathf.Max(2, (_choices.Count + AvatarColumns - 1) / AvatarColumns);
            for (int i = 0; i < _choices.Count; i++)
            {
                AvatarChoice choice = _choices[i];
                int column = i % AvatarColumns, row = i / AvatarColumns;
                var min = new Vector2(column / (float)AvatarColumns + 0.01f, 1f - (row + 1) / (float)rows + 0.02f);
                var max = new Vector2((column + 1) / (float)AvatarColumns - 0.01f, 1f - row / (float)rows - 0.02f);
                string name = "Choice " + (choice.SpiritId.HasValue ? choice.SpiritId.Value.ToString() : "Default");
                int? spiritId = choice.SpiritId;
                GameObject cell = AddButton(name, _avatarGrid, _font, string.Empty, Plain, Color.white, min, max, () => ChooseAvatar(spiritId));
                if (choice.Art)
                {
                    Image art = UIFactory.Image("Art", cell.transform, Color.white, new Vector2(0.08f, 0.3f), new Vector2(0.92f, 0.96f));
                    art.sprite = choice.Art;
                    art.preserveAspect = true;
                }
                Text caption = cell.transform.Find("Caption").GetComponent<Text>();
                caption.text = choice.Name;
                caption.fontSize = 24;
                // 서버가 준 도깨비 이름의 꺾쇠가 서식으로 읽히지 않게 한다.
                caption.supportRichText = false;
                caption.horizontalOverflow = HorizontalWrapMode.Wrap;
                // 긴 이름은 잘라 내지 않고 칸에 들어가도록 글자를 줄인다.
                FitText(caption, 14);
                if (choice.Art)
                {
                    var rect = (RectTransform)caption.transform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = new Vector2(1f, 0.3f);
                }
                _choiceButtons.Add(cell.GetComponent<Button>());
            }
        }

        /// <summary>창을 프로필 바가 있는 캔버스의 맨 위에 짓는다. 캔버스를 찾지 못하면 짓지 않는다.</summary>
        private bool Build()
        {
            Canvas canvas = _bar.GetComponentInParent<Canvas>(true);
            if (!canvas)
            {
                Debug.LogError("계정 창을 지을 캔버스를 찾지 못했습니다. 프로필 바가 캔버스 아래에 있는지 확인합니다.", this);
                return false;
            }

            // 바의 글자는 TMP라 창(기본 Text)에 쓸 글꼴은 바가 따로 들고 있다.
            Font font = _bar.panelFont;
            _font = font;
            Transform parent = canvas.rootCanvas.transform;

            // 바탕: 화면 전체를 덮어 아래의 누르기를 막는다. 바탕을 누르면 닫힌다.
            _root = UIFactory.Rect("Account Panel", parent, Vector2.zero, Vector2.one).gameObject;
            _root.SetActive(false);
            Image shade = UIFactory.Image("Shade", _root.transform, Shade, Vector2.zero, Vector2.one);
            shade.raycastTarget = true;
            var dismiss = shade.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(Close);

            // 창: 바탕의 자식으로 두지 않는다. 자식이면 창을 누른 것이 바탕의 버튼으로 올라가 창이 닫힌다.
            Image sheet = UIFactory.Image("Sheet", _root.transform, Sheet, new Vector2(0.08f, 0.28f), new Vector2(0.92f, 0.72f));
            sheet.raycastTarget = true;
            Transform body = sheet.transform;
            UIFactory.Label("Title", body, font, "계정", 52, Color.white, new Vector2(0.06f, 0.8f), new Vector2(0.94f, 0.96f));

            _info = UIFactory.Rect("Info", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            Transform rows = _info.transform;
            UIFactory.Label("Nickname Caption", rows, font, "닉네임", 34, Faint, new Vector2(0f, 0.76f), new Vector2(0.32f, 1f),
                alignment: TextAnchor.MiddleLeft);
            _nickname = UIFactory.Label("Nickname", rows, font, string.Empty, 42, Color.white, new Vector2(0.32f, 0.76f),
                new Vector2(0.74f, 1f), alignment: TextAnchor.MiddleLeft);
            // "바꾸기" 버튼에 자리를 내준 만큼 좁다. 허용되는 가장 긴 이름도 잘리지 않게 글자를 줄인다.
            FitText(_nickname, 22);
            _rename = AddButton("Rename", rows, font, "바꾸기", Plain, Color.white, new Vector2(0.76f, 0.78f), new Vector2(1f, 0.98f), BeginNicknameEdit);
            UIFactory.Label("Friend Code Caption", rows, font, "친구 코드", 34, Faint, new Vector2(0f, 0.51f), new Vector2(0.32f, 0.75f),
                alignment: TextAnchor.MiddleLeft);
            _friendCode = UIFactory.Label("Friend Code", rows, font, string.Empty, 42, Color.white, new Vector2(0.32f, 0.51f),
                new Vector2(0.74f, 0.75f), alignment: TextAnchor.MiddleLeft);
            _copy = AddButton("Copy", rows, font, "복사", Plain, Color.white, new Vector2(0.76f, 0.53f), new Vector2(1f, 0.73f), CopyFriendCode);
            // 최고 기록을 모르면(모의 모드, 서버가 주지 않음) 줄째로 감춘다.
            _bestStreakRow = UIFactory.Rect("Best Streak Row", rows, new Vector2(0f, 0.26f), new Vector2(1f, 0.5f)).gameObject;
            UIFactory.Label("Best Streak Caption", _bestStreakRow.transform, font, "최고 연속", 34, Faint, Vector2.zero, new Vector2(0.32f, 1f),
                alignment: TextAnchor.MiddleLeft);
            _bestStreak = UIFactory.Label("Best Streak", _bestStreakRow.transform, font, string.Empty, 42, Color.white, new Vector2(0.32f, 0f),
                Vector2.one, alignment: TextAnchor.MiddleLeft);
            _notice = UIFactory.Label("Notice", rows, font, string.Empty, 32, Accent, new Vector2(0f, 0f), new Vector2(1f, 0.24f));

            _changeAvatar = AddButton("Change Avatar", body, font, "프로필 그림", Plain, Color.white, new Vector2(0.64f, 0.83f),
                new Vector2(0.94f, 0.94f), BeginAvatarChoice);

            // 새 닉네임을 받는 단계.
            _edit = UIFactory.Rect("Edit Nickname", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            _editMessage = UIFactory.Label("Text", _edit.transform, font, string.Empty, 34, Color.white, new Vector2(0f, 0.5f), Vector2.one);
            _editMessage.lineSpacing = 1.2f;
            _nicknameInput = AddInput("Input", _edit.transform, font, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.44f));

            // 프로필 그림을 고르는 단계.
            _avatars = UIFactory.Rect("Choose Avatar", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            _avatarMessage = UIFactory.Label("Text", _avatars.transform, font, string.Empty, 30, Color.white, new Vector2(0f, 0.74f), Vector2.one);
            _avatarGrid = UIFactory.Rect("Grid", _avatars.transform, Vector2.zero, new Vector2(1f, 0.72f));

            _message = UIFactory.Rect("Message", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            _messageText = UIFactory.Label("Text", _message.transform, font, string.Empty, 40, Color.white, Vector2.zero, Vector2.one);
            _messageText.lineSpacing = 1.2f;

            _signOut = AddButton("Sign Out", body, font, "로그아웃", Plain, Color.white, new Vector2(0.06f, 0.07f), new Vector2(0.48f, 0.25f), AskSignOut);
            _close = AddButton("Close", body, font, "닫기", Accent, AccentText, new Vector2(0.52f, 0.07f), new Vector2(0.94f, 0.25f), Close);
            _confirm = AddButton("Confirm Sign Out", body, font, "로그아웃", Accent, AccentText, new Vector2(0.06f, 0.07f), new Vector2(0.48f, 0.25f),
                ConfirmSignOut);
            _cancel = AddButton("Cancel", body, font, "취소", Plain, Color.white, new Vector2(0.52f, 0.07f), new Vector2(0.94f, 0.25f), CancelSignOut);
            _save = AddButton("Save Nickname", body, font, "저장", Accent, AccentText, new Vector2(0.06f, 0.07f), new Vector2(0.48f, 0.25f), SaveNickname);
            _back = AddButton("Cancel Edit", body, font, "취소", Plain, Color.white, new Vector2(0.52f, 0.07f), new Vector2(0.94f, 0.25f), CancelEdit);
            return true;
        }

        private static InputField AddInput(string name, Transform parent, Font font, Vector2 min, Vector2 max)
        {
            Image image = UIFactory.Image(name, parent, InputBack, min, max);
            image.raycastTarget = true;
            var input = image.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            input.textComponent = InputLabel("Text", image.transform, font, string.Empty, AccentText);
            input.placeholder = InputLabel("Placeholder", image.transform, font, "이름", InputHint);
            input.lineType = InputField.LineType.SingleLine;
            // 이모지는 UTF-16 두 칸이라 넉넉히 받고, 실제 길이는 NicknameRule이 코드포인트로 센다.
            input.characterLimit = NicknameRule.MaxLength * 2;
            // 방향키로 창 밖의 버튼(하단 탭)으로 옮겨 가지 않게 한다.
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            return input;
        }

        private static Text InputLabel(string name, Transform parent, Font font, string text, Color color)
        {
            Text label = UIFactory.Label(name, parent, font, text, 40, color, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f));
            // 입력한 글의 꺾쇠가 서식으로 읽히지 않게 한다.
            label.supportRichText = false;
            return label;
        }

        /// <summary>글이 칸을 넘치면 잘라 내는 대신 <paramref name="smallest"/>까지 글자를 줄이게 한다. 가장 큰 크기는 지금 크기다.</summary>
        private static void FitText(Text label, int smallest)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = smallest;
            label.resizeTextMaxSize = label.fontSize;
        }

        private static GameObject AddButton(string name, Transform parent, Font font, string caption, Color back, Color text,
            Vector2 min, Vector2 max, UnityAction clicked)
        {
            Image image = UIFactory.Image(name, parent, back, min, max);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // 방향키로 창 밖의 버튼(하단 탭)으로 옮겨 가지 않게 한다.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(clicked);
            UIFactory.Label("Caption", image.transform, font, caption, 36, text, Vector2.zero, Vector2.one);
            return image.gameObject;
        }
    }
}
