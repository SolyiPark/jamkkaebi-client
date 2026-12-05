using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈의 목록 패널 움직임을 매 프레임 진행시킨다. 패널(시트) 루트에 붙는다.
    /// </summary>
    /// <remarks>
    /// 패널은 끌어서 움직이지 않는다. 꺾쇠를 누르면(<see cref="WorkbenchSheetMotion.Toggle"/>) 펼치고 접으며, 여기서는 그 움직임에 시간만 넣는다.
    /// 탭이 숨겨져 꺼지면 Update가 멈추므로 움직임도 함께 멈춘다.
    /// </remarks>
    public sealed class WorkbenchSheetTicker : MonoBehaviour
    {
        private Action<float> _tick;

        /// <summary>매 프레임 부를 함수(지난 시간을 받는다)를 잇는다.</summary>
        public void Initialize(Action<float> tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));

        private void Update() => _tick?.Invoke(Time.unscaledDeltaTime);
    }
}
