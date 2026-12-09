using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common.Audio;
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
        // 친구 목록 전체 조회(ReloadServer)가 도는 중인지와, 마지막 조회가 실패했는지. 빈 목록 안내를 고르는 데 쓴다.
        // _serverBusy는 조회를 품은 최상위 요청이 끝나야 풀려, 조회 결과를 그리는 순간에는 아직 true다.
        private bool _reloading;
        private bool _reloadFailed;
        private int _serverRevision;
        // 요청을 보낸 순서. 지금 화면에 반영된 친구 목록과 방문 스냅샷이 각각 몇 번째로 보낸 요청의 응답인지 적어 둔다.
        // 응답이 도착한 순서가 아니라 보낸 순서로 비교해야, 두 요청이 겹쳐도 더 늦게 물어본 쪽을 새 값으로 본다.
        private int _requestClock;
        private int _listRequestedAt;
        private int _visitRequestedAt;
        private string _lookupRelation;
        public bool UsesServer => _server != null;
        public bool ServerBusy => _serverBusy;
        /// <summary>친구 목록을 받는 중이 아니고 마지막 조회가 실패하지 않았는지. 서버 없이 도는 모의 모드는 늘 true다.</summary>
        public bool ListReady => !_reloading && !_reloadFailed;
        private Coroutine _rewardRequest;
        private bool _claimingReward;
        public ExhibitionVisitSession VisitSession => _rebuilder.Session;
        public FriendExhibitionRebuilder Rebuilder => _rebuilder;
        /// <summary>방문 중 친구의 도깨비를 탭하면 뜨는 상세 화면.</summary>
        public FriendDokkaebiDetailScreen DokkaebiDetail => _detail;
        public ExhibitionPreviewScenario PreviewScenario { get => _visitScenario; set => _visitScenario = value; }
        private static readonly Color Paper = new Color(.98f, .98f, .96f);
        private MirrorSceneRoot _root;
        private RectTransform _canvas;
        // 목록·방문 HUD를 두는 가운데 1080 띠. 다시 그릴 때마다 새로 만든다.
        private RectTransform _column;
        // 알림을 두는 가운데 1080 띠. 방문 HUD·친구 추가 가리개보다 위에 그리도록 캔버스의 마지막 자식으로 둔다.
        private RectTransform _content;
        // 결과 알림(공용 토스트 모양). 다시 그려도 지우지 않는다.
        private FriendsToast _toast;
        // 친구 도깨비 상세 화면과 그 화면을 그리는 층(캔버스 전체). 다시 그려도 지우지 않는다.
        private FriendDokkaebiDetailScreen _detail;
        private RectTransform _detailLayer;
        // 방문 화면 ···의 관리 패널. 다시 그리면 함께 지워진다.
        private RectTransform _managePanel;
        // 떠 있는 확인 팝업. 다시 그리면 함께 지워질 수 있어 매 프레임 살아 있는지 본다.
        private CommonPopup _confirmPopup;
        // 확인 팝업 때문에 셸 탭 줄을 어둡게 하고 탭 이동을 잠갔는지. 이 화면이 건 것만 푼다.
        private bool _shellHeld;
        // 목록 머리의 정성 칩 글자. 보상을 받아 잔액이 바뀌면 목록을 다시 짓지 않고 이 글자만 고친다.
        private TMP_Text _jeongseongLabel;
        private MockWorkbenchBackend _mockWorkbench;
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
        public TMP_InputField CodeInput { get; private set; }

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
            // 방문 중 친구의 도깨비를 탭하면 내 홈처럼 상세 화면을 띄운다. 같은 캔버스에 그려 셸의 입력이 그대로 닿는다.
            _detailLayer = UIFactory.Rect("Dokkaebi Detail Layer", _canvas, Vector2.zero, Vector2.one);
            _detail = gameObject.AddComponent<FriendDokkaebiDetailScreen>();
            _detail.Configure(_rebuilder, _root, _detailLayer, _rebuilder.Catalog ? _rebuilder.Catalog.PedestalArt : null);
            _detail.OpenChanged += OnDetailOpenChanged;
            // 정성 칩: 서버 모드는 세션 계정의 잔액, 모의 모드는 셸의 모의 작업대 잔액을 그린다.
            ServerSession.AccountChanged += ShowJeongseong;
            // 셸 바가 덮는 높이(노치·하단 탭 줄)가 바뀌면 그만큼 비켜 다시 그린다. 방문 중 탭 줄을 숨기면 아래 여백이 줄어든다.
            _root.InsetsChanged += OnInsetsChanged;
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
            // 첫 조회가 곧 시작되므로 빈 화면에 '없음' 대신 '불러오는 중'을 먼저 그린다.
            _reloading = true; _reloadFailed = false;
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
            _reloading = true;
            for (int i = 0; i < paths.Length; i++)
            {
                ServerApiResult result = null;
                yield return server.Send("GET", paths[i], null, value => result = value);
                if (revision != _serverRevision) yield break;
                if (!result.Success)
                {
                    _reloading = false; _reloadFailed = true;
                    Render(); Notify(result.Code + ": " + result.Message); completed?.Invoke(false); yield break;
                }
                data[i] = result.Data;
            }
            FriendsPreviewState mapped = null;
            _reloading = false;
            try { mapped = FriendsServerMapper.Create(data[0], data[1], data[2], data[3], data[4]); }
            catch (Exception) { _reloadFailed = true; Render(); Notify("친구 응답 형식이 올바르지 않아요."); }
            if (mapped != null)
            {
                _reloadFailed = false;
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

        /// <summary>
        /// 위 탭(친구·추가·요청·차단)을 눌렀다. 그 화면으로 가고, 서버 모드면 친구 상태를 다시 조회한다.
        /// 지금 탭을 다시 눌러도 조회하므로 첫 조회 실패·새 요청·날이 바뀐 보상 상태를 직접 새로 고칠 수 있다(다른 요청 중이면 건너뜀).
        /// </summary>
        private void SelectPage(string page)
        {
            // 조회를 시작할 수 있으면 화면을 그리기 전에 조회 중으로 표시해, 응답을 기다리는 동안 지난 실패 문구가 남지 않게 한다.
            bool refresh = UsesServer && !_serverBusy;
            if (refresh) _reloading = true;
            Show(page);
            if (refresh) StartSocialRequest(ReloadServer());
        }

        /// <summary>서버 모드의 빈 목록 안내. 조회 중이면 loading, 마지막 조회가 실패했으면 다시 불러오는 법, 아니면 empty다.</summary>
        private string EmptyText(string loading, string empty)
        {
            if (!UsesServer) return empty;
            if (_reloading) return loading;
            return _reloadFailed ? "목록을 불러오지 못했어요.\n위 탭을 눌러 다시 불러와 주세요." : empty;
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
            if (_detail) _detail.OpenChanged -= OnDetailOpenChanged;
            ServerSession.AccountChanged -= ShowJeongseong;
            if (_root) _root.InsetsChanged -= OnInsetsChanged;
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
                // 받지 못했다. 아직 친구면 방문 화면에 들어가 가운데에 이유와 '다시 시도'를 보인다.
                // 전시를 못 받아도 ··· 관리 패널(친구 삭제·차단)은 쓸 수 있어야 하기 때문이다. 친구가 아니면 들어가지 않는다.
                loading.Cancel();
                _enteringVisit = false;
                if (Page != "Visit")
                {
                    if (!IsFriend(_visitor))
                    {
                        string error = VisitSession.Error;
                        CancelVisit();
                        Render(); Notify(error);
                        return;
                    }
                    Page = "Visit";
                }
            }
            if (Page != "Visit") return;
            Render();
        }

        /// <summary>친구 도깨비 상세 화면이 열리면 방문 HUD(제목 줄·안내·보상·선물)를 숨기고, 닫히면 되돌린다.</summary>
        private void OnDetailOpenChanged(bool open)
        {
            if (_column) _column.gameObject.SetActive(!open);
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
                if (_detailLayer && child == _detailLayer.gameObject) continue;
                child.SetActive(false); Destroy(child);
            }
            _buttons.Clear(); CodeInput = null; _managePanel = null;
            Scroll = null; _jeongseongLabel = null;
            bool visiting = Page == "Visit";
            _canvas.GetChild(0).gameObject.SetActive(!visiting);
            _canvas.GetChild(0).GetComponent<Image>().color = FriendsListView.Background;
            _canvas.GetComponent<Canvas>().sortingOrder = visiting ? 3000 : 0;
            // 목록과 방문 HUD는 가운데 1080 띠 안에 그린다(넓은 화면에서 한쪽으로 몰리지 않는다).
            _column = DesignUI.Column("Column", _canvas);
            // 친구 탭은 셸 바 아래까지 그린다(overlayBars). 위는 노치만큼 내리고, 방문 화면은 아래도 홈 표시줄만큼 올린다.
            // 목록은 아래를 비키지 않고 탭 줄 뒤까지 스크롤되며(셸이 그 자리를 흐리게 덮는다), 내용 끝에 탭 줄 높이만큼 여백을 둔다.
            _column.offsetMax = new Vector2(_column.offsetMax.x, -TopInsetPx);
            _column.offsetMin = new Vector2(_column.offsetMin.x, visiting ? BottomInsetPx : 0);
            _content = visiting ? UIFactory.Rect("Visit HUD", _column, Vector2.zero, Vector2.one,
                new Vector2(64, 0), new Vector2(-64, 0)) : null;
            if (visiting) BuildVisit();
            else if (Page == "Friends") BuildFriendList();
            else BuildPage();
            // 도깨비 상세 화면은 방문 HUD 위에 둔다. 열려 있는 동안 HUD는 숨긴다(보상·선물·관리 버튼이 상세 화면 뒤로 비치지 않게).
            if (_detailLayer) _detailLayer.SetAsLastSibling();
            if (_detail && _detail.IsOpen) _column.gameObject.SetActive(false);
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

        /// <summary>
        /// 새 목록 화면: 위에 고정한 제목·칩·탭·오늘 현황과, 그 아래에서 스크롤되는 친구 알약 줄.
        /// 줄을 누르면 방문하고 선물 상자를 누르면 선물을 묻는다. 삭제·차단은 방문 화면의 관리 패널에서 한다.
        /// </summary>
        private void BuildFriendList()
        {
            _jeongseongLabel = FriendsListView.BuildHeader(_column, _art, HeaderData(), SelectPage, Register);
            _content = MakeScroll(_column, 0, FriendsListView.HeaderHeight, 0);
            float y = 0;
            foreach (var profile in State.Friends)
            {
                bool giftable = !profile.GiftFull && State.GiftRecipient == null && (!UsesServer || profile.GiftState == "AVAILABLE");
                FriendsListView.BuildRow(_content, _art, AvatarLookOf, profile, y, State.Visited.Contains(profile.Code), giftable,
                    () => Visit(profile), () => Gift(profile), Register);
                y += FriendsListView.RowStep;
            }
            if (State.Friends.Count == 0) FriendsListView.BuildEmpty(_content, _art, EmptyText("친구 목록을 불러오는 중이에요.", "아직 친구가 없어요.\n추가 탭에서 친구 코드로 요청해 보세요."));
            Height(FriendsListView.ContentHeight(State.Friends.Count));
        }

        /// <summary>목록 머리(칩·위 탭·오늘 현황)에 그릴 값.</summary>
        private FriendsListHeader HeaderData()
        {
            int tab = Math.Max(0, Array.IndexOf(FriendsListView.TabPages, Page));
            return new FriendsListHeader(State.ReceivedGifts, KnownJeongseong(), tab, State.Received.Count,
                State.Friends.Count, State.FriendLimit, State.VisitClaimed, State.GiftRecipient != null);
        }

        /// <summary>
        /// 추가·요청·차단 탭: 위 탭까지의 고정 머리 아래 스크롤에 그 탭의 구역과 줄을 짓는다.
        /// 좌표는 스크롤 내용의 위 끝(시안 y − <see cref="FriendsListView.CompactHeaderHeight"/>) 기준이다.
        /// </summary>
        private void BuildPage()
        {
            _jeongseongLabel = FriendsListView.BuildHeader(_column, _art, HeaderData(), SelectPage, Register, false);
            _content = MakeScroll(_column, 0, FriendsListView.CompactHeaderHeight, 0);
            float height = Page == "Add" ? BuildAdd() : Page == "Requests" ? BuildRequests() : BuildBlocked();
            Height(height);
        }

        /// <summary>목록 뷰가 만든 버튼을 이름으로 찾을 수 있게 적어 둔다.</summary>
        private void Register(string id, Button button) => _buttons[id] = button;

        /// <summary>친구가 고른 도깨비의 동그란 프로필 재료. 셸이 없으면(친구 씬만 열었을 때) 바탕 없이 그림만 찾는다.</summary>
        /// <summary>
        /// 프로필 그림 재료. 셸이 넣어 둔 구운 그림(프로필 바·계정 창과 같은 그림)이 있으면 그것도 담는다.
        /// 셸 없이 친구 씬만 열었거나 그 도깨비의 구운 그림이 없으면 portrait와 바탕만 담는다.
        /// </summary>
        private AvatarLook AvatarLookOf(int? spiritId)
        {
            SharedRecords shared = SharedRecords.Current;
            AvatarLook look = AccountProfile.FindLook(spiritId, _art ? _art.Portraits : null, WorkbenchRelicSeed.Instance,
                shared ? shared.SealMediums : null);
            Func<int?, Sprite> circles = shared ? shared.AvatarCircles : null;
            return look.WithCircle(circles?.Invoke(spiritId));
        }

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

        // 추가 탭(시안 y − 354): 내 코드 카드, '코드로 찾기' 제목, 입력칸, 찾은 사람 줄, '오늘의 추천'.
        private const float CodeCardTop = 30;
        private const float SearchTitleTop = 226;
        private const float SearchTop = 296;
        private const float SearchHeight = 112;
        private const float LookupGap = 24;
        private const float RecommendGap = 60;

        /// <summary>
        /// 추가 탭: 내 친구 코드와 복사, 코드로 찾기(입력·찾기·찾은 사람 줄), 오늘의 추천(연속 출석·수집률과 요청 버튼, 남은 수는 쓰지 않는다).
        /// </summary>
        /// <returns>스크롤 내용의 높이.</returns>
        private float BuildAdd()
        {
            FriendsPagesView.CodeCard(_content, _art, State.MyCode, CodeCardTop, CopyCode, Register);
            FriendsPagesView.Section(_content, _art, "코드로 찾기", null, null, SearchTitleTop);
            CodeInput = FriendsPagesView.CodeSearch(_content, _art, _code, FriendsPreviewState.IsValidCode(_code), SearchTop, Lookup,
                Register);
            CodeInput.onValueChanged.AddListener(value =>
            {
                // 다시 그리면 입력 중인 칸의 초점을 잃으므로 버튼 상태만 바꾼다. 찾은 사람 줄은 다음에 그릴 때 사라진다.
                _code = value; _lookup = null;
                if (_buttons.TryGetValue("Lookup", out var lookup)) FriendsPagesView.SetEnabled(lookup, FriendsPreviewState.IsValidCode(value));
                if (_buttons.TryGetValue("SendRequest", out var request)) FriendsPagesView.SetEnabled(request, false);
            });
            CodeInput.onSubmit.AddListener(_ => Lookup());

            float y = SearchTop + SearchHeight;
            if (_lookup != null)
            {
                y += LookupGap;
                var profile = _lookup;
                RectTransform row = FriendsPagesView.PersonRow(_content, _art, AvatarLookOf, profile, y, profile.Code);
                (string caption, bool enabled) = LookupAction(profile);
                FriendsPagesView.RowButton(row, _art, "SendRequest", caption, FriendsPagesView.RightButton, FriendsPagesView.Ink.Accept,
                    enabled, () => RequestFriend(profile), Register);
                y += FriendsListView.RowHeight;
            }
            y += RecommendGap;
            FriendsPagesView.Section(_content, _art, "오늘의 추천", null, null, y);
            y += FriendsPagesView.SectionGap;
            if (State.Recommendations.Count == 0)
                return y + FriendsPagesView.Empty(_content, _art,
                    EmptyText("추천을 불러오는 중이에요.", "오늘의 추천을 모두 확인했어요."), y) + FriendsPagesView.BottomMargin;
            foreach (var profile in State.Recommendations)
            {
                RectTransform row = FriendsPagesView.PersonRow(_content, _art, AvatarLookOf, profile, y, null);
                (string caption, bool enabled) = RecommendAction(profile);
                FriendsPagesView.RowButton(row, _art, "Recommend_" + profile.Code, caption, FriendsPagesView.RightButton,
                    FriendsPagesView.Ink.Accept, enabled, () => RequestFriend(profile), Register);
                y += FriendsListView.RowStep;
            }
            return y - FriendsListView.RowStep + FriendsListView.RowHeight + FriendsPagesView.BottomMargin;
        }

        /// <summary>찾은 사람 줄의 버튼 글자와 누를 수 있는지.</summary>
        private (string caption, bool enabled) LookupAction(FriendProfile profile)
        {
            if (State.Friends.Contains(profile) || _lookupRelation == "FRIEND") return ("친구", false);
            if (State.Sent.Contains(profile) || _lookupRelation == "REQUEST_SENT") return ("보냄", false);
            if (_lookupRelation == "SELF") return ("나", false);
            return ("요청", true);
        }

        /// <summary>추천 줄의 버튼 글자와 누를 수 있는지.</summary>
        private (string caption, bool enabled) RecommendAction(FriendProfile profile)
        {
            if (State.Friends.Contains(profile)) return ("친구", false);
            if (State.Sent.Contains(profile) || profile.Requested) return ("보냄", false);
            if (State.Blocked.Contains(profile)) return ("차단", false);
            return ("요청", true);
        }

        // 요청·차단 탭의 첫 구역 제목 위 끝(시안 y 384).
        private const float FirstSectionTop = 30;

        /// <summary>요청 탭: 받은 요청(거절·수락)과 보낸 요청(취소). 이름 아래에 사라지기까지 남은 날을 쓴다.</summary>
        /// <returns>스크롤 내용의 높이.</returns>
        private float BuildRequests()
        {
            float y = FirstSectionTop;
            FriendsPagesView.Section(_content, _art, "받은 요청", State.Received.Count,
                FriendsPreviewState.RequestDays + "일이 지나면 사라져요", y);
            y = Rows(State.Received, y + FriendsPagesView.SectionGap, ExpiryOf, "받은 요청이 없어요.", (row, profile) =>
            {
                ButtonSound.Attach(FriendsPagesView.RowButton(row, _art, "Reject_" + profile.Code, "거절", FriendsPagesView.LeftButton,
                    FriendsPagesView.Ink.Quiet, true, () => ActOnRequest(profile, "reject"), Register), SoundEffect.UiBack);
                FriendsPagesView.RowButton(row, _art, "Accept_" + profile.Code, "수락", FriendsPagesView.RightButton,
                    FriendsPagesView.Ink.Accept, true, () => ActOnRequest(profile, "accept"), Register);
            });
            y += FriendsPagesView.SectionSpacing;
            FriendsPagesView.Section(_content, _art, "보낸 요청", State.Sent.Count, null, y);
            y = Rows(State.Sent, y + FriendsPagesView.SectionGap, ExpiryOf, "보낸 요청이 없어요.", (row, profile) =>
                ButtonSound.Attach(FriendsPagesView.RowButton(row, _art, "Cancel_" + profile.Code, "취소", FriendsPagesView.RightButton,
                    FriendsPagesView.Ink.Quiet, true, () => ActOnRequest(profile, "cancel"), Register), SoundEffect.UiBack));
            return y + FriendsPagesView.BottomMargin;
        }

        // 서버 시각(KST, UTC+9)의 시차.
        private const int KstOffsetHours = 9;

        /// <summary>"13일 후 만료". 사라지는 시각을 모르면 받은 그대로의 안내를 쓴다.</summary>
        private string ExpiryOf(FriendProfile profile)
        {
            // 서버의 만료 시각은 오프셋 없는 KST라 서버 모드는 지금도 KST로 맞춰 날짜를 센다. 모의 모드는 기기 현지 날짜다.
            DateTime now = UsesServer ? DateTime.UtcNow.AddHours(KstOffsetHours) : DateTime.Now;
            string label = FriendsPreviewState.ExpiryLabel(State.RequestExpiry(profile), now);
            return label.Length > 0 ? label : profile.LastSeen;
        }

        /// <summary>사람 줄을 차례로 놓는다. 없으면 안내 한 줄을 둔다.</summary>
        /// <returns>마지막 줄(또는 안내)의 아래 끝.</returns>
        private float Rows(IReadOnlyList<FriendProfile> people, float top, Func<FriendProfile, string> subtitle, string empty,
            Action<RectTransform, FriendProfile> buttons)
        {
            if (people.Count == 0) return top + FriendsPagesView.Empty(_content, _art, empty, top);
            float y = top;
            foreach (var profile in people.ToList())
            {
                RectTransform row = FriendsPagesView.PersonRow(_content, _art, AvatarLookOf, profile, y, subtitle(profile));
                buttons(row, profile);
                y += FriendsListView.RowStep;
            }
            return y - FriendsListView.RowStep + FriendsListView.RowHeight;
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

        /// <summary>차단 탭: 차단한 사람과 친구 코드, 해제(한 번 더 묻는다).</summary>
        /// <returns>스크롤 내용의 높이.</returns>
        private float BuildBlocked()
        {
            float y = FirstSectionTop;
            FriendsPagesView.Section(_content, _art, "차단", State.Blocked.Count, null, y);
            y = Rows(State.Blocked, y + FriendsPagesView.SectionGap, profile => profile.Code, "차단한 사람이 없어요.", (row, profile) =>
                FriendsPagesView.RowButton(row, _art, "Unblock_" + profile.Code, "해제", FriendsPagesView.RightButton,
                    FriendsPagesView.Ink.Quiet, true,
                    () => Confirm("차단 해제", profile.Name + "의 차단을 풀까요?\n풀어도 친구 목록으로 돌아오지는 않아요.", "해제",
                        () => UnblockFriend(profile)), Register));
            return y + FriendsPagesView.BottomMargin;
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
        /// 본문과 버튼(340×114 반원 알약, 간격 40)은 공용 팝업의 문장형 배치(<see cref="CommonPopup.AddMessage"/>)를 따른다.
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
            popup = CommonPopup.Open(_canvas, art, "Confirmation", title, CommonPopup.MessageHeight, Close);
            _confirmPopup = popup;
            // '그만두기'가 X와 같은 일을 하므로 X는 두지 않는다(바깥 누르기는 그대로 닫는다).
            popup.CloseButton.gameObject.SetActive(false);
            int split = message.IndexOf('\n');
            TMP_Text body = CommonPopup.AddMessage(popup.Panel, art, split < 0 ? message : message.Substring(0, split),
                split < 0 ? null : message.Substring(split + 1));
            float top = CommonPopup.ButtonTopBelow(body);
            popup.SetHeight(CommonPopup.HeightForButtonTop(top));
            float left = CommonPopup.ButtonRowLeft(2);
            ConfirmButton("Dismiss", popup.Panel, art, "그만두기", CommonPopup.HintInk, left, top, Close);
            ButtonSound.Attach(_buttons["Dismiss"], SoundEffect.UiBack);
            // 확인을 누르면 창부터 닫는다. 요청이 바로 시작되지 못해도(앞 요청 처리 중) 창이 남지 않는다.
            ConfirmButton("Confirm", popup.Panel, art, confirm, CommonPopup.ConfirmInk,
                left + CommonPopup.ButtonWidth + CommonPopup.ButtonGap, top, () => { Close(); action(); });
            MirrorSceneRoot.SetLayer(popup.Root, gameObject.layer);
            SyncShellDim();
        }

        /// <summary>확인 팝업의 공용 버튼. 검사용으로 이름을 등록한다.</summary>
        private void ConfirmButton(string id, RectTransform panel, CommonPopupArt art, string caption, Color ink, float left, float top,
            Action click)
        {
            _buttons[id] = CommonPopup.AddButton(panel, art, id, caption, ink, left, top, click);
        }

        /// <summary>내 친구 코드를 실제 클립보드에 복사하고 완료를 알립니다.</summary>
        private void CopyCode() { GUIUtility.systemCopyBuffer = State.MyCode; Notify("친구 코드를 복사했어요."); }
        /// <summary>현재 화면 위에 일정 시간 표시할 결과 메시지를 갱신합니다.</summary>
        private void Notify(string message)
        {
            // 방문 화면에서는 아래쪽 보상·선물 버튼 위에 띄운다.
            _toast.Show(message, (Page == "Visit" ? ToastAboveActions : ToastBottom) + BottomInsetPx);
        }
        // 토스트 아래 끝(셸 바가 덮는 높이 위로): 목록은 탭 줄 위 120(촬영 모드 토스트와 같다), 방문 화면은 아래 버튼(아래 54 + 높이 150) 위 40.
        private const float ToastBottom = 120;
        private const float ToastAboveActions = 244;
        /// <summary>셸 바(노치 포함)가 위쪽을 덮는 높이(캔버스 단위). 셸 없이 열면 0이다.</summary>
        private float TopInsetPx => _root && _canvas ? _root.TopInset * _canvas.rect.height : 0;
        /// <summary>셸 하단 탭 줄(홈 표시줄 포함)이 아래쪽을 덮는 높이(캔버스 단위). 방문 중 탭 줄을 숨기면 홈 표시줄 높이뿐이다.</summary>
        private float BottomInsetPx => _root && _canvas ? _root.BottomInset * _canvas.rect.height : 0;

        /// <summary>
        /// 안전 영역·화면 크기가 바뀌어 셸 바가 덮는 높이가 달라졌다. 다시 그리지 않고 띠의 여백과 목록 끝의 여백만 고친다.
        /// 다시 그리면 스크롤 위치·입력칸 초점·떠 있는 확인 팝업이 사라지기 때문이다.
        /// </summary>
        private void OnInsetsChanged()
        {
            if (!_canvas || State == null || !_column) return;
            bool visiting = Page == "Visit";
            _column.offsetMax = new Vector2(_column.offsetMax.x, -TopInsetPx);
            _column.offsetMin = new Vector2(_column.offsetMin.x, visiting ? BottomInsetPx : 0);
            if (!visiting && _content) Height(_contentHeight);
        }

        // 목록 내용 높이(아래 탭 줄 여백 제외). 여백이 바뀌면 이 값에 새 여백을 더해 다시 맞춘다.
        private float _contentHeight;

        /// <summary>내부 목록의 콘텐츠 높이를 설정해 세로 스크롤 범위를 조정합니다. 탭 줄이 덮는 아래 여백을 더한다.</summary>
        private void Height(float height)
        {
            _contentHeight = height;
            _content.sizeDelta = new Vector2(0, height + BottomInsetPx);
        }
    }
}
