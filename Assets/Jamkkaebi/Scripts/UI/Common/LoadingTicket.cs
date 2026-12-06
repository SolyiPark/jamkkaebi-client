using System;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// <see cref="LoadingOverlay.Begin"/>로 시작한 로딩 하나. 끝나면 <see cref="Complete"/>나 <see cref="Cancel"/> 중 하나를 한 번 부른다.
    /// </summary>
    /// <remarks>두 번째 부름부터는 아무 일도 하지 않는다. 실패 경로와 성공 경로가 겹쳐도 로딩 수가 어긋나지 않게 하려는 것이다.</remarks>
    public sealed class LoadingTicket
    {
        private Action<Action> _end;
        private readonly Behaviour _owner;
        private readonly bool _hasOwner;

        /// <param name="end">로딩을 끝낼 때 부를 일. 다음 화면 열기를 받는다(넘어가지 않으면 null).</param>
        /// <param name="owner">로딩을 시작한 화면. 주면 그 화면이 꺼지거나 사라졌는지 <see cref="OwnerGone"/>으로 알 수 있다.</param>
        internal LoadingTicket(Action<Action> end, Behaviour owner = null)
        {
            _end = end ?? throw new ArgumentNullException(nameof(end));
            _owner = owner;
            // Unity의 == 는 파괴된 오브젝트도 null로 본다. 처음부터 주지 않은 것과 나중에 사라진 것을 가르려고 참조로 비교한다.
            _hasOwner = !ReferenceEquals(owner, null);
        }

        /// <summary>이미 끝냈는지.</summary>
        public bool IsEnded => _end == null;

        /// <summary>
        /// 로딩을 시작한 화면이 꺼졌거나(탭을 숨겨 비활성이 된 작업대 등) 사라졌는지. 화면을 주지 않았으면 늘 false.
        /// </summary>
        /// <remarks>꺼진 화면은 늦게 온 응답을 버리므로 이 표를 끝내 줄 곳이 없다. 로딩 화면이 이것을 보고 대신 취소한다.</remarks>
        internal bool OwnerGone => _hasOwner && (_owner == null || !_owner.enabled || !_owner.gameObject.activeInHierarchy);

        /// <summary>
        /// 로딩이 끝났다. 로딩 화면이 떠 있으면 도깨비를 가득 채운 뒤 <paramref name="showNext"/>로 다음 화면을 열고, 그 위에서 사라진다.
        /// 화면이 뜨기 전에 끝났으면 바로 연다.
        /// </summary>
        /// <param name="showNext">다음 화면을 여는 일. 화면을 바꿀 일이 없으면 비워도 되고, 그래도 도깨비는 가득 채운 뒤 사라진다.</param>
        public void Complete(Action showNext = null) => End(showNext ?? DoNothing);

        /// <summary>다음 화면으로 넘어가지 않고 끝낸다(실패·취소). 다른 로딩도 없으면 채우지 않고 바로 사라진다.</summary>
        public void Cancel() => End(null);

        private void End(Action showNext)
        {
            if (_end == null) return;
            Action<Action> end = _end;
            _end = null;
            end(showNext);
        }

        private static void DoNothing() { }
    }
}
