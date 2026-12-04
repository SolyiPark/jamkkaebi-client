using System;
using System.Collections;
using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 프로필 바를 누르면 뜨는 계정 창. 닉네임과 친구 코드, 연속 정화 성공의 최고 기록을 보이고, 친구 코드를 복사하고, 로그아웃한다.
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
    /// <item>모의 모드와 로그인하지 않은 상태에서는 로그아웃을 감춘다.</item>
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

        private static readonly Color Shade = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Sheet = new Color(0.13f, 0.15f, 0.22f, 0.97f);
        private static readonly Color Faint = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color Accent = new Color(1f, 0.93f, 0.72f, 1f);
        private static readonly Color AccentText = new Color(0.15f, 0.13f, 0.1f, 1f);
        private static readonly Color Plain = new Color(1f, 1f, 1f, 0.2f);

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

        private void OnEnable()
        {
            if (_bar) Subscribe();
        }

        private void OnDisable() => Unsubscribe();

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
            // 프로필 바가 없는 화면으로 바뀌면(탭 전환, 화면 전체를 쓰는 콘텐츠) 창도 닫는다. 로그아웃하는 중이면 끝까지 둔다.
            if (IsOpen && Step != AccountPanelStep.SigningOut && _bar && !_bar.isActiveAndEnabled) Close();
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
            Show(AccountPanelStep.Info);
        }

        /// <summary>창을 닫는다. 로그아웃하는 중에는 닫지 않는다.</summary>
        public void Close()
        {
            if (!IsOpen || Step == AccountPanelStep.SigningOut) return;
            _root.SetActive(false);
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
            _info.SetActive(info);
            _message.SetActive(!info);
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

        /// <summary>창을 프로필 바가 있는 캔버스의 맨 위에 짓는다. 캔버스를 찾지 못하면 짓지 않는다.</summary>
        private bool Build()
        {
            Canvas canvas = _bar.GetComponentInParent<Canvas>(true);
            if (!canvas)
            {
                Debug.LogError("계정 창을 지을 캔버스를 찾지 못했습니다. 프로필 바가 캔버스 아래에 있는지 확인합니다.", this);
                return false;
            }

            Font font = _bar.nickname ? _bar.nickname.font : null;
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
            Image sheet = UIFactory.Image("Sheet", _root.transform, Sheet, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.68f));
            sheet.raycastTarget = true;
            Transform body = sheet.transform;
            UIFactory.Label("Title", body, font, "계정", 52, Color.white, new Vector2(0.06f, 0.8f), new Vector2(0.94f, 0.96f));

            _info = UIFactory.Rect("Info", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            Transform rows = _info.transform;
            UIFactory.Label("Nickname Caption", rows, font, "닉네임", 34, Faint, new Vector2(0f, 0.76f), new Vector2(0.32f, 1f),
                alignment: TextAnchor.MiddleLeft);
            _nickname = UIFactory.Label("Nickname", rows, font, string.Empty, 42, Color.white, new Vector2(0.32f, 0.76f), Vector2.one,
                alignment: TextAnchor.MiddleLeft);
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

            _message = UIFactory.Rect("Message", body, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.8f)).gameObject;
            _messageText = UIFactory.Label("Text", _message.transform, font, string.Empty, 40, Color.white, Vector2.zero, Vector2.one);
            _messageText.lineSpacing = 1.2f;

            _signOut = AddButton("Sign Out", body, font, "로그아웃", Plain, Color.white, new Vector2(0.06f, 0.07f), new Vector2(0.48f, 0.25f), AskSignOut);
            _close = AddButton("Close", body, font, "닫기", Accent, AccentText, new Vector2(0.52f, 0.07f), new Vector2(0.94f, 0.25f), Close);
            _confirm = AddButton("Confirm Sign Out", body, font, "로그아웃", Accent, AccentText, new Vector2(0.06f, 0.07f), new Vector2(0.48f, 0.25f),
                ConfirmSignOut);
            _cancel = AddButton("Cancel", body, font, "취소", Plain, Color.white, new Vector2(0.52f, 0.07f), new Vector2(0.94f, 0.25f), CancelSignOut);
            return true;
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
