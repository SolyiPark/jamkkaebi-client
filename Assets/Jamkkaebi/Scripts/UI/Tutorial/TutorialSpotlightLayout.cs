using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Tutorial
{
    /// <summary>
    /// 튜토리얼 강조 구멍의 자리 계산. 모든 사각형은 오버레이의 왼쪽 아래를 원점으로 한 같은 좌표계(캔버스 단위)다.
    /// </summary>
    /// <remarks>
    /// 구멍은 동그라미다. 강조할 곳을 감싸는 원의 바깥 사각형(정사각형)으로 다룬다.
    /// 가로로 긴 곳(<see cref="IsWide"/>, 긴 버튼)은 동그라미가 버튼 바깥까지 밝히므로 그 모양대로 모서리가 둥근 네모로 뚫고, 말풍선은 바로 위에 둔다.
    /// </remarks>
    public static class TutorialSpotlightLayout
    {
        /// <summary>강조할 곳의 대각선보다 구멍 지름을 이만큼(양쪽 합) 크게 잡아 가장자리가 원에 닿지 않게 한다.</summary>
        public const float HolePadding = 32f;

        /// <summary>구멍의 가장 작은 지름(캔버스 단위). 작은 아이콘도 동그라미가 눈에 띄게 한다.</summary>
        public const float MinHoleDiameter = 180f;

        /// <summary>말풍선과 구멍 사이 간격.</summary>
        public const float BubbleGap = 32f;

        /// <summary>말풍선과 화면 가장자리 사이 최소 여백.</summary>
        public const float EdgeMargin = 48f;

        /// <summary>너비가 높이의 이 배수 이상이면 가로로 긴 곳으로 보고 그 모양대로 뚫는다.</summary>
        public const float WideAspect = 3f;

        /// <summary>가로로 긴 곳의 구멍을 강조할 곳보다 사방으로 이만큼 크게 잡는다.</summary>
        public const float WideHolePadding = 8f;

        /// <summary>가로로 긴 구멍의 모서리 반지름 최대값. 구멍 높이의 반을 넘지 않는다.</summary>
        public const float MaxWideCornerRadius = 40f;

        /// <summary>가로로 긴 곳(긴 버튼)인지. 그 모양대로 뚫고 말풍선을 바로 위에 둔다.</summary>
        public static bool IsWide(Rect target) => target.height > 0 && target.width >= WideAspect * target.height;

        /// <summary>가로로 긴 구멍의 모서리 반지름.</summary>
        public static float CornerRadius(Rect hole) => Mathf.Min(hole.height / 2, MaxWideCornerRadius);

        /// <summary>
        /// 구멍 자리. 보통은 강조할 곳을 감싸는 동그라미 구멍의 바깥 정사각형(가운데는 강조할 곳의 가운데)이고,
        /// 가로로 긴 곳(<see cref="IsWide"/>)이나 그 모양대로 밝히라고 한 곳(<paramref name="shaped"/>)은 그곳을 사방
        /// <see cref="WideHolePadding"/>만큼 키운 사각형이다.
        /// </summary>
        public static Rect HoleFor(Rect target, bool shaped = false)
        {
            if (shaped || IsWide(target))
                return new Rect(target.x - WideHolePadding, target.y - WideHolePadding,
                    target.width + 2 * WideHolePadding, target.height + 2 * WideHolePadding);
            float diameter = Mathf.Max(Mathf.Sqrt(target.width * target.width + target.height * target.height) + HolePadding,
                MinHoleDiameter);
            return new Rect(target.center.x - diameter / 2, target.center.y - diameter / 2, diameter, diameter);
        }

        /// <summary>
        /// bounds 안에서 inner 바깥을 겹치지 않게 덮는 네 사각형(왼쪽, 오른쪽, 아래, 위). inner가 bounds를 넘으면 잘라 계산한다.
        /// 덮을 곳이 없는 쪽은 크기가 0이다.
        /// </summary>
        public static Rect[] Surround(Rect bounds, Rect inner)
        {
            float x0 = Mathf.Clamp(inner.xMin, bounds.xMin, bounds.xMax);
            float x1 = Mathf.Clamp(inner.xMax, x0, bounds.xMax);
            float y0 = Mathf.Clamp(inner.yMin, bounds.yMin, bounds.yMax);
            float y1 = Mathf.Clamp(inner.yMax, y0, bounds.yMax);
            return new[]
            {
                new Rect(bounds.xMin, bounds.yMin, x0 - bounds.xMin, bounds.height),
                new Rect(x1, bounds.yMin, bounds.xMax - x1, bounds.height),
                new Rect(x0, bounds.yMin, x1 - x0, y0 - bounds.yMin),
                new Rect(x0, y1, x1 - x0, bounds.yMax - y1)
            };
        }

        /// <summary>
        /// 말풍선 자리. 구멍이 화면 위쪽 반에 있으면 구멍 아래에, 아니면 위에 두고 화면 밖으로 나가지 않게 민다.
        /// 구멍이 없으면 화면 가운데다. above면 구멍 바로 위에 두고, 위에 자리가 모자랄 때만 아래에 둔다.
        /// </summary>
        /// <param name="bounds">화면 전체.</param>
        /// <param name="hole">구멍. 없으면 null.</param>
        /// <param name="size">말풍선 크기.</param>
        /// <param name="above">구멍 바로 위에 둘지(가로로 긴 구멍).</param>
        public static Rect BubbleFor(Rect bounds, Rect? hole, Vector2 size, bool above = false)
        {
            if (size.x < 0 || size.y < 0) throw new ArgumentOutOfRangeException(nameof(size));

            Vector2 position;
            if (hole.HasValue)
            {
                Rect h = hole.Value;
                bool fitsAbove = h.yMax + BubbleGap + size.y <= bounds.yMax - EdgeMargin;
                bool below = above ? !fitsAbove : h.center.y > bounds.center.y;
                float y = below ? h.yMin - BubbleGap - size.y : h.yMax + BubbleGap;
                position = new Vector2(h.center.x - size.x / 2, y);
            }
            else
            {
                position = bounds.center - size / 2;
            }

            position.x = Clamp(position.x, bounds.xMin + EdgeMargin, bounds.xMax - EdgeMargin - size.x);
            position.y = Clamp(position.y, bounds.yMin + EdgeMargin, bounds.yMax - EdgeMargin - size.y);
            return new Rect(position, size);
        }

        // 화면이 말풍선보다 좁으면 가운데에 둔다.
        private static float Clamp(float value, float min, float max) =>
            max < min ? (min + max) / 2 : Mathf.Clamp(value, min, max);
    }
}
