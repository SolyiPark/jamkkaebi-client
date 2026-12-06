using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 공용 로딩 화면의 진행 규칙. 언제 보이고, 언제 다음 화면으로 넘기고, 언제 사라지는지 정한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>로딩 화면은 넘어가기 전 화면 위에 뜬다. 로딩이 끝나면 도깨비를 마저 채우고, 다음 화면으로 넘긴 뒤 사라진다.</item>
    /// <item>로딩이 <c>showDelay</c>보다 빨리 끝나면 화면을 띄우지 않고 바로 다음 화면으로 넘긴다. 기다리는 동안에도 입력은 막는다.</item>
    /// <item>여러 곳이 함께 로딩하면 모두 끝나야 넘긴다. 다음 화면을 여는 일은 받은 순서대로 돌려준다.</item>
    /// </list>
    /// 화면에 그리지 않고 시간도 스스로 재지 않는다. <see cref="LoadingOverlay"/>가 <see cref="Tick"/>으로 시간을 흘리고,
    /// <see cref="TakeReadyActions"/>로 받은 일을 실행한다.
    /// </remarks>
    public sealed class LoadingOverlayFlow
    {
        private readonly float _showDelay;
        private readonly float _fadeSeconds;
        // 모든 로딩이 끝나면 부를 다음 화면 열기. null은 넣지 않는다.
        private readonly List<Action> _pending = new List<Action>();
        // 지금 실행할 차례가 된 다음 화면 열기
        private readonly List<Action> _ready = new List<Action>();
        private float _waited;

        /// <param name="motion">도깨비 물높이.</param>
        /// <param name="showDelay">로딩을 시작하고 화면이 보이기까지 기다리는 시간(초).</param>
        /// <param name="fadeSeconds">화면이 나타나고 사라지는 시간(초).</param>
        public LoadingOverlayFlow(LoadingFillMotion motion, float showDelay, float fadeSeconds)
        {
            Motion = motion ?? throw new ArgumentNullException(nameof(motion));
            _showDelay = Mathf.Max(0f, showDelay);
            _fadeSeconds = Mathf.Max(0.01f, fadeSeconds);
        }

        /// <summary>도깨비 물높이.</summary>
        public LoadingFillMotion Motion { get; }

        /// <summary>지금 하는 일.</summary>
        public LoadingOverlayStage Stage { get; private set; } = LoadingOverlayStage.Hidden;

        /// <summary>화면 전체의 불투명도(0~1).</summary>
        public float Opacity { get; private set; }

        /// <summary>끝나지 않은 로딩 수.</summary>
        public int ActiveCount { get; private set; }

        /// <summary>아래 화면으로 가는 입력을 막아야 하는지. 보이기 전 기다리는 동안에도 막는다.</summary>
        public bool BlocksInput => Stage != LoadingOverlayStage.Hidden;

        /// <summary>로딩 하나를 시작한다.</summary>
        public void Begin()
        {
            ActiveCount++;
            switch (Stage)
            {
                case LoadingOverlayStage.Hidden:
                    Stage = LoadingOverlayStage.Waiting;
                    _waited = 0f;
                    Opacity = 0f;
                    break;
                case LoadingOverlayStage.Finishing:
                    // 아직 다음 화면으로 넘기지 않았다. 새 로딩까지 끝나기를 기다리며 차오르기를 이어 간다.
                    Motion.CancelFinish();
                    Stage = LoadingOverlayStage.Showing;
                    break;
                case LoadingOverlayStage.Leaving:
                    // 이미 넘긴 화면 위에서 새 로딩이 시작됐다. 빈 실루엣부터 다시 보인다.
                    Motion.Restart();
                    Stage = LoadingOverlayStage.Showing;
                    break;
            }
        }

        /// <summary>로딩 하나를 끝낸다.</summary>
        /// <param name="showNext">
        /// 다음 화면을 여는 일. 모든 로딩이 끝나고 도깨비가 가득 찬 뒤에 <see cref="TakeReadyActions"/>로 나온다.
        /// null이면 넘어가지 않고 끝낸 것(실패·취소)으로 보고, 다른 로딩도 넘길 화면이 없으면 채우지 않고 바로 사라진다.
        /// </param>
        public void End(Action showNext)
        {
            if (ActiveCount == 0) return;
            ActiveCount--;
            if (showNext != null) _pending.Add(showNext);
            if (ActiveCount > 0) return;

            switch (Stage)
            {
                case LoadingOverlayStage.Waiting:
                    // 보이기 전에 끝났다. 띄우지 않고 바로 넘긴다.
                    MovePendingToReady();
                    Stage = LoadingOverlayStage.Hidden;
                    break;
                case LoadingOverlayStage.Showing:
                    if (_pending.Count > 0)
                    {
                        Motion.BeginFinish();
                        Stage = LoadingOverlayStage.Finishing;
                    }
                    else Stage = LoadingOverlayStage.Leaving;
                    break;
            }
        }

        /// <summary>시간을 흘린다.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) deltaTime = 0f;
            float fade = deltaTime / _fadeSeconds;
            switch (Stage)
            {
                case LoadingOverlayStage.Waiting:
                    _waited += deltaTime;
                    if (_waited < _showDelay) return;
                    Motion.Restart();
                    Stage = LoadingOverlayStage.Showing;
                    return;
                case LoadingOverlayStage.Showing:
                    Opacity = Mathf.MoveTowards(Opacity, 1f, fade);
                    Motion.Advance(deltaTime);
                    return;
                case LoadingOverlayStage.Finishing:
                    Opacity = Mathf.MoveTowards(Opacity, 1f, fade);
                    Motion.Advance(deltaTime);
                    if (!Motion.IsFull) return;
                    MovePendingToReady();
                    Stage = LoadingOverlayStage.Leaving;
                    return;
                case LoadingOverlayStage.Leaving:
                    Opacity = Mathf.MoveTowards(Opacity, 0f, fade);
                    Motion.Advance(deltaTime);
                    if (Opacity <= 0f) Stage = LoadingOverlayStage.Hidden;
                    return;
            }
        }

        /// <summary>실행할 차례가 된 다음 화면 열기를 받은 순서대로 꺼낸다. 없으면 빈 배열.</summary>
        public Action[] TakeReadyActions()
        {
            if (_ready.Count == 0) return Array.Empty<Action>();
            Action[] actions = _ready.ToArray();
            _ready.Clear();
            return actions;
        }

        private void MovePendingToReady()
        {
            _ready.AddRange(_pending);
            _pending.Clear();
        }
    }
}
