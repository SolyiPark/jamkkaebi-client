using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 로딩 화면 도깨비의 물높이를 시간에 따라 정한다. 검은 실루엣에 흰 물이 물결치며 차오르고,
    /// 가득 차면 잠깐 머문 뒤 검정으로 되돌아가기를 반복한다.
    /// </summary>
    /// <remarks>
    /// 화면에 그리지는 않는다. <see cref="LoadingOverlay"/>가 매 프레임 <see cref="Advance"/>를 부르고 값을 셰이더에 넣는다.
    /// 로딩이 끝나면 <see cref="BeginFinish"/>로 남은 만큼 빠르게 채워 흰 실루엣으로 끝낸다.
    /// </remarks>
    public sealed class LoadingFillMotion
    {
        // 차오르는 동안의 속도 곡선에서 일정한 속도가 차지하는 몫. 나머지는 천천히 시작해 천천히 끝나는 곡선이다.
        private const float LinearShare = 0.15f;

        private readonly float _fillSeconds;
        private readonly float _holdSeconds;
        private readonly float _resetSeconds;
        private readonly float _finishSeconds;
        private readonly float _waveSpeed;
        private float _cycleTime;

        /// <param name="fillSeconds">빈 실루엣이 가득 차는 데 걸리는 시간(초).</param>
        /// <param name="holdSeconds">가득 찬 채로 머무는 시간(초).</param>
        /// <param name="resetSeconds">흰색이 검정으로 돌아가는 시간(초).</param>
        /// <param name="finishSeconds">로딩이 끝났을 때 빈 실루엣을 가득 채우는 데 걸리는 시간(초). 남은 만큼만 채우므로 보통은 더 짧다.</param>
        /// <param name="waveSpeed">물결이 1초에 흐르는 파장 수.</param>
        public LoadingFillMotion(float fillSeconds, float holdSeconds, float resetSeconds, float finishSeconds, float waveSpeed)
        {
            // 0으로 나누지 않게 시간에는 하한을 둔다. 머무는 시간은 0이어도 된다.
            _fillSeconds = Mathf.Max(0.01f, fillSeconds);
            _holdSeconds = Mathf.Max(0f, holdSeconds);
            _resetSeconds = Mathf.Max(0.01f, resetSeconds);
            _finishSeconds = Mathf.Max(0.01f, finishSeconds);
            _waveSpeed = waveSpeed;
            Restart();
        }

        /// <summary>물높이. 0이면 비어 있고 1이면 가득 찼다.</summary>
        public float Progress { get; private set; }

        /// <summary>차오른 흰색이 보이는 정도. 반복할 때 흰색을 검정으로 되돌리는 동안 1에서 0으로 줄어든다.</summary>
        public float FillVisibility { get; private set; }

        /// <summary>물결의 가로 위치. 0~1이 한 파장이다.</summary>
        public float WavePhase { get; private set; }

        /// <summary><see cref="BeginFinish"/> 뒤로 가득 채우는 중인지.</summary>
        public bool IsFinishing { get; private set; }

        /// <summary>흰색으로 가득 찼는지.</summary>
        public bool IsFull => Progress >= 1f && FillVisibility >= 1f;

        /// <summary>한 번 차오르고 되돌아가는 데 걸리는 시간(초).</summary>
        public float CycleSeconds => _fillSeconds + _holdSeconds + _resetSeconds;

        /// <summary>빈 실루엣부터 다시 시작한다. 물결 위치는 이어 간다.</summary>
        public void Restart()
        {
            _cycleTime = 0f;
            Progress = 0f;
            FillVisibility = 1f;
            IsFinishing = false;
        }

        /// <summary>반복을 멈추고 지금 높이에서 가득 찰 때까지 채운다.</summary>
        public void BeginFinish() => IsFinishing = true;

        /// <summary>
        /// 채우기를 그만두고 반복으로 돌아간다. 지금 높이에서 이어서 차오르므로 물이 갑자기 빠지지 않는다.
        /// </summary>
        public void CancelFinish()
        {
            if (!IsFinishing) return;
            IsFinishing = false;
            if (FillVisibility < 1f)
                _cycleTime = _fillSeconds + _holdSeconds + (1f - FillVisibility) * _resetSeconds;
            else if (Progress >= 1f)
                _cycleTime = _fillSeconds;
            else
                _cycleTime = InverseEase(Progress) * _fillSeconds;
        }

        /// <summary>시간을 흘린다. 0 이하의 시간은 무시한다.</summary>
        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            WavePhase = Mathf.Repeat(WavePhase + deltaTime * _waveSpeed, 1f);

            if (IsFinishing)
            {
                // 빈 실루엣을 다 채우는 데 finishSeconds가 걸리는 속도로 올린다. 검정으로 돌아가던 중이었다면 흰색도 다시 살린다.
                Progress = Mathf.MoveTowards(Progress, 1f, deltaTime / _finishSeconds);
                FillVisibility = Mathf.MoveTowards(FillVisibility, 1f, deltaTime / _resetSeconds);
                return;
            }

            _cycleTime = Mathf.Repeat(_cycleTime + deltaTime, CycleSeconds);
            if (_cycleTime < _fillSeconds)
            {
                Progress = Ease(_cycleTime / _fillSeconds);
                FillVisibility = 1f;
            }
            else if (_cycleTime < _fillSeconds + _holdSeconds)
            {
                Progress = 1f;
                FillVisibility = 1f;
            }
            else
            {
                Progress = 1f;
                FillVisibility = 1f - (_cycleTime - _fillSeconds - _holdSeconds) / _resetSeconds;
            }
        }

        /// <summary>차오르는 속도 곡선. 천천히 시작해 빨라졌다가 가득 차기 전에 다시 느려진다. 0과 1은 그대로 둔다.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            float smooth = t * t * (3f - 2f * t);
            return LinearShare * t + (1f - LinearShare) * smooth;
        }

        // Ease의 역함수. 곡선이 늘 오르기만 하므로 반씩 좁혀 찾는다.
        private static float InverseEase(float value)
        {
            value = Mathf.Clamp01(value);
            float low = 0f, high = 1f;
            for (int i = 0; i < 24; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Ease(middle) < value) low = middle;
                else high = middle;
            }
            return (low + high) * 0.5f;
        }
    }
}
