using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 붙은 오브젝트가 켜질 때 미니게임 도움말 팝업(<see cref="UIPopup"/>)과 같은 팝 연출을 한 번 한다. 코드로 짓는 팝업의 틀에 붙인다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>시작 크기 → 최대 크기 → 원래 크기 순서로 바뀐다. 게임이 멈춰 있어도(timeScale 0) 움직이도록 unscaledDeltaTime을 쓴다.</item>
    /// <item>원래 크기에 배율을 곱한다. 연출 중에 다른 코드가 크기를 새로 정하면(화면 맞춤 등) 그 값을 원래 크기로 삼는다.</item>
    /// <item>LateUpdate에서 고치므로 다른 코드의 Update 배치보다 늦게 적용되고, 실행 중이 아닐 때(EditMode 테스트)는 크기를 건드리지 않는다.</item>
    /// </list>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PopIn : MonoBehaviour
    {
        /// <summary>연출 전체 시간(초). 미니게임 팝업 프리팹의 값과 같다.</summary>
        public const float Duration = .28f;
        /// <summary>처음 나타날 때의 크기 배율.</summary>
        public const float StartScale = .9f;
        /// <summary>가장 커질 때의 크기 배율.</summary>
        public const float PeakScale = 1.06f;
        /// <summary>전체 시간 중 커지는 앞부분의 비율. 나머지는 원래 크기로 돌아온다.</summary>
        private const float GrowPart = .6f;

        private float _elapsed;
        private bool _playing;
        private bool _hasWritten;
        private Vector3 _base;
        private Vector3 _written;

        /// <summary>target에 연출을 붙인다. 이미 붙어 있으면 그것을 돌려준다. 켜져 있으면 지금부터 연출한다.</summary>
        /// <exception cref="System.ArgumentNullException">target이 null인 경우.</exception>
        public static PopIn Attach(Transform target)
        {
            if (!target) throw new System.ArgumentNullException(nameof(target));
            return target.TryGetComponent(out PopIn pop) ? pop : target.gameObject.AddComponent<PopIn>();
        }

        /// <summary>연출 중인지.</summary>
        public bool Playing => _playing;

        /// <summary>
        /// 진행률 t(0~1)에서의 크기 배율. 앞 60%는 처음엔 빠르고 끝에서 느리게 커지고, 뒤 40%는 부드럽게 1로 돌아온다.
        /// </summary>
        public static float ScaleAt(float t, float start, float peak)
        {
            t = Mathf.Clamp01(t);
            if (t < GrowPart)
            {
                float grow = t / GrowPart;
                return Mathf.Lerp(start, peak, 1f - (1f - grow) * (1f - grow));
            }
            return Mathf.Lerp(peak, 1f, Mathf.SmoothStep(0f, 1f, (t - GrowPart) / (1f - GrowPart)));
        }

        private void OnEnable()
        {
            _elapsed = 0;
            _hasWritten = false;
            _playing = Application.isPlaying;
        }

        private void OnDisable()
        {
            // 연출 도중에 꺼져도 다음에 켤 때 크기가 어긋나지 않게 되돌려 둔다.
            if (_playing && _hasWritten) transform.localScale = _base;
            _playing = false;
        }

        private void LateUpdate()
        {
            if (!_playing) return;
            // 처음이거나 다른 코드가 크기를 새로 정했으면 그것을 원래 크기로 삼는다.
            if (!_hasWritten || transform.localScale != _written) _base = transform.localScale;
            float t = _elapsed / Duration;
            if (t >= 1)
            {
                transform.localScale = _base;
                _playing = false;
                return;
            }
            float scale = ScaleAt(t, StartScale, PeakScale);
            _written = new Vector3(_base.x * scale, _base.y * scale, _base.z);
            transform.localScale = _written;
            _hasWritten = true;
            _elapsed += Time.unscaledDeltaTime;
        }
    }
}
