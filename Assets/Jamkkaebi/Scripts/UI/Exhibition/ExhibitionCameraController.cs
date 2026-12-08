using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>화면별 시점을 보관하며 카메라 적용과 방문 전 시점 복구를 단독으로 담당합니다.</summary>
    public sealed class ExhibitionCameraController : MonoBehaviour
    {
        /// <summary>모든 시점에 적용하는 배율 하한.</summary>
        public const float MinimumZoom = .75f;

        /// <summary>기본 시점과 정책 포커스의 배율 상한. 배율을 직접 지정한 포커스에는 적용하지 않습니다.</summary>
        public const float MaximumViewZoom = 2f;

        /// <summary>손가락으로 확대·축소할 수 있는 배율 범위. 1은 기본 시점(그림이 화면을 덮음)이고 상한은 기본 시점 상한과 같다.</summary>
        public const float MinimumGestureZoom = 1f;
        public const float MaximumGestureZoom = MaximumViewZoom;

        /// <summary>배경 그림(4320×7680, 1000 PPU)의 절반 너비·높이. 그림 가운데가 원점이다.</summary>
        public const float ArtworkHalfWidth = 2.16f;
        public const float ArtworkHalfHeight = 3.84f;

        private static readonly Vector2 ViewportCenter = new Vector2(.5f, .5f);

        [SerializeField] private Camera _camera;
        [Tooltip("기본 시점에서 배경 그림이 화면을 빈틈없이 덮게 맞춥니다(시안 Home.psd). 긴 화면에서는 그림의 좌우가 잘립니다. " +
                 "끄면 상판 너비에 여유를 둔 시점이고, 남는 위아래는 배경 레이어가 늘어나 채웁니다.")]
        [SerializeField] private bool _coverArtwork;
        [SerializeField, Range(.75f, 2)] private float _focusZoom = 1.5f;
        [SerializeField, Min(0)] private float _transitionSeconds = .15f;
        private Vector2 _center;
        private float _zoom = 1;
        private Transform _focus;
        // 0이면 정책 배율(_focusZoom)을 쓴다. 0보다 크면 그 배율을 상한 없이 쓴다.
        private float _focusZoomOverride;
        private Vector2 _focusAnchor = ViewportCenter;
        // true면 포커스 중에도 배경 그림 밖이 보이지 않게 카메라 중심을 막는다(타이틀 화면).
        private bool _focusInsideArtwork;
        private Vector3 _savedPosition;
        private float _savedSize;
        private Vector2 _savedCenter;
        private float _savedZoom;
        private bool _captured;
        private bool _transitioning;
        // 지금 진행 중인 전환의 길이. 보통은 _transitionSeconds이고, 타이틀처럼 길이를 정해 부른 전환만 다르다.
        private float _transitionLength;
        private float _transitionStarted;
        private Vector3 _transitionPosition;
        private float _transitionSize;
        public Camera SceneCamera => _camera;
        public Vector2 Center => _center;
        public float Zoom => _zoom;
        public bool HasFocus => _focus && _focus.gameObject.activeInHierarchy;
        /// <summary>기본 시점이 배경 그림으로 화면을 덮는지(<see cref="CalculateCoverOrthographicSize"/>).</summary>
        public bool CoverArtwork => _coverArtwork;
        public void Configure(Camera camera) => _camera = camera;
        /// <summary>기본 시점의 맞춤 방식을 바꾼다. 포커스 배율(<see cref="SetFocus(Transform, float, Vector2, bool)"/>)에는 영향이 없다.</summary>
        public void SetCoverArtwork(bool cover) => _coverArtwork = cover;
        public void SetView(Vector2 center, float zoom) { _center = center; _zoom = Mathf.Clamp(zoom, .75f, 2); }

        /// <summary>
        /// 손가락 끌기로 시점을 옮긴다. 카메라 그림의 픽셀 좌표(렌더 텍스처 px)에서 from에 보이던 자리가 to로 오게 한다.
        /// 배경 그림 밖이 보이지 않게 가운데를 막는다(<see cref="ClampCenter"/>). 포커스 중에는 움직이지 않는다.
        /// </summary>
        /// <returns>시점을 옮겼으면 true.</returns>
        public bool Pan(Vector2 from, Vector2 to)
        {
            if (!_camera || HasFocus) return false;
            float size = ViewSize(_camera.aspect, _zoom);
            float perPixel = 2 * size / Mathf.Max(1, _camera.pixelHeight);
            _center = ClampCenter(_center - (to - from) * perPixel, size, _camera.aspect);
            return true;
        }

        /// <summary>
        /// 카메라 그림의 픽셀 좌표 point를 붙박고 배율을 factor배 한다(손가락 모으기·휠). 배율은
        /// <see cref="MinimumGestureZoom"/>~<see cref="MaximumGestureZoom"/>로 막고, 배경 그림 밖이 보이지 않게 가운데를 막는다.
        /// </summary>
        /// <returns>시점을 바꿨으면 true. 포커스 중이거나 factor가 양수가 아니면 false.</returns>
        public bool ZoomAt(Vector2 point, float factor)
        {
            if (!_camera || HasFocus || !(factor > 0) || float.IsInfinity(factor)) return false;
            float aspect = _camera.aspect;
            float size = ViewSize(aspect, _zoom);
            float perPixel = 2 * size / Mathf.Max(1, _camera.pixelHeight);
            Vector2 offset = (point - new Vector2(_camera.pixelWidth, _camera.pixelHeight) / 2) * perPixel;
            Vector2 anchor = _center + offset;
            float zoom = Mathf.Clamp(_zoom * factor, MinimumGestureZoom, MaximumGestureZoom);
            float next = ViewSize(aspect, zoom);
            _zoom = zoom;
            _center = ClampCenter(anchor - offset * (next / size), next, aspect);
            return true;
        }

        /// <summary>
        /// 배율은 그대로 두고 월드 위치 worldPoint가 화면 가운데에 오도록 시점을 부드럽게 옮긴다. 배치 모드가 고른 물건을 비출 때 쓴다.
        /// 배경 그림 밖이 보이지 않게 가운데를 막으므로 가장자리 근처의 대상은 가운데에서 조금 비켜 보일 수 있다. 포커스는 푼다.
        /// </summary>
        public void MoveTo(Vector3 worldPoint)
        {
            if (!_camera) return;
            var parent = _camera.transform.parent;
            Vector2 local = parent ? parent.InverseTransformPoint(worldPoint) : worldPoint;
            _focus = null;
            BeginTransition();
            _center = ClampCenter(local, ViewSize(_camera.aspect, _zoom), _camera.aspect);
        }

        /// <summary>
        /// 크기 size(카메라 절반 높이)·비율 aspect의 화면이 배경 그림(<see cref="ArtworkHalfWidth"/>×<see cref="ArtworkHalfHeight"/>) 밖을
        /// 보이지 않도록 가운데를 막는다. 화면이 그림보다 넓은 축은 가운데(0)에 둔다.
        /// </summary>
        public static Vector2 ClampCenter(Vector2 center, float size, float aspect)
        {
            float x = Mathf.Max(0, ArtworkHalfWidth - size * aspect);
            float y = Mathf.Max(0, ArtworkHalfHeight - size);
            return new Vector2(Mathf.Clamp(center.x, -x, x), Mathf.Clamp(center.y, -y, y));
        }

        /// <summary>대상을 화면 가운데에 두고 정책 배율(<c>_focusZoom</c>, 기본 시점 상한 2배 안)로 확대합니다.</summary>
        public void SetFocus(Transform target) => ApplyFocus(target, 0, ViewportCenter);

        /// <summary>
        /// 대상을 화면의 지정한 자리에 두고 지정한 배율로 확대합니다. 도깨비 상세 화면처럼 화면 일부(무대)에 대상을 맞출 때 씁니다.
        /// 기본 시점(<see cref="SetView"/>)의 2배 상한은 이 배율에 적용하지 않습니다.
        /// </summary>
        /// <param name="zoom">기본 화면(배율 1) 대비 확대 배율. 0보다 커야 하고 하한 0.75 아래는 0.75로 올립니다.</param>
        /// <param name="viewportAnchor">대상의 바닥 접점이 놓일 화면 위치. 왼쪽 아래가 (0,0), 오른쪽 위가 (1,1)입니다.</param>
        /// <param name="insideArtwork">
        /// true면 대상이 그림 가장자리에 가까워도 배경 그림 밖이 보이지 않게 카메라 중심을 막습니다(<see cref="ClampCenter"/>).
        /// 화면이 그림보다 크면 그림을 덮는 크기까지 더 확대합니다. 이때 대상은 viewportAnchor에서 조금 비켜 보일 수 있습니다.
        /// </param>
        /// <exception cref="System.ArgumentOutOfRangeException">zoom이 0 이하이거나 수가 아닌 경우.</exception>
        public void SetFocus(Transform target, float zoom, Vector2 viewportAnchor, bool insideArtwork = false)
        {
            if (!(zoom > 0) || float.IsInfinity(zoom)) throw new System.ArgumentOutOfRangeException(nameof(zoom), "배율은 0보다 커야 합니다.");
            ApplyFocus(target, Mathf.Max(MinimumZoom, zoom), viewportAnchor, _transitionSeconds, insideArtwork);
        }

        /// <summary>
        /// <see cref="SetFocus(Transform, float, Vector2, bool)"/>와 같되, 지금 시점에서 포커스 시점으로 옮겨 가는 시간을 정한다.
        /// 타이틀 화면처럼 천천히 다가가는 연출에 쓴다.
        /// </summary>
        /// <param name="transitionSeconds">옮겨 가는 시간(초). 0이면 바로 옮긴다.</param>
        /// <param name="insideArtwork">
        /// true면 대상이 그림 가장자리에 가까워도 배경 그림 밖이 보이지 않게 카메라 중심을 막는다(<see cref="ClampCenter"/>).
        /// 화면이 그림보다 크면 그림을 덮는 크기까지 더 확대한다. 이때 대상은 viewportAnchor에서 조금 비켜 보일 수 있다.
        /// </param>
        /// <exception cref="System.ArgumentOutOfRangeException">zoom이 0 이하이거나 수가 아닌 경우, transitionSeconds가 음수이거나 수가 아닌 경우.</exception>
        public void SetFocus(Transform target, float zoom, Vector2 viewportAnchor, float transitionSeconds, bool insideArtwork = false)
        {
            if (!(zoom > 0) || float.IsInfinity(zoom)) throw new System.ArgumentOutOfRangeException(nameof(zoom), "배율은 0보다 커야 합니다.");
            if (!(transitionSeconds >= 0) || float.IsInfinity(transitionSeconds))
                throw new System.ArgumentOutOfRangeException(nameof(transitionSeconds), "전환 시간은 0 이상이어야 합니다.");
            ApplyFocus(target, Mathf.Max(MinimumZoom, zoom), viewportAnchor, transitionSeconds, insideArtwork);
        }

        private void ApplyFocus(Transform target, float zoom, Vector2 viewportAnchor, float transitionSeconds = -1,
            bool insideArtwork = false)
        {
            if (_focus == target && Mathf.Approximately(_focusZoomOverride, zoom) && _focusAnchor == viewportAnchor
                && _focusInsideArtwork == insideArtwork) return;
            BeginTransition(transitionSeconds < 0 ? _transitionSeconds : transitionSeconds);
            _focus = target; _focusZoomOverride = zoom; _focusAnchor = viewportAnchor; _focusInsideArtwork = insideArtwork;
        }

        public void ClearFocus() => ClearFocus(_transitionSeconds);

        /// <summary>포커스를 풀고 기본 시점으로 돌아가되, 돌아가는 시간을 정한다.</summary>
        /// <param name="transitionSeconds">돌아가는 시간(초). 0이면 바로 돌아간다.</param>
        /// <exception cref="System.ArgumentOutOfRangeException">transitionSeconds가 음수이거나 수가 아닌 경우.</exception>
        public void ClearFocus(float transitionSeconds)
        {
            if (!(transitionSeconds >= 0) || float.IsInfinity(transitionSeconds))
                throw new System.ArgumentOutOfRangeException(nameof(transitionSeconds), "전환 시간은 0 이상이어야 합니다.");
            // 파괴된 Unity 객체도 C# 참조는 남으므로 복귀 전환을 시작합니다.
            if (ReferenceEquals(_focus, null)) return;
            BeginTransition(transitionSeconds);
            _focus = null;
        }

        private void BeginTransition() => BeginTransition(_transitionSeconds);

        private void BeginTransition(float seconds)
        {
            if (!_camera) return;
            _transitionStarted = Time.unscaledTime;
            _transitionPosition = _camera.transform.localPosition;
            _transitionSize = _camera.orthographicSize;
            _transitionLength = seconds;
            _transitioning = seconds > 0;
        }

        public void ResetView() { ClearFocus(); SetView(Vector2.zero, 1); _transitioning = false; }

        public void CaptureView()
        {
            if (_captured || !_camera) return;
            _savedPosition = _camera.transform.localPosition; _savedSize = _camera.orthographicSize;
            _savedCenter = _center; _savedZoom = _zoom; _captured = true;
        }

        public void RestoreView()
        {
            ClearFocus(); _transitioning = false;
            if (!_captured) return;
            _captured = false; _center = _savedCenter; _zoom = _savedZoom;
            if (!_camera) return;
            _camera.transform.localPosition = _savedPosition; _camera.orthographicSize = _savedSize;
        }

        /// <summary>이동 객체 갱신 이후, 배경 레이어 갱신 이전에 화면 소유자가 호출합니다.</summary>
        public void Apply()
        {
            if (!_camera) return;
            float size = ViewSize(_camera.aspect, _zoom);
            // 화면 비율이 바뀌어도 옮긴 시점이 그림 밖으로 나가지 않게 한다. 기본 가운데(0,0)는 그대로다.
            _center = ClampCenter(_center, size, _camera.aspect);
            Vector2 center = _center;
            if (HasFocus)
            {
                var parent = _camera.transform.parent;
                Vector3 local = parent ? parent.InverseTransformPoint(_focus.position) : _focus.position;
                size = _focusZoomOverride > 0
                    ? CalculateFocusOrthographicSize(_camera.aspect, _focusZoomOverride)
                    : ViewSize(_camera.aspect, Mathf.Clamp(_zoom * _focusZoom, MinimumZoom, MaximumViewZoom));
                // 긴 화면에서는 정한 배율로도 화면이 그림보다 클 수 있다. 중심만 막아서는 빈 곳이 보이므로 그림을 덮는 크기까지 줄인다.
                if (_focusInsideArtwork) size = Mathf.Min(size, CoverOrthographicSize(_camera.aspect));
                // 대상이 화면 가운데가 아닌 자리에 오도록 카메라 중심을 그만큼 반대로 민다.
                center = (Vector2)local - new Vector2((_focusAnchor.x - .5f) * 2 * size * _camera.aspect,
                    (_focusAnchor.y - .5f) * 2 * size);
                // 대상을 따라 움직여도 그림 밖의 빈 배경이 드러나지 않게 한다. 전환 중 보간도 두 끝이 막힌 범위 안이라 밖으로 나가지 않는다.
                if (_focusInsideArtwork) center = ClampCenter(center, size, _camera.aspect);
            }
            else ClearFocus();
            var position = new Vector3(center.x, center.y, -10);
            if (_transitioning)
            {
                float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01((Time.unscaledTime - _transitionStarted) / _transitionLength));
                position = Vector3.Lerp(_transitionPosition, position, t);
                size = Mathf.Lerp(_transitionSize, size, t);
                if (t >= 1) _transitioning = false;
            }
            _camera.transform.localPosition = position;
            _camera.orthographicSize = size;
        }

        public static float CalculateOrthographicSize(float aspect, float zoom) =>
            BaseOrthographicSize(aspect) / Mathf.Clamp(zoom, MinimumZoom, MaximumViewZoom);

        /// <summary>
        /// 배경 그림이 화면을 빈틈없이 덮는 카메라 크기. 배율 1에서 화면이 그림 안에 들어가고, 그림보다 긴 화면은 좌우를,
        /// 넓은 화면은 위아래를 자른다. 시안(Home.psd)이 1080×1920 그림을 1080×2400 화면 높이에 맞춘 것과 같다.
        /// </summary>
        public static float CalculateCoverOrthographicSize(float aspect, float zoom) =>
            CoverOrthographicSize(aspect) / Mathf.Clamp(zoom, MinimumZoom, MaximumViewZoom);

        private float ViewSize(float aspect, float zoom) =>
            _coverArtwork ? CalculateCoverOrthographicSize(aspect, zoom) : CalculateOrthographicSize(aspect, zoom);

        private static float CoverOrthographicSize(float aspect) =>
            Mathf.Min(ArtworkHalfHeight, ArtworkHalfWidth / Mathf.Max(.1f, aspect));

        /// <summary>포커스 전용 배율의 카메라 크기. 기본 시점과 달리 위쪽 상한이 없습니다.</summary>
        public static float CalculateFocusOrthographicSize(float aspect, float zoom) =>
            BaseOrthographicSize(aspect) / Mathf.Max(MinimumZoom, zoom);

        /// <summary>
        /// 세로 길이가 worldHeight인 대상이 화면 높이의 viewportFraction만큼 차지하게 하는 포커스 배율.
        /// </summary>
        /// <exception cref="System.ArgumentOutOfRangeException">worldHeight나 viewportFraction이 0 이하인 경우.</exception>
        public static float ZoomToFit(float aspect, float worldHeight, float viewportFraction)
        {
            if (!(worldHeight > 0)) throw new System.ArgumentOutOfRangeException(nameof(worldHeight));
            if (!(viewportFraction > 0)) throw new System.ArgumentOutOfRangeException(nameof(viewportFraction));
            // 화면 전체 높이는 카메라 크기의 두 배다.
            return BaseOrthographicSize(aspect) * 2 * viewportFraction / worldHeight;
        }

        private static float BaseOrthographicSize(float aspect) => Mathf.Max(3.84f, 2.32f / Mathf.Max(.1f, aspect));
    }
}
