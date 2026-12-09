using System.Collections;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 빈 새 계정을 첫 도깨비를 홈에 세우고 도감을 알기까지 이끈다. 셸(<see cref="TabHost"/>)이 시작할 때 붙인다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>단계는 저장하지 않고 작업대 수·홈에 세운 도깨비 수·계정 기록으로 계산한다(<see cref="TutorialProgress.Decide"/>).
    /// 작업대 수는 처음과 상자를 열거나 도깨비가 깨어나거나 작업대 화면이 바뀔 때만 다시 묻는다.
    /// 다시 묻기가 실패하면 예전 수를 믿지 않고 버린 뒤, 안내를 걷은 채 <see cref="RetrySeconds"/> 뒤에 다시 묻는다.</item>
    /// <item>매 프레임 화면 상태(<see cref="TutorialScene"/>)를 읽어 가리킬 곳을 정하고(<see cref="TutorialGuidance.For"/>),
    /// 그 자리를 재어 오버레이(<see cref="TutorialSpotlight"/>)를 띄운다. 잴 수 없거나 화면 밖이면 오버레이를 걷는다.</item>
    /// <item>오버레이는 자기 Overlay 캔버스(<see cref="SortingOrder"/>)에 그린다. 셸 위, 로딩 화면·타이틀·종료 묻기 창 아래다.</item>
    /// <item>끝냈거나 이미 진행한 계정이면 작업대를 묻지 않는다. 계정이 바뀌면 그 계정으로 처음부터 다시 본다.</item>
    /// <item>튜토리얼을 시작한 계정(<see cref="TutorialAccount.ShowsTips"/>)에는 필수 안내를 마친 뒤에도, 화면을 처음 볼 때
    /// 탭 상황 팁(<see cref="TutorialTips"/>)을 한 번씩 말한다. 팁은 필수 안내보다 먼저 띄우고, 누르면 본 것으로 남긴다.</item>
    /// <item>기록을 둘 곳과 계정 열쇠는 <see cref="TutorialAccount"/>가 정한다.</item>
    /// </list>
    /// </remarks>
    public sealed class TutorialGuide : MonoBehaviour
    {
        /// <summary>오버레이 캔버스의 정렬 순서. 로딩 화면(1000)과 타이틀(2000) 아래, 셸(0)과 미니게임 HUD 위다.</summary>
        public const int SortingOrder = 900;

        /// <summary>작업대 조회가 실패했을 때 다시 묻기까지 기다리는 시간(초).</summary>
        public const float RetrySeconds = 5;

        /// <summary>강조할 곳이 이보다 적게 움직이면(화면 픽셀) 오버레이를 다시 그리지 않는다.</summary>
        public const float MoveTolerance = 2;

        private TabHost _host;
        private TMP_FontAsset _messageFont;
        private TMP_FontAsset _hintFont;
        private Sprite _jeongseongIcon; // 말풍선 글 안의 정성 아이콘. 없으면 아이콘 자리를 빼고 말한다.
        private GameObject _canvasObject;
        private TutorialSpotlight _spotlight;
        private LoadingScreen _title;
        private SettingsPanel _settings;
        private AccountPanel _account;
        private readonly TutorialScene _scene = new TutorialScene();

        // 계정과 기록
        private SharedRecords _records;
        private string _owner;
        private TutorialRecord _record;
        private bool _accountDirty;
        private float _ownerRetryAt;

        // 작업대 수. 모르면 null.
        private int? _slotCount;
        private int? _spiritCount;
        // 작업대 칸 유물별 지금 페이즈(정화를 마친 횟수)
        private readonly Dictionary<int, int> _phases = new Dictionary<int, int>();
        private int _firstSlotRelic;
        private bool _fetching;
        private bool _fetchAgain;
        private int _fetchGeneration;
        private float _retryAt;
        private int? _placed;

        // 들은 곳. 인스턴스가 바뀌면 옮겨 단다.
        private BoxDesk _boxes;
        private CollectionProgress _collection;
        private DokkaebiDetailView _detailView;
        private WorkbenchScreenController.Page? _lastPage;

        // 탭 화면(찾으면 들고 있는다)
        private ExhibitionHousing _housing;
        private ExhibitionIntro _intro;
        private WorkbenchScreenController _workbench;
        private CollectionPresenter _collectionScreen;
        private FriendsPresenter _friends;
        private ProfileBar _profileBar;
        private RectTransform _slotTarget;

        private TutorialStep _step = TutorialStep.Done;
        private bool _stepDirty = true;
        private bool _finished;
        private TutorialGuidance _shown;
        private Rect? _shownRect;
        private TutorialTip? _shownTip;

        /// <summary>지금 단계. 아직 모르거나 끝났으면 <see cref="TutorialStep.Done"/>.</summary>
        public TutorialStep Step => _step;

        /// <summary>지금 띄운 안내. 걷었거나 팁을 말하는 중이면 <see cref="TutorialGuidance.Nothing"/>.</summary>
        public TutorialGuidance Shown => _shown;

        /// <summary>지금 말하는 탭 상황 팁. 없으면 null.</summary>
        public TutorialTip? ShownTip => _shownTip;

        /// <summary>오버레이. 테스트가 구멍 자리와 글을 본다.</summary>
        public TutorialSpotlight Spotlight => _spotlight;

        /// <summary>지금 계정의 기록. 아직 계정을 모르면 null.</summary>
        public TutorialRecord Record => _record;

        /// <summary>셸이 시작할 때 한 번 부른다.</summary>
        /// <param name="host">셸.</param>
        /// <param name="messageFont">말풍선 글꼴(세종학당체). 없으면 TMP 기본 글꼴.</param>
        /// <param name="hintFont">넘어가기 안내 글꼴(Pretendard). 없으면 TMP 기본 글꼴.</param>
        public void Initialize(TabHost host, TMP_FontAsset messageFont, TMP_FontAsset hintFont, Sprite jeongseongIcon = null)
        {
            if (_host) return;
            _host = host;
            _messageFont = messageFont;
            _hintFont = hintFont;
            _jeongseongIcon = jeongseongIcon;
            _title = FindAnyObjectByType<LoadingScreen>();
            _settings = GetComponent<SettingsPanel>();
            _account = GetComponent<AccountPanel>();
            ServerSession.AccountChanged += OnAccountChanged;
        }

        private void OnDestroy()
        {
            ServerSession.AccountChanged -= OnAccountChanged;
            Unsubscribe();
            _spotlight?.Destroy();
            _spotlight = null;
            if (_canvasObject) Destroy(_canvasObject);
        }

        private void Update()
        {
            if (!_host) return;
            SyncAccount();
            if (_record == null || (_finished && !TutorialAccount.ShowsTips(_record)))
            {
                Hide();
                return;
            }

            // 화면 크기가 바뀌면 띄운 말풍선을 그 자리에서 다시 놓는다. 아래 같은 안내·팁은 다시 띄우지 않으므로 여기서 맞춘다.
            _spotlight?.RelayoutIfResized();
            ExhibitionHousing housing = Housing();
            if (!_finished) Follow(housing);

            ReadScene(housing);
            TutorialTip? tip = TutorialAccount.ShowsTips(_record) ? TutorialTips.Next(_scene, _finished, _record.Has) : null;
            if (tip.HasValue)
            {
                ShowTip(tip.Value);
                return;
            }
            bool flowDone = _finished || _step == TutorialStep.Done;
            Show(flowDone
                    ? TutorialGuidance.Nothing
                    : TutorialGuidance.For(_step, _scene, PurifiedPhases(_phases, ShownRelic(), _firstSlotRelic)),
                housing);
        }

        /// <summary>필수 안내를 마치지 않은 계정의 작업대 수·세운 도깨비 수를 따라가며 단계를 다시 정한다.</summary>
        private void Follow(ExhibitionHousing housing)
        {
            SyncSubscriptions(housing);
            WatchWorkbenchPage();
            if (!_slotCount.HasValue && !_fetching && Time.unscaledTime >= _retryAt) Fetch();

            int? placed = PlacedCount(housing);
            if (placed != _placed)
            {
                _placed = placed;
                _stepDirty = true;
            }
            if (_stepDirty) Decide();
        }

        // ───── 계정 ─────

        private void OnAccountChanged() => _accountDirty = true;

        private void SyncAccount()
        {
            SharedRecords records = SharedRecords.Current;
            bool retryOwner = _owner == null && records && Time.unscaledTime >= _ownerRetryAt;
            if (records == _records && !_accountDirty && !retryOwner) return;
            _accountDirty = false;
            string owner = TutorialAccount.OwnerOf(records);
            if (owner == null) _ownerRetryAt = Time.unscaledTime + 1;
            if (records == _records && owner == _owner) return;
            Reset(records, owner);
        }

        private void Reset(SharedRecords records, string owner)
        {
            Unsubscribe();
            Hide();
            _records = records;
            _owner = owner;
            _record = records && owner != null ? new TutorialRecord(TutorialAccount.StoreFor(records), owner) : null;
            _slotCount = null;
            _spiritCount = null;
            _phases.Clear();
            _firstSlotRelic = 0;
            _placed = null;
            _fetching = false;
            _fetchAgain = false;
            _fetchGeneration++;
            _retryAt = 0;
            _step = TutorialStep.Done;
            _stepDirty = true;
            // 끝낸 계정은 작업대를 묻지 않는다.
            _finished = _record != null && _record.Has(TutorialMilestone.Finished);
        }

        // ───── 단계 ─────

        private void Decide()
        {
            if (_record == null || !_slotCount.HasValue || !_spiritCount.HasValue) return;
            // 빈 계정이면 홈 배치를 기다리지 않고 시작을 남긴다. 그 사이 상자를 열어도 안내를 건너뛰지 않는다.
            if (TutorialProgress.BeginsNow(_record, _slotCount.Value, _spiritCount.Value)) _record.Mark(TutorialMilestone.Began);
            if (!_placed.HasValue) return;
            _stepDirty = false;
            _step = TutorialProgress.Decide(_record, _slotCount.Value, _spiritCount.Value, _placed.Value);
            if (_step == TutorialStep.Done)
            {
                _record.Mark(TutorialMilestone.Finished);
                _finished = true;
                Unsubscribe();
                return;
            }
            _record.Mark(TutorialMilestone.Began);
        }

        /// <summary>홈에 세운 도깨비 수. 서버 계정은 홈 배치를 받기 전에는 모른다(null).</summary>
        private int? PlacedCount(ExhibitionHousing housing)
        {
            if (!housing) return null;
            if (_records && _records.UsesServer && !(housing.ServerSync && housing.ServerSync.Loaded)) return null;
            return housing.Wanderers.Count;
        }

        private void Fetch()
        {
            if (_fetching)
            {
                _fetchAgain = true;
                return;
            }
            IWorkbenchBackend backend = _records ? _records.Workbench : null;
            if (backend == null) return;
            _fetching = true;
            StartCoroutine(FetchRoutine(backend, _fetchGeneration));
        }

        private IEnumerator FetchRoutine(IWorkbenchBackend backend, int generation)
        {
            WorkbenchSnapshot snapshot = null;
            yield return backend.GetWorkbench(got => snapshot = got, _ => { });
            // 그 사이 계정이 바뀌었으면 버린다.
            if (generation != _fetchGeneration) yield break;
            _fetching = false;
            if (snapshot != null)
            {
                _slotCount = snapshot.Slots.Count;
                _spiritCount = snapshot.Spirits.Count;
                _phases.Clear();
                foreach (WorkbenchSlot slot in snapshot.Slots) _phases[slot.RelicId] = (int)slot.CurrentPhase;
                _firstSlotRelic = snapshot.Slots.Count > 0 ? snapshot.Slots[0].RelicId : 0;
                _stepDirty = true;
            }
            else
            {
                // 바뀌었을 수 있어서 다시 물은 것이다. 예전 수로 안내하면 이미 지난 곳을 가리킬 수 있으니 버리고,
                // 단계를 모르는 채로 안내를 걷은 뒤 잠시 뒤에 다시 묻는다(Update).
                _slotCount = null;
                _spiritCount = null;
                _step = TutorialStep.Done;
                _stepDirty = true;
                _retryAt = Time.unscaledTime + RetrySeconds;
            }
            if (_fetchAgain)
            {
                _fetchAgain = false;
                Fetch();
            }
        }

        /// <summary>작업대 상세가 보이는 유물. 상세가 아니면 0.</summary>
        private int ShownRelic()
        {
            WorkbenchScreenController workbench = Workbench();
            return workbench && workbench.CurrentPage == WorkbenchScreenController.Page.RelicDetail ? workbench.RelicId : 0;
        }

        /// <summary>
        /// 작업대 홈이 지금 그린 목록에서 칸이 모두 찼는지. 상자 쪽 상태(<see cref="BoxStatus.WorkbenchFull"/>)는 최종 정화로 칸이 비어도
        /// 바뀌지 않아 쓰지 않는다. 목록을 아직 그리지 않았으면(불러오는 중) false다.
        /// </summary>
        internal static bool WorkbenchShowsFull(WorkbenchHomeView home) => home != null && home.ShowsFull;

        /// <summary>
        /// 상자 팝업이 고를 수 있는 선택지 창을 보이는지. 상자 상태를 묻는 동안의 대기 창도 같은 제목이지만 선택지가 없고,
        /// 상자를 연 뒤의 결과 연출도 선택지 창이 아니다.
        /// </summary>
        internal static bool GachaChoicesShown(GachaView view)
        {
            if (view == null || !view.WindowVisible || (view.Reveal != null && view.Reveal.Visible)) return false;
            if (!view.TitleLabel || view.TitleLabel.text != GachaDataBuilder.Title) return false;
            foreach (Button option in view.OptionButtons)
                if (option)
                    return true;
            return false;
        }

        /// <summary>
        /// 작업대 홈에 보내지 못한 정화 결과의 다시 보내기·버리기 상자가 보이는지. 그 결과를 처리하기 전에는 정화를 시작할 수 없고,
        /// 안내 오버레이가 그 상자를 막으면 진행할 길이 없다. 다시 보낸 뒤 상세로 넘어가면 홈은 다시 그리지 않고 숨기기만 해
        /// 버튼이 남으므로, 실제로 보이는 상자만 센다.
        /// </summary>
        internal static bool HoldsUnsent(WorkbenchHomeView home) =>
            home != null && home.ResendButton && home.ResendButton.gameObject.activeInHierarchy;

        /// <summary>
        /// 안내 글에 보일 정화 횟수. 작업대 상세가 보이면 그 유물의 페이즈이고(칸에 없으면 0), 아니면 강조하는 첫 칸 유물의 페이즈다.
        /// 칸이 여럿이어도 가리키는 유물과 다른 칸의 횟수를 보이지 않는다.
        /// </summary>
        /// <param name="phases">작업대 칸 유물별 페이즈.</param>
        /// <param name="shownRelic">작업대 상세가 보이는 유물. 없으면 0.</param>
        /// <param name="firstSlotRelic">강조하는 첫 칸 유물. 없으면 0.</param>
        internal static int PurifiedPhases(IReadOnlyDictionary<int, int> phases, int shownRelic, int firstSlotRelic)
        {
            int relic = shownRelic > 0 ? shownRelic : firstSlotRelic;
            return phases.TryGetValue(relic, out int done) ? done : 0;
        }

        private void SyncSubscriptions(ExhibitionHousing housing)
        {
            BoxDesk boxes = _records ? _records.Boxes : null;
            if (boxes != _boxes)
            {
                if (_boxes != null)
                {
                    _boxes.Opened -= OnBoxOpened;
                    _boxes.Failed -= OnBoxFailed;
                }
                _boxes = boxes;
                if (_boxes != null)
                {
                    _boxes.Opened += OnBoxOpened;
                    _boxes.Failed += OnBoxFailed;
                }
            }
            CollectionProgress collection = _records ? _records.Collection : null;
            if (collection != _collection)
            {
                if (_collection != null) _collection.Changed -= OnCollectionChanged;
                _collection = collection;
                if (_collection != null) _collection.Changed += OnCollectionChanged;
            }
            DokkaebiDetailView detail = housing && housing.DetailScreen ? housing.DetailScreen.View : null;
            if (detail != _detailView)
            {
                if (_detailView != null) _detailView.AskStatusClicked -= OnAskStatus;
                _detailView = detail;
                if (_detailView != null) _detailView.AskStatusClicked += OnAskStatus;
            }
        }

        private void Unsubscribe()
        {
            if (_boxes != null)
            {
                _boxes.Opened -= OnBoxOpened;
                _boxes.Failed -= OnBoxFailed;
            }
            if (_collection != null) _collection.Changed -= OnCollectionChanged;
            if (_detailView != null) _detailView.AskStatusClicked -= OnAskStatus;
            _boxes = null;
            _collection = null;
            _detailView = null;
        }

        private void OnBoxOpened(BoxOpenOutcome _) => Fetch();

        /// <summary>열기 응답을 받지 못했어도 서버는 이미 열었을 수 있다. 작업대를 다시 물어 실제로 얻었는지 본다.</summary>
        private void OnBoxFailed(string _) => Fetch();

        private void OnCollectionChanged() => Fetch();

        private void OnAskStatus()
        {
            if (_record == null || _step != TutorialStep.TalkToSpirit) return;
            _record.Mark(TutorialMilestone.TalkedToSpirit);
            _stepDirty = true;
        }

        /// <summary>작업대 화면이 바뀌면(정화 결과를 보고 돌아옴 등) 페이즈가 바뀌었을 수 있어 다시 묻는다.</summary>
        private void WatchWorkbenchPage()
        {
            WorkbenchScreenController workbench = Workbench();
            WorkbenchScreenController.Page? page = workbench ? workbench.CurrentPage : (WorkbenchScreenController.Page?)null;
            if (page == _lastPage) return;
            bool first = !_lastPage.HasValue;
            _lastPage = page;
            if (!first && _slotCount.HasValue) Fetch();
        }

        private void OnSaid(TutorialFocus focus)
        {
            if (_record == null) return;
            if (focus == TutorialFocus.Greeting) _record.Mark(TutorialMilestone.GreetingSeen);
            else if (focus == TutorialFocus.Closing) _record.Mark(TutorialMilestone.CollectionIntroSeen);
            _stepDirty = true;
            _shown = TutorialGuidance.Nothing;
            _shownRect = null;
        }

        // ───── 화면 읽기 ─────

        private ExhibitionHousing Housing()
        {
            if (!_housing)
            {
                MirrorSceneRoot root = _host.GetRoot(_host.IndexOf(ShellNavigator.HomeTabId));
                _housing = root ? root.GetComponent<ExhibitionHousing>() : null;
                _intro = _housing ? _housing.GetComponent<ExhibitionIntro>() : null;
            }
            return _housing;
        }

        private WorkbenchScreenController Workbench()
        {
            if (!_workbench)
            {
                MirrorSceneRoot root = _host.GetRoot(_host.IndexOf(ShellNavigator.WorkbenchTabId));
                _workbench = root ? root.GetComponent<WorkbenchScreenController>() : null;
            }
            return _workbench;
        }

        private CollectionPresenter CollectionScreen()
        {
            if (!_collectionScreen)
            {
                MirrorSceneRoot root = _host.GetRoot(_host.IndexOf(TutorialTabs.CollectionTabId));
                _collectionScreen = root ? root.GetComponent<CollectionPresenter>() : null;
            }
            return _collectionScreen;
        }

        private FriendsPresenter Friends()
        {
            if (!_friends)
            {
                MirrorSceneRoot root = _host.GetRoot(_host.IndexOf(TutorialTabs.FriendsTabId));
                _friends = root ? root.GetComponent<FriendsPresenter>() : null;
            }
            return _friends;
        }

        private ProfileBar ProfileBarOf()
        {
            if (!_profileBar && _host.profileBar) _profileBar = _host.profileBar.GetComponent<ProfileBar>();
            return _profileBar;
        }

        private void ReadScene(ExhibitionHousing housing)
        {
            TutorialScene scene = _scene;
            scene.Ready = IsReady(housing);
            scene.Tab = _host.ActiveIndex >= 0 && _host.catalog && _host.ActiveIndex < _host.catalog.tabs.Count
                ? TutorialTabs.Of(_host.catalog.tabs[_host.ActiveIndex].id)
                : TutorialTab.Other;

            GachaScreen gacha = housing ? housing.Gacha : null;
            scene.GachaOpen = gacha && gacha.IsOpen;
            GachaReveal reveal = gacha && gacha.View != null ? gacha.View.Reveal : null;
            scene.GachaPurifyReady = scene.GachaOpen && reveal != null && reveal.Current == GachaReveal.Stage.Result
                                     && IsPressable(reveal.PurifyButton);

            ArrangeMode arrange = housing ? housing.Arrange : null;
            scene.ArrangeActive = arrange && arrange.IsActive;
            scene.ArrangeSpiritMode = scene.ArrangeActive && arrange.SpiritMode;
            scene.ArrangeDrawerOpen = scene.ArrangeActive && arrange.View != null && arrange.View.DrawerOpen;
            scene.HasUnplacedSpiritCard = scene.ArrangeSpiritMode && UnplacedCard(arrange);

            DokkaebiDetailScreen detail = housing ? housing.DetailScreen : null;
            scene.SpiritDetailOpen = detail && detail.IsOpen;
            scene.AskStatusReady = scene.SpiritDetailOpen && detail.View != null && IsPressable(detail.View.AskStatusButton);

            WorkbenchScreenController workbench = Workbench();
            WorkbenchDetailView detailView = workbench ? workbench.Detail : null;
            scene.WorkbenchPage = workbench ? workbench.CurrentPage : WorkbenchScreenController.Page.Home;
            scene.WorkbenchBusy = workbench && (workbench.Busy || HoldsUnsent(workbench.Home) || detailView != null
                && (detailView.SuccessShowing || detailView.DifficultyPopupShowing || detailView.RenamePopupShowing));
            scene.PurifyReady = IsPressable(PurifyButtonOf(workbench));
            scene.WorkbenchSheetOpen = workbench && workbench.Home != null && !workbench.Home.Sheet.IsCollapsed;

            // 탭 상황 팁
            scene.SpiritPageReady = workbench && workbench.CurrentPage == WorkbenchScreenController.Page.SpiritDetail
                                    && detailView != null && detailView.Buttons.ContainsKey("Rename");
            scene.WorkbenchFull = WorkbenchShowsFull(workbench ? workbench.Home : null);
            // 받아 둔 상자 상태가 있으면 상자 창은 선택지를 먼저 그리고 상태를 다시 묻는다. 그 응답을 받은 뒤에 설명한다.
            BoxDesk desk = _records ? _records.Boxes : null;
            scene.GachaChoicesOpen = scene.GachaOpen && !(desk != null && desk.LoadingStatus)
                                     && GachaChoicesShown(gacha ? gacha.View : null);
            // 배치 모드는 들어갈 때마다 서랍의 유물·보유 목록을 다시 받는다.
            scene.ArrangeLoading = scene.ArrangeActive && housing
                                   && ((housing.Inventory && housing.Inventory.Loading) || (housing.ServerSync && housing.ServerSync.Busy));
            CollectionPresenter collection = CollectionScreen();
            scene.CollectionRelicOpen = collection && collection.Page == CollectionPage.Relic;
            FriendsPresenter friends = Friends();
            scene.FriendsListOpen = friends && friends.Page == "Friends" && !friends.ServerBusy && friends.ListReady;
            // 친구 도깨비 상세는 방문 화면과 보상 버튼을 가리므로, 닫힐 때까지 방문 팁을 미룬다.
            scene.FriendVisitOpen = friends && friends.Page == "Visit" && !friends.ServerBusy && friends.VisitSession != null
                                    && friends.VisitSession.Scene != null && !friends.VisitSession.Loading
                                    && !(friends.DokkaebiDetail && friends.DokkaebiDetail.IsOpen);
            ProfileBar bar = ProfileBarOf();
            scene.StreakVisible = bar && bar.streak && bar.streak.gameObject.activeInHierarchy;
            scene.SuccessJeongseongShown = workbench && workbench.CurrentPage == WorkbenchScreenController.Page.Result
                                           && detailView != null && detailView.SuccessDone && detailView.SuccessJeongseongPill;
        }

        /// <summary>
        /// 안내를 띄워도 되는지. 셸이 준비됐고 탭을 바꾸는 중이 아니며, 타이틀 덮개와 로딩 화면이 걷혔고, 홈 등장 연출을 마쳤으며,
        /// 미니게임처럼 다른 화면이 셸을 덮지 않고, 설정·계정 창이 닫혀 있으며, 홈이 촬영 모드가 아닐 때다.
        /// </summary>
        private bool IsReady(ExhibitionHousing housing)
        {
            if (!_host.IsReady || _host.IsBusy || _host.BarsHeld) return false;
            if (_title && _title.Stage != TitleStage.Done) return false;
            if (LoadingOverlay.CurrentStage != LoadingOverlayStage.Hidden) return false;
            MirrorSceneRoot active = _host.ActiveRoot;
            if (!active || active.CoverShell) return false;
            if (_settings && _settings.IsOpen) return false;
            if (_account && _account.IsOpen) return false;
            if (!housing || (_intro && !_intro.IsComplete)) return false;
            // 촬영 모드는 홈 입력을 잠그고 나가기 X와 셔터만 남긴다. 오버레이가 그것들을 막지 않게 걷는다.
            if (housing.Screenshot && housing.Screenshot.IsActive) return false;
            return true;
        }

        private static bool IsPressable(Selectable button) =>
            button && button.gameObject.activeInHierarchy && button.IsInteractable();

        private static Button UnplacedCard(ArrangeMode arrange)
        {
            if (!arrange || arrange.View == null) return null;
            var cards = arrange.View.Cards;
            var placed = arrange.View.CardPlaced;
            for (int i = 0; i < cards.Count && i < placed.Count; i++)
                if (cards[i] && cards[i].gameObject.activeInHierarchy && !placed[i]) return cards[i];
            return null;
        }

        private static Button PurifyButtonOf(WorkbenchScreenController workbench)
        {
            if (!workbench || workbench.CurrentPage != WorkbenchScreenController.Page.RelicDetail) return null;
            WorkbenchDetailView detail = workbench.Detail;
            return detail != null && detail.Buttons.TryGetValue("Purify", out Button button) ? button : null;
        }

        // ───── 띄우기 ─────

        private void Show(TutorialGuidance guidance, ExhibitionHousing housing)
        {
            if (guidance.Focus == TutorialFocus.None)
            {
                Hide();
                return;
            }
            EnsureSpotlight();
            _shownTip = null;
            if (guidance.IsSay)
            {
                if (guidance == _shown && _spotlight.IsShowing) return;
                _shown = guidance;
                _shownRect = null;
                TutorialFocus focus = guidance.Focus;
                _spotlight.Say(guidance.Message, () => OnSaid(focus));
                return;
            }

            Rect? rect = Resolve(guidance.Focus, housing);
            if (!rect.HasValue)
            {
                Hide();
                return;
            }
            if (guidance == _shown && _spotlight.IsShowing && _shownRect.HasValue && Near(_shownRect.Value, rect.Value)) return;
            _shown = guidance;
            _shownRect = rect;
            _spotlight.Point(rect.Value, guidance.Message, IsShaped(guidance.Focus));
        }

        private void Hide()
        {
            if (_spotlight != null && _spotlight.IsShowing) _spotlight.Hide();
            _shown = TutorialGuidance.Nothing;
            _shownRect = null;
            _shownTip = null;
        }

        /// <summary>탭 상황 팁을 말한다. 가리킬 곳이 있으면 동그라미로 보이지만 누르기는 막고, 화면 어디든 누르면 본 것으로 남긴다.</summary>
        private void ShowTip(TutorialTip tip)
        {
            EnsureSpotlight();
            Rect? rect = TutorialTarget.OnScreen(TipTarget(tip));
            bool sameSpot = rect.HasValue == _shownRect.HasValue && (!rect.HasValue || Near(rect.Value, _shownRect.Value));
            if (_shownTip == tip && _spotlight.IsShowing)
            {
                // 같은 팁이 떠 있는데 짚을 곳만 옮겼으면(화면 크기 변화 등) 말풍선 순서를 그대로 두고 구멍만 옮긴다.
                if (!sameSpot)
                {
                    _shownRect = rect;
                    _spotlight.Retarget(rect);
                }
                return;
            }
            _shown = TutorialGuidance.Nothing;
            _shownRect = rect;
            _shownTip = tip;
            // 정성 설명은 정화 성공 연출 위에 뜬다. 뒤의 밝은 글자가 겹쳐 보이지 않게 짙게 덮고, 정성 알약은 그 모양대로 밝힌다.
            bool onSuccess = tip == TutorialTip.Jeongseong;
            _spotlight.Say(TutorialText.Tip(tip), rect, () => OnTipSaid(tip), shaped: onSuccess, deep: onSuccess);
        }

        private void OnTipSaid(TutorialTip tip)
        {
            _record?.Mark(tip);
            _shownTip = null;
            _shownRect = null;
        }

        /// <summary>팁이 가리킬 곳. 없으면 null(구멍 없이 말한다).</summary>
        private Rect? TipTarget(TutorialTip tip)
        {
            switch (tip)
            {
                case TutorialTip.SuccessStreak:
                    ProfileBar bar = ProfileBarOf();
                    return bar && bar.streak ? TutorialTarget.ScreenRectOf(bar.streak.rectTransform) : null;
                case TutorialTip.Jeongseong:
                    WorkbenchScreenController workbench = Workbench();
                    RectTransform pill = workbench && workbench.Detail != null ? workbench.Detail.SuccessJeongseongPill : null;
                    return pill ? TutorialTarget.ScreenRectOf(pill) : null;
                case TutorialTip.FriendVisit:
                    FriendsPresenter friends = Friends();
                    // 누르기를 바라는 안내가 아니라 설명이므로, 오늘 보상을 받아 버튼이 꺼져 있어도 보이면 가리킨다.
                    return friends && friends.Buttons != null && friends.Buttons.TryGetValue("VisitReward", out Button reward) && reward
                        ? RectOf(reward)
                        : null;
                default:
                    return null;
            }
        }

        private void EnsureSpotlight()
        {
            if (_spotlight != null) return;
            _canvasObject = new GameObject("Tutorial Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            // 셸 씬과 함께 내려가도록 셸 씬에 둔다(시작할 때 활성 씬이 로딩 씬일 수 있다).
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(_canvasObject, gameObject.scene);
            var canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            DesignUI.FitDesign(_canvasObject.GetComponent<CanvasScaler>());
            _spotlight = new TutorialSpotlight((RectTransform)_canvasObject.transform, _messageFont, _hintFont, _jeongseongIcon);
        }

        private static bool Near(Rect a, Rect b) =>
            Mathf.Abs(a.xMin - b.xMin) <= MoveTolerance && Mathf.Abs(a.yMin - b.yMin) <= MoveTolerance &&
            Mathf.Abs(a.xMax - b.xMax) <= MoveTolerance && Mathf.Abs(a.yMax - b.yMax) <= MoveTolerance;

        /// <summary>
        /// 가리킬 곳의 화면 사각형. 지금 잴 수 없거나 가운데가 화면 밖이면 null이다.
        /// 오버레이는 구멍 밖 누르기를 막으므로, 보이지 않는 곳을 가리키면 화면 전체가 막힌다.
        /// </summary>
        private Rect? Resolve(TutorialFocus focus, ExhibitionHousing housing) => TutorialTarget.OnScreen(Measure(focus, housing));

        private Rect? Measure(TutorialFocus focus, ExhibitionHousing housing)
        {
            switch (focus)
            {
                case TutorialFocus.HomeTab:
                    return TabRect(ShellNavigator.HomeTabId);
                case TutorialFocus.WorkbenchTab:
                    return TabRect(ShellNavigator.WorkbenchTabId);
                case TutorialFocus.CollectionTab:
                    return TabRect(TutorialTabs.CollectionTabId);
                case TutorialFocus.GachaIcon:
                    return housing && housing.Gacha && housing.Gacha.View != null && housing.Gacha.View.IconVisible
                        ? RectOf(housing.Gacha.View.IconButton)
                        : null;
                case TutorialFocus.GachaPurify:
                    return housing && housing.Gacha && housing.Gacha.View != null ? RectOf(housing.Gacha.View.Reveal.PurifyButton) : null;
                case TutorialFocus.WorkbenchSlot:
                    return RectOf(SlotTarget());
                case TutorialFocus.PurifyButton:
                    return RectOf(PurifyButtonOf(Workbench()));
                case TutorialFocus.SpiritArrangeIcon:
                    return housing && housing.Hud && housing.Hud.View != null && housing.Hud.View.Visible
                        ? RectOf(housing.Hud.View.DokkaebiButton)
                        : null;
                case TutorialFocus.ArrangeDrawer:
                    return housing && housing.Arrange && housing.Arrange.View != null ? RectOf(housing.Arrange.View.RelicTabButton) : null;
                case TutorialFocus.SpiritCard:
                    return housing ? RectOf(UnplacedCard(housing.Arrange)) : null;
                case TutorialFocus.ArrangeExit:
                    return housing && housing.Arrange && housing.Arrange.View != null ? RectOf(housing.Arrange.View.ExitButton) : null;
                case TutorialFocus.PlacedSpirit:
                    return PlacedSpiritRect(housing);
                case TutorialFocus.AskStatus:
                    return housing && housing.DetailScreen && housing.DetailScreen.View != null
                        ? RectOf(housing.DetailScreen.View.AskStatusButton)
                        : null;
                default:
                    return null;
            }
        }

        private static Rect? RectOf(Component target) =>
            target ? TutorialTarget.ScreenRectOf((RectTransform)target.transform) : null;

        /// <summary>
        /// 동그라미 대신 그 버튼 크기·모양대로(모서리가 둥근 네모) 밝힐 곳인지. 하단 탭 버튼과 [안부 묻기] 버튼이다.
        /// 가로로 아주 긴 버튼(<see cref="TutorialSpotlightLayout.IsWide"/>)은 따로 정하지 않아도 그 모양대로 밝힌다.
        /// </summary>
        private static bool IsShaped(TutorialFocus focus) =>
            focus == TutorialFocus.HomeTab || focus == TutorialFocus.WorkbenchTab || focus == TutorialFocus.CollectionTab
            || focus == TutorialFocus.AskStatus;

        private Rect? TabRect(string tabId)
        {
            Transform tab = _host.toolbar ? _host.toolbar.Find("Tab_" + tabId) : null;
            return tab ? TutorialTarget.ScreenRectOf((RectTransform)tab) : null;
        }

        /// <summary>작업대 홈에서 정화 중인 첫 유물의 칸. 작업대가 다시 그리면 새로 찾는다.</summary>
        private RectTransform SlotTarget()
        {
            if (_firstSlotRelic <= 0) return null;
            string name = "Slot_" + _firstSlotRelic;
            if (_slotTarget && _slotTarget.name == name && _slotTarget.gameObject.activeInHierarchy) return _slotTarget;
            WorkbenchScreenController workbench = Workbench();
            _slotTarget = workbench ? FindDeep(workbench.transform, name) as RectTransform : null;
            return _slotTarget;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (!child.gameObject.activeSelf) continue;
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        /// <summary>
        /// 셸 바(위 프로필 바·아래 탭 줄) 밖의 홈 화면에 보이는 첫 도깨비. 홈을 확대했거나 걸어 나가 바 아래나 화면 밖에만 있으면 null.
        /// 바 아래를 누르면 셸 바가 받아 도깨비에 닿지 않는다.
        /// </summary>
        private static Rect? PlacedSpiritRect(ExhibitionHousing housing)
        {
            if (!housing || !housing.SafeArea) return null;
            Rect? safe = TutorialTarget.ScreenRectOf(housing.SafeArea);
            if (!safe.HasValue) return null;
            foreach (DokkaebiWanderer wanderer in housing.Wanderers)
            {
                if (!wanderer || !TitleFocus.TryBounds(wanderer.transform, out Bounds bounds)) continue;
                Rect? rect = TutorialTarget.Inside(TutorialTarget.ScreenRectOf(bounds, housing.SceneCamera), safe.Value);
                if (rect.HasValue) return rect;
            }
            return null;
        }
    }
}
