using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Purification;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Workbench
{
    /// <summary>
    /// 새로 받은 건물을 알릴 차례를 기억한다. 정산 응답이 알려 준 건물과, 정산 응답을 받지 못해 작업대 조회의
    /// 건물 목록에서야 보인 건물을 한 줄로 세우고, 같은 건물은 한 번만 알린다.
    /// </summary>
    /// <remarks>
    /// 셸이 쓰는 것은 씬보다 오래 사는 <see cref="Shared"/> 하나다. 로그인이 풀려 셸이 다시 떠도 같은 계정이면 그대로 이어진다:
    /// 정산이 알린 건물을 보기 전이었으면 그 알림이 남고(그 판은 이미 정산돼 다시 보낼 것이 없다), 정산 응답을 받지 못했으면
    /// 앞서 잡은 기준과 견줘 다음 목록에서 새 건물을 찾는다. 기억은 실행 중에만 남는다.
    /// 처음 본 건물 목록은 "원래 가지고 있던 것"으로 보고 알리지 않는다. 그래서 정산 응답을 잃고 앱까지 다시 켠 경우,
    /// 그 판을 다시 보내 정산을 받지 않는 한 알림은 뜨지 않는다.
    /// </remarks>
    public sealed class BuildingAwardNotices
    {
        // 가진 것으로 아는 건물. 처음 본 목록과 그 뒤에 알게 된 건물이 모두 들어간다.
        private readonly HashSet<int> _known = new HashSet<int>();
        // 알림 줄에 한 번이라도 세운 건물. 다시 세우지 않는다.
        private readonly HashSet<int> _announced = new HashSet<int>();
        private readonly Queue<AwardedBuilding> _pending = new Queue<AwardedBuilding>();
        private bool _hasBaseline;
        private string _owner;
        // 주인을 기다리는 동안 들어온 것. 주인이 정해지면 그때 반영한다.
        private bool _awaitingOwner;
        // 들어온 차례대로 둔다. 새 계정이면 첫 목록이 기준이 되고 그 뒤 목록에 생긴 건물은 알려야 해서, 마지막 목록만 남기면 안 된다.
        private readonly List<Action> _held = new List<Action>();

        /// <summary>주인을 기다리다 주인이 정해졌고, 보여 줄 알림이 있다. 떠 있는 화면이 바로 보여 줄 수 있게 알린다.</summary>
        public event Action BecameAvailable;

        /// <summary>셸이 쓰는 하나. 씬을 다시 불러와도 남는다.</summary>
        public static BuildingAwardNotices Shared { get; } = new BuildingAwardNotices();

        // 도메인 다시 불러오기를 끈 에디터에서는 static이 Play 사이에 남는다. 앞 실행의 알림과 기준을 새 실행에 넘기지 않는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Shared.Reset();

        /// <summary>지금 보여 줄 알림이 있는지. 주인을 기다리는 동안에는 없다.</summary>
        public bool HasPending => !_awaitingOwner && _pending.Count > 0;

        /// <summary>다음에 보여 줄 건물. 없으면 null.</summary>
        public AwardedBuilding Next => HasPending ? _pending.Peek() : null;

        /// <summary>
        /// 지금 계정이 누구인지 아직 모른다(토큰만 있고 프로필이 오기 전). <see cref="ClaimFor"/>로 주인이 정해질 때까지
        /// 알림을 보여 주지 않고, 그사이 들어온 정산의 건물과 건물 목록은 쥐고만 있는다.
        /// </summary>
        /// <remarks>
        /// 앞 셸에서 넘어온 기억이 다른 계정의 것일 수 있다. 그대로 쓰면 앞 계정의 알림이 뜨거나 새 계정의 건물이 새로 받은 것으로 보인다.
        /// 보류가 새로 시작되는 때(로그아웃, 셸이 다시 뜸)는 접속이 바뀌는 경계다. 그 전에 쥐고 있던 응답은 누구의 것인지 끝내 확인하지 못한
        /// 앞 접속의 것이라 버린다. 남겨 두면 그 뒤에 로그인한 다른 계정의 것으로 반영된다. 이미 주인을 알고 세운 알림과 기준은 그대로다.
        /// </remarks>
        public void AwaitOwner()
        {
            _awaitingOwner = true;
            _held.Clear();
        }

        /// <summary>정산 응답이 건물을 지급했다고 알렸다. 이미 알림 줄에 세운 건물이면 다시 세우지 않는다.</summary>
        /// <remarks>
        /// 정산은 같은 판을 다시 보내면 같은 건물을 다시 싣는다. 다시 보내는 것은 앞선 응답을 받지 못했을 때뿐이라,
        /// 이미 가진 것으로 아는 건물이어도(다시 켠 뒤의 첫 목록에 들어 있던 경우) 알린 적이 없으면 알린다.
        /// </remarks>
        public void Award(AwardedBuilding building)
        {
            if (building == null) throw new ArgumentNullException(nameof(building));
            if (_awaitingOwner)
            {
                _held.Add(() => Award(building));
                return;
            }
            _known.Add(building.BuildingId);
            if (_announced.Add(building.BuildingId)) _pending.Enqueue(building);
        }

        /// <summary>
        /// 작업대 조회가 준 보유 건물 목록과 맞춘다. 처음 받은 목록은 기준으로만 삼고, 그 뒤 목록에 처음 나타난 건물을 알림 줄에 세운다.
        /// </summary>
        /// <param name="owned">보유 건물. 백엔드가 목록을 주지 않았으면 null이고, 그때는 아무것도 하지 않는다.</param>
        public void SyncOwned(IEnumerable<AwardedBuilding> owned)
        {
            if (owned == null) return;
            if (_awaitingOwner)
            {
                List<AwardedBuilding> copy = new List<AwardedBuilding>(owned);
                _held.Add(() => SyncOwned(copy));
                return;
            }
            foreach (AwardedBuilding building in owned)
            {
                if (building == null || !_known.Add(building.BuildingId)) continue;
                if (_hasBaseline && _announced.Add(building.BuildingId)) _pending.Enqueue(building);
            }
            _hasBaseline = true;
        }

        /// <summary>맨 앞의 알림을 보여 주었다. 줄에서 뺀다.</summary>
        public void Dismiss()
        {
            if (HasPending) _pending.Dequeue();
        }

        /// <summary>
        /// 이 기억의 주인(친구 코드)을 알린다. 앞서 알린 주인과 다르면 앞 계정의 것이므로 모두 버린다.
        /// 주인을 처음 알릴 때는, 주인 없이 쌓인 것이 있어도 버리지 않는다(같은 계정의 프로필이 늦게 온 경우).
        /// 주인을 기다리던 중이었으면(<see cref="AwaitOwner"/>) 그사이 쥐고 있던 것을 이제 반영한다.
        /// </summary>
        public void ClaimFor(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (owner != _owner)
            {
                if (_owner != null) Forget();
                _owner = owner;
            }
            if (!_awaitingOwner) return;

            _awaitingOwner = false;
            List<Action> held = new List<Action>(_held);
            _held.Clear();
            foreach (Action apply in held) apply();
            if (HasPending) BecameAvailable?.Invoke();
        }

        /// <summary>다른 계정으로 바뀌었다. 앞 계정의 건물 기억을 모두 버린다.</summary>
        public void Reset()
        {
            Forget();
            _owner = null;
            _awaitingOwner = false;
            _held.Clear();
        }

        // 가진 건물과 알림의 기억만 버린다. 주인과, 주인을 기다리며 쥐고 있는 것은 그대로다.
        private void Forget()
        {
            _known.Clear();
            _announced.Clear();
            _pending.Clear();
            _hasBaseline = false;
        }
    }
}
