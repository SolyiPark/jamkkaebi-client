using Jamkkaebi.Scripts.UI.Shell;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 홈 전시관의 누름 입력. 누르기는 선택, 길게 누르기는 메뉴(도깨비 끌기 포함)이고, 길게 누르기 전에 끌면 시점을 옮긴다.
    /// 두 손가락은 모으기·벌리기로 확대·축소하며 함께 옮기고, 마우스 휠은 그 자리를 붙박고 확대·축소한다.
    /// 시점 이동은 <see cref="ExhibitionHousing.CanMoveCamera"/>일 때만 한다.
    /// 배치 모드(<see cref="ArrangeMode"/>)가 켜져 있으면 누르기는 편집할 물건 고르기이고, 편집 대상을 끌면 옮기며, 그 밖을 끌면 시점을 옮긴다.
    /// </summary>
    public sealed class HousingSurfaceInput : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
        IPointerUpHandler, IDragHandler, IMirrorGestureOwner, IMirrorCancelHandler, IMirrorPinchHandler, IScrollHandler
    {
        /// <summary>누른 자리에서 이만큼(렌더 텍스처 px) 움직이면 누르기를 취소하고 시점 이동으로 본다.</summary>
        public const float PanThreshold = 12;
        /// <summary>휠 한 칸의 확대 비.</summary>
        public const float WheelStep = 1.15f;
        [SerializeField] private float _holdSeconds = .45f;
        private ExhibitionHousing _housing;
        private PointerEventData _pointer;
        private Vector2 _press;
        private float _pressedAt;
        private int _itemId;
        private bool _chosen;
        private bool _validPress;
        private bool _holding;
        private bool _cancelClick;
        private bool _dragging;
        private bool _panning;
        // 이 누름이 배치 모드의 편집 대상을 끄는 중인지.
        private bool _arranging;
        public bool OwnsGesture => _holding && _pointer != null;
        private bool ArrangeActive => _housing && _housing.Arrange && _housing.Arrange.IsActive;
        public void Configure(ExhibitionHousing housing) => _housing = housing;
        public void OnPointerDown(PointerEventData data)
        {
            // 앞선 누름이 끝났다는 신호를 받지 못한 채 새 누름이 오면, 끌던 도깨비를 되돌리고 새로 시작한다.
            if (_dragging) CancelHold();
            _cancelClick = false;
            _panning = false;
            _pointer = data; _press = data.position; _pressedAt = Time.unscaledTime; _chosen = false;
            _itemId = _housing.ItemAtTexturePoint(data.position);
            if (ArrangeActive)
            {
                // 배치 모드에서는 길게 누르기 메뉴가 없다. 편집 대상을 눌렀으면 끌기, 아니면 끌어서 시점 이동이다.
                _validPress = false;
                _arranging = _housing.Arrange.BeginDrag(data.position);
                return;
            }
            _validPress = _housing.CanEdit && (_itemId != 0 || _housing.Surface.TryGetCell(_housing.SceneCamera, data.position, out _));
        }

        private void Update()
        {
            if (_pointer == null || !_validPress || OwnsGesture || !_housing.CanEdit) return;
            if (Time.unscaledTime - _pressedAt < _holdSeconds) return;
            _pointer.eligibleForClick = false;
            _cancelClick = true;
            _holding = true;
            _housing.ShowHoldMenu(_press, _itemId);
        }

        public void OnDrag(PointerEventData data)
        {
            if (_pointer == null) return;
            if (_arranging)
            {
                if ((data.position - _press).magnitude > PanThreshold) { _cancelClick = true; _pointer.eligibleForClick = false; }
                _housing.Arrange.DragTo(data.position);
                return;
            }
            if (!OwnsGesture)
            {
                // 길게 누르기 전에 움직이면 누르기와 클릭을 함께 취소하고 시점을 옮깁니다.
                if (!_panning && (data.position - _press).magnitude > PanThreshold)
                { _validPress = false; _cancelClick = true; _pointer.eligibleForClick = false; _panning = true; }
                if (_panning && _housing && _housing.CanMoveCamera) _housing.CameraController.Pan(data.position - data.delta, data.position);
                return;
            }
            // 도깨비의 이동을 고르면 같은 누름으로 끌고 다니다가 손을 뗀 칸에 놓는다.
            if (_dragging) { _housing.DragSpiritTo(data.position); return; }
            if (_chosen) return;
            if (!_housing.Menu.TryChoose(data.position, out var action)) return;
            _chosen = true;
            if (action == HousingAction.Move && _housing.BeginSpiritDrag(_itemId, data.position)) { _dragging = true; return; }
            _housing.ExecuteAction(_itemId, action);
        }

        /// <summary>
        /// 손을 떼지 않았는데 입력이 끊겼을 때(포커스 상실, 탭 전환 등) 누름 종료보다 먼저 불린다.
        /// 끌던 도깨비를 마지막 손가락 위치에 놓지 않고 원래 자리로 되돌린다.
        /// </summary>
        public void OnMirrorCancel() => CancelHold();

        /// <summary>
        /// 두 손가락: 가운데의 이동만큼 옮기고 그 자리를 붙박아 거리 비만큼 확대·축소한다. 길게 누르기 메뉴나 도깨비 끌기 중이면 무시한다.
        /// 두 번째 손가락이 닿으면 누르기·길게 누르기는 취소된다.
        /// </summary>
        public void OnMirrorPinch(Vector2 previousCenter, Vector2 center, float scale)
        {
            if (OwnsGesture || !_housing) return;
            // 두 손가락이 닿으면 편집 대상 끌기를 멈추고 확대·축소한다.
            if (_arranging) { _housing.Arrange.EndDrag(); _arranging = false; }
            _validPress = false; _cancelClick = true; _panning = true;
            if (_pointer != null) _pointer.eligibleForClick = false;
            if (!_housing.CanMoveCamera) return;
            var camera = _housing.CameraController;
            camera.Pan(previousCenter, center);
            camera.ZoomAt(center, scale);
        }

        /// <summary>마우스 휠(에디터): 휠 자리를 붙박고 한 칸에 <see cref="WheelStep"/>배씩 확대·축소한다.</summary>
        public void OnScroll(PointerEventData data)
        {
            if (!_housing || OwnsGesture || !_housing.CanMoveCamera || Mathf.Approximately(data.scrollDelta.y, 0)) return;
            _housing.CameraController.ZoomAt(data.position, data.scrollDelta.y > 0 ? WheelStep : 1 / WheelStep);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (_dragging && _housing) _housing.EndSpiritDrag(data.position);
            _dragging = false;
            if (_arranging && _housing && _housing.Arrange) _housing.Arrange.EndDrag();
            _arranging = false;
            CancelHold();
        }

        private void CancelHold()
        {
            // 손을 떼지 않고 끊긴 끌기(화면 숨김 등)는 놓지 않고 되돌린다.
            if (_dragging && _housing) _housing.CancelSpiritDrag();
            _dragging = false;
            if (_arranging && _housing && _housing.Arrange) _housing.Arrange.EndDrag();
            _arranging = false;
            _panning = false;
            _pointer = null; _itemId = 0; _chosen = false; _validPress = false; _holding = false;
            if (_housing) _housing.HideHoldMenu();
        }
        private void OnDisable() { _cancelClick = true; CancelHold(); }
        public void OnPointerClick(PointerEventData data)
        {
            if (!_housing || _cancelClick || OwnsGesture) return;
            if (ArrangeActive) { _housing.Arrange.Tap(data.position); return; }
            if (_housing.IsEditingCell)
            {
                if (_housing.Surface.TryGetCell(_housing.SceneCamera, data.position, out var cell)) _housing.SelectCell(cell);
            }
            else _housing.SelectAtTexturePoint(data.position);
        }
    }
}
