using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 작업대 홈의 목록 패널을 펼치고 접는 움직임. 진행도 0은 접힘(꺾쇠만 하단 바 위로 보이게 숨김), 1은 펼침(Workbench0.psd)이다.
    /// 화면과 상관없는 계산이라 EditMode 테스트 대상이다.
    /// </summary>
    /// <remarks>
    /// 패널은 끌지 않고 꺾쇠를 눌러서만 움직인다(<see cref="Toggle"/>). 끌기·튕기기는 2026-12-05에 뺐다.
    /// 붙는 움직임은 서랍처럼 처음에 빠르고 도착할 때 부드럽게 느려진다(<see cref="Ease"/>, 3차 감속). 걸리는 시간은 남은 거리에 따라
    /// <see cref="MinDuration"/>~<see cref="FullDuration"/>초다. <see cref="Step"/>을 부르는 쪽(화면의 Update)이 시간을 넣어 진행시킨다.
    /// </remarks>
    public sealed class WorkbenchSheetMotion
    {
        /// <summary>끝에서 끝까지 붙는 데 걸리는 시간(초).</summary>
        public const float FullDuration = .6f;

        /// <summary>조금만 남았을 때도 이만큼은 걸려 툭 멈추지 않는다(초).</summary>
        public const float MinDuration = .25f;

        // 붙는 움직임: 출발 진행도, 흐른 시간, 걸릴 시간.
        private float _from;
        private float _elapsed;
        private float _duration;

        /// <summary>지금 진행도(0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>붙으려는 쪽(0 또는 1).</summary>
        public float Target { get; private set; }

        /// <summary>펼친 채 멈춰 있는지. 이때만 목록을 스크롤한다.</summary>
        public bool IsExpanded => Target >= 1 && Progress >= 1;

        /// <summary>접힌 채 멈춰 있는지.</summary>
        public bool IsCollapsed => Target <= 0 && Progress <= 0;

        /// <summary>펼쳐 있거나 펼치는 중이면 접고, 아니면 펼친다(꺾쇠를 눌렀을 때). 움직이는 중에 누르면 그 자리에서 돌아선다.</summary>
        public void Toggle() => MoveTo(Target >= 1 ? 0 : 1);

        /// <summary>펼침·접힘을 정한다.</summary>
        /// <param name="immediate">true면 움직이지 않고 바로 그 자리에 둔다.</param>
        public void SetExpanded(bool expanded, bool immediate)
        {
            MoveTo(expanded ? 1 : 0);
            if (immediate) Progress = Target;
        }

        /// <summary>붙는 움직임을 시간만큼 진행한다.</summary>
        /// <param name="deltaTime">지난 시간(초). 0 이하면 움직이지 않는다.</param>
        /// <returns>진행도가 바뀌었으면 true.</returns>
        public bool Step(float deltaTime)
        {
            if (deltaTime <= 0 || Progress == Target) return false;
            _elapsed += deltaTime;
            float u = _duration > 0 ? Mathf.Clamp01(_elapsed / _duration) : 1;
            Progress = u >= 1 ? Target : Mathf.LerpUnclamped(_from, Target, Ease(u));
            return true;
        }

        /// <summary>서랍이 열리는 느낌의 감속 곡선(3차 ease-out). 0에서 빠르게 출발해 1에 기울기 0으로 부드럽게 닿는다.</summary>
        public static float Ease(float u)
        {
            u = Mathf.Clamp01(u);
            float rest = 1 - u;
            return 1 - rest * rest * rest;
        }

        /// <summary>지금 자리에서 목표로 붙기 시작한다. 남은 거리가 짧을수록 빨리 끝난다.</summary>
        private void MoveTo(float target)
        {
            Target = target;
            _from = Progress;
            _elapsed = 0;
            _duration = Mathf.Lerp(MinDuration, FullDuration, Mathf.Abs(target - Progress));
        }
    }
}
