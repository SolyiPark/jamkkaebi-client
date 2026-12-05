using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈(전시관)의 보물상자 아이콘과 가챠 창. 상자를 여는 유일한 입구다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>아이콘은 내 홈에서만 보인다(배치를 고칠 수 있는 화면). 등장 연출 중, 도깨비 상세·배치 목록·끌기·편집 중,
    /// 창이 떠 있는 동안, 셸이 없을 때(홈 씬만 열었을 때)는 숨긴다.</item>
    /// <item>창이 열려 있는 동안 홈의 입력을 잠그고(<see cref="ExhibitionHousing.SetInteractionLocked"/>) 하단 탭 줄을 숨긴다.
    /// 나가는 길은 닫기 버튼이다(가득 찼을 때의 "작업대로 가기"는 닫고 넘어간다).</item>
    /// <item>상자 요청은 셸의 상자 창구(<see cref="BoxDesk"/>)가 보낸다. 창을 닫거나 탭이 꺼져도 요청은 끝까지 가고,
    /// 그때 온 결과는 다음에 창을 열 때 보인다. 이 화면은 요청 번호를 들지 않는다.</item>
    /// <item>구매는 재화를 쓰므로 한 번 더 묻는다. 정성이 모자란지는 여기서 막지 않고 서버의 거절을 그대로 보인다.</item>
    /// </list>
    /// </remarks>
    public sealed class GachaScreen : MonoBehaviour
    {
        private enum Mode { List, Confirm, Result }

        private ExhibitionHousing _housing;
        private MirrorSceneRoot _root;
        private ExhibitionIntro _intro;
        private ExhibitionView _exhibition;
        private DateTime? _resetAsked;   // 이미 다시 물은 초기화 시각. 같은 시각으로 또 묻지 않는다.
        private GachaView _view;
        private BoxDesk _desk;
        private BoxDesk _subscribed;
        private Func<DateTime> _clock;
        private Func<bool> _openWorkbench;
        private IWorkbenchRelicCatalog _catalog;
        private Mode _mode;
        private GachaData _data;
        private BoxOpenOutcome _shown;
        private string _error;
        private bool _openRequested;

        public bool IsOpen { get; private set; }
        public GachaView View => _view;

        /// <summary>하우징이 화면을 만들 때 한 번 부른다.</summary>
        /// <param name="canvas">창을 그릴 곳.</param>
        /// <param name="iconSlot">아이콘 자리. 없으면 canvas의 오른쪽 위에 그린다(<see cref="GachaView"/>).</param>
        /// <exception cref="ArgumentNullException">housing이나 canvas가 null인 경우.</exception>
        public void Configure(ExhibitionHousing housing, RectTransform canvas, Font font, RectTransform iconSlot = null)
        {
            if (!housing) throw new ArgumentNullException(nameof(housing));
            if (!canvas) throw new ArgumentNullException(nameof(canvas));
            if (_view != null) return;
            _housing = housing;
            _root = housing.GetComponent<MirrorSceneRoot>();
            _intro = housing.GetComponent<ExhibitionIntro>();
            _catalog = WorkbenchRelicSeed.Instance;
            _view = new GachaView(canvas, font, iconSlot);
            _view.IconClicked += OnIconClicked;
            _view.CloseClicked += Close;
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

        /// <summary>검증용. 셸의 상자 창구·시계(UTC)·작업대 이동 대신 쓸 것을 넣는다.</summary>
        internal void SetDesk(BoxDesk desk, Func<DateTime> clock = null, Func<bool> openWorkbench = null)
        {
            Unsubscribe();
            _desk = desk;
            _clock = clock;
            _openWorkbench = openWorkbench;
        }

        /// <summary>
        /// 열 수 있게 되는 대로 창을 연다. 다른 탭에서 넘어올 때(작업대의 안내) 쓴다. 홈이 아직 꺼져 있거나 등장 연출 중이면 기다린다.
        /// </summary>
        public void RequestOpen() => _openRequested = true;

        /// <summary>가챠 창을 연다. 이미 열려 있거나 지금 열 수 없으면 아무 일도 하지 않는다.</summary>
        /// <returns>열었으면 true.</returns>
        public bool Open()
        {
            if (IsOpen || !CanShowIcon()) return false;
            BoxDesk desk = Desk;
            IsOpen = true;
            _openRequested = false;
            _error = null;
            _housing.SetInteractionLocked(true);
            if (_root) _root.SetNavigationLocked(true);

            // 창이 닫혀 있던 사이에 온 결과가 있으면 그것부터 보인다.
            _shown = desk.TakeUnseen();
            _mode = _shown != null ? Mode.Result : Mode.List;
            desk.Refresh();
            Render();
            return true;
        }

        /// <summary>창을 닫고 홈의 입력과 탭 줄을 되돌린다. 나가 있는 상자 요청은 창구가 끝까지 보낸다.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shown = null;
            _error = null;
            _mode = Mode.List;
            if (_housing) _housing.SetInteractionLocked(false);
            if (_root) _root.SetNavigationLocked(false);
            _view?.HideWindow();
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
            return !_housing.InteractionLocked && !_housing.IsPicking && !_housing.IsDraggingSpirit && !_housing.IsEditingCell;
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
            if (!desk.Open(option.Source)) Render();
        }

        private void OnFooterClicked()
        {
            BoxDesk desk = Desk;
            if (!IsOpen || desk == null || _data == null) return;
            switch (_data.Footer)
            {
                case GachaFooter.Back:
                case GachaFooter.Dismiss:
                    _shown = null;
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
            if (IsOpen) Render();
        }

        private void OnOpened(BoxOpenOutcome outcome)
        {
            // 창이 닫혀 있으면 창구에 남겨 두었다가 다음에 열 때 보인다.
            if (!IsOpen) return;
            _shown = Desk.TakeUnseen() ?? outcome;
            _error = null;
            _mode = Mode.Result;
            Render();
        }

        private void OnFailed(string error)
        {
            if (!IsOpen) return;
            _error = error;
            _mode = Mode.List;
            // 실패했어도 화면이 서버의 지금 상태와 어긋나 있을 수 있어 상태만 다시 묻는다. 열기는 다시 보내지 않는다.
            if (!Desk.Refresh()) Render();
        }

        private void Render()
        {
            BoxDesk desk = Desk;
            if (!IsOpen || desk == null || _view == null) return;
            _data = _mode == Mode.Result && _shown != null ? GachaDataBuilder.Result(_shown, _catalog)
                : _mode == Mode.Confirm ? GachaDataBuilder.Confirm(desk.Status, desk.LoadingStatus)
                : GachaDataBuilder.List(desk.Status, desk.LoadingStatus, desk.Opening, desk.HasPending, desk.PendingSource,
                    NowUtc(), _error);
            _view.Render(_data);
        }

        private void Update()
        {
            if (_view == null) return;
            bool can = CanShowIcon();
            if (_openRequested && can && !IsOpen) Open();
            BoxDesk desk = Desk;
            // 창을 열어 두거나 홈에 머문 채 일일 초기화 시각을 넘기면 무료 상자·구매 상한이 풀렸는지 한 번 다시 묻는다.
            // 여는 중에는 미룬다. 초기화 전에 처리된 열기 응답이 늦게 와 옛 상태를 실으면 그 뒤에 물어야 바로잡힌다.
            if (desk != null && !desk.Opening && !desk.LoadingStatus
                && GachaDataBuilder.ResetPassed(desk.Status, NowUtc(), _resetAsked))
            {
                _resetAsked = desk.Status.NextResetAt;
                desk.Refresh();
            }
            _view.SetIcon(can && !IsOpen,
                desk != null && GachaDataBuilder.HasSomethingToOpen(desk.Status, desk.HasPending, desk.Unseen != null));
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
            _view.OptionClicked -= OnOptionClicked;
            _view.FooterClicked -= OnFooterClicked;
        }
    }
}
