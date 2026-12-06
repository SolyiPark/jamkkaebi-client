using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈(전시관)의 상자 아이콘과 상자 팝업. 상자를 여는 유일한 입구다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>아이콘은 내 홈에서만 보인다(배치를 고칠 수 있는 화면). 등장 연출 중, 도깨비 상세·끌기·편집 중,
    /// 팝업이 떠 있는 동안, 셸이 없을 때(홈 씬만 열었을 때)는 숨긴다.</item>
    /// <item>무료 상자가 없으면 아이콘 아래에 다음 무료 상자까지 남은 시간을 띄운다. 그 시각이 지나면 상태를 한 번 다시 묻는다.</item>
    /// <item>아이콘을 누르면 무료 상자가 있을 때는 팝업 없이 바로 열고, 없으면 선물 상자와 상자 구매
    /// 두 가지를 고르는 팝업을 띄운다(<see cref="GachaDataBuilder.OpensFreeDirectly"/>). 상태를 모르면 물어 보고 정한다.
    /// 작업대의 빈 슬롯에서 넘어올 때(<see cref="RequestOpen"/>)도 아이콘을 누른 것과 같다.</item>
    /// <item>상자를 열면(무료·선물·구매·결과 다시 확인) 팝업을 닫고 상자를 여는 연출(<see cref="GachaReveal"/>)을 띄운다.
    /// 흔들리는 상자를 누르면 열리고 「도깨비 발견!」 화면으로 끝난다. 연출 중에는 셸의 바도 같은 세기로 어둡게 한다
    /// (<see cref="MirrorSceneRoot.SetShellDim"/>). 열기가 실패하면 연출을 닫고 팝업에 이유를 보인다.</item>
    /// <item>팝업이 떠 있는 동안 홈의 입력을 잠근다(<see cref="ExhibitionHousing.SetInteractionLocked"/>). 팝업의 어두운 막은 셸의 바 아래까지
    /// 화면 전체를 덮고, 셸의 바도 막과 같은 세기로 어둡게 하되 상단 바의 정성 칸만 밝게 둔다(가진 정성을 보며 고른다). 그래서 하단 탭 줄은
    /// 숨기지 않고 어둡게 보인다.
    /// 나가는 길은 X다(가득 찼을 때의 "작업대로"도 닫는다). 연출은 결과 화면의 닫기로만 닫는다.</item>
    /// <item>상자 요청은 셸의 상자 창구(<see cref="BoxDesk"/>)가 보낸다. 팝업을 닫거나 탭이 꺼져도 요청은 끝까지 가고,
    /// 그때 온 결과는 다음에 아이콘을 누를 때 먼저 보인다. 이 화면은 요청 번호를 들지 않는다.</item>
    /// <item>구매는 재화를 쓰므로 한 번 더 묻는다. 정성이 모자란지는 여기서 막지 않고 서버의 거절을 그대로 보인다.</item>
    /// <item>이미 가진 도깨비가 나오면 작업대를 한 번 조회해 작업대에서 보이는 모습·이름으로 그린다(<see cref="GachaDataBuilder.DuplicateLook"/>,
    /// <see cref="GachaDataBuilder.DuplicateName"/>). 조회가 끝날 때까지 상자는 결과를 기다리는 채로 흔들린다. 조회가 실패하거나 작업대에 없으면
    /// 실루엣과 별칭으로 그린다.</item>
    /// </list>
    /// </remarks>
    public sealed class GachaScreen : MonoBehaviour
    {
        // Checking: 아이콘을 눌렀지만 상태를 몰라 무료 상자를 바로 열지 팝업을 띄울지 기다리는 중.
        // Reveal: 상자를 여는 연출(응답을 기다리는 중 포함)과 결과 화면.
        private enum Mode { List, Confirm, Checking, Reveal }

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private ExhibitionIntro _intro;
        private ExhibitionView _exhibition;
        private DateTime? _resetAsked;   // 이미 다시 물은 초기화 시각. 같은 시각으로 또 묻지 않는다.
        private DateTime? _freeAsked;    // 이미 다시 물은 무료 상자 시각.
        private GachaView _view;
        private BoxDesk _desk;
        private BoxDesk _subscribed;
        private Func<DateTime> _clock;
        private Func<bool> _openWorkbench;
        private Func<int, bool> _openRelic;
        private IWorkbenchRelicCatalog _catalog;
        private Mode _mode;
        private GachaData _data;
        private string _error;
        private bool _openRequested;
        private bool _dimmedShell;       // 셸의 바를 어둡게 걸어 두었는지. 건 것만 푼다.
        private int? _balanceBefore;     // 연출이 보낸 열기 요청 직전의 가진 정성. 모르거나 다시 보낸 요청이면 null.
        private int _lookRequest;        // 이미 가진 도깨비의 작업대 모습을 묻는 요청 번호. 연출을 새로 띄우거나 닫으면 올려 늦은 응답을 버린다.

        public bool IsOpen { get; private set; }
        public GachaView View => _view;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <param name="canvas">팝업을 그릴 곳.</param>
        /// <param name="iconSlot">아이콘 자리. 없으면 canvas의 오른쪽 위에 그린다(<see cref="GachaView"/>).</param>
        /// <param name="art">아이콘 그림·남은 시간 글꼴·공용 팝업 그림·연출 그림. 없으면 단색으로 그린다.</param>
        /// <param name="stage">상자를 여는 연출을 그릴 화면 전체. 없으면 canvas에 그린다.</param>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, Font font, RectTransform iconSlot = null,
            HomeHudArt art = null, RectTransform stage = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _intro = housing.GetComponent<ExhibitionIntro>();
            _catalog = WorkbenchRelicSeed.Instance;
            _view = new GachaView(canvas, font, iconSlot, art, stage);
            _view.IconClicked += OnIconClicked;
            _view.CloseClicked += Close;
            _view.Reveal.CloseClicked += Close;
            _view.Reveal.PurifyClicked += OnPurifyClicked;
            _view.OptionClicked += OnOptionClicked;
            _view.FooterClicked += OnFooterClicked;
            _exhibition = housing.GetComponent<ExhibitionView>();
            if (_exhibition) _exhibition.BecameVisible += OnHomeVisible;
            if (isActiveAndEnabled) Desk?.Refresh();
        }

        // 홈은 다른 탭에 가 있어도 꺼지지 않는다(ContinueRunning). 그래서 다시 보일 때의 갱신은 OnEnable이 아니라 탭 표시 통지에 건다.
        private void OnHomeVisible()
        {
            if (_view != null && isActiveAndEnabled) Desk?.Refresh();
        }

        /// <summary>검증용. 셸의 상자 창구·시계(UTC)·작업대 이동·유물 상세 이동 대신 쓸 것을 넣는다.</summary>
        internal void SetDesk(BoxDesk desk, Func<DateTime> clock = null, Func<bool> openWorkbench = null,
            Func<int, bool> openRelic = null)
        {
            Unsubscribe();
            _desk = desk;
            _clock = clock;
            _openWorkbench = openWorkbench;
            _openRelic = openRelic;
        }

        /// <summary>
        /// 열 수 있게 되는 대로 아이콘을 누른 것처럼 한다. 다른 탭에서 넘어올 때(작업대의 안내) 쓴다.
        /// 홈이 아직 꺼져 있거나 등장 연출 중이면 기다린다.
        /// </summary>
        public void RequestOpen() => _openRequested = true;

        /// <summary>
        /// 아이콘을 누른 것과 같다. 팝업을 띄우고 홈을 잠근다. 닫혀 있던 사이에 온 결과가 있으면 그 상자의 연출부터 보이고,
        /// 무료 상자가 있으면 바로 열며, 없으면 선물·구매 선택지를 보인다. 이미 떠 있거나 지금 띄울 수 없으면 아무 일도 하지 않는다.
        /// </summary>
        /// <returns>팝업을 띄웠으면 true.</returns>
        public bool Open()
        {
            if (IsOpen || !CanShowIcon()) return false;
            BoxDesk desk = Desk;
            IsOpen = true;
            _openRequested = false;
            _error = null;
            _housing.SetInteractionLocked(true);
            if (_root) _root.SetNavigationLocked(true);

            BoxOpenOutcome unseen = desk.TakeUnseen();
            if (unseen != null)
            {
                // 닫혀 있던 사이에 온 결과는 이미 잔액에 들어 있다.
                ShowReveal();
                Present(desk, unseen, CurrentJeongseong(desk));
                desk.Refresh();
                return true;
            }

            // 상태를 모르면 물어 보고, 답이 오면(OnDeskChanged) 무엇을 보일지 정한다. 실패해도 다시 묻지 않고 선택지를 보인다.
            _mode = Mode.Checking;
            if (desk.Status == null && !desk.LoadingStatus) desk.Refresh();
            if (desk.LoadingStatus) Render();
            else Decide(desk, true);
            return true;
        }

        /// <summary>무료 상자를 바로 열지, 선물·구매 선택지를 보일지 정한다.</summary>
        /// <param name="refresh">선택지를 보일 때 상태를 다시 물을지. 방금 받은 상태로 정했으면 다시 묻지 않는다.</param>
        private void Decide(BoxDesk desk, bool refresh)
        {
            _mode = Mode.List;
            if (GachaDataBuilder.OpensFreeDirectly(desk.Status, desk.LoadingStatus, desk.Opening, desk.HasPending))
            {
                // 여는 동안과 결과는 연출이 그린다.
                if (StartOpening(desk, BoxSource.Free)) return;
            }
            else if (refresh)
            {
                // 가격·선물·구매 횟수는 서버가 바꿨을 수 있어 선택지를 띄우며 새로 묻는다. 묻는 동안 선택지는 잠긴다.
                desk.Refresh();
            }
            Render();
        }

        /// <summary>
        /// 연출을 띄우고 그 경로로 상자를 연다. 모의 백엔드는 응답을 같은 프레임에 줄 수 있어(창구의 Opened가 Open 안에서 불린다)
        /// 연출을 먼저 띄운다.
        /// </summary>
        /// <returns>요청을 내보냈으면 true. 여는 중이라 창구가 받지 않았으면 연출을 거두고 false.</returns>
        private bool StartOpening(BoxDesk desk, BoxSource source)
        {
            ShowReveal();
            // 다시 보내는 요청은 서버가 앞서 이미 뽑고 정성을 셈했을 수 있어 요청 직전 값으로 셈하지 않는다.
            _balanceBefore = desk.HasPending ? null : CurrentJeongseong(desk);
            if (desk.Open(source)) return true;
            _view.Reveal.Hide();
            _mode = Mode.List;
            return false;
        }

        /// <summary>팝업을 거두고 연출을 처음부터 띄운다. 결과는 오는 대로 <see cref="Present"/>가 넣는다.</summary>
        private void ShowReveal()
        {
            _mode = Mode.Reveal;
            _error = null;
            _lookRequest++;
            _view.HideWindow();
            _view.Reveal.Begin();
            // 누른 그 프레임에 셸이 탭 줄을 숨기지 않도록 바로 알린다(잠금과 어둡게 하기가 같은 프레임에 걸린다).
            SyncShellDim();
        }

        /// <summary>창을 닫고 홈의 입력과 탭 줄을 되돌린다. 나가 있는 상자 요청은 창구가 끝까지 보낸다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _error = null;
            _mode = Mode.List;
            if (_housing) _housing.SetInteractionLocked(false);
            if (_root)
            {
                _root.SetNavigationLocked(false);
                if (_dimmedShell) _root.SetShellDim(0);
            }
            _dimmedShell = false;
            _balanceBefore = null;
            _lookRequest++;
            _view?.HideWindow();
            _view?.Reveal.Hide();
        }

        /// <summary>셸의 상자 창구. 셸이 없으면(홈 씬만 열었을 때) null이고 아이콘을 보이지 않는다.</summary>
        private BoxDesk Desk
        {
            get
            {
                BoxDesk desk = _desk ?? SharedRecords.Current?.Boxes;
                if (!ReferenceEquals(desk, _subscribed))
                {
                    Unsubscribe();
                    _subscribed = desk;
                    if (desk != null)
                    {
                        desk.Changed += OnDeskChanged;
                        desk.Opened += OnOpened;
                        desk.Failed += OnFailed;
                    }
                }
                return desk;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed == null) return;
            _subscribed.Changed -= OnDeskChanged;
            _subscribed.Opened -= OnOpened;
            _subscribed.Failed -= OnFailed;
            _subscribed = null;
        }

        // "오늘·내일"은 서버의 날짜로 가른다. 셸의 공유 시계는 서버 시각에 맞춰져 있어 기기 시계가 어긋나도 맞다.
        private DateTime NowUtc()
        {
            if (_clock != null) return _clock();
            GameClock clock = SharedRecords.Current ? SharedRecords.Current.GameClock : null;
            return clock != null ? DateTime.SpecifyKind(clock.Now - GameClock.KoreaOffset, DateTimeKind.Utc) : DateTime.UtcNow;
        }

        private bool CanShowIcon()
        {
            if (_view == null || !isActiveAndEnabled || !_housing || Desk == null) return false;
            var policy = _housing.BehaviorPolicy;
            if (policy && !policy.AllowLayoutEditing) return false;
            if (_intro && !_intro.IsComplete) return false;
            if (_root && _root.ShellBarsHeld) return false;
            return !_housing.InteractionLocked && !_housing.IsDraggingSpirit && !_housing.IsEditingCell;
        }

        private void OnIconClicked() => Open();

        private void OnOptionClicked(int index)
        {
            BoxDesk desk = Desk;
            if (!IsOpen || desk == null || _data == null || index < 0 || index >= _data.Options.Count) return;
            GachaOption option = _data.Options[index];
            if (!option.Enabled) return;
            _error = null;
            if (_mode == Mode.List && option.NeedsConfirm && !desk.HasPending)
            {
                _mode = Mode.Confirm;
                Render();
                return;
            }

            _mode = Mode.List;
            // 여는 중이면 창구가 받지 않는다. 그때는 그대로 둔다.
            if (!StartOpening(desk, option.Source)) Render();
        }

        private void OnFooterClicked()
        {
            BoxDesk desk = Desk;
            if (!IsOpen || desk == null || _data == null) return;
            switch (_data.Footer)
            {
                case GachaFooter.Back:
                    _mode = Mode.List;
                    Render();
                    break;
                case GachaFooter.ForgetPending:
                    _error = null;
                    if (desk.ForgetPending()) desk.Refresh();
                    Render();
                    break;
                case GachaFooter.GoToWorkbench:
                    // 탭 잠금을 먼저 풀어야 탭 줄이 돌아온 뒤에 전환된다.
                    Close();
                    if (_openWorkbench != null) _openWorkbench();
                    else ShellNavigator.OpenWorkbench();
                    break;
            }
        }

        private void OnDeskChanged()
        {
            // 연출은 창구의 상태와 상관없이 제 시간으로 흐른다. 결과와 실패만 받는다.
            if (!IsOpen || _mode == Mode.Reveal) return;
            BoxDesk desk = Desk;
            if (_mode == Mode.Checking && desk != null && !desk.LoadingStatus) Decide(desk, false);
            else Render();
        }

        private void OnOpened(BoxOpenOutcome outcome)
        {
            // 창이 닫혀 있으면 창구에 남겨 두었다가 다음에 열 때 보인다.
            if (!IsOpen) return;
            BoxDesk desk = Desk;
            BoxOpenOutcome shown = desk.TakeUnseen() ?? outcome;
            // 연출이 보낸 요청의 결과면 요청 직전 값에서 셈한다(서버 모드의 프로필은 이 응답 뒤에 다시 조회해 아직 묵었다).
            int? before = _mode == Mode.Reveal && shown == outcome ? _balanceBefore : null;
            _balanceBefore = null;
            int? balance = GachaDataBuilder.BalanceAfter(shown, before, CurrentJeongseong(desk));
            // 연출 중이면 흔들리는 상자에 결과를 넣는다. 앞서 보낸 요청의 응답이 팝업을 보는 사이에 왔으면 연출을 새로 띄운다.
            if (_mode != Mode.Reveal) ShowReveal();
            Present(desk, shown, balance);
        }

        /// <summary>
        /// 결과를 띄운 연출에 넣는다. 새 도깨비는 바로 넣고, 이미 가진 도깨비는 작업대를 조회해 그 모습·이름을 정한 뒤에 넣는다.
        /// </summary>
        /// <param name="balance">결과를 반영한 가진 정성. 조회 전에 셈해 둔다(조회하는 사이에 바뀌지 않는다).</param>
        private void Present(BoxDesk desk, BoxOpenOutcome outcome, int? balance)
        {
            int request = ++_lookRequest;
            if (outcome.Result != AcquireResult.Duplicate || desk.Backend == null)
            {
                Deliver(request, outcome, balance, null);
                return;
            }
            // 최초 정화 중인 도깨비가 완성된 초상·이름으로 나오면 정화로 드러날 정체를 미리 보이게 된다. 그래서 작업대의 지금 모습·이름을 따른다.
            // 응답은 같은 프레임에 올 수도 있다(모의 백엔드). 실패하면 정체를 드러내지 않는 실루엣과 별칭으로 둔다.
            StartCoroutine(desk.Backend.GetWorkbench(
                snapshot => Deliver(request, outcome, balance, snapshot),
                _ => Deliver(request, outcome, balance, null)));
        }

        private void Deliver(int request, BoxOpenOutcome outcome, int? balance, WorkbenchSnapshot workbench)
        {
            // 연출을 닫았거나 새로 띄웠으면 늦은 조회 응답을 버린다.
            if (request != _lookRequest || !IsOpen || _mode != Mode.Reveal || _view == null) return;
            _view.Reveal.SetOutcome(GachaDataBuilder.Reveal(outcome, _catalog, balance, workbench));
        }

        /// <summary>새 도깨비의 「유물 정화하러 가기」. 창을 닫아 탭 잠금을 푼 뒤 작업대의 그 유물 상세로 간다.</summary>
        private void OnPurifyClicked(int relicId)
        {
            if (!IsOpen) return;
            Close();
            if (_openRelic != null) _openRelic(relicId);
            else ShellNavigator.OpenWorkbenchDetail(relicId);
        }

        private static int? CurrentJeongseong(BoxDesk desk) =>
            desk == null ? null : WorkbenchScreenController.JeongseongOf(desk.Backend);

        private void OnFailed(string error)
        {
            if (!IsOpen) return;
            _error = error;
            if (_mode == Mode.Reveal) _view.Reveal.Hide();
            _mode = Mode.List;
            // 실패했어도 화면이 서버의 지금 상태와 어긋나 있을 수 있어 상태만 다시 묻는다. 열기는 다시 보내지 않는다.
            if (!Desk.Refresh()) Render();
        }

        private void Render()
        {
            BoxDesk desk = Desk;
            if (!IsOpen || desk == null || _view == null || _mode == Mode.Reveal) return;
            _data = _mode == Mode.Checking ? GachaDataBuilder.Checking()
                : _mode == Mode.Confirm ? GachaDataBuilder.Confirm(desk.Status, desk.LoadingStatus)
                : GachaDataBuilder.List(desk.Status, desk.LoadingStatus, desk.Opening, desk.HasPending, desk.PendingSource,
                    NowUtc(), _error, CurrentJeongseong(desk));
            _view.Render(_data);
        }

        /// <summary>
        /// 상자를 고르는 팝업이 떠 있는 동안 남은 시간(분)이나 가진 정성이 바뀌면 다시 그린다. 상태가 그대로면 분마다 한 번이다.
        /// </summary>
        private void RefreshChoices(BoxDesk desk, TimeSpan? remaining)
        {
            if (!IsOpen || _mode != Mode.List || _data == null || !_data.Choices || desk == null) return;
            string countdown = _data.Countdown.Length > 0 && remaining.HasValue
                ? GachaDataBuilder.FormatCountdown(GachaDataBuilder.CountdownMinutes(remaining.Value))
                : _data.Countdown;
            if (countdown != _data.Countdown || CurrentJeongseong(desk) != _data.Jeongseong) Render();
        }

        private void Update()
        {
            if (_view == null) return;
            bool can = CanShowIcon();
            if (_openRequested && can && !IsOpen) Open();
            BoxDesk desk = Desk;
            DateTime now = NowUtc();
            // 팝업을 열어 두거나 홈에 머문 채 일일 초기화 시각이나 다음 무료 상자 시각을 넘기면 무료 상자·구매 상한이 풀렸는지
            // 한 번 다시 묻는다. 여는 중에는 미룬다. 초기화 전에 처리된 열기 응답이 늦게 와 옛 상태를 실으면 그 뒤에 물어야 바로잡힌다.
            if (desk != null && !desk.Opening && !desk.LoadingStatus)
            {
                if (GachaDataBuilder.ResetPassed(desk.Status, now, _resetAsked))
                {
                    _resetAsked = desk.Status.NextResetAt;
                    desk.Refresh();
                }
                else if (GachaDataBuilder.FreeTimePassed(desk.Status, now, _freeAsked))
                {
                    _freeAsked = desk.Status.FreeNextOpenAt;
                    desk.Refresh();
                }
            }
            TimeSpan? remaining = desk != null ? GachaDataBuilder.FreeRemaining(desk.Status, now) : null;
            // 무료·선물 상자처럼 열 것이 있을 때만 원래 색에 점을 붙이고, 구매만 남으면 흐리게 그린다(누르면 팝업은 뜬다).
            _view.SetIcon(can && !IsOpen,
                desk != null && GachaDataBuilder.HasSomethingToOpen(desk.Status, desk.HasPending, desk.Unseen != null),
                remaining.HasValue ? GachaDataBuilder.CountdownMinutes(remaining.Value) : (int?)null);
            RefreshChoices(desk, remaining);
            _view.Relayout();
            _view.Tick(Time.unscaledDeltaTime);
            if (IsOpen && _mode == Mode.Reveal) _view.Reveal.Tick(Time.unscaledDeltaTime);
            SyncShellDim();
        }

        /// <summary>
        /// 창의 어두운 막과 같은 세기로 셸의 바를 어둡게 한다. 연출은 연출의 막을, 팝업은 공용 팝업의 막(<see cref="CommonPopup.DimAlpha"/>)을 따른다.
        /// 막이 걷히면 0으로 돌린다.
        /// 이 창이 건 것만 풀어, 다른 화면이 건 요청은 건드리지 않는다.
        /// </summary>
        private void SyncShellDim()
        {
            bool reveal = IsOpen && _mode == Mode.Reveal && _view != null;
            bool popup = IsOpen && !reveal && _view != null && _view.WindowVisible;
            float dim = reveal ? _view.Reveal.DimLevel : popup ? CommonPopup.DimAlpha : 0;
            if (!_root || (dim <= 0 && !_dimmedShell)) return;
            _root.SetShellDim(dim);
            _dimmedShell = dim > 0;
        }

        private void OnEnable()
        {
            // 홈 루트가 꺼졌다 켜지는 정책으로 바뀌어도 상태를 다시 묻게 둔다.
            if (_view != null) Desk?.Refresh();
        }

        private void OnDisable()
        {
            Close();
            if (_view != null) _view.SetIcon(false, false);
        }

        private void OnDestroy()
        {
            Close();
            Unsubscribe();
            if (_exhibition) _exhibition.BecameVisible -= OnHomeVisible;
            if (_view == null) return;
            _view.IconClicked -= OnIconClicked;
            _view.CloseClicked -= Close;
            _view.Reveal.CloseClicked -= Close;
            _view.Reveal.PurifyClicked -= OnPurifyClicked;
            _view.OptionClicked -= OnOptionClicked;
            _view.FooterClicked -= OnFooterClicked;
        }
    }
}
