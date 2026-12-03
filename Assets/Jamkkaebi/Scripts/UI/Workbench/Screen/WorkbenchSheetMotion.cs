using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈의 목록 패널을 끌어 펼치고 접는 움직임. 진행도 0은 접힘(Workbench.psd), 1은 펼침(Workbench0.psd)이다.
    /// 화면과 상관없는 계산이라 EditMode 테스트 대상이다.
    /// </summary>
    /// <remarks>
    /// 끄는 동안에는 손가락을 그대로 따라가고, 놓으면 빠르게 튕긴 쪽으로, 아니면 가까운 쪽으로 붙는다.
    /// 붙는 움직임은 <see cref="Step"/>을 부르는 쪽(화면의 Update)이 시간을 넣어 진행시킨다.
    /// </remarks>
    public sealed class WorkbenchSheetMotion
    {
        /// <summary>패널이 접힘에서 펼침까지 올라가는 거리(시안 단위).</summary>
        public const float Travel = 250;

        /// <summary>놓을 때 이보다 빠르면(시안 단위/초) 위치와 상관없이 튕긴 쪽으로 붙는다.</summary>
        public const float FlickSpeed = 900;

        // 붙는 빠르기. 클수록 빨리 붙는다(1초에 남은 거리가 e^-Sharpness배로 준다).
        private const float Sharpness = 14;
        // 이만큼 가까우면 목표에 닿은 것으로 본다.
        private const float SnapDistance = 0.002f;

        /// <summary>지금 진행도(0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>붙으려는 쪽(0 또는 1).</summary>
        public float Target { get; private set; }

        /// <summary>손가락으로 끄는 중인지.</summary>
        public bool Dragging { get; private set; }

        /// <summary>펼친 채 멈춰 있는지. 이때만 목록을 스크롤한다.</summary>
        public bool IsExpanded => !Dragging && Target >= 1 && Progress >= 1;

        /// <summary>접힌 채 멈춰 있는지.</summary>
        public bool IsCollapsed => !Dragging && Target <= 0 && Progress <= 0;

        public void BeginDrag() => Dragging = true;

        /// <summary>끈 만큼 진행도를 옮긴다. 위로 끌면(양수) 펼친다. 끄는 중이 아니면 무시한다.</summary>
        /// <param name="deltaUnits">이번에 끈 거리(시안 단위). 위쪽이 양수다.</param>
        public void Drag(float deltaUnits)
        {
            if (!Dragging) return;
            Progress = Mathf.Clamp01(Progress + deltaUnits / Travel);
        }

        /// <summary>손을 뗐다. 빠르게 튕겼으면 그쪽으로, 아니면 절반을 넘은 쪽으로 붙는다.</summary>
        /// <param name="velocity">놓기 직전의 속도(시안 단위/초). 위쪽이 양수다.</param>
        public void Release(float velocity)
        {
            if (!Dragging) return;
            Dragging = false;
            if (velocity >= FlickSpeed) Target = 1;
            else if (velocity <= -FlickSpeed) Target = 0;
            else Target = Progress >= 0.5f ? 1 : 0;
        }

        /// <summary>펼쳐 있거나 펼치는 중이면 접고, 아니면 펼친다(꺾쇠를 눌렀을 때). 끄는 중이면 무시한다.</summary>
        public void Toggle()
        {
            if (Dragging) return;
            Target = Target >= 1 ? 0 : 1;
        }

        /// <summary>펼침·접힘을 정한다.</summary>
        /// <param name="immediate">true면 움직이지 않고 바로 그 자리에 둔다.</param>
        public void SetExpanded(bool expanded, bool immediate)
        {
            Dragging = false;
            Target = expanded ? 1 : 0;
            if (immediate) Progress = Target;
        }

        /// <summary>붙는 움직임을 시간만큼 진행한다. 끄는 중에는 움직이지 않는다.</summary>
        /// <param name="deltaTime">지난 시간(초). 0 이하면 움직이지 않는다.</param>
        /// <returns>진행도가 바뀌었으면 true.</returns>
        public bool Step(float deltaTime)
        {
            if (Dragging || deltaTime <= 0 || Mathf.Approximately(Progress, Target)) return false;
            float next = Mathf.Lerp(Progress, Target, 1 - Mathf.Exp(-Sharpness * deltaTime));
            Progress = Mathf.Abs(Target - next) <= SnapDistance ? Target : next;
            return true;
        }
    }
}
