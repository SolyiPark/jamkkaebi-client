using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// UI 요소를 제자리에서 위아래로 천천히 띄운다(작업대 도깨비 위의 말풍선). 붙을 때의 위치를 기준으로 삼는다.
    /// </summary>
    /// <remarks>
    /// 게임 시간 배율과 상관없이 움직인다. 탭이 숨겨지면(루트 비활성화) 멈췄다가 다시 보이면 이어서 움직인다.
    /// </remarks>
    public sealed class WorkbenchFloat : MonoBehaviour
    {
        [Tooltip("위아래로 움직이는 거리(시안 단위). 가운데에서 한쪽까지.")]
        public float amplitude = 6;
        [Tooltip("한 번 오르내리는 데 걸리는 시간(초).")]
        public float period = 2.6f;
        [Tooltip("움직임의 시작 위치(0~1). 여러 개가 같이 움직이지 않게 다르게 준다.")]
        [UnityEngine.Range(0, 1)] public float phase;

        private RectTransform _rect;
        private Vector2 _origin;
        private bool _hasOrigin;

        /// <summary>지금 기준 위치에서 떨어진 거리. 테스트가 본다.</summary>
        public float Offset { get; private set; }

        private void OnEnable()
        {
            _rect = (RectTransform)transform;
            if (!_hasOrigin)
            {
                _origin = _rect.anchoredPosition;
                _hasOrigin = true;
            }
        }

        private void OnDisable()
        {
            // 멈출 때는 기준 위치로 돌려 둔다. 다시 켜질 때 기준이 어긋나지 않게 한다.
            if (_rect) _rect.anchoredPosition = _origin;
        }

        private void Update() => Apply(Time.unscaledTime);

        /// <summary>시각에 맞는 위치로 옮긴다.</summary>
        public void Apply(float time)
        {
            if (!_rect) return;
            Offset = OffsetAt(time, amplitude, period, phase);
            _rect.anchoredPosition = _origin + new Vector2(0, Offset);
        }

        /// <summary>시각의 위아래 거리. 사인 곡선이라 끝에서 느려진다.</summary>
        public static float OffsetAt(float time, float amplitude, float period, float phase)
        {
            if (period <= 0) return 0;
            return amplitude * Mathf.Sin((time / period + phase) * Mathf.PI * 2);
        }
    }
}
