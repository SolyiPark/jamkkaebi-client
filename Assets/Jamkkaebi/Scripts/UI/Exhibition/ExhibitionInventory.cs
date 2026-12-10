using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 전시관에 놓을 수 있는 보유 객체 목록. 도깨비는 셸 공유 기록의 작업대 조회(최초 정화를 마친 정령)에서 읽는다.
    /// 건물은 서버 모드에서는 내 전시관 조회의 보유 건물이고, 모의 모드에서는 도감 기록에서 건물을 받은 시대다.
    /// 유물은 도깨비와 같은 조회에서 정령이 깨어난 유물마다 하나씩 만든다(클라이언트 전용, <see cref="ExhibitionPlaceable.RelicType"/>).
    /// </summary>
    /// <remarks>
    /// 조회에 실패해도 모의 데이터로 바꾸지 않고 이전 목록을 그대로 둔다. 숨겨지거나 다시 조회하면 앞선 조회의 늦은 응답은 버린다.
    /// </remarks>
    public sealed class ExhibitionInventory : MonoBehaviour
    {
        private readonly List<ExhibitionPlaceable> _items = new List<ExhibitionPlaceable>();
        private readonly Dictionary<int, WorkbenchSpirit> _spirits = new Dictionary<int, WorkbenchSpirit>();
        private ReadOnlyCollection<ExhibitionPlaceable> _readOnly;
        private int _generation;

        public IReadOnlyList<ExhibitionPlaceable> Items => _readOnly ??= _items.AsReadOnly();

        /// <summary>조회가 진행 중인지.</summary>
        public bool Loading { get; private set; }

        /// <summary>마지막 조회가 실패했으면 그 사유. 성공했거나 조회한 적이 없으면 null.</summary>
        public string Error { get; private set; }

        /// <summary>
        /// 셸의 작업대에서 정령 목록을 한 번이라도 받았는지. 받은 목록으로 <see cref="Changed"/>를 알리기 전에 true가 되고, 그 뒤로 돌아가지 않는다.
        /// </summary>
        public bool HasLoaded { get; private set; }

        /// <summary>목록이나 조회 상태가 바뀌었을 때.</summary>
        public event Action Changed;

        /// <summary>목록을 통째로 바꾼다. 같은 Key가 여러 번 오면 처음 것만 남긴다.</summary>
        /// <exception cref="ArgumentNullException">items가 null인 경우.</exception>
        public void Set(IEnumerable<ExhibitionPlaceable> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            // 먼저 새 목록을 다 만든 뒤 바꾼다. items가 Items나 그것을 걸러 낸 지연 열거라면 먼저 비우는 순간 내용이 사라진다.
            var keys = new HashSet<string>();
            var next = new List<ExhibitionPlaceable>();
            foreach (var item in items)
                if (item != null && keys.Add(item.Key)) next.Add(item);
            _items.Clear();
            _items.AddRange(next);
            Changed?.Invoke();
        }

        /// <summary>
        /// 이 정령의 작업대 상태(선명도·이름 등). 마지막 작업대 조회에서 받은 값이며, 받은 적이 없으면 false.
        /// 도깨비 배치 모드의 카드와 전시관 도깨비의 선명도 표현이 쓴다.
        /// </summary>
        public bool TryGetSpirit(int relicId, out WorkbenchSpirit spirit) => _spirits.TryGetValue(relicId, out spirit);

        /// <summary>정령들의 작업대 상태를 통째로 바꾼다. 작업대 조회 결과를 넣고, 테스트도 쓴다.</summary>
        /// <exception cref="ArgumentNullException">spirits가 null인 경우.</exception>
        public void SetSpiritStates(IEnumerable<WorkbenchSpirit> spirits)
        {
            if (spirits == null) throw new ArgumentNullException(nameof(spirits));
            _spirits.Clear();
            foreach (var spirit in spirits)
                if (spirit != null) _spirits[spirit.RelicId] = spirit;
            Changed?.Invoke();
        }

        /// <summary>Key가 같은 보유 객체를 찾는다. 없으면 null.</summary>
        public ExhibitionPlaceable Find(string key)
        {
            foreach (var item in _items)
                if (item.Key == key) return item;
            return null;
        }

        /// <summary>도깨비는 그대로 두고 건물만 통째로 바꾼다. 건물이 아닌 것과 같은 건물의 두 번째 것은 버린다.</summary>
        /// <exception cref="ArgumentNullException">buildings가 null인 경우.</exception>
        public void SetBuildings(IEnumerable<ExhibitionPlaceable> buildings)
        {
            if (buildings == null) throw new ArgumentNullException(nameof(buildings));
            var next = new List<ExhibitionPlaceable>();
            foreach (var item in _items)
                if (!item.IsBuilding) next.Add(item);
            foreach (var item in buildings)
                if (item != null && item.IsBuilding) next.Add(item);
            Set(next);
        }

        /// <summary>
        /// 복원한 유물 하나. 이름은 작업대 유물 목록(서버 시드와 같은 relicId)의 실제 유물 이름이고, 목록에 없으면 fallbackName이다.
        /// </summary>
        public static ExhibitionPlaceable RelicOf(int relicId, string fallbackName)
        {
            string name = WorkbenchRelicSeed.Instance.TryFind(relicId, out var info) ? info.RealName : fallbackName;
            return new ExhibitionPlaceable(ExhibitionPlaceable.RelicType, relicId, name);
        }

        /// <summary>건물은 그대로 두고 도깨비·유물만 통째로 바꾼다.</summary>
        private void SetSpirits(List<ExhibitionPlaceable> spirits)
        {
            foreach (var item in _items)
                if (item.IsBuilding) spirits.Add(item);
            Set(spirits);
        }

        /// <summary>
        /// 도감 기록에서 건물을 받은 시대를 찾아 보유 건물로 만든다. 서버 없이 도는 모의 모드에서만 쓴다.
        /// </summary>
        /// <remarks>
        /// 서버는 한 시대의 유물을 모두 마치면 그 시대의 건물을 준다. 도감의 건물 해금(<see cref="CollectionProgress.IsBuildingUnlocked"/>)이
        /// 같은 규칙이다. buildingId는 카탈로그의 시대 순서(1부터)이며 서버 시드의 건물 번호와 같다(<c>Docs/collection-integration.md</c>).
        /// </remarks>
        /// <exception cref="ArgumentNullException">progress가 null인 경우.</exception>
        public static List<ExhibitionPlaceable> UnlockedBuildings(CollectionProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            var buildings = new List<ExhibitionPlaceable>();
            var eras = progress.Catalog.Eras;
            for (int i = 0; i < eras.Count; i++)
                if (progress.IsBuildingUnlocked(eras[i].Id))
                    buildings.Add(new ExhibitionPlaceable(ExhibitionPlaceable.BuildingType, i + 1, eras[i].BuildingName));
            return buildings;
        }

        /// <summary>
        /// 셸의 작업대 백엔드에서 정령 목록을 다시 읽는다. 셸 없이 이 씬만 열었으면 아무것도 하지 않는다.
        /// 건물은 서버 모드에서는 전시관 응답을 받는 쪽(<see cref="ExhibitionServerSync"/>)이 넣고, 모의 모드에서는 여기서 도감 기록으로 채운다.
        /// </summary>
        public void Refresh()
        {
            var records = SharedRecords.Current;
            if (records == null || !isActiveAndEnabled) return;
            if (!records.UsesServer && records.Collection != null) SetBuildings(UnlockedBuildings(records.Collection));
            if (records.Workbench == null) return;
            int generation = ++_generation;
            Loading = true; Error = null;
            Changed?.Invoke();
            StartCoroutine(records.Workbench.GetWorkbench(
                snapshot =>
                {
                    if (generation != _generation) return;
                    Loading = false;
                    HasLoaded = true;
                    var spirits = new List<ExhibitionPlaceable>();
                    foreach (var spirit in snapshot.Spirits)
                        spirits.Add(new ExhibitionPlaceable(ExhibitionPlaceable.SpiritType, spirit.RelicId, spirit.SpiritName));
                    // 복원을 마친 유물(정령이 깨어난 유물)은 받침대에 올려 전시관에 놓을 수 있다.
                    foreach (var spirit in snapshot.Spirits) spirits.Add(RelicOf(spirit.RelicId, spirit.SpiritName));
                    // 상태를 먼저 넣는다. 목록이 바뀐 것을 듣는 쪽(서랍·도깨비 표현)이 새 선명도를 읽게 한다.
                    _spirits.Clear();
                    foreach (var spirit in snapshot.Spirits) _spirits[spirit.RelicId] = spirit;
                    SetSpirits(spirits);
                },
                error =>
                {
                    if (generation != _generation) return;
                    Loading = false; Error = error;
                    Changed?.Invoke();
                }));
        }

        private void OnDisable()
        {
            // 비활성화되면 코루틴이 멈춘다. 끝나지 못한 조회의 늦은 응답이 와도 버리도록 세대를 올린다.
            _generation++;
            Loading = false;
        }
    }
}
