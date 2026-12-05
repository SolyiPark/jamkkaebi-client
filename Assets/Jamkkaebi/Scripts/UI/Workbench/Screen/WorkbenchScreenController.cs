using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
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
            ReportRetry = 5
        }

        private MirrorSceneRoot _root;
        private RectTransform _canvas;
        private RectTransform _homeRoot;   // 홈 화면. 캔버스 전체.
        private RectTransform _pageLayer;  // 상세·정화 중·결과 화면. 바탕이 캔버스 전체를 덮는다.
        private RectTransform _pageRoot;   // 상세 화면을 그릴 곳. 셸의 바가 덮는 위아래를 뺀다.
        private RectTransform _relicRoot;  // 최초 정화 중인 유물 상세. 캔버스 전체(바가 위에 겹친다).
        private IWorkbenchBackend _backend;
        private WorkbenchViewDataBuilder _builder;
        private WorkbenchHomeView _home;
        private WorkbenchDetailView _detail;
        private int _lifetime;         // 숨길 때마다 올린다. 이전 수명에서 시작한 요청의 응답은 버린다.
        private int _viewSequence;     // 화면을 바꿀 때마다 올린다. 이전 화면에서 시작한 요청의 응답은 화면을 바꾸지 않는다.
        private string _pendingStatus; // 다음에 홈을 그린 뒤 안내 자리에 보일 문장(상세를 열지 못한 이유 등)
        private bool _initialized;
        private CollectionRecorder _recorder; // 셸이 없으면 null. 최초 정화를 마치면 도감에 등록한다.
        private ISpiritDialogueSource _dialogue; // 셸이 없으면 null. 최초 정화를 마치거나 관리 플레이가 성공하면 그 정령이 전할 감사를, 이름을 저장하면 이름 짓기 반응을 남긴다.

        private Func<DateTime> _clock;
        private int _relicId;                  // 상세·정화 중인 유물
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
        private string _playingTitle;          // 정화 중 화면의 제목. 재전송할 때 같은 화면을 다시 그린다.
        private string _playingDetail;         // 정화 중 화면의 두 번째 줄(유물·정령 이름과 난이도)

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
        public void Initialize(MirrorSceneRoot root, Font font, IWorkbenchBackend backend = null, Func<DateTime> clock = null,
            CollectionRecorder recorder = null, ISpiritDialogueSource dialogue = null, WorkbenchHomeArt homeArt = null)
        {
            if (_initialized) return;
            _root = root ? root : throw new ArgumentNullException(nameof(root));
            if (!font) throw new ArgumentNullException(nameof(font));

            _clock = clock ?? (() => DateTime.UtcNow);
            _recorder = recorder;
            _dialogue = dialogue;
            _backend = backend ?? WorkbenchDemo.CreateBackend(_clock);
            _builder = new WorkbenchViewDataBuilder(WorkbenchRelicSeed.Instance, IntimacyPolicy.Default, RestorePolicy.Default);
            _canvas = CreateCanvas();
            _homeRoot = UIFactory.Rect("Home", _canvas, Vector2.zero, Vector2.one);
            _pageLayer = UIFactory.Rect("Page", _canvas, Vector2.zero, Vector2.one);
            UIFactory.Image("Page Backdrop", _pageLayer, WorkbenchUI.Backdrop, Vector2.zero, Vector2.one);
            _pageRoot = UIFactory.Rect("Page Content", _pageLayer, Vector2.zero, Vector2.one);
            _relicRoot = UIFactory.Rect("Relic Content", _pageLayer, Vector2.zero, Vector2.one);
            _launcher = GetComponent<MinigameLauncher>();
            if (!_launcher) _launcher = gameObject.AddComponent<MinigameLauncher>();
            _launcher.Initialize(_root);

            _home = new WorkbenchHomeView(_homeRoot, homeArt);
            _home.Rebuilt += ApplyLayer;
            _home.SlotSelected += OpenDetail;
            _home.SpiritSelected += OpenDetail;

            _detail = new WorkbenchDetailView(_pageRoot, font, _relicRoot, homeArt);
            _detail.Rebuilt += ApplyLayer;
            _detail.BackClicked += OnBack;
            _detail.PurifyClicked += OnPurifyClicked;
            _detail.SuccessFinished += ReturnFromResult;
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
        }

        private void OnEnable()
        {
            if (!_initialized) return;
            // 숨겼다가 다시 보이면(PauseWhileHidden) 그동안 바뀌었을 수 있으니 보던 화면을 새로 조회한다.
            // 정화 중·결과·재전송 화면은 그대로 둔다(화면 오브젝트는 숨김 동안에도 남아 있다).
            if (CurrentPage == Page.Home) ShowHome();
            else if (CurrentPage == Page.RelicDetail || CurrentPage == Page.SpiritDetail) OpenDetail(_relicId);
        }

        private void Update()
        {
            // 정령 상세의 남은 시간·난이도 안내 말풍선과 성공 화면의 연출. 탭이 숨겨져 비활성이면 멈춘다.
            if (_initialized) _detail.Tick(_clock(), Time.unscaledDeltaTime);
        }

        private void OnDisable()
        {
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
                _home.SlotSelected -= OpenDetail;
                _home.SpiritSelected -= OpenDetail;
            }
            if (_detail != null)
            {
                _detail.Rebuilt -= ApplyLayer;
                _detail.BackClicked -= OnBack;
                _detail.PurifyClicked -= OnPurifyClicked;
                _detail.SuccessFinished -= ReturnFromResult;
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
            // 처음 열 때는 그린 것이 없다. 응답이 올 때까지 배경과 안내만 보인다.
            if (!_home.HasContent) _home.RenderMessage("작업대를 불러오는 중…");
            int sequence = _viewSequence;
            Request<WorkbenchSnapshot>((done, fail) => _backend.GetWorkbench(done, fail),
                snapshot =>
                {
                    // 정산 응답을 잃고 홈으로 나왔으면 완료 등록이 빠져 있다. 정령 목록으로 도감을 맞춘다(화면이 바뀌어도 맞춘다).
                    _recorder?.SyncSpirits(snapshot.Spirits);
                    if (sequence != _viewSequence) return;
                    _home.Render(_builder.Home(snapshot));
                    ShowPendingStatus();
                },
                error =>
                {
                    if (sequence != _viewSequence) return;
                    _home.RenderMessage("작업대를 불러오지 못했어요.\n" + error);
                    _pendingStatus = null;
                });
        }

        // ---------- 유물 상세 ----------

        /// <summary>유물 상세를 조회해 그린다. 최초 정화 중이면 유물 상세, 마쳤으면 정령 상세.</summary>
        public void OpenDetail(int relicId)
        {
            if (relicId != _relicId) _spirit = null;
            _relicId = relicId;
            _shownLook = null;
            SetPage(_spirit != null ? Page.SpiritDetail : Page.RelicDetail);
            if (!isActiveAndEnabled) return;
            int sequence = _viewSequence;
            _detail.RenderLoading();
            Request<RelicDetail>((done, fail) => _backend.GetRelicDetail(relicId, done, fail),
                detail =>
                {
                    if (sequence != _viewSequence) return;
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
                    if (_pendingDetailStatus != null) _detail.ShowStatus(_pendingDetailStatus);
                    _pendingDetailStatus = null;
                    if (_pendingDetailNotice != null) _detail.ShowCenterNotice(_pendingDetailNotice);
                    _pendingDetailNotice = null;
                },
                error =>
                {
                    if (sequence != _viewSequence) return;
                    _pendingStatus = error;
                    _pendingDetailNotice = null; // 상세를 열지 못했으면 띄울 곳이 없다
                    ShowHome();
                });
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
            Busy = true;
            int relicId = _relicId;
            int sequence = _viewSequence;
            // 최초 정화나 난이도가 하나뿐인 계획은 비워 보내고, 고를 수 있으면 고른 난이도를 보낸다.
            MinigameDifficulty? difficulty = CurrentPage == Page.SpiritDetail && _spirit != null && _spirit.DifficultySelectable
                ? _difficulty : (MinigameDifficulty?)null;
            _detail.ShowStatus("정화를 준비하는 중…");
            Request<PurificationSession>((done, fail) => _backend.StartPurification(relicId, difficulty, done, fail),
                session =>
                {
                    Busy = false;
                    // 시작을 기다리는 동안 화면을 떠났으면 이 판은 쓰지 않는다(같은 유물로 새 판을 시작하면 대체된다).
                    if (sequence != _viewSequence) return;
                    _session = session;
                    // 정화를 시작할 때 화면이 보여 주던 값이 관리 전의 값이다. 정산 뒤에는 어느 응답에서도 얻을 수 없다.
                    _careBefore = CareStateBefore(session.RelicId, _spiritDetail);
                    _lookBefore = session.RelicId == relicId ? _shownLook : null;
                    SetPage(Page.Playing);
                    _playingTitle = WorkbenchText.PhaseName(session.Phase)
                        + (session.Route == EntryRoute.Care ? " · 관리 플레이" : "");
                    _playingDetail = $"{PlayingNameOf(session)}\n난이도 {WorkbenchText.DifficultyName(session.Difficulty)}";
                    _detail.RenderPlaying(_playingTitle, _playingDetail);
                    int playSequence = _viewSequence;
                    StartCoroutine(_launcher.Run(session.ToSetup(), report =>
                    {
                        if (playSequence != _viewSequence) return;
                        Report(report);
                    }, error =>
                    {
                        if (playSequence != _viewSequence) return;
                        _session = null;
                        _pendingDetailStatus = error;
                        OpenDetail(relicId);
                    }));
                },
                error =>
                {
                    Busy = false;
                    if (sequence != _viewSequence) return;
                    _detail.ShowStatus(error);
                });
        }

        // ---------- 정화 중·결과 ----------
        
        private void Report(PlayReport report)
        {
            if (Busy || _session == null || report == null) return;
            Busy = true;
            _reported = report;
            string token = _session.SessionToken;
            int relicId = _session.RelicId;
            EntryRoute route = _session.Route;
            SpiritDialogueState careBefore = _careBefore;
            DokkaebiLook? lookBefore = _lookBefore;
            int sequence = _viewSequence;
            _detail.ShowStatus("결과를 보내는 중…");
            Request<SettlementResult>((done, fail) => _backend.ReportPurification(token, report, done, fail),
                settlement =>
                {
                    Busy = false;
                    // 아래 셋은 화면 번호 검사보다 앞에서 한다. 응답을 기다리는 사이 다른 화면으로 옮겼어도 남아야 한다.
                    if (settlement.CompletedNow) _recorder?.RegisterCompleted(relicId, false);
                    if (EarnsAwakening(settlement)) _dialogue?.RememberAwakening(relicId);
                    if (EarnsThanks(route, settlement)) _dialogue?.RememberCare(relicId, careBefore, settlement.Clarity);
                    if (sequence != _viewSequence) return;
                    _session = null;
                    _settlement = _builder.Settlement(relicId, settlement);
                    SetPage(Page.Result);
                    // 성공은 성공 화면(도깨비가 성공 후 모습으로 바뀌는 연출)을 보이고, 끝난 뒤 누르면 상세로 돌아간다.
                    // 실패는 결과 화면 없이 바로 상세로 돌아가 화면 가운데에 짧은 문장을 잠깐 띄운다.
                    SuccessShowData show = WorkbenchViewDataBuilder.SuccessShow(relicId, route, lookBefore, settlement);
                    if (show != null) _detail.RenderSuccess(show);
                    else
                    {
                        _pendingDetailNotice = WorkbenchText.PurifyFailed;
                        ReturnFromResult();
                    }
                },
                error =>
                {
                    // 보고는 같은 토큰·같은 결과로 다시 보내도 한 번만 정산된다(서버와 모의 백엔드 모두).
                    Busy = false;
                    if (sequence != _viewSequence) return;
                    SetPage(Page.ReportRetry);
                    _detail.RenderRetry("결과를 보내지 못했어요.\n" + error);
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

        private void RetryReport()
        {
            if (_session == null) return;
            SetPage(Page.Playing);
            // 재전송 화면의 버튼을 지우고, 보내는 중 문장을 보일 자리(Status)가 있는 정화 중 화면으로 되돌린다.
            _detail.RenderPlaying(_playingTitle, _playingDetail);
            Report(_reported);
        }

        /// <summary>
        /// 정화 중 화면에 보일 이름. 정령이 된 유물의 관리 플레이는 정령 상세와 같은 정령 이름을,
        /// 최초 정화(아직 정령이 아님)는 유물 별칭을 쓴다. 정령 상세를 받지 못했으면 별칭으로 둔다.
        /// </summary>
        private string PlayingNameOf(PurificationSession session)
        {
            bool spiritShown = session.Route == EntryRoute.Care && _spirit != null && _spirit.RelicId == session.RelicId;
            return spiritShown ? _spirit.SpiritName : TitleOf(session.RelicId);
        }

        private void ReturnFromResult()
        {
            // 성공 화면을 닫거나 실패하면 그 유물의 상세로 돌아간다. 최초 정화를 마쳤으면 정령 상세가 열린다.
            SettlementData settlement = _settlement;
            _settlement = null;
            if (settlement == null) ShowHome();
            else OpenDetail(settlement.RelicId);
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
            string previousName = _spirit != null && _spirit.RelicId == relicId ? _spirit.SpiritName : null;
            string defaultName = _spiritDetail != null && _spiritDetail.RelicId == relicId ? _spiritDetail.DefaultSpiritName : null;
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
        private void SetPage(Page page, bool keepSequence = false)
        {
            if (!keepSequence) _viewSequence++;
            CurrentPage = page;
            if (_homeRoot) _homeRoot.gameObject.SetActive(page == Page.Home);
            if (_pageLayer) _pageLayer.gameObject.SetActive(page != Page.Home);
            // 정화 중·결과·재전송 화면에서는 탭을 넘기지 못하게 한다(보고 전에 떠나면 판이 남는다).
            if (_root) _root.SetNavigationLocked(page == Page.Playing || page == Page.Result || page == Page.ReportRetry);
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
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1600);
            scaler.matchWidthOrHeight = 0;
            return (RectTransform)canvas.transform;
        }

        // 실행 중에 만든 UI도 콘텐츠 씬의 렌더 레이어를 따라야 탭 카메라에 보인다.
        private void ApplyLayer() => MirrorSceneRoot.SetLayer(_canvas, _root.gameObject.layer);
    }
}
