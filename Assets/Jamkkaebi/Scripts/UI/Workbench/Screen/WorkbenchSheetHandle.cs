using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈의 목록 패널을 손가락으로 끌어 펼치고 접는다. 패널(시트) 루트에 붙는다.
    /// </summary>
    /// <remarks>
    /// 패널 안의 카드·탭·꺾쇠는 끌기를 받지 않으므로 그 위에서 시작한 끌기도 여기로 올라온다.
    /// 접혀 있으면 목록 스크롤을 꺼 두어 목록 위의 끌기도 여기로 온다. 펼쳐 있으면 목록은 스크롤하고, 패널 윗부분을 끌면 접힌다.
    /// 셸의 MirrorInput이 렌더 텍스처 픽셀 좌표로 끌기를 넘겨주므로, 이동량을 캔버스 배율로 나눠 시안 단위로 바꾼다.
    /// </remarks>
    public sealed class WorkbenchSheetHandle : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler,
        IEndDragHandler
    {
        // 속도를 고르게 하는 정도. 1이면 마지막 프레임 속도만 쓴다.
        private const float VelocitySmoothing = 0.5f;

        private WorkbenchSheetMotion _motion;
        private Action<float> _tick;
        private Canvas _canvas;
        private float _velocity;
        private float _lastDragTime;

        /// <summary>움직임과, 매 프레임 진행시킬 함수(지난 시간을 받는다)를 잇는다.</summary>
        public void Initialize(WorkbenchSheetMotion motion, Action<float> tick)
        {
            _motion = motion ?? throw new ArgumentNullException(nameof(motion));
            _tick = tick;
        }

        private void Update() => _tick?.Invoke(Time.unscaledDeltaTime);

        private void OnDisable()
        {
            // 끄는 중에 탭이 숨겨지면 손을 뗀 것으로 보고 가까운 쪽에 붙인다.
            if (_motion != null && _motion.Dragging) _motion.Release(0);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = true;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_motion == null || eventData.button != PointerEventData.InputButton.Left) return;
            _motion.BeginDrag();
            _velocity = 0;
            _lastDragTime = Time.unscaledTime;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_motion == null || !_motion.Dragging) return;
            float units = eventData.delta.y / ScaleFactor();
            _motion.Drag(units);
            float now = Time.unscaledTime;
            float elapsed = Mathf.Max(0.001f, now - _lastDragTime);
            _lastDragTime = now;
            _velocity = Mathf.Lerp(_velocity, units / elapsed, VelocitySmoothing);
            _tick?.Invoke(0);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_motion == null || !_motion.Dragging) return;
            // 손가락을 멈췄다가 떼면 튕긴 것이 아니다.
            float velocity = Time.unscaledTime - _lastDragTime > 0.1f ? 0 : _velocity;
            _motion.Release(velocity);
        }

        /// <summary>렌더 텍스처 픽셀을 캔버스 단위로 바꾸는 배율.</summary>
        private float ScaleFactor()
        {
            if (!_canvas) _canvas = GetComponentInParent<Canvas>();
            float scale = _canvas ? _canvas.rootCanvas.scaleFactor : 1;
            return scale > 0 ? scale : 1;
        }
    }
}
