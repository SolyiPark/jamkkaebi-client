using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 소프트 키보드가 가리는 만큼 창을 얼마나 올릴지 계산한다. 값은 모두 화면 픽셀(아래가 0, 위로 +)이다.
    /// 기기에서 읽은 값을 받아 계산만 하므로 EditMode 테스트로 확인한다(<see cref="KeyboardAvoider"/>가 쓴다).
    /// </summary>
    public static class KeyboardInset
    {
        /// <summary>키보드 위 끝과 보여야 할 것 사이에 남길 틈(화면 높이에 대한 비율).</summary>
        public const float MarginRatio = .02f;

        /// <summary>
        /// 창을 올릴 거리. 창 아래 끝(<paramref name="keepBottom"/>, 버튼까지)이 키보드 위로 나오도록 올리되,
        /// 입력 칸의 위 끝(<paramref name="fieldTop"/>)이 화면 위로 나가지는 않게 한다. 키보드가 가리지 않으면 0이다.
        /// </summary>
        /// <param name="keyboardHeight">키보드 높이. 0이면 키보드가 없다.</param>
        /// <param name="keepBottom">가리지 않게 하고 싶은 아래 끝(올리기 전 자리).</param>
        /// <param name="fieldTop">입력 칸의 위 끝(올리기 전 자리). 화면 밖으로 밀어내지 않는 한계다.</param>
        /// <param name="screenHeight">화면 높이.</param>
        public static float Lift(float keyboardHeight, float keepBottom, float fieldTop, float screenHeight)
        {
            if (keyboardHeight <= 0 || screenHeight <= 0) return 0;
            float margin = screenHeight * MarginRatio;
            float wanted = keyboardHeight + margin - keepBottom;
            if (wanted <= 0) return 0;
            float room = screenHeight - margin - fieldTop;
            return Mathf.Clamp(wanted, 0, Mathf.Max(0, room));
        }

        /// <summary>
        /// 기기 창 픽셀로 잰 키보드 높이를 Unity가 그리는 화면 픽셀로 바꾼다.
        /// 해상도 배율을 쓰면 <c>Screen.height</c>가 기기 창 높이보다 작다.
        /// </summary>
        /// <param name="nativeHeight">기기 창 픽셀로 잰 키보드 높이.</param>
        /// <param name="nativeWindowHeight">기기 창 높이(픽셀).</param>
        /// <param name="screenHeight">Unity 화면 높이(<c>Screen.height</c>).</param>
        public static float ToScreen(float nativeHeight, float nativeWindowHeight, float screenHeight)
        {
            if (nativeHeight <= 0 || nativeWindowHeight <= 0 || screenHeight <= 0) return 0;
            return Mathf.Min(nativeHeight, nativeWindowHeight) * screenHeight / nativeWindowHeight;
        }

        /// <summary>
        /// 보이는 영역(<c>getWindowVisibleDisplayFrame</c>)의 아래 끝으로 어림한 키보드 높이(기기 창 픽셀).
        /// 내비게이션 바처럼 키보드가 아닌 것이 아래를 조금 가려도 키보드로 보지 않도록, 창 높이의
        /// <paramref name="minimumRatio"/>보다 작은 차이는 0으로 본다.
        /// </summary>
        /// <param name="windowHeight">기기 창 높이(픽셀).</param>
        /// <param name="visibleBottom">보이는 영역의 아래 끝(픽셀, 위가 0).</param>
        /// <param name="minimumRatio">키보드로 볼 가장 작은 높이(창 높이에 대한 비율).</param>
        public static float FromVisibleFrame(float windowHeight, float visibleBottom, float minimumRatio = .15f)
        {
            if (windowHeight <= 0) return 0;
            float covered = windowHeight - visibleBottom;
            return covered >= windowHeight * minimumRatio ? covered : 0;
        }

        /// <summary>지금 올린 거리에서 목표 거리로 부드럽게 다가간다. 거의 닿으면 목표에 붙인다.</summary>
        /// <param name="speed">클수록 빨리 다가간다(초당 비율).</param>
        public static float Approach(float current, float target, float deltaTime, float speed = 14)
        {
            float next = Mathf.Lerp(current, target, 1 - Mathf.Exp(-speed * Mathf.Max(0, deltaTime)));
            return Mathf.Abs(next - target) < .5f ? target : next;
        }
    }
}
