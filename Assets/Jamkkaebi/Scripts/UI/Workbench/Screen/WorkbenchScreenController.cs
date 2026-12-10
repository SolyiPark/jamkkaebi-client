using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 화면의 흐름을 맡는다. 백엔드를 부르고, 응답을 화면 값으로 바꿔 View에 넘긴다.
    /// 작업대 탭은 숨기면 루트가 비활성화되어(PauseWhileHidden) 코루틴이 멈추므로,
    /// 다시 보일 때 보던 화면을 새로 조회하고, 숨기기 전에 시작한 요청의 늦은 응답은 버린다(수명 번호).
    /// 화면을 바꿀 때마다 화면 번호를 올린다. 조회(홈·상세)와 명령(정화 시작·보고·이름 저장)의 응답은
    /// 시작할 때의 화면 번호가 그대로일 때만 화면을 바꾼다. 그래서 사용자가 다른 화면으로 옮긴 뒤 늦게 온 응답이
    /// 새 화면을 덮지 않는다. 명령이 진행 중(Busy)이면 화면을 떠나는 버튼(뒤로·홈으로·그만두기)을 받지 않는다.
    /// 새 유물 뽑기(상자 열기)는 홈(전시관)에서 하므로 작업대에는 없다.
    /// 다음 화면을 받아야 넘어가는 곳(처음 여는 홈, 상세 열기, 건물 강화 팝업 열기, 정화 시작부터 미니게임까지, 결과 보내기)은
    /// 지금 화면을 그대로 둔 채 공용 로딩 화면(<see cref="LoadingOverlay"/>)을 덮고, 받으면 로딩 화면이 다 찬 뒤에 넘어간다.
    /// 받지 못하면 넘어가지 않고 지금 화면에 이유를 보인다.
    /// </summary>
    /// <remarks>
    /// 홈과 최초 정화 중인 유물 상세는 셸의 바 아래까지 화면 전체에 그리고, 바가 덮는 높이만 받아 여백을 맞춘다.
    /// 정령 상세·정화 중·결과 화면은 바가 덮지 않는 자리(<see cref="MirrorSceneRoot.TopInset"/>·<see cref="MirrorSceneRoot.BottomInset"/>를 뺀 곳)에 그린다.
    /// </remarks>
    public sealed class WorkbenchScreenController : MonoBehaviour
    {
        public enum Page
        {
            Home = 0,
            RelicDetail = 1,
            SpiritDetail = 2,
            Playing = 3,
            Result = 4,
            ReportRetry = 5,

            /// <summary>건물 획득 알림. 결과를 확인한 뒤나 홈을 그리기 전에 뜬다.</summary>
            BuildingNotice = 6,

            /// <summary>건물 강화 팝업. 홈 위에 뜬다.</summary>
            BuildingLevelUp = 7,

            /// <summary>그날 처음 성공해 연속 일수가 늘었을 때의 연출. 정화 성공 화면을 닫은 뒤, 건물 획득 알림보다 먼저 뜬다.</summary>
            StreakUp = 8
        }

        private MirrorSceneRoot _root;
        private RectTransform _canvas;
        private RectTransform _homeRoot;   // 홈 화면. 캔버스 전체.
        private RectTransform _pageLayer;  // 상세·정화 중·결과 화면. 바탕이 캔버스 전체를 덮는다.
        private Image _pageBackdrop;       // 상세 화면의 바탕. 홈 위에 뜨는 건물 강화 팝업에서는 끈다.
        private RectTransform _pageRoot;   // 상세 화면을 그릴 곳. 셸의 바가 덮는 위아래를 뺀다.
        private RectTransform _relicRoot;  // 최초 정화 중인 유물 상세. 캔버스 전체(바가 위에 겹친다).
        private IWorkbenchBackend _backend;
        private WorkbenchViewDataBuilder _builder;
        private WorkbenchHomeView _home;
        private WorkbenchDetailView _detail;
        private int _lifetime;         // 숨길 때마다 올린다. 이전 수명에서 시작한 요청의 응답은 버린다.
        private BoxDesk _boxes;        // 듣고 있는 셸의 상자 창구. 화면이 꺼지면 놓는다.
        private int _viewSequence;     // 화면을 바꿀 때마다 올린다. 이전 화면에서 시작한 요청의 응답은 화면을 바꾸지 않는다.
        private string _pendingStatus; // 다음에 홈을 그린 뒤 안내 자리에 보일 문장(상세를 열지 못한 이유 등)
        private bool _initialized;
        private CollectionRecorder _recorder; // 셸이 없으면 null. 최초 정화를 마치면 도감에 등록한다.
        private ISpiritDialogueSource _dialogue; // 셸이 없으면 null. 최초 정화를 마치거나 관리 플레이가 성공하면 그 정령이 전할 감사를, 이름을 저장하면 이름 짓기 반응을 남긴다.

        private Func<DateTime> _clock;
        private int _relicId;                  // 상세·정화 중인 유물
        /// <summary>상세·정화 중인 유물 번호(테스트에서 어느 유물의 상세가 열렸는지 확인한다).</summary>
        internal int RelicId => _relicId;
        private SpiritDetailData _spirit;      // 보고 있는 정령 상세(난이도를 고를 때 다시 그린다)
        private RelicDetail _spiritDetail;     // 보고 있는 정령 상세의 원래 값. 관리 전의 선명도와 정화 시각을 여기서 얻는다.
        private SpiritDialogueState _careBefore = SpiritDialogueState.Unknown; // 시작한 판의 관리 전 상태
        private MinigameDifficulty _difficulty = MinigameDifficulty.Normal; // 관리 플레이에서 고른 난이도
        private string _pendingDetailStatus;   // 다음에 상세를 그린 뒤 보일 문장(이름 저장 등)
        private string _pendingDetailNotice;   // 다음에 상세를 그린 뒤 화면 가운데에 잠깐 띄울 문장(정화 실패)
        // 이름 저장 응답을 기다리는 유물. 이 요청은 셸에서 돌아 화면을 숨겨도 끝까지 가므로 Busy와 따로 둔다.
        // 같은 정령에 저장을 겹쳐 보내면 응답이 뒤바뀌어 올 때 이름 짓기 반응이 예전 이름으로 남는다.
        private readonly HashSet<int> _renaming = new HashSet<int>();
        private PurificationSession _session;  // 시작한 판
        private MinigameLauncher _launcher;
        private PlayReport _reported;          // 보낸 보고. 보고가 실패하면 이것을 그대로 다시 보낸다(서버는 같은 내용이어야 정산을 돌려줌)
        private SettlementData _settlement;
        private DokkaebiLook? _shownLook;      // 상세 화면이 보여 주는 도깨비 모습. 상세를 그릴 때 정한다.
        private DokkaebiLook? _lookBefore;     // 시작한 판의 정화 전 모습(성공 연출의 시작 모습)
        private int? _jeongseongBefore;        // 시작한 판의 정화 전 가진 정성(성공 화면이 세어 올릴 처음 값). 모르면 null.
        private BuildingAwardNotices _notices; // 새로 받은 건물을 알릴 차례. 셸이 있으면 셸의 것이라 이 화면보다 오래 산다.
        private Action _afterNotice;           // 알림을 다 본 뒤에 갈 화면
        private StreakShowData _streakShow;    // 성공 화면을 닫은 뒤 보일 연속 기록 연출. 그날 첫 성공이 아니거나 모르면 null.
        private Action _afterStreak;           // 연속 기록 연출을 닫은 뒤에 갈 화면
        private int _buildingId;               // 강화 팝업에서 보고 있는 건물
        private BuildingLevelInfo _building;      // 강화 팝업이 보여 주는 값. 강화 응답을 여기에 반영해 다시 그린다.
        private LoadingTicket _screenLoading;  // 홈·상세·건물 팝업을 받는 동안 띄운 로딩. 다른 화면을 새로 받기 시작하면 앞의 것은 바로 끝낸다.
        private int? _drawnDetail;             // 지금 보이는 상세의 유물 번호. 다른 화면을 보이면 비운다.

        /// <summary>정화 시작·보고·이름 저장처럼 상태를 바꾸는 요청이 진행 중인지. 진행 중에는 버튼을 다시 받지 않는다.</summary>
        public bool Busy
        {
            get => _busy;
            private set
            {
                _busy = value;
                // 셸에도 알린다. 응답을 기다리는 동안 계정 창(로그아웃)이 열리지 않게 한다.
                if (_root) _root.SetCommandPending(value);
            }
        }
        private bool _busy;

        public Page CurrentPage { get; private set; } = Page.Home;
        public WorkbenchHomeView Home => _home;
        public WorkbenchDetailView Detail => _detail;
        public IWorkbenchBackend Backend => _backend;

        /// <summary>화면을 만든다. 씬의 WorkbenchPresenter가 Awake에서 부른다.</summary>
        /// <param name="clock">지금 시각. 백엔드와 같은 시계를 써야 경과일이 맞는다. 생략하면 UTC 현재 시각.</param>
        /// <param name="recorder">최초 정화를 마친 유물을 도감에 등록한다. 생략하면(셸 없이 단독 실행) 등록하지 않는다.</param>
        /// <param name="dialogue">관리 플레이가 성공하면 그 정령이 전할 감사를 남겨 둘 곳. 생략하면(셸 없이 단독 실행) 남기지 않는다.</param>
        /// <param name="homeArt">홈·유물 상세 화면의 그림·글꼴. 생략하면 단색 상자와 기본 글꼴로 그린다.</param>
        /// <param name="notices">새로 받은 건물을 알릴 차례. 생략하면(셸 없이 단독 실행) 이 화면만의 것을 만든다.</param>
        public void Initialize(MirrorSceneRoot root, Font font, IWorkbenchBackend backend = null, Func<DateTime> clock = null,
            CollectionRecorder recorder = null, ISpiritDialogueSource dialogue = null, WorkbenchHomeArt homeArt = null,
            BuildingAwardNotices notices = null)
        {
            if (_initialized) return;
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            if (!font) throw new ArgumentNullException(nameof(font));

            _clock = clock ?? (() => DateTime.UtcNow);
            _recorder = recorder;
            _dialogue = dialogue;
            _notices = notices ?? new BuildingAwardNotices();
            _backend = backend ?? WorkbenchDemo.CreateBackend(_clock);
            _builder = new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);
            _canvas = CreateCanvas();
            _homeRoot = UIFactory.Rect("Home", _canvas, Vector2.zero, Vector2.one);
            _pageLayer = UIFactory.Rect("Page", _canvas, Vector2.zero, Vector2.one);
            _pageBackdrop = UIFactory.Image("Page Backdrop", _pageLayer, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            _pageRoot = UIFactory.Rect("Page Content", _pageLayer, Vector2.zero, Vector2.one);
            _relicRoot = UIFactory.Rect("Relic Content", _pageLayer, Vector2.zero, Vector2.one);
            _launcher = GetComponent<MinigameLauncher>();
            if (!_launcher) _launcher = gameObject.AddComponent<MinigameLauncher>();
            _launcher.Initialize(_root);

            _home = new WorkbenchHomeView(_homeRoot, homeArt);
            _home.Rebuilt += ApplyLayer;
            _home.RegisterClicked += Register;
            _home.SlotSelected += OpenDetail;
            _home.SpiritSelected += OpenDetail;
            _home.BuildingSelected += OpenBuilding;
            _home.BuildingIllustration = BuildingIllustrationOf;
            _home.ResendClicked += ResendUnsent;
            _home.DiscardClicked += DiscardUnsent;

            _detail = new WorkbenchDetailView(_pageRoot, font, _relicRoot, homeArt);
            _detail.Rebuilt += ApplyLayer;
            _detail.BackClicked += OnBack;
            _detail.PurifyClicked += OnPurifyClicked;
            _detail.SuccessFinished += ReturnFromResult;
            _detail.NoticeConfirmed += ConfirmBuildingNotice;
            _detail.StreakConfirmed += ConfirmStreak;
            _detail.LevelUpClicked += LevelUpBuilding;
            _detail.RetryClicked += RetryReport;
            _detail.DifficultySelected += SelectDifficulty;
            _detail.RenameClicked += OpenRename;
            _detail.RenameSubmitted += Rename;
            _detail.RenameCancelled += _detail.HideRenameSheet;

            _root.InsetsChanged += ApplyInsets;
            ApplyInsets();
            ApplyLayer();

            _initialized = true;
            ShowHome();
            if (isActiveAndEnabled) WatchBoxes();
        }

        private void OnEnable()
        {
            if (!_initialized) return;
            // 숨겼다가 다시 보이면(PauseWhileHidden) 그동안 바뀌었을 수 있으니 보던 화면을 새로 조회한다.
            // 정화 중·결과·재전송 화면은 그대로 둔다(화면 오브젝트는 숨김 동안에도 남아 있다).
            if (CurrentPage == Page.Home) ShowHome();
            else if (CurrentPage == Page.RelicDetail || CurrentPage == Page.SpiritDetail)
            {
                // 숨겨져 있는 동안에는 알림이 생겼다는 신호를 듣지 않는다. 그사이 생긴 알림은 돌아온 지금 보인 뒤 상세로 간다.
                int relicId = _relicId;
                if (_notices.HasPending) ShowBuildingNotice(() => OpenDetail(relicId));
                else OpenDetail(relicId);
            }
            // 강화 팝업도 숨김 동안 응답을 버렸을 수 있다(강화가 서버에서는 끝났을 수 있음). 새로 조회해 그린다.
            else if (CurrentPage == Page.BuildingLevelUp) OpenBuilding(_buildingId);
            WatchBoxes();
        }

        // 전시관에서 보낸 상자 요청이 이 화면이 뜬 뒤에 끝나면, 먼저 끝난 작업대 조회에는 새 유물이 없다. 끝났다는 알림에 다시 조회한다.
        private void WatchBoxes()
        {
            WatchNotices();
            BoxDesk boxes = SharedRecords.Current ? SharedRecords.Current.Boxes : null;
            if (ReferenceEquals(boxes, _boxes)) return;
            if (_boxes != null) _boxes.Opened -= OnBoxOpened;
            _boxes = boxes;
            if (_boxes != null) _boxes.Opened += OnBoxOpened;
        }

        // 계정을 확인하기 전에 온 조회는 알림을 띄우지 못하고 홈을 그렸다. 계정이 확인돼 알림이 생기면 다시 조회해 홈보다 먼저 보여 준다.
        private void WatchNotices()
        {
            if (_notices == null) return;
            _notices.BecameAvailable -= OnBoxesOrNoticesChanged;
            _notices.BecameAvailable += OnBoxesOrNoticesChanged;
        }

        private void OnBoxesOrNoticesChanged()
        {
            if (!isActiveAndEnabled) return;
            if (CurrentPage == Page.Home)
            {
                ShowHome();
                return;
            }
            // 결과를 확인하고 상세로 넘어온 뒤에 계정이 확인된 경우다. 홈으로 돌아갈 때까지 미루지 않고 여기서 알린 뒤 보던 상세로 돌아온다.
            // 요청이 가는 중이면 건드리지 않는다. 그때는 홈으로 돌아갈 때 뜬다. 정화 중·결과·재전송 화면은 결과 확인이 알림으로 이어 준다.
            bool onDetail = CurrentPage == Page.RelicDetail || CurrentPage == Page.SpiritDetail;
            if (!onDetail || Busy || !_notices.HasPending) return;
            int relicId = _relicId;
            ShowBuildingNotice(() => OpenDetail(relicId));
        }

        private void UnwatchBoxes()
        {
            if (_notices != null) _notices.BecameAvailable -= OnBoxesOrNoticesChanged;
            if (_boxes != null) _boxes.Opened -= OnBoxOpened;
            _boxes = null;
        }

        private void OnBoxOpened(BoxOpenOutcome outcome)
        {
            // ShowHome이 화면 번호를 올려, 아직 오지 않은 앞선 조회의 응답은 버려진다.
            if (isActiveAndEnabled && CurrentPage == Page.Home) ShowHome();
        }

        private void Update()
        {
            // 정령 상세의 남은 시간·난이도 안내 말풍선과 성공 화면의 연출. 탭이 숨겨져 비활성이면 멈춘다.
            if (_initialized) _detail.Tick(_clock(), Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
            UnwatchBoxes();
            // 비활성화되면 코루틴은 멈춘다. 끝나지 못한 요청의 늦은 콜백이 와도 무시하도록 수명을 올린다.
            _lifetime++;
            Busy = false;
            _pendingStatus = null;
            // 셸이 없으면 이름 저장도 이 화면의 코루틴이라 함께 멈췄다. 응답이 오지 않으니 잠금을 푼다.
            if (!SharedRecords.Current) _renaming.Clear();
        }

        private void OnDestroy()
        {
            if (_home != null)
            {
                _home.Rebuilt -= ApplyLayer;
                _home.RegisterClicked -= Register;
                _home.SlotSelected -= OpenDetail;
                _home.SpiritSelected -= OpenDetail;
                _home.BuildingSelected -= OpenBuilding;
                _home.ResendClicked -= ResendUnsent;
                _home.DiscardClicked -= DiscardUnsent;
            }
            if (_detail != null)
            {
                _detail.Rebuilt -= ApplyLayer;
                _detail.BackClicked -= OnBack;
                _detail.PurifyClicked -= OnPurifyClicked;
                _detail.SuccessFinished -= ReturnFromResult;
                _detail.NoticeConfirmed -= ConfirmBuildingNotice;
                _detail.StreakConfirmed -= ConfirmStreak;
                _detail.LevelUpClicked -= LevelUpBuilding;
                _detail.RetryClicked -= RetryReport;
                _detail.DifficultySelected -= SelectDifficulty;
                _detail.RenameClicked -= OpenRename;
                _detail.RenameSubmitted -= Rename;
                _detail.RenameCancelled -= _detail.HideRenameSheet;
            }
            if (_root)
            {
                _root.InsetsChanged -= ApplyInsets;
                _root.SetNavigationLocked(false);
            }
        }

        /// <summary>셸의 바가 덮는 높이를 홈 목록 여백과 상세 화면 자리에 반영한다.</summary>
        private void ApplyInsets()
        {
            if (!_root) return;
            _home?.SetInsets(_root.TopInset, _root.BottomInset);
            _detail?.SetInsets(_root.TopInset, _root.BottomInset);
            if (_pageRoot)
            {
                _pageRoot.anchorMin = new Vector2(0, _root.BottomInset);
                _pageRoot.anchorMax = new Vector2(1, 1 - _root.TopInset);
                _pageRoot.offsetMin = Vector2.zero;
                _pageRoot.offsetMax = Vector2.zero;
            }
        }

        // ---------- 홈 ----------

        /// <summary>작업대를 다시 조회해 홈을 그린다.</summary>
        public void ShowHome()
        {
            SetPage(Page.Home);
            if (!isActiveAndEnabled) return;
            // 이미 알릴 건물이 있으면 조회를 기다리지 않고 먼저 알린다. 조회가 실패해도 알림은 뜬다. 확인하면 다시 여기로 와 조회한다.
            if (_notices.HasPending)
            {
                ShowBuildingNotice(ShowHome);
                return;
            }
            // 목록을 그린 적이 없으면(처음 열 때, 앞서 받지 못했을 때) 배경만 깔고 로딩 화면을 덮은 채 응답을 기다린다.
            // 이미 그린 홈은 그대로 보이며 뒤에서 새로 받는다.
            LoadingTicket loading = null;
            if (!_home.HasData)
            {
                _home.RenderMessage(null);
                loading = LoadingOverlay.Begin(this);
            }
            ReplaceScreenLoading(loading);
            int sequence = _viewSequence;
            Request<WorkbenchSnapshot>((done, fail) => _backend.GetWorkbench(done, fail),
                snapshot =>
                {
                    // 정산 응답을 잃고 홈으로 나왔으면 완료 등록이 빠져 있다. 정령 목록으로 도감을 맞춘다(화면이 바뀌어도 맞춘다).
                    _recorder?.SyncSpirits(snapshot.Spirits);
                    // 건물도 같다. 정산 응답이 알려 주지 못한 새 건물을 건물 목록에서 찾아 알림 줄에 세운다.
                    _notices.SyncOwned(snapshot.Buildings);
                    if (sequence != _viewSequence)
                    {
                        loading?.Cancel();
                        return;
                    }
                    Action show = () =>
                    {
                        // 알릴 건물이 있으면 홈보다 먼저 보인다. 확인하면 홈을 다시 조회해 그린다(안내 문장은 그때 쓴다).
                        if (_notices.HasPending)
                        {
                            ShowBuildingNotice(ShowHome);
                            return;
                        }
                        _home.Render(_builder.Home(snapshot, BuildingNameOf));
                        ShowPendingStatus();
                        ShowUnsent();
                    };
                    if (loading != null) ShowWhenLoaded(loading, sequence, show);
                    else show();
                },
                error =>
                {
                    loading?.Cancel();
                    if (sequence != _viewSequence) return;
                    _home.RenderMessage("작업대를 불러오지 못했어요.\n" + error);
                    _pendingStatus = null;
                });
        }

        /// <summary>
        /// 빈칸의 안내를 눌렀다. 상자는 작업대에서 열지 않고, 전시관(홈)으로 넘어가 상자 아이콘을 누른 것처럼 연다.
        /// 셸이 없으면(작업대 씬만 열었을 때) 넘어갈 곳이 없어 안내만 보인다.
        /// </summary>
        private void Register()
        {
            if (Busy) return;
            bool opened = OpenGacha != null ? OpenGacha() : ShellNavigator.OpenHomeGacha();
            if (!opened) _home.ShowStatus(WorkbenchText.GachaUnavailable);
        }

        /// <summary>검증용. 전시관의 가챠 창으로 넘어가는 셸 중계 대신 부를 것. 넘어갔으면 true를 돌려준다.</summary>
        internal Func<bool> OpenGacha { get; set; }

        // ---------- 유물 상세 ----------

        /// <summary>
        /// 유물 상세를 조회해 그린다. 최초 정화 중이면 유물 상세, 마쳤으면 정령 상세.
        /// 받을 때까지 지금 화면을 그대로 두고 로딩 화면을 덮는다.
        /// </summary>
        public void OpenDetail(int relicId) => OpenDetail(relicId, null);

        /// <param name="loading">이미 띄운 로딩 화면(결과를 보낸 뒤 이어서 상세를 받을 때). 없으면 새로 띄운다.</param>
        private void OpenDetail(int relicId, LoadingTicket loading)
        {
            // 보고 있는 그 상세를 다시 받으면(이름 저장 뒤, 탭에 돌아옴) 넘어갈 화면이 없다. 상세를 그대로 두고 뒤에서 받는다.
            bool refreshing = loading == null && _drawnDetail == relicId
                && (CurrentPage == Page.RelicDetail || CurrentPage == Page.SpiritDetail);
            if (relicId != _relicId) _spirit = null;
            _relicId = relicId;
            if (!refreshing) _shownLook = null;
            // 화면 번호는 먼저 올려 앞선 요청의 늦은 응답이 상세를 덮지 않게 하고, 보이는 화면은 받은 뒤에 바꾼다.
            SetPage(_spirit != null ? Page.SpiritDetail : Page.RelicDetail, show: refreshing);
            if (!isActiveAndEnabled)
            {
                loading?.Cancel();
                return;
            }
            if (!refreshing) loading ??= LoadingOverlay.Begin(this);
            ReplaceScreenLoading(loading);
            int sequence = _viewSequence;
            Request<RelicDetail>((done, fail) => _backend.GetRelicDetail(relicId, done, fail),
                detail =>
                {
                    if (sequence != _viewSequence)
                    {
                        loading?.Cancel();
                        return;
                    }
                    if (loading != null) ShowWhenLoaded(loading, sequence, () => RenderDetail(detail));
                    else RenderDetail(detail);
                },
                error =>
                {
                    if (sequence != _viewSequence)
                    {
                        loading?.Cancel();
                        return;
                    }
                    if (refreshing)
                    {
                        // 보던 상세를 그대로 두고 그 화면에 이유를 보인다. 함께 띄우려던 문장(이름 저장 등)은 이유로 바뀐다.
                        _pendingDetailStatus = null;
                        _pendingDetailNotice = null;
                        _detail.ShowStatus(error);
                        return;
                    }
                    _pendingStatus = error;
                    _pendingDetailNotice = null; // 상세를 열지 못했으면 띄울 곳이 없다
                    // 홈을 먼저 열고 로딩을 끝낸다. 홈도 받아야 하면 로딩 화면이 사라졌다 다시 뜨지 않고 이어진다.
                    ShowHome();
                    loading.Cancel();
                });
        }

        /// <summary>받은 상세를 그린다. 최초 정화 중이면 유물 상세, 마쳤으면 정령 상세.</summary>
        private void RenderDetail(RelicDetail detail)
        {
            if (detail.Status == RelicStatus.InProgress)
            {
                _spirit = null;
                _spiritDetail = null;
                SetPage(Page.RelicDetail, keepSequence: true);
                RelicDetailData relic = _builder.RelicDetail(detail);
                _shownLook = WorkbenchViewDataBuilder.LookOf(relic.RevealLevel);
                _detail.RenderRelic(relic);
            }
            else
            {
                _spirit = _builder.SpiritDetail(detail, _clock());
                _spiritDetail = detail;
                _difficulty = ChooseDifficulty(_spirit, _difficulty);
                SetPage(Page.SpiritDetail, keepSequence: true);
                _shownLook = WorkbenchViewDataBuilder.LookOf(_spirit.Clarity);
                _detail.RenderSpirit(_spirit, _clock());
            }
            _drawnDetail = detail.RelicId;
            if (_pendingDetailStatus != null) _detail.ShowStatus(_pendingDetailStatus);
            _pendingDetailStatus = null;
            if (_pendingDetailNotice != null) _detail.ShowCenterNotice(_pendingDetailNotice);
            _pendingDetailNotice = null;
        }

        /// <summary>
        /// 정화 버튼. 정령 상세에서 난이도를 고를 수 있으면 난이도 선택 팝업을 띄우고(카드를 누르면 <see cref="SelectDifficulty"/>가 시작한다),
        /// 최초 정화나 난이도가 하나뿐이면 바로 시작한다.
        /// </summary>
        private void OnPurifyClicked()
        {
            if (Busy) return;
            if (CurrentPage == Page.SpiritDetail && _spirit != null && _spirit.DifficultySelectable)
            {
                _detail.ShowDifficultyPopup(_spirit);
                return;
            }
            StartPurification();
        }

        private void StartPurification()
        {
            if (Busy) return;
            // 새 판을 시작하면 서버가 보고하지 않은 앞의 판을 대체한다. 못 보낸 결과가 있으면 먼저 그것을 정하게 한다.
            if (Unsent() != null)
            {
                _detail.ShowStatus(WorkbenchText.UnsentBlocksStart);
                return;
            }
            Busy = true;
            int relicId = _relicId;
            int sequence = _viewSequence;
            // 최초 정화나 난이도가 하나뿐인 계획은 비워 보내고, 고를 수 있으면 고른 난이도를 보낸다.
            MinigameDifficulty? difficulty = CurrentPage == Page.SpiritDetail && _spirit != null && _spirit.DifficultySelectable
                ? _difficulty : (MinigameDifficulty?)null;
            // 상세를 그대로 둔 채 로딩 화면을 덮는다. 서버의 판 시작부터 미니게임 씬 읽기·보드 만들기까지 이 로딩 하나로 기다린다.
            LoadingTicket loading = LoadingOverlay.Begin(this);
            Request<PurificationSession>((done, fail) => _backend.StartPurification(relicId, difficulty, done, fail),
                session =>
                {
                    Busy = false;
                    // 시작을 기다리는 동안 화면을 떠났으면 이 판은 쓰지 않는다(같은 유물로 새 판을 시작하면 대체된다).
                    if (sequence != _viewSequence)
                    {
                        loading.Cancel();
                        return;
                    }
                    _session = session;
                    // 정화를 시작할 때 화면이 보여 주던 값이 관리 전의 값이다. 정산 뒤에는 어느 응답에서도 얻을 수 없다.
                    _careBefore = CareStateBefore(session.RelicId, _spiritDetail);
                    _lookBefore = session.RelicId == relicId ? _shownLook : null;
                    _jeongseongBefore = CurrentJeongseong();
                    // 정화 중 화면(미니게임 뒤에 깔리는 작업대 방)은 미니게임이 보일 때 그린다. 그때까지는 상세가 그대로 보인다.
                    SetPage(Page.Playing);
                    int playSequence = _viewSequence;
                    StartCoroutine(_launcher.Run(session.ToSetup(), loading, () =>
                    {
                        if (playSequence == _viewSequence) _detail.RenderPlaying();
                    }, (report, leaving) =>
                    {
                        if (playSequence != _viewSequence)
                        {
                            leaving.Cancel();
                            return;
                        }
                        Report(report, leaving);
                    }, error =>
                    {
                        if (playSequence != _viewSequence) return;
                        _session = null;
                        _pendingDetailStatus = error;
                        OpenDetail(relicId);
                    }, report => Forgive(session, report)));
                },
                error =>
                {
                    Busy = false;
                    if (sequence == _viewSequence) _detail.ShowStatus(error);
                    loading.Cancel();
                });
        }

        /// <summary>
        /// 실패한 판을 튜토리얼 봐주기로 성공으로 넘길지(<see cref="TutorialMercy"/>). 넘기면 미니게임에 보일 글, 아니면 null.
        /// 튜토리얼 기록은 셸이 있을 때만 있다(단독 실행·셸 없는 테스트에서는 넘기지 않는다).
        /// </summary>
        private static string Forgive(PurificationSession session, PlayReport report) =>
            TutorialMercy.Judge(TutorialAccount.RecordOf(SharedRecords.Current), session.Route, session.Phase, report);

        // ---------- 정화 중·결과 ----------
        
        private void Report(PlayReport report) => Report(report, null);

        /// <summary>
        /// 결과를 보내고 정산을 받는다. 보내는 동안 지금 화면(끝난 미니게임, 재전송 화면, 홈)을 그대로 두고 로딩 화면을 덮으며,
        /// 받으면 결과 화면으로, 받지 못하면 재전송 화면으로 넘어간다.
        /// </summary>
        /// <param name="loading">미니게임에서 나오며 띄운 로딩 화면. 끝내면 미니게임이 내려간다. 없으면 새로 띄운다.</param>
        private void Report(PlayReport report, LoadingTicket loading)
        {
            if (Busy || _session == null || report == null)
            {
                loading?.Cancel();
                return;
            }
            Busy = true;
            _reported = report;
            string token = _session.SessionToken;
            int relicId = _session.RelicId;
            EntryRoute route = _session.Route;
            SpiritDialogueState careBefore = _careBefore;
            DokkaebiLook? lookBefore = _lookBefore;
            int? jeongseongBefore = _jeongseongBefore;
            int sequence = _viewSequence;
            // 정산을 받을 때까지 씬 밖에 맡겨 둔다. 화면이 응답을 받지 못하고 내려가도(홈으로, 탭 숨김, 로그인이 풀림) 다시 보낼 수 있다.
            object owner = UnsentOwner();
            if (owner != null)
                UnsentReports.Hold(new UnsentReport(owner, _session, report, careBefore, jeongseongBefore));
            // 정산 응답이 세션의 연속 기록을 바꾼다(서버 계정만). 보내기 전 값과 견주어 그날 첫 성공인지 본다.
            AccountIdentity accountBefore = ServerSession.Account;
            loading ??= LoadingOverlay.Begin(this);
            Request<SettlementResult>((done, fail) => _backend.ReportPurification(token, report, done, fail),
                settlement =>
                {
                    Busy = false;
                    UnsentReports.Clear(token);
                    // 아래 넷은 화면 번호 검사보다 앞에서 한다. 응답을 기다리는 사이 다른 화면으로 옮겼어도 남아야 한다.
                    if (settlement.CompletedNow) _recorder?.RegisterCompleted(relicId, false);
                    if (settlement.AwardedBuilding != null) _notices.Award(settlement.AwardedBuilding);
                    if (EarnsAwakening(settlement)) _dialogue?.RememberAwakening(relicId);
                    if (EarnsThanks(route, settlement)) _dialogue?.RememberCare(relicId, careBefore, settlement.Clarity);
                    if (sequence != _viewSequence)
                    {
                        loading.Cancel();
                        return;
                    }
                    _session = null;
                    _settlement = _builder.Settlement(relicId, settlement);
                    // 성공은 성공 화면(도깨비가 성공 후 모습으로 바뀌는 연출)을 보이고, 끝난 뒤 누르면 상세로 돌아간다.
                    // 실패는 결과 화면 없이 바로 상세로 돌아가 화면 가운데에 짧은 문장을 잠깐 띄운다. 상세도 같은 로딩으로 이어 받는다.
                    SuccessShowData show = WorkbenchViewDataBuilder.SuccessShow(relicId, route, lookBefore, settlement,
                        jeongseongBefore);
                    _streakShow = show != null ? StreakShowAfter(accountBefore) : null;
                    if (show != null)
                    {
                        ShowWhenLoaded(loading, sequence, () =>
                        {
                            SetPage(Page.Result);
                            _detail.RenderSuccess(show);
                            // 최초 정화를 마쳐 도감에 처음 오를 때도 정화 소리다. 등록 소리(CollectionRegister)는 도감 쪽에서 낸다
                            SoundManager.Play(SoundEffect.PurifyDone);
                        });
                    }
                    else
                    {
                        _pendingDetailNotice = WorkbenchText.PurifyFailed;
                        ReturnFromResult(loading);
                    }
                },
                error =>
                {
                    // 보고는 같은 토큰·같은 결과로 다시 보내도 한 번만 정산된다(서버와 모의 백엔드 모두).
                    Busy = false;
                    if (sequence != _viewSequence)
                    {
                        loading.Cancel();
                        return;
                    }
                    ShowWhenLoaded(loading, sequence, () =>
                    {
                        SetPage(Page.ReportRetry);
                        _detail.RenderRetry("결과를 보내지 못했어요.\n" + error);
                    });
                });
        }

        /// <summary>
        /// 이 정산으로 정령이 주인에게 관리 감사를 전하게 되는지. 관리 플레이의 성공만 해당한다.
        /// 최초 정화의 완료는 여기가 아니라 <see cref="EarnsAwakening"/>이 가린다. 관리 감사 대사는 "관리해 주었다"는 상황이라
        /// 처음 만난 사이에 맞지 않는다.
        /// </summary>
        /// <exception cref="ArgumentNullException">settlement가 null인 경우.</exception>
        internal static bool EarnsThanks(EntryRoute route, SettlementResult settlement)
        {
            if (settlement == null) throw new ArgumentNullException(nameof(settlement));
            return route == EntryRoute.Care && settlement.Result == PlayResult.Success;
        }

        /// <summary>
        /// 이 정산으로 정령이 처음 깨어나, 깨워 준 감사를 전하게 되는지. 최초 정화의 마지막 페이즈를 성공한 정산만 해당한다
        /// (도감 등록과 같은 조건). 정산 응답을 잃은 판은 남기지 못한다: 작업대 조회의 정령 목록으로 알아낼 수는 있지만,
        /// 그렇게 하면 이미 정령을 갖고 시작한 계정의 정령이 한꺼번에 감사를 전한다.
        /// </summary>
        /// <exception cref="ArgumentNullException">settlement가 null인 경우.</exception>
        internal static bool EarnsAwakening(SettlementResult settlement)
        {
            if (settlement == null) throw new ArgumentNullException(nameof(settlement));
            return settlement.CompletedNow;
        }

        /// <summary>관리 전의 정령 상태. 정화를 시작할 때 보고 있던 정령 상세에서 얻고, 그 정령의 것이 아니면 모르는 값이다.</summary>
        internal static SpiritDialogueState CareStateBefore(int relicId, RelicDetail detail)
        {
            return detail != null && detail.RelicId == relicId && detail.Status == RelicStatus.Completed
                ? new SpiritDialogueState(detail.Clarity, detail.LastPurifiedAt, detail.CareCount)
                : SpiritDialogueState.Unknown;
        }

        /// <summary>
        /// 이름 짓기 반응에 넘길 바꾸기 전 이름과 기본 이름. 보고 있는 정령 상세에서 얻고, 그 정령의 것이 아니면 null이다.
        /// 미리 만들기(시트를 열 때)와 반응 남기기(저장할 때)가 같은 값을 쓰게 한곳에서 정한다. 둘이 다르면 만들어 둔 대사를 쓰지 못한다.
        /// </summary>
        internal static void NamesBeforeNaming(int relicId, SpiritDetailData spirit, RelicDetail detail,
            out string previousName, out string defaultName)
        {
            previousName = spirit != null && spirit.RelicId == relicId ? spirit.SpiritName : null;
            defaultName = detail != null && detail.RelicId == relicId ? detail.DefaultSpiritName : null;
        }

        private void RetryReport()
        {
            if (_session == null) return;
            // 보내는 동안은 재전송 화면을 그대로 두고 로딩 화면을 덮는다(버튼은 로딩 화면이 막는다).
            SetPage(Page.Playing);
            Report(_reported);
        }

        /// <summary>
        /// 지금 가진 정성. 서버 모드는 계정 프로필의 값(정성이 바뀌는 응답 뒤에 다시 조회해 맞춘다), 모의 모드는 모의 백엔드의 값이다.
        /// 모르면(프로필을 아직 받지 못함, 잔액을 주지 않는 서버, 그 밖의 백엔드) null.
        /// </summary>
        private int? CurrentJeongseong() => JeongseongOf(_backend);

        /// <summary>그 백엔드로 아는 지금 가진 정성. 상자 결과 화면도 같은 값을 쓴다. 모르면 null.</summary>
        internal static int? JeongseongOf(IWorkbenchBackend backend) => backend switch
        {
            MockWorkbenchBackend mock => mock.Jeongseong,
            ServerWorkbenchBackend _ => ServerSession.Account?.Jeongseong,
            _ => null
        };

        // ---------- 못 보낸 결과 ----------

        /// <summary>
        /// 못 보낸 결과를 누구 것으로 맡길지. 서버 모드는 계정(셸을 다시 불러와도 같은 계정이면 다시 보낸다)이고,
        /// 계정을 아직 모르면 null이라 맡기지 않는다. 그 밖에는 이 백엔드 자신이다(모의 판은 시작한 백엔드만 안다).
        /// </summary>
        private object UnsentOwner() =>
            _backend is ServerWorkbenchBackend ? ServerSession.Account?.FriendCode : (object)_backend;

        private UnsentReport Unsent() => UnsentReports.Find(UnsentOwner());

        private void ShowUnsent()
        {
            UnsentReport held = Unsent();
            if (held != null) _home.ShowUnsent(WorkbenchText.UnsentCaption(TitleOf(held.Session.RelicId)));
        }

        /// <summary>맡겨 둔 결과를 같은 판·같은 결과로 다시 보낸다. 사용자가 홈의 버튼으로 고른다.</summary>
        private void ResendUnsent()
        {
            if (Busy) return;
            UnsentReport held = Unsent();
            if (held == null)
            {
                ShowHome();
                return;
            }
            // 모의 판은 주인이 이 백엔드 자신이라 이미 안다. 서버 백엔드는 셸과 함께 새로 만들어져 그 판을 넘겨받아야 한다.
            if (_backend is ServerWorkbenchBackend server && !server.Resume(held.Session))
            {
                UnsentReports.Clear(held.Session.SessionToken);
                _pendingStatus = WorkbenchText.UnsentGone;
                ShowHome();
                return;
            }

            _session = held.Session;
            _relicId = held.Session.RelicId;
            _careBefore = held.CareBefore;
            _jeongseongBefore = held.JeongseongBefore;
            // 보내는 동안은 홈을 그대로 두고 로딩 화면을 덮는다. 받으면 결과 화면이나 재전송 화면으로 넘어간다.
            SetPage(Page.Playing, show: false);
            Report(held.Report);
        }

        /// <summary>맡겨 둔 결과를 버린다. 서버가 더 받지 않는 판(만료 등)을 치울 길이다.</summary>
        private void DiscardUnsent()
        {
            if (Busy) return;
            UnsentReport held = Unsent();
            if (held == null) return;
            UnsentReports.Clear(held.Session.SessionToken);
            _pendingStatus = WorkbenchText.UnsentDiscarded;
            ShowHome();
        }

        private void ReturnFromResult() => ReturnFromResult(null);

        /// <param name="loading">결과를 보내며 띄운 로딩 화면. 있으면 끝내지 않고 이어서 다음 화면을 받는다.</param>
        private void ReturnFromResult(LoadingTicket loading)
        {
            SettlementData settlement = _settlement;
            _settlement = null;
            // 그날 처음 성공해 연속 일수가 늘었으면 성공 화면을 닫은 뒤 먼저 보이고, 닫으면 원래 가려던 곳으로 간다.
            StreakShowData streak = _streakShow;
            _streakShow = null;
            if (streak != null)
            {
                if (loading != null) ShowWhenLoaded(loading, _viewSequence, () => ShowStreak(streak, () => LeaveResult(settlement, null)));
                else ShowStreak(streak, () => LeaveResult(settlement, null));
                return;
            }
            LeaveResult(settlement, loading);
        }

        /// <summary>결과(성공 화면·실패·연속 기록 연출)를 떠난다.</summary>
        /// <param name="settlement">본 결과. 없으면 홈으로 간다.</param>
        /// <param name="loading">결과를 보내며 띄운 로딩 화면. 있으면 끝내지 않고 이어서 다음 화면을 받는다.</param>
        private void LeaveResult(SettlementData settlement, LoadingTicket loading)
        {
            // 성공 화면을 닫거나 실패하면 그 유물의 상세로 돌아간다. 최초 정화를 마쳤으면 정령 상세가 열린다.
            Action next = settlement == null ? (Action)ShowHome : () => OpenDetail(settlement.RelicId);
            // 이 판으로 건물을 받았으면 결과를 확인한 뒤에 따로 알린다.
            if (_notices.HasPending)
            {
                if (loading != null) ShowWhenLoaded(loading, _viewSequence, () => ShowBuildingNotice(next));
                else ShowBuildingNotice(next);
            }
            else if (settlement != null) OpenDetail(settlement.RelicId, loading);
            else if (loading != null) ShowWhenLoaded(loading, _viewSequence, ShowHome);
            else ShowHome();
        }

        // ---------- 연속 기록 ----------

        /// <summary>
        /// 보고를 보내기 전 계정의 연속 기록과 지금 세션의 기록을 견주어, 그날 처음 성공해 늘었으면 연출 값을 돌려준다.
        /// 정산 응답의 기록은 응답을 받은 자리에서 세션에 먼저 들어간다. 그사이 계정이 바뀌었거나 기록을 모르면 null이다.
        /// </summary>
        private static StreakShowData StreakShowAfter(AccountIdentity before)
        {
            AccountIdentity now = ServerSession.Account;
            if (before == null || now == null || !string.Equals(before.FriendCode, now.FriendCode, StringComparison.Ordinal))
                return null;
            return WorkbenchViewDataBuilder.StreakShow(before.SuccessStreak, now.SuccessStreak);
        }

        /// <summary>연속 기록 연출을 보인다. 닫으면 <paramref name="after"/>로 넘어간다.</summary>
        private void ShowStreak(StreakShowData data, Action after)
        {
            ReplaceScreenLoading(null);
            _afterStreak = after;
            SetPage(Page.StreakUp);
            _detail.RenderStreak(data);
        }

        private void ConfirmStreak()
        {
            if (CurrentPage != Page.StreakUp) return;
            Action after = _afterStreak;
            _afterStreak = null;
            if (after != null) after();
            else ShowHome();
        }

        /// <summary>
        /// 에디터 Play 중 인스펙터의 메뉴로 연속 기록 연출을 미리 본다. 서버 계정이 아니어도(모의 모드) 지금 일수에서 하루 늘려 보이고, 닫으면 홈으로 간다.
        /// 홈·상세를 보고 있을 때만 띄운다.
        /// </summary>
        [ContextMenu("연속 기록 연출 미리 보기")]
        private void PreviewStreak()
        {
            if (!Application.isPlaying || !_initialized || Busy) return;
            if (CurrentPage != Page.Home && CurrentPage != Page.RelicDetail && CurrentPage != Page.SpiritDetail) return;
            int to = (ServerSession.Account?.SuccessStreak?.Days ?? 0) + 1;
            ShowStreak(new StreakShowData(to - 1, to), ShowHome);
        }

        // ---------- 건물 획득 알림 ----------

        /// <summary>알림 줄의 맨 앞 건물을 알린다. 줄을 다 보면 <paramref name="after"/>로 넘어간다.</summary>
        private void ShowBuildingNotice(Action after)
        {
            ReplaceScreenLoading(null);
            _afterNotice = after;
            SetPage(Page.BuildingNotice);
            int buildingId = _notices.Next.BuildingId;
            _detail.RenderBuildingNotice(_builder.BuildingNotice(_notices.Next, BuildingNameOf(buildingId)),
                BuildingIllustrationOf(buildingId));
        }

        private void ConfirmBuildingNotice()
        {
            if (CurrentPage != Page.BuildingNotice) return;
            _notices.Dismiss();
            if (_notices.HasPending)
            {
                ShowBuildingNotice(_afterNotice);
                return;
            }
            Action after = _afterNotice;
            _afterNotice = null;
            if (after != null) after();
            else ShowHome();
        }

        /// <summary>도감 카탈로그의 건물 그림. 셸이 없거나 모르는 번호면 null.</summary>
        private static Sprite BuildingIllustrationOf(int buildingId)
        {
            var eras = SharedRecords.Current ? SharedRecords.Current.Collection?.Catalog?.Eras : null;
            return eras != null && buildingId >= 1 && buildingId <= eras.Count ? eras[buildingId - 1]?.BuildingIllustration : null;
        }

        // ---------- 건물 강화 ----------

        /// <summary>
        /// 건물 상세를 조회해 강화 팝업을 홈 위에 띄운다. 받을 때까지 홈을 그대로 두고 로딩 화면을 덮는다.
        /// 열지 못하면 홈 안내 자리에 이유를 보인다.
        /// </summary>
        public void OpenBuilding(int buildingId)
        {
            if (Busy) return;
            if (buildingId != _buildingId) _building = null;
            _buildingId = buildingId;
            // 앞서 연 건물을 다시 열면(탭에 돌아옴, 닫았다 다시 누름) 앞의 값으로 팝업을 바로 보이고 뒤에서 새로 받는다.
            // 처음 여는 건물이면 화면 번호만 올리고(앞선 요청의 늦은 응답을 막는다) 팝업은 받은 뒤에 띄운다.
            bool known = _building != null;
            SetPage(Page.BuildingLevelUp, show: known);
            if (!isActiveAndEnabled) return;
            if (known) RenderBuilding();
            LoadingTicket loading = ReplaceScreenLoading(known ? null : LoadingOverlay.Begin(this));
            int sequence = _viewSequence;
            LoadHomeBehindPopup(sequence);
            Request<BuildingLevelInfo>((done, fail) => _backend.GetBuilding(buildingId, done, fail),
                detail =>
                {
                    if (sequence != _viewSequence)
                    {
                        loading?.Cancel();
                        return;
                    }
                    Action show = () =>
                    {
                        _building = detail;
                        SetPage(Page.BuildingLevelUp, keepSequence: true);
                        RenderBuilding();
                    };
                    if (loading != null) ShowWhenLoaded(loading, sequence, show);
                    else show();
                },
                error =>
                {
                    if (sequence != _viewSequence)
                    {
                        loading?.Cancel();
                        return;
                    }
                    _pendingStatus = error;
                    // 홈을 먼저 열고 로딩을 끝낸다(상세 열기와 같다).
                    ShowHome();
                    loading?.Cancel();
                });
        }

        /// <summary>
        /// 홈을 그린 적 없이 강화 팝업을 열면(도감의 건물 카드로 작업대에 처음 들어옴) 팝업 뒤 홈이 비어 방 그림(창문·책상)이 없다.
        /// 그때는 작업대도 함께 받아 팝업 뒤에 홈을 그린다. 화면은 팝업 그대로 두고, 그사이 다른 화면으로 옮겼으면 그리지 않는다.
        /// </summary>
        private void LoadHomeBehindPopup(int sequence)
        {
            if (_home.HasData) return;
            Request<WorkbenchSnapshot>((done, fail) => _backend.GetWorkbench(done, fail),
                snapshot =>
                {
                    _recorder?.SyncSpirits(snapshot.Spirits);
                    _notices.SyncOwned(snapshot.Buildings);
                    if (sequence != _viewSequence || CurrentPage != Page.BuildingLevelUp || _home.HasData) return;
                    _home.Render(_builder.Home(snapshot, BuildingNameOf));
                    ShowUnsent();
                },
                // 받지 못해도 팝업은 그대로 둔다. 팝업을 닫아 홈으로 가면 다시 조회한다.
                _ => { });
        }

        /// <summary>
        /// 강화하기. 목표 레벨은 지금 레벨 + 1이다. 실패해도 스스로 다시 보내지 않고 이유만 보인다
        /// (사용자가 다시 누르면 같은 목표 레벨이라, 앞의 요청이 서버에서 끝났어도 결정이 두 번 빠지지 않는다).
        /// </summary>
        private void LevelUpBuilding()
        {
            if (Busy || CurrentPage != Page.BuildingLevelUp || _building == null) return;
            BuildingNextLevel next = _building.Next;
            if (next == null || !next.Affordable) return;

            Busy = true;
            int buildingId = _building.BuildingId;
            int target = next.Level;
            int sequence = _viewSequence;
            Request<BuildingLevelUpResult>((done, fail) => _backend.LevelUpBuilding(buildingId, target, done, fail),
                result =>
                {
                    Busy = false;
                    if (sequence != _viewSequence || _building == null || _building.BuildingId != buildingId) return;
                    _building = _building.With(result);
                    // 다시 그린 팝업의 별·줄이 오른 레벨을 보여 주고, 새 별을 찍는 연출로 성공을 알린다. 따로 성공 문구는 쓰지 않는다.
                    RenderBuilding();
                    _detail.PlayLevelUp(_building.Level);
                },
                error =>
                {
                    Busy = false;
                    if (sequence != _viewSequence) return;
                    _detail.ShowStatus(error);
                });
        }

        private void RenderBuilding()
        {
            int buildingId = _building.BuildingId;
            _detail.RenderBuilding(_builder.BuildingLevelUp(_building, BuildingNameOf(buildingId)),
                BuildingIllustrationOf(buildingId));
        }

        /// <summary>도감 카탈로그의 건물 이름. 건물 번호는 시대 순서(1부터)다. 셸이 없거나 모르는 번호면 null.</summary>
        private static string BuildingNameOf(int buildingId)
        {
            var eras = SharedRecords.Current ? SharedRecords.Current.Collection?.Catalog?.Eras : null;
            return eras != null && buildingId >= 1 && buildingId <= eras.Count ? eras[buildingId - 1]?.BuildingName : null;
        }
        
        /// <summary>개발용. Play 중 이 컴포넌트를 우클릭해 다음 보고의 응답 유실을 흉내 낸다(모의 백엔드일 때만).</summary>
        [ContextMenu("Dev/다음 보고 응답 유실")]
        private void DropNextReportResponse()
        {
            if (_backend is MockWorkbenchBackend mock)
            {
                mock.DropReportResponses += 1;
                Debug.Log("[WorkbenchScreenController] 다음 응답을 유실시킵니다.");
                return;
            }
            
            Debug.LogWarning("[WorkbenchScreenController] 실제 서버 백엔드에서는 응답 유실 흉내를 낼 수 없습니다.");
        }

        // ---------- 정령 상세 ----------

        /// <summary>난이도 선택 팝업에서 카드를 골랐다. 팝업을 닫고 그 난이도로 바로 정화를 시작한다.</summary>
        private void SelectDifficulty(MinigameDifficulty difficulty)
        {
            if (_spirit == null || CurrentPage != Page.SpiritDetail || Busy) return;
            _difficulty = difficulty;
            _detail.HideDifficultyPopup();
            StartPurification();
        }

        /// <summary>
        /// 고를 수 있는(회색이 아닌) 난이도 중 이전에 고른 것을, 없으면 보통을, 그것도 없으면 첫 번째를 고른다.
        /// 상세를 열 때 정해 두는 기본값이며, 팝업에서 카드를 고르면 그 난이도로 바뀐다.
        /// </summary>
        public static MinigameDifficulty ChooseDifficulty(SpiritDetailData spirit, MinigameDifficulty previous)
        {
            List<DifficultyOption> enabled = spirit.Difficulties.Where(option => option.Enabled).ToList();
            if (enabled.Count == 0) return previous;
            if (enabled.Any(option => option.Difficulty == previous)) return previous;
            if (enabled.Any(option => option.Difficulty == MinigameDifficulty.Normal)) return MinigameDifficulty.Normal;
            return enabled[0].Difficulty;
        }

        private void OpenRename()
        {
            if (_spirit == null || Busy) return;
            _detail.ShowRenameSheet(_spirit.SpiritName, DefaultSpiritNameOf(_relicId));
            // 이름을 치는 동안 이름 짓기 반응의 대사를 미리 만들게 한다. 넘기는 이름은 저장할 때 반응에 넘기는 값(Rename)과 같은 식으로 얻는다.
            NamesBeforeNaming(_relicId, _spirit, _spiritDetail, out string previousName, out string defaultName);
            _dialogue?.ExpectNaming(_relicId, CareStateBefore(_relicId, _spiritDetail), previousName, defaultName);
        }

        private void Rename(string name)
        {
            if (Busy) return;
            // 서버에 보내기 전에 같은 규칙으로 먼저 걸러 바로 알려 준다(금칙어는 서버만 검사).
            if (!SpiritNameRule.TryNormalize(name, out string normalized, out string error))
            {
                _detail.ShowStatus(error);
                return;
            }

            int relicId = _relicId;
            // 앞선 저장의 응답이 아직 오지 않았다(저장 중에 탭을 떠났다 돌아온 경우). 겹쳐 보내지 않는다.
            if (_renaming.Contains(relicId))
            {
                _detail.ShowStatus("앞서 보낸 이름을 저장하는 중이에요. 잠시 뒤에 다시 해 주세요.");
                return;
            }

            Busy = true;
            _renaming.Add(relicId);
            int sequence = _viewSequence;
            // 이름 짓기 반응에 넘길 값. 저장을 누를 때 화면이 보여 주던 이름이 바꾸기 전의 이름이다.
            NamesBeforeNaming(relicId, _spirit, _spiritDetail, out string previousName, out string defaultName);
            bool reset = normalized == null;
            _detail.ShowStatus("저장하는 중…");
            // 이름 저장은 정화와 달리 탭을 잠그지 않는다. 응답을 기다리는 사이 다른 탭으로 가면 이 화면의 코루틴은 멈추지만
            // 서버는 이름을 저장한다. 그래서 요청을 셸에서 돌리고, 이름 짓기 반응은 화면이 숨겨졌어도 남긴다.
            ISpiritDialogueSource dialogue = _dialogue;
            RequestOnShell<string>((done, fail) => _backend.RenameSpirit(relicId, name, done, fail),
                saved => dialogue?.RememberNaming(relicId, previousName, saved, defaultName, reset),
                () => _renaming.Remove(relicId),
                saved =>
                {
                    Busy = false;
                    if (sequence != _viewSequence) return;
                    _pendingDetailStatus = $"이름을 '{saved}'(으)로 저장했어요.";
                    OpenDetail(relicId);
                },
                error2 =>
                {
                    Busy = false;
                    if (sequence != _viewSequence) return;
                    _detail.ShowStatus(error2);
                });
        }

        // ---------- 공통 ----------

        /// <summary>뒤로가기·홈으로. 명령이 진행 중이면 응답을 받을 화면을 지키기 위해 무시한다.</summary>
        private void OnBack()
        {
            if (Busy) return;
            ShowHome();
        }

        /// <param name="keepSequence">조회 응답이 같은 상세 안에서 유물/정령 화면을 고를 때만 true. 그 외 화면 전환은 이전 요청을 무효화한다.</param>
        /// <param name="show">
        /// 보이는 화면도 바로 바꿀지. false면 화면 번호와 탭 잠금만 바꾸고 지금 보이는 화면은 그대로 둔다.
        /// 로딩 화면을 덮은 채 다음 화면을 받는 동안 쓰고, 받은 뒤 그 화면을 그리며 다시 부른다.
        /// </param>
        private void SetPage(Page page, bool keepSequence = false, bool show = true)
        {
            if (!keepSequence) _viewSequence++;
            CurrentPage = page;
            if (show)
            {
                if (page != Page.RelicDetail && page != Page.SpiritDetail) _drawnDetail = null;
                // 건물 강화 팝업은 홈 위에 뜬다. 홈을 그대로 두고 상세 바탕만 끈다(팝업의 어두운 바탕이 홈을 가리고 누르기를 막는다).
                if (_homeRoot) _homeRoot.gameObject.SetActive(page == Page.Home || page == Page.BuildingLevelUp);
                if (_pageLayer) _pageLayer.gameObject.SetActive(page != Page.Home);
                if (_pageBackdrop) _pageBackdrop.gameObject.SetActive(page != Page.BuildingLevelUp);
            }
            // 정화 중·결과·재전송 화면에서는 탭을 넘기지 못하게 한다(보고 전에 떠나면 판이 남는다). 건물 획득 알림과 연속 기록 연출도 확인할 때까지 잡아 둔다.
            if (_root)
                _root.SetNavigationLocked(page == Page.Playing || page == Page.Result || page == Page.ReportRetry
                    || page == Page.BuildingNotice || page == Page.StreakUp);
        }

        /// <summary>
        /// 홈·상세·건물 팝업을 받는 로딩을 바꾼다. 앞의 로딩은 응답을 기다리지 않고 바로 끝낸다(새 로딩을 먼저 띄워 화면이 이어진다).
        /// 앞의 응답은 화면 번호가 달라 어차피 버려지는데, 그 응답이 늦으면 로딩 화면이 그동안 남아 입력을 막기 때문이다.
        /// </summary>
        private LoadingTicket ReplaceScreenLoading(LoadingTicket next)
        {
            LoadingTicket previous = _screenLoading;
            _screenLoading = next;
            if (previous != null && !ReferenceEquals(previous, next)) previous.Cancel();
            return next;
        }

        /// <summary>
        /// 로딩 화면이 다 차면 <paramref name="show"/>로 다음 화면을 그린다(로딩 화면이 뜨기 전에 받았으면 바로 그린다).
        /// 그사이 다른 화면으로 옮겼거나 이 화면이 숨겨졌으면 그리지 않는다.
        /// </summary>
        private void ShowWhenLoaded(LoadingTicket loading, int sequence, Action show)
        {
            int lifetime = _lifetime;
            loading.Complete(() =>
            {
                if (sequence == _viewSequence && lifetime == _lifetime) show();
            });
        }

        private static string DefaultSpiritNameOf(int relicId) =>
            WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info) ? info.DefaultSpiritName : "기본 이름";

        private string TitleOf(int relicId) =>
            WorkbenchRelicSeed.Instance.TryFind(relicId, out WorkbenchRelicInfo info) ? info.PoeticAlias : WorkbenchText.UnknownRelic;

        private void ShowPendingStatus()
        {
            if (_pendingStatus == null) return;
            _home.ShowStatus(_pendingStatus);
            _pendingStatus = null;
        }

        /// <summary>
        /// 백엔드 코루틴을 이 컴포넌트에서 돌린다. 시작한 뒤 화면이 숨겨졌으면 늦게 온 콜백을 버린다
        /// (친구 탭의 늦은 응답 세대 검사와 같은 방식).
        /// </summary>
        private void Request<T>(Func<Action<T>, Action<string>, IEnumerator> call, Action<T> completed, Action<string> failed)
        {
            int lifetime = _lifetime;
            StartCoroutine(call(
                value => { if (lifetime == _lifetime) completed(value); },
                error => { if (lifetime == _lifetime) failed(error); }));
        }

        /// <summary>
        /// 백엔드 코루틴을 꺼지지 않는 셸에서 돌린다. 이 화면이 숨겨져도 요청은 끝까지 가고, 성공하면 recorded를 늘 부른다.
        /// 화면을 바꾸는 completed·failed는 <see cref="Request{T}"/>처럼 시작한 뒤 화면이 숨겨졌으면 부르지 않는다.
        /// 셸이 없으면(작업대 씬만 단독 실행) 이 컴포넌트에서 돌리고, 그때는 숨기면 요청도 멈춘다.
        /// </summary>
        /// <param name="recorded">성공하면 화면 상태와 상관없이 부른다. 화면을 건드리지 않는 기록만 한다.</param>
        /// <param name="settled">성공이든 실패든 응답이 오면 화면 상태와 상관없이 부른다. recorded보다 뒤, completed·failed보다 앞이다.</param>
        private void RequestOnShell<T>(Func<Action<T>, Action<string>, IEnumerator> call, Action<T> recorded, Action settled,
            Action<T> completed, Action<string> failed)
        {
            int lifetime = _lifetime;
            MonoBehaviour host = SharedRecords.Current ? SharedRecords.Current : (MonoBehaviour)this;
            host.StartCoroutine(call(
                value =>
                {
                    recorded(value);
                    settled();
                    // 이 화면이 그사이 파괴됐어도 수명 번호는 OnDisable에서 올라가 있어 화면을 건드리지 않는다.
                    if (lifetime == _lifetime) completed(value);
                },
                error =>
                {
                    settled();
                    if (lifetime == _lifetime) failed(error);
                }));
        }

        private RectTransform CreateCanvas()
        {
            Canvas canvas = new GameObject("Workbench Screen UI", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(_root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _root.sceneCamera;
            canvas.planeDistance = 5;
            // 시안(1080×2400) 전체가 화면 안에 들어오는 배율. 셸의 바와 같은 배율이라 바가 덮는 비율도 시안과 같다.
            DesignUI.FitDesign(canvas.GetComponent<CanvasScaler>());
            return (RectTransform)canvas.transform;
        }

        // 실행 중에 만든 UI도 콘텐츠 씬의 렌더 레이어를 따라야 탭 카메라에 보인다.
        private void ApplyLayer() => MirrorSceneRoot.SetLayer(_canvas, _root.gameObject.layer);
    }
}
