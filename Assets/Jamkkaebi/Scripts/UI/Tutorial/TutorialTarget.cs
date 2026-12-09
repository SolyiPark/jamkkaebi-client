using Jamkkaebi.Scripts.UI.Common;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 강조할 곳이 실제 화면의 어디에 보이는지(화면 픽셀) 잰다. 셸의 UI와, 렌더 텍스처로 그리는 탭 씬의 UI·물체를 모두 다룬다.
    /// </summary>
    /// <remarks>
    /// 탭 씬은 카메라가 렌더 텍스처에 그리고 셸이 그 텍스처를 화면에 보인다. 그래서 텍스처 픽셀을 구한 뒤
    /// <see cref="TextureDisplay.ScreenRectOf"/>로 화면 픽셀로 한 번 더 바꾼다. 그 텍스처가 지금 보이지 않으면(숨겨진 탭) 잴 수 없다.
    /// </remarks>
    public static class TutorialTarget
    {
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>
        /// UI 요소의 화면 사각형. 잴 수 없으면(꺼졌거나, 그리는 캔버스가 꺼졌거나, 그 탭이 보이지 않음) null.
        /// </summary>
        /// <remarks>
        /// 셸은 콘텐츠가 화면을 덮는 동안 오브젝트는 켜 둔 채 캔버스 컴포넌트만 끈다. 그래서 오브젝트가 켜져 있어도
        /// 위쪽 캔버스가 하나라도 꺼져 있으면 보이지 않는 것으로 본다.
        /// </remarks>
        public static Rect? ScreenRectOf(RectTransform target)
        {
            if (!target || !target.gameObject.activeInHierarchy) return null;
            Canvas canvas = null;
            foreach (Canvas parent in target.GetComponentsInParent<Canvas>())
            {
                if (!parent.enabled) return null;
                canvas = parent;
            }
            if (!canvas) return null;
            // GetComponentsInParent는 가까운 것부터 주므로 마지막이 맨 위 캔버스다.
            canvas = canvas.rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            target.GetWorldCorners(Corners);
            return FromWorld(Corners, camera);
        }

        /// <summary>월드에 놓인 물체(도깨비 그림 등)의 화면 사각형. 잴 수 없으면 null.</summary>
        /// <param name="bounds">물체의 월드 범위(Renderer.bounds 등).</param>
        /// <param name="camera">그 물체를 그리는 카메라.</param>
        public static Rect? ScreenRectOf(Bounds bounds, Camera camera)
        {
            if (!camera) return null;
            Vector3 min = bounds.min, max = bounds.max;
            Corners[0] = new Vector3(min.x, min.y, bounds.center.z);
            Corners[1] = new Vector3(min.x, max.y, bounds.center.z);
            Corners[2] = new Vector3(max.x, max.y, bounds.center.z);
            Corners[3] = new Vector3(max.x, min.y, bounds.center.z);
            return FromWorld(Corners, camera);
        }

        /// <summary>
        /// 화면 안에서 누를 수 있는 사각형만 남긴다. 가운데가 화면 밖이면(홈을 확대해 밀려났거나 도깨비가 걸어 나감) null.
        /// </summary>
        /// <param name="rect">화면 픽셀 사각형. null이면 null.</param>
        public static Rect? OnScreen(Rect? rect) => OnScreen(rect, new Vector2(Screen.width, Screen.height));

        /// <summary><see cref="OnScreen(Rect?)"/>를 주어진 화면 크기(픽셀)로 잰다.</summary>
        internal static Rect? OnScreen(Rect? rect, Vector2 screenSize) => Inside(rect, new Rect(Vector2.zero, screenSize));

        /// <summary>가운데가 area(화면 픽셀) 안에 드는 사각형만 남긴다. 아니면 null.</summary>
        /// <param name="rect">화면 픽셀 사각형. null이면 null.</param>
        /// <param name="area">누를 수 있는 곳(셸 바를 뺀 홈 화면 등).</param>
        public static Rect? Inside(Rect? rect, Rect area)
        {
            if (!rect.HasValue) return null;
            return area.Contains(rect.Value.center) ? rect : null;
        }

        /// <summary>
        /// 카메라가 그린 점(텍스처에 그리면 텍스처 픽셀)들을 감싸는 화면 사각형. camera가 null이면 점이 이미 화면 픽셀이다(Overlay 캔버스).
        /// </summary>
        private static Rect? FromWorld(Vector3[] corners, Camera camera)
        {
            RenderTexture texture = camera ? camera.targetTexture : null;
            Rect? shown = null;
            if (texture && TextureDisplay.ScreenRectOf != null)
            {
                shown = TextureDisplay.ScreenRectOf(texture);
                if (!shown.HasValue) return null;
            }

            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector3 point = camera ? camera.WorldToScreenPoint(corner) : corner;
                // 셸이 없으면(탭 씬만 단독으로 연 경우) 텍스처 픽셀을 화면 픽셀로 본다.
                if (shown.HasValue)
                {
                    point.x = TextureDisplay.ToScreenX(point.x, texture.width, shown.Value);
                    point.y = TextureDisplay.ToScreenY(point.y, texture.height, shown.Value);
                }
                xMin = Mathf.Min(xMin, point.x);
                yMin = Mathf.Min(yMin, point.y);
                xMax = Mathf.Max(xMax, point.x);
                yMax = Mathf.Max(yMax, point.y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }
    }
}
