using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Friends
{
    /// <summary>PDF의 친구 화면을 기존 카메라·입력 브리지 안에서 구성하는 로컬 프론트엔드입니다.</summary>
    [RequireComponent(typeof(MirrorSceneRoot))]
    public sealed class FriendsPresenter : MonoBehaviour
    {
        [SerializeField] private Font _font;
        [Tooltip("목록 화면과 확인 팝업의 그림·글꼴. Jamkkaebi/Friends/Setup Friends Art 메뉴가 넣는다.")]
        [SerializeField] private FriendsArt _art;
        [SerializeField] private FriendExhibitionRebuilder _rebuilder;
        [SerializeField] private ExhibitionPreviewScenario _visitScenario;
        [SerializeField] private string _serverBaseUrl = "";
        private JamkkaebiApiClient _server;
        private Coroutine _socialRequest;
        private bool _serverBusy;
        private int _serverRevision;
        // 요청을 보낸 순서. 지금 화면에 반영된 친구 목록과 방문 스냅샷이 각각 몇 번째로 보낸 요청의 응답인지 적어 둔다.
        // 응답이 도착한 순서가 아니라 보낸 순서로 비교해야, 두 요청이 겹쳐도 더 늦게 물어본 쪽을 새 값으로 본다.
        private int _requestClock;
        private int _listRequestedAt;
        private int _visitRequestedAt;
        private string _lookupRelation;
        public bool UsesServer => _server != null;
        public bool ServerBusy => _serverBusy;
        private Coroutine _rewardRequest;
        private bool _claimingReward;
        public ExhibitionVisitSession VisitSession => _rebuilder.Session;
        public FriendExhibitionRebuilder Rebuilder => _rebuilder;
        public ExhibitionPreviewScenario PreviewScenario { get => _visitScenario; set => _visitScenario = value; }
        private static readonly Color Paper = new Color(.98f, .98f, .96f);
        private static readonly Color Ink = new Color(.12f, .13f, .12f);
        private static readonly Color Muted = new Color(.43f, .45f, .42f);
        private static readonly Color Green = new Color(.25f, .48f, .42f);
        private static readonly Color Pale = new Color(.85f, .9f, .87f);
        private static readonly Color Line = new Color(.86f, .87f, .84f);
        private const float Width = 952;
        private MirrorSceneRoot _root;
        private RectTransform _canvas;
        // 목록·방문 HUD를 두는 가운데 1080 띠. 다시 그릴 때마다 새로 만든다.
        private RectTransform _column;
        // 알림을 두는 가운데 1080 띠. 방문 HUD·친구 추가 가리개보다 위에 그리도록 캔버스의 마지막 자식으로 둔다.
        private RectTransform _content;
        // 결과 알림(공용 토스트 모양). 다시 그려도 지우지 않는다.
        private FriendsToast _toast;
        // 방문 화면 ···의 관리 패널. 다시 그리면 함께 지워진다.
        private RectTransform _managePanel;
        // 떠 있는 확인 팝업. 다시 그리면 함께 지워질 수 있어 매 프레임 살아 있는지 본다.
        private CommonPopup _confirmPopup;
        // 확인 팝업 때문에 셸 탭 줄을 어둡게 하고 탭 이동을 잠갔는지. 이 화면이 건 것만 푼다.
        private bool _shellHeld;
        // 목록 머리의 정성 칩 글자. 보상을 받아 잔액이 바뀌면 목록을 다시 짓지 않고 이 글자만 고친다.
        private TMP_Text _jeongseongLabel;
        private MockWorkbenchBackend _mockWorkbench;
        private bool _sentRequests;
        private string _code = "";
        private FriendProfile _lookup;
        private FriendProfile _visitor;
        // 친구 전시를 받는 동안 친구 목록을 덮은 로딩 화면. 받으면 방문 화면으로 넘어간다.
        private LoadingTicket _visitLoading;
        // 방문을 시작하거나 그만둘 때마다 올린다. 로딩 화면이 다 차기 전에 방문을 그만뒀으면 방문 화면으로 넘어가지 않는다.
        private int _visitGeneration;
        // 방문을 시작해 방문 화면으로 넘어가기 전까지(전시를 받는 중, 받고 로딩 화면이 다 차기를 기다리는 중) true.
        private bool _enteringVisit;
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();
        public FriendsPreviewState State { get; private set; }
        public string Page { get; private set; } = "Friends";
        public CollectionScrollRect Scroll { get; private set; }
        public IReadOnlyDictionary<string, Button> Buttons => _buttons;
        public InputField CodeInput { get; private set; }

        /// <summary>일회성 씬 이관에서 방문 표시의 소유자를 연결합니다.</summary>
        public void ConfigureVisit(FriendExhibitionRebuilder rebuilder) => _rebuilder = rebuilder;

        /// <summary>친구 UI의 필수 참조를 검증하고 모의 화면 또는 설정된 서버 연결을 초기화합니다.</summary>
        private void Awake()
        {
            _root = GetComponent<MirrorSceneRoot>();
            if (!_font || !_root.sceneCamera || !_rebuilder)
            { Debug.LogError("친구 화면의 글꼴·카메라·방문 재구축기 참조가 필요합니다.", this); enabled = false; return; }
            _rebuilder.Changed += OnVisitChanged;
            State = new FriendsPreviewState(DateTime.Now);
            var canvas = new GameObject("Friends UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _root.sceneCamera; canvas.planeDistance = 5;
            // 셸의 바와 같은 배율로 그린다. 넓은 화면에서는 캔버스가 1080보다 넓어지므로 목록·시트·알림은 가운데 1080 띠에 둔다.
            ShellScaledCanvas.Attach(canvas);
            _canvas = (RectTransform)canvas.transform;
            UIFactory.Image("Paper", _canvas, Paper, Vector2.zero, Vector2.one);
            _root.uiRaycasters = new[] { canvas.GetComponent<GraphicRaycaster>() };
            // 정성 칩: 서버 모드는 세션 계정의 잔액, 모의 모드는 셸의 모의 작업대 잔액을 그린다.
            ServerSession.AccountChanged += ShowJeongseong;
            _mockWorkbench = SharedRecords.Current ? SharedRecords.Current.Workbench as MockWorkbenchBackend : null;
            if (_mockWorkbench != null) _mockWorkbench.JeongseongChanged += OnMockJeongseong;
            Render();
            // 셸이 있으면 셸의 공용 클라이언트를 쓴다(토큰 상태를 작업대와 하나로 둔다). 친구 씬만 단독으로 열었을 때만 직접 만든다.
            JamkkaebiApiClient client = SharedRecords.Current != null ? SharedRecords.Current.Api : ServerConnection.Create(_serverBaseUrl);
            if (client != null) ConnectServer(client);
        }

        /// <summary>진행 중인 방문·소셜 요청을 취소하고 새 인증 클라이언트로 친구 상태를 조회합니다.</summary>
        public void ConnectServer(JamkkaebiApiClient client)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            _serverRevision++;
            CancelVisit();
            if (_socialRequest != null) StopCoroutine(_socialRequest);
            _socialRequest = null; _serverBusy = false;
            _server = client;
            State.ClearForServer(); _lookup = null; Page = "Friends"; Render();
            StartSocialRequest(ReloadServer());
        }
        /// <summary>서버 모드에서 다른 소셜 요청이 없을 때 최신 친구 상태를 다시 조회합니다.</summary>
        public void RefreshServer() { if (UsesServer && !_serverBusy) StartSocialRequest(ReloadServer()); }
        /// <summary>소셜 요청의 최상위 코루틴을 시작하고 취소용 핸들을 보관합니다.</summary>
        private void StartSocialRequest(IEnumerator request)
        { _socialRequest = StartCoroutine(RunSocialRequest(request)); }
        /// <summary>중첩 조회·알림까지 요청 소유권을 유지하고 최상위 요청 종료 시 핸들을 해제합니다.</summary>
        private IEnumerator RunSocialRequest(IEnumerator request)
        {
            int revision = _serverRevision;
            _serverBusy = true;
            try { yield return request; }
            finally { if (revision == _serverRevision) { _serverBusy = false; _socialRequest = null; } }
        }
        /// <summary>친구·요청·추천·차단 응답을 모두 받은 뒤 화면 상태를 한 번에 교체합니다.</summary>
        private IEnumerator ReloadServer(Action<bool> completed = null)
        {
            int revision = _serverRevision;
            int requestedAt = ++_requestClock;
            var server = _server;
            string[] paths = { "/api/friends", "/api/friend-requests?direction=RECEIVED", "/api/friend-requests?direction=SENT", "/api/friends/recommendations", "/api/blocks" };
            var data = new JToken[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                ServerApiResult result = null;
                yield return server.Send("GET", paths[i], null, value => result = value);
                if (revision != _serverRevision) yield break;
                if (!result.Success) { Render(); Notify(result.Code + ": " + result.Message); completed?.Invoke(false); yield break; }
                data[i] = result.Data;
            }
            FriendsPreviewState mapped = null;
            try { mapped = FriendsServerMapper.Create(data[0], data[1], data[2], data[3], data[4]); }
            catch (Exception) { Render(); Notify("친구 응답 형식이 올바르지 않아요."); }
            if (mapped != null)
            {
                State = mapped;
                _listRequestedAt = requestedAt;
                if (_visitor != null)
                    _visitor = State.Friends.FirstOrDefault(p => FriendsPreviewState.NormalizeCode(p.Code) == FriendsPreviewState.NormalizeCode(_visitor.Code)) ?? _visitor;
                Render();
            }
            completed?.Invoke(mapped != null);
        }
        /// <summary>중복 변경을 차단하고 서버 상태 변경 요청을 최상위 소셜 작업으로 시작합니다.</summary>
        private void ChangeServer(string method, string path, JObject body = null, Action succeeded = null)
        {
            if (_serverBusy) { Notify("이전 요청을 처리 중이에요."); return; }
            StartSocialRequest(ChangeServerRoutine(method, path, body, succeeded));
        }
        /// <summary>
        /// 변경 요청의 응답이 정성을 주는 것(방문 보상, 선물의 <c>jeongseongGained</c>)인지 봅니다. 실패한 응답과 그 값이 없는 응답(친구 요청, 차단 등)은 아닙니다.
        /// </summary>
        internal static bool GrantsJeongseong(ServerApiResult result) =>
            result != null && result.Success && result.Data is JObject data && data["jeongseongGained"] != null;

        /// <summary>상태 변경 성공 후 목록을 다시 읽고 결과를 알립니다. 실패한 변경은 자동 재시도하지 않습니다.</summary>
        private IEnumerator ChangeServerRoutine(string method, string path, JObject body, Action succeeded)
        {
            int revision = _serverRevision;
            ServerApiResult result = null;
            yield return _server.Send(method, path, body, value =>
            {
                result = value;
                // 방문 보상과 선물은 정성을 준다. 잔액은 프로필에서만 오므로 받은 양을 더하지 않고 다시 조회하게 한다.
                // 화면이 그사이 다른 요청으로 넘어갔어도(아래의 세대 검사) 받은 응답이면 알린다.
                if (GrantsJeongseong(value)) ServerSession.MarkProfileStale(_server);
            });
            if (revision != _serverRevision) yield break;
            // 재화 요청은 네트워크 실패 시 자동 재시도하지 않습니다. 성공 후 서버 상태를 다시 읽습니다.
            if (result.Success)
            {
                succeeded?.Invoke();
                _lookup = null;
                bool reloaded = false;
                yield return ReloadServer(value => reloaded = value);
                if (revision != _serverRevision) yield break;
                string message = result.Message + (result.Data?["jeongseongGained"] != null ? " (정성 +" + (int)result.Data["jeongseongGained"] + ")" : "");
                Notify(reloaded ? message : message + " · 요청은 완료됐지만 목록을 갱신하지 못했어요.");
            }
            else { Render(); Notify(result.Code + ": " + result.Message); }
        }
        /// <summary>현재 모드에 따라 친구 요청을 서버에 보내거나 모의 상태에 반영합니다.</summary>
        private void RequestFriend(FriendProfile profile)
        {
            if (UsesServer) { ChangeServer("POST", "/api/friend-requests", new JObject { ["friendCode"] = FriendsPreviewState.NormalizeCode(profile.Code) }); return; }
            bool sent = State.Request(profile); Render(); Notify(sent ? "친구 요청을 보냈어요." : "요청을 보낼 수 없어요.");
        }
        /// <summary>받은 요청 수락·거절 또는 보낸 요청 취소를 현재 모드의 상태에 반영합니다.</summary>
        private void ActOnRequest(FriendProfile profile, string action)
        {
            if (UsesServer)
            {
                ChangeServer(action == "cancel" ? "DELETE" : "POST", "/api/friend-requests/" + FriendsServerMapper.CodePath(profile.Code) + (action == "cancel" ? "" : "/" + action)); return;
            }
            if (action == "cancel") State.Sent.Remove(profile);
            else if (action == "reject") State.Received.Remove(profile);
            else State.Accept(profile);
            Render();
        }
        /// <summary>친구를 차단하고 모의 모드에서는 친구 목록 화면으로 돌아갑니다.</summary>
        private void BlockFriend(FriendProfile profile)
        {
            if (UsesServer)
            {
                string code = FriendsPreviewState.NormalizeCode(profile.Code);
                ChangeServer("POST", "/api/blocks", new JObject { ["friendCode"] = code }, () =>
                {
                    if (VisitingFriend(code)) Show("Friends");
                });
                return;
            }
            State.Block(profile); Show("Friends");
        }
        /// <summary>
        /// 친구 관계를 끊습니다. 차단과 달리 다시 친구 요청을 주고받을 수 있습니다. 서버에는 한 번만 보내고 실패해도 다시 보내지 않습니다.
        /// </summary>
        private void RemoveFriend(FriendProfile profile)
        {
            if (UsesServer)
            {
                string code = FriendsPreviewState.NormalizeCode(profile.Code);
                // 삭제가 확인되면 목록에서 먼저 뺀다. 뒤이은 목록 조회가 실패해도 지운 친구와 그 버튼이 남지 않는다.
                ChangeServer("DELETE", "/api/friends/" + FriendsServerMapper.CodePath(profile.Code), null,
                    () =>
                    {
                        State.Friends.RemoveAll(friend => FriendsPreviewState.NormalizeCode(friend.Code) == code);
                        // 답을 기다리는 사이 그 친구의 전시에 들어가 있었거나 받는 중이었으면 나온다. 친구가 아닌 사람의 방문 화면과 보상·선물 버튼을 남기지 않는다.
                        if (VisitingFriend(code)) Show("Friends");
                    });
                return;
            }
            bool removed = State.Remove(profile);
            // 방문 화면의 관리 패널에서 지웠으면 그 친구의 전시관에서 나와 목록으로 돌아간다.
            if (VisitingFriend(FriendsPreviewState.NormalizeCode(profile.Code))) Show("Friends"); else Render();
            Notify(removed ? "친구를 삭제했어요." : "이미 친구가 아니에요.");
        }
        /// <summary>친구 삭제를 한 번 더 묻는 문구입니다.</summary>
        /// <summary>
        /// 친구 삭제를 한 번 더 묻고, 확인하면 삭제한다. 방문 화면의 관리 패널이 부른다(목록 줄에는 삭제 버튼이 없다).
        /// </summary>
        internal void ConfirmRemoval(FriendProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            Confirm("친구 삭제", RemoveConfirmation(profile.Name), "삭제", () => RemoveFriend(profile));
        }
        internal static string RemoveConfirmation(string name) =>
            name + "님을 친구에서 삭제할까요?\n다시 친구가 되려면 친구 요청을 새로 보내야 해요.";
        /// <summary>차단을 해제하되 이전 친구 관계를 자동으로 복원하지 않습니다.</summary>
        private void UnblockFriend(FriendProfile profile)
        {
            if (UsesServer) { ChangeServer("DELETE", "/api/blocks/" + FriendsServerMapper.CodePath(profile.Code)); return; }
            State.Blocked.Remove(profile); Render(); Notify("차단을 해제했어요.");
        }
        /// <summary>친구 코드를 조회하고 입력이나 화면이 바뀌지 않았을 때만 검색 결과를 표시합니다.</summary>
        private IEnumerator LookupServer(string code)
        {
            ServerApiResult result = null;
            yield return _server.Send("GET", "/api/friends/lookup/" + FriendsServerMapper.CodePath(code), null, value => result = value);
            if (Page != "Add" || FriendsPreviewState.NormalizeCode(_code) != FriendsPreviewState.NormalizeCode(code)) yield break;
            _lookup = null;
            if (result.Success)
            {
                try { _lookup = FriendsServerMapper.Lookup(result.Data, State); _lookupRelation = (string)result.Data["relation"]; }
                catch (Exception) { Notify("친구 조회 응답 형식이 올바르지 않아요."); yield break; }
                Render();
            }
            else { Render(); Notify(result.Code + ": " + result.Message); }
        }

        /// <summary>알림 수명을 처리하고 모의 일일 초기화와 방문 NPC의 임시 이동을 갱신합니다.</summary>
        private void Update()
        {
            _toast?.Tick(Time.unscaledDeltaTime);
            if (State != null && State.RefreshDay(DateTime.Now)) Render();
            SyncShellDim();

        }

        /// <summary>요청한 내부 페이지를 표시하고 방문 페이지를 떠날 때 진행 중인 방문을 취소합니다.</summary>
        public void Show(string page)
        {
            if (page != "Visit") CancelVisit();
            Page = page; Render();
        }

        /// <summary>방문 조회·보상 코루틴을 취소하고 응답 세대와 방문 화면 데이터를 초기화합니다.</summary>
        private void CancelVisit()
        {
            _visitGeneration++;
            _enteringVisit = false;
            LoadingTicket loading = _visitLoading;
            _visitLoading = null;
            loading?.Cancel();
            if (_rewardRequest != null) StopCoroutine(_rewardRequest);
            _rewardRequest = null; _claimingReward = false;
            if (_rebuilder) _rebuilder.Leave();
        }
        /// <summary>
        /// 확인 팝업의 어두운 막은 친구 씬 안에만 그려진다. 떠 있는 동안 셸의 하단 탭 줄도 같은 세기로 어둡게 하고 탭 이동을 잠근다
        /// (뽑기 창과 같은 방식). 방문 중에는 탭 줄이 이미 숨어 있어 건드리지 않는다. 걸면 탭 줄이 다시 보여 화면 높이가 바뀌기 때문이다.
        /// </summary>
        private void SyncShellDim()
        {
            bool want = _confirmPopup != null && _confirmPopup.Root && Page != "Visit" && isActiveAndEnabled;
            if (want == _shellHeld || !_root) return;
            _shellHeld = want;
            _root.SetNavigationLocked(want);
            _root.SetShellDim(want ? CommonPopup.DimAlpha : 0);
        }

        private void OnDisable() => SyncShellDim();

        /// <summary>종료 시 요청과 방문 이벤트 구독을 정리합니다.</summary>
        private void OnDestroy()
        {
            if (_rebuilder) { _rebuilder.Changed -= OnVisitChanged; }
            ServerSession.AccountChanged -= ShowJeongseong;
            if (_mockWorkbench != null) _mockWorkbench.JeongseongChanged -= OnMockJeongseong;
            CancelVisit(); if (_socialRequest != null) StopCoroutine(_socialRequest);
        }

        /// <summary>
        /// 현재 친구 코드를 해석하고 재구축기에서 새 방문을 시작합니다.
        /// 전시를 받는 동안 지금 화면(친구 목록)을 그대로 두고 공용 로딩 화면을 덮으며, 받으면 방문 화면으로 넘어갑니다.
        /// </summary>
        public void Visit(FriendProfile profile)
        {
            var current = profile == null ? null : State.Friends.FirstOrDefault(p =>
                FriendsPreviewState.NormalizeCode(p.Code) == FriendsPreviewState.NormalizeCode(profile.Code));
            if (current == null) { Notify("현재 친구 목록에 없는 전시는 방문할 수 없어요."); return; }
            if (_rewardRequest != null) StopCoroutine(_rewardRequest);
            _rewardRequest = null; _claimingReward = false;
            _visitor = current;
            // 앞서 받던 방문이 있으면 그 로딩은 끝내고 새로 시작한다. 재구축기가 바로 알려 올 수 있어 방문을 시작하기 전에 띄운다.
            _visitGeneration++;
            _enteringVisit = true;
            LoadingTicket previous = _visitLoading;
            _visitLoading = LoadingOverlay.Begin(this);
            previous?.Cancel();
            IExhibitionBackend backend = UsesServer ? new ServerExhibitionBackend(_server) : new MockExhibitionBackend(_visitScenario);
            _visitRequestedAt = ++_requestClock;
            _rebuilder.Visit(current.Code, backend);
        }

        /// <summary>공용 선택기의 선택·해제 상태를 유지하며 최신 방문 세션을 표시합니다.</summary>
        private void OnVisitChanged()
        {
            if (_visitLoading != null)
            {
                if (VisitSession.Loading) return;
                LoadingTicket loading = _visitLoading;
                _visitLoading = null;
                if (string.IsNullOrEmpty(VisitSession.Error))
                {
                    int generation = _visitGeneration;
                    loading.Complete(() =>
                    {
                        if (generation != _visitGeneration) return;
                        // 전시를 받는 사이 친구 목록을 새로 받아 그 사람이 빠졌으면 들어가지 않는다(보상·선물 버튼을 남기지 않는다).
                        if (!IsFriend(_visitor))
                        {
                            CancelVisit();
                            Render(); Notify("현재 친구 목록에 없는 전시는 방문할 수 없어요.");
                            return;
                        }
                        _enteringVisit = false;
                        Page = "Visit"; Render();
                    });
                    return;
                }
                // 받지 못했다. 방문 화면에 들어가 있지 않았으면 넘어가지 않고 지금 화면에 이유를 알린다.
                loading.Cancel();
                _enteringVisit = false;
                if (Page != "Visit")
                {
                    string error = VisitSession.Error;
                    CancelVisit();
                    Render(); Notify(error);
                    return;
                }
            }
            if (Page != "Visit") return;
            Render();
        }

        /// <summary>지금 친구 목록에 있는 사람인지.</summary>
        private bool IsFriend(FriendProfile profile) => profile != null && State.Friends.Any(friend =>
            FriendsPreviewState.NormalizeCode(friend.Code) == FriendsPreviewState.NormalizeCode(profile.Code));

        /// <summary>그 친구의 전시를 보고 있거나 들어가는 중인지.</summary>
        private bool VisitingFriend(string code) =>
            (Page == "Visit" || _enteringVisit) && _visitor != null && FriendsPreviewState.NormalizeCode(_visitor.Code) == code;


        /// <summary>전시 로딩·중복 수령을 차단하고 방문 보상을 별도 명령으로 요청합니다.</summary>
        private void ClaimReward(FriendProfile profile)
        {
            if (_claimingReward || VisitSession.Loading || VisitSession.Scene == null || State.VisitClaimed) return;
            if (UsesServer) { ChangeServer("POST", "/api/friends/" + FriendsServerMapper.CodePath(profile.Code) + "/visit-reward", succeeded: () => { State.MarkServerVisitClaimed(); Render(); }); return; }
            _claimingReward = true; Render();
            _rewardRequest = StartCoroutine(LoadReward(profile));
        }
        /// <summary>방문 보상 결과를 화면에 알리고 보상 요청의 진행 상태를 해제합니다.</summary>
        private IEnumerator LoadReward(FriendProfile profile)
        {
            IExhibitionBackend backend = UsesServer ? new ServerExhibitionBackend(_server) : new MockExhibitionBackend(_visitScenario, State);
            yield return backend.ClaimVisitReward(profile.Code, gained =>
            {
                _claimingReward = false; Render();
                Notify(gained > 0 ? "방문 보상을 받았어요. (미리보기)" : "오늘의 방문 보상을 이미 받았어요.");
            }, error => { _claimingReward = false; Render(); Notify(error); });
            _rewardRequest = null;
        }

        /// <summary>기존 내부 UI를 제거하고 현재 페이지를 다시 구성하며 미러 입력과 레이어를 연결합니다.</summary>
        private void Render()
        {
            if (Scroll) Scroll.StopMovement();
            for (int i = _canvas.childCount - 1; i >= 1; i--)
            {
                var child = _canvas.GetChild(i).gameObject;
                if (_toast != null && child == _toast.Layer.gameObject) continue;
                child.SetActive(false); Destroy(child);
            }
            _buttons.Clear(); CodeInput = null; _managePanel = null;
            Scroll = null; _jeongseongLabel = null;
            bool visiting = Page == "Visit";
            // 친구 목록(과 그 위의 추가 시트)은 새 목록 화면으로 그린다. 요청·추천·차단은 아직 이전 화면이다.
            bool list = Page == "Friends" || Page == "Add";
            _canvas.GetChild(0).gameObject.SetActive(!visiting);
            _canvas.GetChild(0).GetComponent<Image>().color = list ? FriendsListView.Background : Paper;
            _canvas.GetComponent<Canvas>().sortingOrder = visiting ? 3000 : 0;
            // 목록과 방문 HUD는 가운데 1080 띠 안에 그린다(넓은 화면에서 한쪽으로 몰리지 않는다).
            _column = DesignUI.Column("Column", _canvas);
            _content = visiting ? UIFactory.Rect("Visit HUD", _column, Vector2.zero, Vector2.one,
                new Vector2(64, 0), new Vector2(-64, 0)) : list ? null : MakeScroll(_column, 24, 0);
            if (Page == "Visit") BuildVisit();
            else if (list)
            {
                BuildFriendList();
                if (Page == "Add") BuildAddSheet();
            }
            else if (Page == "Blocked") BuildBlocked();
            else
            {
                BuildHeader();
                if (Page == "Requests") BuildRequests();
                else BuildRecommendations();
            }
            // 알림은 목록·방문 화면보다 위에 둔다(확인 팝업은 그 뒤에 열려 알림보다 위다).
            _toast ??= new FriendsToast(_canvas, _art && _art.Popup ? _art.Popup.BodyFont : null);
            _toast.Layer.SetAsLastSibling();
            MirrorSceneRoot.SetLayer(_canvas, gameObject.layer);
            Canvas.ForceUpdateCanvases(); if (Scroll) Scroll.verticalNormalizedPosition = 1;
        }

        /// <summary>친구 화면용 세로 스크롤을 만들고 가로 드래그는 공통 탭 전환에 맡깁니다.</summary>
        private RectTransform MakeScroll(Transform parent, float bottom, float top, float side = 64)
        {
            var viewport = UIFactory.Rect("Friends Scroll", parent, Vector2.zero, Vector2.one,
                new Vector2(side, bottom), new Vector2(-side, -top));
            var hit = viewport.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            Scroll = viewport.gameObject.AddComponent<CollectionScrollRect>();
            Scroll.horizontal = false; Scroll.vertical = true; Scroll.movementType = ScrollRect.MovementType.Clamped;
            Scroll.scrollSensitivity = 35; Scroll.decelerationRate = .08f;
            var body = UIFactory.Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            body.pivot = new Vector2(.5f, 1); body.sizeDelta = new Vector2(0, 1550);
            Scroll.viewport = viewport; Scroll.content = body; return body;
        }

        /// <summary>친구 코드·목록 수·내부 탭과 서버 새로고침 조작을 구성합니다.</summary>
        private void BuildHeader()
        {
            Label("Title", _content, UsesServer ? "친구 · 서버" : "친구 · 모의", 44, Ink, 0, 44, 450, 62);
            if (UsesServer) Button("ServerRefresh", _content, "새로고침", 480, 40, 160, 68, RefreshServer, false);
            Label("Count", _content, $"친구 {State.Friends.Count} / {State.FriendLimit}", 28, Muted, 650, 44, 302, 62, TextAnchor.MiddleRight);
            Label("Introduction", _content, "서로의 전시를 둘러보는 곳", 27, Muted, 0, 112, Width, 45);
            Box("Accent", _content, Green, 0, 178, 60, 4);
            var codeCard = Box("My Code Card", _content, Color.white, 0, 222, Width, 144);
            Border(codeCard);
            Label("Code Label", codeCard.transform, "내 친구 코드", 25, Muted, 32, 24, 390, 40);
            Label("Own Code", codeCard.transform, State.MyCode, 36, Ink, 32, 69, 470, 52);
            Button("Copy", codeCard.transform, "복사", 562, 29, 105, 88, () => CopyCode(), false);
            Button("Add", codeCard.transform, "+ 코드로 추가", 692, 29, 226, 88, () => Show("Add"));
            string[] pages = { "Friends", "Requests", "Recommendations" };
            string[] captions = { $"친구 {State.Friends.Count}", $"요청함 {State.Received.Count}", "오늘의 추천" };
            for (int i = 0; i < 3; i++)
            {
                string page = pages[i];
                var tab = Button("Tab_" + page, _content, captions[i], i * Width / 3, 404, Width / 3, 90, () => Show(page), false, Page == page ? Ink : Muted);
                tab.GetComponent<Outline>().enabled = false;
                Box("Tab Rule", _content, Page == page ? Green : Line, i * Width / 3, 495, Width / 3, Page == page ? 4 : 2);
            }
        }

        /// <summary>
        /// 새 목록 화면: 위에 고정한 제목·칩·탭·오늘 현황과, 그 아래에서 스크롤되는 친구 알약 줄.
        /// 줄을 누르면 방문하고 선물 상자를 누르면 선물을 묻는다. 삭제·차단은 방문 화면의 관리 패널에서 한다.
        /// </summary>
        private void BuildFriendList()
        {
            int tab = Math.Max(0, Array.IndexOf(FriendsListView.TabPages, Page));
            var header = new FriendsListHeader(State.ReceivedGifts, KnownJeongseong(), tab, State.Received.Count,
                State.Friends.Count, State.FriendLimit, State.VisitClaimed, State.GiftRecipient != null);
            _jeongseongLabel = FriendsListView.BuildHeader(_column, _art, header, Show, Register);
            _content = MakeScroll(_column, 0, FriendsListView.HeaderHeight, 0);
            float y = 0;
            foreach (var profile in State.Friends)
            {
                bool giftable = !profile.GiftFull && State.GiftRecipient == null && (!UsesServer || profile.GiftState == "AVAILABLE");
                FriendsListView.BuildRow(_content, _art, AvatarLookOf, profile, y, State.Visited.Contains(profile.Code), giftable,
                    () => Visit(profile), () => Gift(profile), Register);
                y += FriendsListView.RowStep;
            }
            if (State.Friends.Count == 0) FriendsListView.BuildEmpty(_content, _art, UsesServer && _serverBusy ? "친구 목록을 불러오는 중이에요." : "아직 친구가 없어요.\n추가 탭에서 친구 코드로 요청해 보세요.");
            Height(FriendsListView.ContentHeight(State.Friends.Count));
        }

        /// <summary>목록 뷰가 만든 버튼을 이름으로 찾을 수 있게 적어 둔다.</summary>
        private void Register(string id, Button button) => _buttons[id] = button;

        /// <summary>친구가 고른 도깨비의 동그란 프로필 재료. 셸이 없으면(친구 씬만 열었을 때) 바탕 없이 그림만 찾는다.</summary>
        private AvatarLook AvatarLookOf(int? spiritId) => AccountProfile.FindLook(spiritId, _art ? _art.Portraits : null,
            WorkbenchRelicSeed.Instance, SharedRecords.Current ? SharedRecords.Current.SealMediums : null);

        /// <summary>지금 아는 정성 잔액. 서버 모드는 세션 계정의 값, 모의 모드는 모의 작업대의 값이며 모르면 null.</summary>
        private int? KnownJeongseong() => UsesServer ? ServerSession.Account?.Jeongseong : _mockWorkbench?.Jeongseong;

        /// <summary>정성 칩 글자만 지금 잔액으로 고친다.</summary>
        private void ShowJeongseong()
        {
            if (!_jeongseongLabel) return;
            int? amount = KnownJeongseong();
            _jeongseongLabel.text = amount.HasValue ? ProfileBar.FormatJeongseong(amount.Value) : "-";
        }

        private void OnMockJeongseong(int _) => ShowJeongseong();

        /// <summary>받은·보낸 요청 목록과 수락·거절·취소 버튼을 구성합니다.</summary>
        private void BuildRequests()
        {
            Button("Received", _content, $"받은 요청 {State.Received.Count}/20", 0, 535, 275, 72, () => { _sentRequests = false; Render(); }, !_sentRequests);
            Button("Sent", _content, $"보낸 요청 {State.Sent.Count}/10", 293, 535, 275, 72, () => { _sentRequests = true; Render(); }, _sentRequests);
            Label("Expiry", _content, "요청은 14일이 지나면 자동으로 사라져요.", 25, Muted, 0, 626, Width, 46);
            float y = 712;
            foreach (var profile in _sentRequests ? State.Sent : State.Received)
            {
                Avatar(_content, profile, 0, y, 88);
                Label("Name", _content, profile.Name, 31, Ink, 112, y - 10, 475, 48);
                Label("Stats", _content, $"<color=#B9483E>연속 {profile.Streak}일</color> · 수집률 {profile.CollectionPercent}%", 25, Muted, 112, y + 40, 515, 43);
                Label("Time", _content, _sentRequests ? "요청 보냄 · 14일 동안 유지" : profile.LastSeen, 23, Muted, 112, y + 84, 525, 42);
                if (_sentRequests)
                    Button("Cancel_" + profile.Code, _content, "취소", 844, y + 12, 108, 72, () => ActOnRequest(profile, "cancel"), false);
                else
                {
                    Button("Reject_" + profile.Code, _content, "거절", 735, y + 12, 98, 72, () => ActOnRequest(profile, "reject"), false);
                    Button("Accept_" + profile.Code, _content, "수락", 844, y + 12, 108, 72, () => ActOnRequest(profile, "accept"));
                }
                Box("Divider", _content, Line, 0, y + 141, Width, 1); y += 178;
            }
            if ((_sentRequests ? State.Sent : State.Received).Count == 0) Label("Empty", _content, "아직 요청이 없어요.", 29, Muted, 0, 735, Width, 80, TextAnchor.MiddleCenter);
            Height(Math.Max(1150, y + 60));
        }

        /// <summary>추천 프로필과 시대별 복원 현황을 표시하고 중복 요청을 차단합니다.</summary>
        private void BuildRecommendations()
        {
            Label("Intro", _content, $"최근 접속한 사람 중 매일 3명을 골라 드려요 · 남은 추천 {State.RemainingRecommendations}", 25, Ink, 0, 525, Width, 54);
            Label("Reset", _content, "자정에 새로 채워짐", 22, Muted, 0, 585, Width, 38, TextAnchor.MiddleRight);
            float y = 644;
            foreach (var profile in State.Recommendations)
            {
                var card = Box("Recommendation", _content, Color.white, 0, y, Width, 300); Border(card);
                Avatar(card.transform, profile, 32, 32, 96);
                Label("Name", card.transform, profile.Name, 33, Ink, 154, 37, 430, 48);
                Label("Stats", card.transform, $"연속 {profile.Streak}일 · 수집률 {profile.CollectionPercent}%", 25, Muted, 154, 89, 455, 43);
                var button = Button("Recommend_" + profile.Code, card.transform, (State.Sent.Contains(profile) || profile.Requested) ? "요청 보냄" : State.Friends.Contains(profile) ? "친구" : "친구 요청", 720, 42, 200, 80,
                    () => RequestFriend(profile));
                button.interactable = !State.Sent.Contains(profile) && !profile.Requested && !State.Friends.Contains(profile) && !State.Blocked.Contains(profile);
                Restoration(card.transform, profile, 160); y += 326;
            }
            Height(y + 50);
        }

        /// <summary>코드 입력·조회·요청과 공유 준비 상태를 표시하는 추가 시트를 구성합니다.</summary>
        private void BuildAddSheet()
        {
            var overlay = UIFactory.Image("Sheet Shade", _canvas, new Color(0, 0, 0, .38f), Vector2.zero, Vector2.one).rectTransform;
            overlay.GetComponent<Image>().raycastTarget = true;
            var sheet = UIFactory.Image("Add Friend Sheet", DesignUI.Column("Column", overlay), Paper, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -180)).rectTransform;
            var body = MakeScroll(sheet, 24, 0);
            Box("Handle", body, Line, 435, 20, 82, 7);
            Label("Sheet Title", body, "친구 추가", 39, Ink, 0, 68, 640, 62);
            Button("CloseAdd", body, "×", 870, 64, 82, 70, () => Show("Friends"), false, Ink);
            Label("Code Label", body, "친구 코드", 26, Muted, 0, 151, Width, 43);
            var field = Box("Code Input", body, Color.white, 0, 206, 796, 96); Border(field, Ink);
            field.raycastTarget = true;
            CodeInput = field.gameObject.AddComponent<InputField>();
            var inputText = Label("Input Text", field.transform, _code, 36, Ink, 27, 12, 740, 72);
            CodeInput.textComponent = inputText; CodeInput.characterLimit = 32;
            CodeInput.contentType = InputField.ContentType.Standard; CodeInput.lineType = InputField.LineType.SingleLine;
            var placeholder = Label("Placeholder", field.transform, "H2RX-9KTA", 33, Muted, 27, 12, 740, 72);
            CodeInput.placeholder = placeholder; CodeInput.text = _code;
            CodeInput.onValueChanged.AddListener(value =>
            {
                _code = value; _lookup = null;
                if (_buttons.TryGetValue("Lookup", out var lookup)) lookup.interactable = FriendsPreviewState.IsValidCode(value);
                if (_buttons.TryGetValue("SendRequest", out var request)) request.interactable = false;
            });
            var lookupButton = Button("Lookup", body, "조회", 814, 206, 138, 96, Lookup);
            lookupButton.interactable = FriendsPreviewState.IsValidCode(_code);
            Label("Hint", body, "영문·숫자 8자리를 모두 입력하면 조회할 수 있어요.", 23, Muted, 0, 318, Width, 44);
            if (_lookup != null)
            {
                var card = Box("Lookup Result", body, Color.white, 0, 388, Width, 550); Border(card);
                Avatar(card.transform, _lookup, 35, 40, 120);
                Label("Name", card.transform, _lookup.Name, 35, Ink, 184, 36, 650, 52);
                Label("Code", card.transform, _lookup.Code, 26, Muted, 184, 94, 650, 42);
                Label("Stats", card.transform, $"연속 {_lookup.Streak}일 · 수집률 {_lookup.CollectionPercent}%", 25, Muted, 184, 139, 650, 42);
                Restoration(card.transform, _lookup, 214);
                Label("Request Hint", card.transform, "상대가 수락하면 친구가 돼요. 요청은 14일 동안 유지돼요.", 24, Muted, 35, 355, 883, 50);
                var profile = _lookup;
                bool friend = State.Friends.Contains(profile), sent = State.Sent.Contains(profile);
                var request = Button("SendRequest", card.transform, friend ? "이미 친구예요" : sent ? "요청 보냄" : "친구 요청 보내기", 35, 433, 882, 90,
                    () => RequestFriend(profile));
                request.interactable = !friend && !sent && (!UsesServer || (_lookupRelation != "SELF" && _lookupRelation != "FRIEND" && _lookupRelation != "REQUEST_SENT"));
            }
            else Label("Empty Search", body, UsesServer ? "친구 코드를 조회해 보세요." : "친구 코드를 조회해 보세요.\n샘플 코드: G2RY-4ABC", 28, Muted, 0, 423, Width, 145, TextAnchor.MiddleCenter);
            Box("Rule", body, Line, 0, 1095, Width, 2);
            Label("Share Hint", body, "내 코드를 알려 주세요", 25, Muted, 0, 1128, 510, 48);
            Label("Own Code", body, State.MyCode, 33, Ink, 540, 1128, 412, 48, TextAnchor.MiddleRight);
            Button("ShareCopy", body, "코드 복사", 0, 1205, 300, 86, CopyCode, false);
            Button("ShareLink", body, "링크 공유", 326, 1205, 300, 86, () => Notify("공유 링크는 서버 연결 후 사용할 수 있어요."), false);
            Button("ShareQR", body, "QR 코드", 652, 1205, 300, 86, () => Notify("QR 공유는 초대 링크가 정해진 뒤 연결할 예정이에요."), false);
            body.sizeDelta = new Vector2(0, 1340);
        }

        /// <summary>유효한 입력 코드만 조회하고 현재 모드의 검색 결과를 표시합니다.</summary>
        private void Lookup()
        {
            if (!FriendsPreviewState.IsValidCode(_code)) return;
            if (UsesServer) { if (!_serverBusy) StartSocialRequest(LookupServer(_code)); return; }
            _lookup = State.Find(_code); Render();
            if (_lookup == null) Notify(FriendsPreviewState.NormalizeCode(_code) == FriendsPreviewState.NormalizeCode(State.MyCode) ? "내 코드는 추가할 수 없어요." : "조회할 수 있는 친구가 없어요.");
        }

        /// <summary>
        /// 오늘 이 친구에게 상자를 선물했는지. 방문 화면의 선물 버튼 글자를 정한다.
        /// </summary>
        /// <remarks>
        /// 모의 모드는 선물한 친구의 코드를 <paramref name="giftRecipient"/>에 적어 두지만, 서버 모드에서는 그 값이
        /// 받는 사람과 무관한 표시("SERVER_SENT")라 코드와 비교할 수 없다. 서버 모드는 서버가 친구별로 알려 주는
        /// 선물 상태(SENT = 이 친구에게 보냄)를 본다. 선물 직후에는 목록 재조회로 프로필이 먼저 바뀌고,
        /// 방문 스냅샷은 다시 방문해야 바뀌므로 둘 중 하나라도 SENT면 보낸 것으로 본다.
        /// 단, 목록보다 오래된 스냅샷의 값은 호출하는 쪽이 넘기지 않는다(CurrentSnapshotGiftState).
        /// 선물은 성공했는데 목록 재조회가 실패하면 둘 다 옛 값이므로, 이 화면이 방금 보낸 친구의 코드도 함께 본다.
        /// </remarks>
        /// <param name="snapshotGiftState">방문 응답의 선물 상태. 아직 불러오지 못했으면 null.</param>
        /// <param name="serverGiftCode">서버 모드에서 이 화면이 방금 선물한 친구의 코드(정규화). 없으면 null.</param>
        internal static bool GiftSentTo(FriendProfile profile, string giftRecipient, bool usesServer, string snapshotGiftState, string serverGiftCode = null)
        {
            if (profile == null) return false;
            if (!usesServer) return giftRecipient == profile.Code;
            if (profile.GiftState == "SENT" || snapshotGiftState == "SENT") return true;
            return !string.IsNullOrEmpty(serverGiftCode) && FriendsPreviewState.NormalizeCode(profile.Code) == serverGiftCode;
        }
        /// <summary>
        /// 방문 스냅샷의 선물 상태를 믿어도 되는지 가린다. 방문을 요청한 뒤에 요청한 친구 목록이 화면에 반영돼 있으면
        /// 목록 쪽이 더 새 값이므로 스냅샷의 값은 쓰지 않는다(null). 비교는 응답이 도착한 순서가 아니라 요청을 보낸 순서로 한다.
        /// </summary>
        /// <remarks>
        /// 방문 화면을 연 채로 날짜가 바뀐 뒤 보상을 받으면 목록은 오늘 값(AVAILABLE)으로 다시 오는데
        /// 스냅샷은 어제의 SENT 그대로다. 이때 스냅샷을 믿으면 오늘 보내지 않았는데 "보냄"으로 그려진다.
        /// </remarks>
        /// <param name="visitRequestedAt">방문 요청을 보낸 순번.</param>
        /// <param name="listRequestedAt">지금 화면에 반영된 친구 목록의 요청을 보낸 순번.</param>
        internal static string CurrentSnapshotGiftState(string snapshotGiftState, int visitRequestedAt, int listRequestedAt) =>
            visitRequestedAt > listRequestedAt ? snapshotGiftState : null;

        /// <summary>방문 소유자·객체·선택 정보·오류와 보상·선물 조작을 스냅샷 상태에 맞게 표시합니다.</summary>
        private void BuildVisit()
        {
            var scene = VisitSession.Scene;
            var visibleProfile = scene == null ? _visitor : State.Friends.FirstOrDefault(p => p.Code == scene.Snapshot.OwnerCode) ?? _visitor;
            FriendsVisitView.BuildTop(_column, _art, visibleProfile, () => Show("Friends"), () => OpenManagePanel(visibleProfile), Register);

            // 전시가 비었거나, 불러오지 못했거나, 서버가 알린 주의가 있으면 가운데에 안내한다.
            if (!string.IsNullOrEmpty(VisitSession.Error))
                FriendsVisitView.BuildStatus(_column, _art, VisitSession.Error, () => Visit(_visitor), Register);
            else if (scene != null && scene.Objects.Count == 0)
                FriendsVisitView.BuildStatus(_column, _art, "아직 전시된 도깨비와 건물이 없어요.", null, Register);
            else if (scene != null && scene.Warnings.Count > 0)
                FriendsVisitView.BuildStatus(_column, _art, scene.Warnings[0], null, Register);

            bool ready = scene != null && !VisitSession.Loading;
            bool rewardOpen = ready && !_claimingReward && !State.VisitClaimed && (!UsesServer || scene.Snapshot.VisitRewardAvailable);
            var reward = State.VisitClaimed
                ? new FriendsVisitAction("방문 보상 받음", "오늘 받았어요", false)
                : new FriendsVisitAction("방문 보상 받기", UsesServer ? "오늘 1번" : "오늘 1번 · 정성 +3", rewardOpen);
            string snapshotGiftState = scene == null ? null : CurrentSnapshotGiftState(scene.Snapshot.GiftState, _visitRequestedAt, _listRequestedAt);
            bool sent = GiftSentTo(visibleProfile, State.GiftRecipient, UsesServer, snapshotGiftState, State.ServerGiftCode);
            bool giftOpen = ready && State.GiftRecipient == null && !visibleProfile.GiftFull && (!UsesServer || scene.Snapshot.GiftState == "AVAILABLE");
            var gift = sent
                ? new FriendsVisitAction("상자 선물 보냄", "오늘 보냈어요", false)
                : new FriendsVisitAction("상자 선물하기", visibleProfile.GiftFull ? "상대의 보관함이 가득 찼어요" : "하루 1명", giftOpen);
            FriendsVisitView.BuildActions(_column, _art, reward, gift, () => ClaimReward(visibleProfile), () => Gift(visibleProfile), Register);
        }

        /// <summary>
        /// ···의 관리 패널을 아래에서 올린다. 친구 삭제·차단하기는 패널을 닫고 한 번 더 묻는다.
        /// </summary>
        private void OpenManagePanel(FriendProfile profile)
        {
            CloseManagePanel();
            _managePanel = FriendsVisitView.BuildManagePanel(_canvas, _art, AvatarLookOf, profile,
                () => { CloseManagePanel(); ConfirmRemoval(profile); },
                () => { CloseManagePanel(); Confirm("차단하기", profile.Name + "님을 차단할까요?\n차단을 해제해도 친구 관계는 돌아오지 않아요.", "차단", () => BlockFriend(profile)); },
                CloseManagePanel, Register, out RectTransform sheet);
            MirrorSceneRoot.SetLayer(_managePanel, gameObject.layer);
            FriendsVisitView.Slide(sheet, 0);
            StartCoroutine(SlideManagePanel(_managePanel, sheet));
        }

        /// <summary>관리 패널을 지운다. 없으면 아무것도 하지 않는다.</summary>
        private void CloseManagePanel()
        {
            if (!_managePanel) { _managePanel = null; return; }
            foreach (string id in new[] { "VisitRemove", "VisitBlock", "ManageClose" }) _buttons.Remove(id);
            _managePanel.gameObject.SetActive(false);
            Destroy(_managePanel.gameObject);
            _managePanel = null;
        }

        /// <summary>패널을 <see cref="ManageSlideSeconds"/> 동안 아래에서 올린다. 그 사이 패널이 닫히면 멈춘다.</summary>
        private IEnumerator SlideManagePanel(RectTransform panel, RectTransform sheet)
        {
            for (float t = 0; t < ManageSlideSeconds; t += Time.unscaledDeltaTime)
            {
                if (!panel || panel != _managePanel) yield break;
                FriendsVisitView.Slide(sheet, t / ManageSlideSeconds);
                yield return null;
            }
            if (panel && panel == _managePanel) FriendsVisitView.Slide(sheet, 1);
        }

        private const float ManageSlideSeconds = .22f;

        /// <summary>차단한 프로필과 해제 확인 조작을 표시합니다.</summary>
        private void BuildBlocked()
        {
            Button("BlockedBack", _content, "‹", 0, 36, 70, 82, () => Show("Friends"), false, Ink);
            Label("Title", _content, "차단 목록", 37, Ink, 85, 37, 650, 70);
            Label("Count", _content, State.Blocked.Count + "명", 28, Muted, 760, 37, 192, 70, TextAnchor.MiddleRight);
            var note = Box("Notice", _content, new Color(.95f, .95f, .93f), 0, 153, Width, 128);
            Label("Explanation", note.transform, "차단한 사람과는 서로 코드로 찾거나 친구 요청을 보낼 수 없어요. 해제해도 친구 관계는 돌아오지 않아요.", 25, Muted, 28, 14, 896, 102);
            float y = 325;
            foreach (var profile in State.Blocked)
            {
                Avatar(_content, profile, 0, y, 88);
                Label("Name", _content, profile.Name, 32, Ink, 112, y, 640, 46);
                Label("Code", _content, profile.Code + " · " + State.BlockLabel(profile), 25, Muted, 112, y + 51, 640, 44);
                Button("Unblock_" + profile.Code, _content, "해제", 846, y + 10, 106, 72, () => Confirm("차단 해제", "차단을 해제할까요?\n친구 관계는 자동으로 복구되지 않아요.", "해제", () => UnblockFriend(profile)), false);
                Box("Divider", _content, Line, 0, y + 119, Width, 1); y += 147;
            }
            if (State.Blocked.Count == 0) Label("Empty", _content, "차단한 사람이 없어요.", 29, Muted, 0, y, Width, 80, TextAnchor.MiddleCenter);
            Height(Math.Max(1250, y + 90));
        }

        /// <summary>선물 확인 창을 열고 현재 모드의 일일 선물 명령을 실행합니다.</summary>
        private void Gift(FriendProfile profile)
        {
            Confirm("선물하기", profile.Name + "님에게 상자를 선물할까요?\n오늘은 한 명에게 보낼 수 있어요.", "선물", () =>
            {
                if (UsesServer) { ChangeServer("POST", "/api/friends/" + FriendsServerMapper.CodePath(profile.Code) + "/gift", succeeded: () => { State.MarkServerGiftSent(profile.Code); Render(); }); return; }
                bool sent = State.SendGift(profile); Render(); Notify(sent ? "상자를 선물했어요. (미리보기)" : "오늘 선물을 보냈거나 상대의 보관함이 가득 찼어요.");
            });
        }

        /// <summary>
        /// 공용 팝업으로 한 번 더 묻고, 확인한 경우에만 지정 동작을 실행한다. 메시지의 첫 줄은 본문, 나머지 줄은 작은 안내 글이다.
        /// 버튼은 방문 관리 패널의 버튼과 같은 340×114 반원 알약을 40 간격으로 가운데에 둔다.
        /// </summary>
        private void Confirm(string title, string message, string confirm, Action action)
        {
            CommonPopupArt art = _art ? _art.Popup : null;
            CommonPopup popup = null;
            void Close()
            {
                popup?.Destroy();
                if (_confirmPopup == popup) _confirmPopup = null;
                SyncShellDim();
            }
            _confirmPopup?.Destroy();
            popup = CommonPopup.Open(_canvas, art, "Confirmation", title, ConfirmHeight, Close);
            _confirmPopup = popup;
            int split = message.IndexOf('\n');
            string text = split < 0 ? message
                : message.Substring(0, split) + "\n<size=34><color=#706969>" + message.Substring(split + 1) + "</color></size>";
            TMP_Text body = DesignUI.Text("Message", popup.Panel, art ? art.BodyFont : null, text, 40, CommonPopup.TextInk,
                CommonPopup.Width / 2, ConfirmBodyTop, CommonPopup.Width - CommonPopup.SideMargin * 2);
            // 기준선 맞춤 상자를 위 끝 기준으로 바꿔 여러 줄을 아래로 늘어뜨린다.
            body.rectTransform.sizeDelta = new Vector2(body.rectTransform.sizeDelta.x, ConfirmButtonTop - ConfirmBodyTop);
            body.rectTransform.anchoredPosition = new Vector2(body.rectTransform.anchoredPosition.x, -ConfirmBodyTop);
            body.alignment = TextAlignmentOptions.Top;
            body.lineSpacing = 18;
            body.textWrappingMode = TextWrappingModes.Normal;
            float left = (CommonPopup.Width - ConfirmButtonWidth * 2 - ConfirmButtonGap) / 2;
            ConfirmButton("Dismiss", popup.Panel, art, "그만두기", CommonPopup.HintInk, left, Close);
            // 확인을 누르면 창부터 닫는다. 요청이 바로 시작되지 못해도(앞 요청 처리 중) 창이 남지 않는다.
            ConfirmButton("Confirm", popup.Panel, art, confirm, CommonPopup.ConfirmInk, left + ConfirmButtonWidth + ConfirmButtonGap,
                () => { Close(); action(); });
            MirrorSceneRoot.SetLayer(popup.Root, gameObject.layer);
            SyncShellDim();
        }

        // 확인 팝업 배치(시안): 틀 높이 530, 본문 위 끝 210(틀 테두리 72 + 138), 버튼 위 끝 354(아래 여백 62).
        private const float ConfirmHeight = 530;
        private const float ConfirmBodyTop = 210;
        private const float ConfirmButtonTop = 354;
        // 방문 관리 패널의 '친구 삭제'·'차단하기'와 같은 크기와 간격.
        private const float ConfirmButtonWidth = 340;
        private const float ConfirmButtonGap = 40;

        /// <summary>확인 팝업의 흰 알약 버튼. 그림을 양 끝 반원으로 늘리고, 글자는 공용 버튼과 같은 Pretendard SemiBold 56이다.</summary>
        private void ConfirmButton(string id, RectTransform panel, CommonPopupArt art, string caption, Color ink, float left, Action click)
        {
            Image image = FriendsListView.Pill(id, panel, art ? art.Button : null, Color.white, left, ConfirmButtonTop,
                ConfirmButtonWidth, CommonPopup.ButtonHeight);
            Button button = DesignUI.Button(image, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text label = DesignUI.Text("Caption", image.rectTransform, art ? art.BodyFont : null, caption, 56, ink,
                ConfirmButtonWidth / 2, 77, ConfirmButtonWidth);
            label.fontWeight = FontWeight.SemiBold;
            _buttons[id] = button;
        }

        /// <summary>내 친구 코드를 실제 클립보드에 복사하고 완료를 알립니다.</summary>
        private void CopyCode() { GUIUtility.systemCopyBuffer = State.MyCode; Notify("친구 코드를 복사했어요."); }
        /// <summary>현재 화면 위에 일정 시간 표시할 결과 메시지를 갱신합니다.</summary>
        private void Notify(string message)
        {
            // 방문 화면에서는 아래쪽 보상·선물 버튼 위에 띄운다.
            _toast.Show(message, Page == "Visit" ? ToastAboveActions : ToastBottom);
        }
        // 토스트 아래 끝: 목록은 화면 아래 120(촬영 모드 토스트와 같다), 방문 화면은 아래 버튼(아래 54 + 높이 150) 위 40.
        private const float ToastBottom = 120;
        private const float ToastAboveActions = 244;
        /// <summary>내부 목록의 콘텐츠 높이를 설정해 세로 스크롤 범위를 조정합니다.</summary>
        private void Height(float height) => _content.sizeDelta = new Vector2(0, height);
        /// <summary>프로필 이름의 첫 글자를 사용하는 임시 아바타를 표시합니다.</summary>
        private void Avatar(Transform parent, FriendProfile profile, float x, float y, float size)
        {
            var avatar = Box("Avatar", parent, new Color(.55f, .7f, .65f), x, y, size, size);
            Label("Initial", avatar.transform, profile.Name.Substring(0, 1), 34, Color.white, 0, 0, size, size, TextAnchor.MiddleCenter);
        }
        /// <summary>세 시대의 복원 완료 수를 진행 표시로 구성합니다.</summary>
        private void Restoration(Transform parent, FriendProfile profile, float y)
        {
            string[] eras = { "삼국 복원", "고려 복원", "조선 복원" };
            for (int i = 0; i < 3; i++)
            {
                var cell = Box("Restoration", parent, new Color(.95f, .95f, .93f), 34 + i * 297, y, 280, 113);
                Label("Era", cell.transform, eras[i], 23, Muted, 20, 13, 250, 40);
                int count = profile.RestoredByEra[i];
                for (int j = 0; j < 3; j++) Box("Progress", cell.transform, j < count ? Green : Pale, 20 + j * 36, 65, 28, 28);
            }
        }
        /// <summary>상단 기준 위치와 크기로 UI 사각형을 생성합니다.</summary>
        private RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            return UIFactory.Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y - height), new Vector2(x + width, -y));
        }
        /// <summary>장식용 이미지를 만들고 포인터 입력을 가로채지 않도록 설정합니다.</summary>
        private Image Box(string name, Transform parent, Color color, float x, float y, float width, float height)
        {
            var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
        }
        /// <summary>이미지에 지정 색상의 테두리를 적용합니다.</summary>
        private void Border(Image image, Color? color = null)
        {
            var outline = image.gameObject.AddComponent<Outline>(); outline.effectColor = color ?? Line; outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
        /// <summary>지정 영역에 글꼴·색·정렬을 적용한 장식용 텍스트를 만듭니다.</summary>
        private Text Label(string name, Transform parent, string value, int size, Color color, float x, float y, float width, float height, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Text>();
            text.font = _font; text.text = value; text.fontSize = size; text.color = color; text.alignment = alignment;
            text.raycastTarget = false; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Noto CJK의 줄 높이가 지정한 Rect보다 커도 한 줄 제목을 생략하지 않습니다.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (name == "Title" || name == "Sheet Title" || name == "Name" || name == "Own Code" || name == "Initial") text.fontStyle = FontStyle.Bold;
            return text;
        }
        /// <summary>버튼의 표시·색상·입력 영역을 구성하고 클릭 동작을 연결합니다.</summary>
        private Button Button(string id, Transform parent, string caption, float x, float y, float width, float height, Action click, bool filled = true, Color? textColor = null)
        {
            var image = Box(id, parent, filled ? Green : Paper, x, y, width, height); image.raycastTarget = true;
            if (!filled) Border(image);
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            var label = Label("Caption", image.transform, caption, caption == "‹" ? 48 : caption == "×" ? 42 : 27, textColor ?? (filled ? Color.white : Green), 8, 0, width - 16, height, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            var colors = button.colors; colors.disabledColor = new Color(.82f, .85f, .82f); colors.pressedColor = new Color(.72f, .81f, .75f); button.colors = colors;
            _buttons[id] = button; return button;
        }
    }
}
