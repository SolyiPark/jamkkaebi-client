using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 붙은 틀(팝업의 <see cref="CommonPopup.Panel"/> 등) 안의 입력 칸에 초점이 있고 소프트 키보드가 그 틀을 가리면,
    /// 가리는 만큼만 틀을 위로 올린다. 키보드가 내려가거나 초점이 빠지면 제자리로 돌린다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>틀 아래 끝(버튼까지)이 키보드 위로 나오게 올리되, 입력 칸이 화면 위로 나가지는 않게 한다(<see cref="KeyboardInset.Lift"/>).</item>
    /// <item>키보드 높이는 <see cref="SoftKeyboard.Height"/>다. 에디터·데스크톱에서는 0이라 아무것도 움직이지 않는다.</item>
    /// <item>올리는 동안 틀의 <c>anchoredPosition</c>만 바꾼다. 올리기 전 자리를 기억했다가 그대로 돌려놓는다.</item>
    /// <item>누르고 있는 동안은 내려가지 않는다. 손을 뗀 뒤에 내려가 버튼 누름이 끊기지 않는다.</item>
    /// <item>탭 씬처럼 렌더 텍스처에 그리는 캔버스는 <see cref="TextureDisplay"/>로 텍스처 픽셀을 화면 픽셀로 바꿔 계산한다.</item>
    /// </list>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class KeyboardAvoider : MonoBehaviour
    {
        private RectTransform _rect;
        // 지금 올려 둔 거리(화면 픽셀)와 올리기 전 자리.
        private float _liftPixels;
        private Vector2 _rest;
        private bool _lifted;

        /// <summary>지금 올려 둔 거리(화면 픽셀). 검증용.</summary>
        internal float LiftPixels => _liftPixels;

        /// <summary>틀에 붙인다. 이미 있으면 그것을 돌려준다.</summary>
        public static KeyboardAvoider Attach(RectTransform panel)
        {
            if (!panel) return null;
            return panel.TryGetComponent(out KeyboardAvoider avoider) ? avoider : panel.gameObject.AddComponent<KeyboardAvoider>();
        }

        private void Awake() => _rect = (RectTransform)transform;

        private void OnDisable() => Settle();

        private void LateUpdate()
        {
            float target = TargetLift();
            _liftPixels = KeyboardInset.Approach(_liftPixels, target, Time.unscaledDeltaTime);
            Apply();
        }

        // 초점이 있는 입력 칸이 이 틀 안에 있고 키보드가 떠 있을 때 올릴 거리. 아니면 0.
        private float TargetLift()
        {
            // 올라간 틀의 버튼을 누르면 그 순간 입력 칸의 초점이 빠진다. 손을 떼기 전에 틀이 내려가면 누른 자리가 버튼을 벗어나
            // 눌림이 사라지므로, 누르고 있는 동안은 지금 자리를 지킨다.
            if (_liftPixels > 0 && PointerHeld()) return _liftPixels;
            RectTransform field = FocusedField();
            if (!field) return 0;
            float keyboard = SoftKeyboard.Height;
            if (keyboard <= 0) return 0;

            Camera camera = CanvasCamera();
            Rect? display = Display(camera);
            (float fieldBottom, float fieldTop) = ScreenSpan(field, camera, display);
            (float panelBottom, _) = ScreenSpan(_rect, camera, display);
            // 지금 자리에는 이미 올린 거리가 들어 있으니 빼서 올리기 전 자리로 계산한다.
            float keepBottom = Mathf.Min(fieldBottom, panelBottom) - _liftPixels;
            return KeyboardInset.Lift(keyboard, keepBottom, fieldTop - _liftPixels, Screen.height);
        }

        // 손가락이나 마우스 왼쪽 버튼이 눌려 있는지.
        private static bool PointerHeld() => Input.touchCount > 0 || Input.GetMouseButton(0);

        private RectTransform FocusedField()
        {
            EventSystem events = EventSystem.current;
            GameObject selected = events ? events.currentSelectedGameObject : null;
            if (!selected || !selected.transform.IsChildOf(transform)) return null;
            if (selected.TryGetComponent(out TMP_InputField tmp) && tmp.isFocused) return (RectTransform)tmp.transform;
            if (selected.TryGetComponent(out InputField legacy) && legacy.isFocused) return (RectTransform)legacy.transform;
            return null;
        }

        private void Apply()
        {
            if (_liftPixels <= 0)
            {
                Settle();
                return;
            }
            if (!_lifted)
            {
                _rest = _rect.anchoredPosition;
                _lifted = true;
            }
            _rect.anchoredPosition = _rest + new Vector2(0, ToParentUnits(_liftPixels));
        }

        // 올려 둔 틀을 제자리로 돌린다.
        private void Settle()
        {
            _liftPixels = 0;
            if (!_lifted || !_rect) return;
            _rect.anchoredPosition = _rest;
            _lifted = false;
        }

        // 화면 픽셀 거리를 부모 좌표의 거리로 바꾼다(캔버스 배율과 부모의 크기 변경을 함께 반영한다).
        // 렌더 텍스처에 그리는 캔버스(탭 씬)는 먼저 텍스처 픽셀 거리로 바꾼다.
        private float ToParentUnits(float pixels)
        {
            if (!(_rect.parent is RectTransform parent)) return pixels;
            Camera camera = CanvasCamera();
            Rect? display = Display(camera);
            if (display.HasValue) pixels = TextureDisplay.ToTextureDistance(pixels, camera.targetTexture.height, display.Value);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, Vector2.zero, camera, out Vector2 from);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(0, pixels), camera, out Vector2 to);
            return to.y - from.y;
        }

        // 캔버스가 렌더 텍스처에 그려지면 그 텍스처가 보이는 화면 사각형. 아니면(화면에 바로 그리면) null.
        private static Rect? Display(Camera camera)
        {
            RenderTexture texture = camera ? camera.targetTexture : null;
            return texture && TextureDisplay.ScreenRectOf != null ? TextureDisplay.ScreenRectOf(texture) : null;
        }

        private Camera CanvasCamera()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (!canvas) return null;
            canvas = canvas.rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        // 사각형의 화면 픽셀 아래 끝과 위 끝. 렌더 텍스처에 그리면 텍스처 픽셀을 그 텍스처가 보이는 화면 자리로 옮긴다.
        private static (float bottom, float top) ScreenSpan(RectTransform rect, Camera camera, Rect? display)
        {
            rect.GetWorldCorners(Corners);
            float bottom = float.MaxValue, top = float.MinValue;
            foreach (Vector3 corner in Corners)
            {
                float y = RectTransformUtility.WorldToScreenPoint(camera, corner).y;
                if (display.HasValue) y = TextureDisplay.ToScreenY(y, camera.targetTexture.height, display.Value);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
            return (bottom, top);
        }
    }
}
