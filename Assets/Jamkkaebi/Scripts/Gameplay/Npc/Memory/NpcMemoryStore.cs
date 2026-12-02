using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Jamkkaebi.Npc;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 정령(relicId)마다의 대화 기억. 저장한 순서(오래된 것 → 새 것)를 그대로 지킨다.
    /// 대사 패키지의 컨텍스트 구성기가 이 순서로 꺼낼 기억을 정한다.
    /// </summary>
    /// <remarks>
    /// 파일 저장은 <see cref="NpcMemoryArchive"/>가 맡는다. 7일이 지난 기억도 스스로 지우지 않는다(구성기가 7일 안의 것만 본다).
    /// 오래된 기억은 저장하는 쪽이 <see cref="RemoveOlderThan"/>으로 버린다.
    /// </remarks>
    public sealed class NpcMemoryStore
    {
        private static readonly IReadOnlyList<NpcMemoryRecord> NoRecords = new List<NpcMemoryRecord>().AsReadOnly();

        private readonly Dictionary<int, List<NpcMemoryRecord>> _records = new Dictionary<int, List<NpcMemoryRecord>>();

        // For가 내준 MemoryEntry가 어느 저장 기억인지. 구성기가 돌려주는 MemoryToMark는 내준 그 객체라서 참조로 찾는다.
        // 내준 객체가 버려지면 항목도 함께 사라진다.
        private readonly ConditionalWeakTable<MemoryEntry, NpcMemoryRecord> _handedOut =
            new ConditionalWeakTable<MemoryEntry, NpcMemoryRecord>();

        /// <summary>기억이 있는 정령의 relicId. 순서는 정하지 않는다.</summary>
        public IReadOnlyCollection<int> RelicIds => _records.Keys;

        /// <summary>이 정령의 저장 기억. 저장한 순서 그대로.</summary>
        public IReadOnlyList<NpcMemoryRecord> RecordsOf(int relicId)
        {
            return _records.TryGetValue(relicId, out List<NpcMemoryRecord> list) ? list.AsReadOnly() : NoRecords;
        }

        /// <summary>
        /// NpcContextInput.Memory에 넘길 목록. 저장한 순서 그대로이고 꺼냈음 표시를 담는다.
        /// </summary>
        /// <param name="today">서버 today. 며칠 전인지 세는 기준이다. 기기 시계를 쓰지 않는다.</param>
        /// <returns>부를 때마다 새로 만든 목록. 저장한 날이 today보다 뒤면 오늘(0일 전)로 센다.</returns>
        public List<MemoryEntry> For(int relicId, DateTime today)
        {
            var result = new List<MemoryEntry>();
            if (!_records.TryGetValue(relicId, out List<NpcMemoryRecord> list)) return result;

            foreach (NpcMemoryRecord record in list)
            {
                int daysAgo = Math.Max(0, (today.Date - record.SavedOn).Days);
                var entry = new MemoryEntry(daysAgo, record.ActionId, record.Summary) { Recalled = record.Recalled };
                _handedOut.Add(entry, record);
                result.Add(entry);
            }
            return result;
        }

        /// <summary>새 기억을 이 정령의 목록 맨 뒤에 붙인다. 꺼냈음 표시는 받은 값 그대로 저장한다(구성기가 주는 기억은 false).</summary>
        /// <param name="memory">NpcContext.Finish가 돌려준 기억.</param>
        /// <param name="today">서버 today. 저장한 날은 여기서 memory.DaysAgo만큼 앞선 날이다.</param>
        /// <param name="deviceDated">today가 서버 날짜를 받기 전의 기기 시계 날짜인지. 서버 날짜를 받으면 <see cref="Redate"/>로 고쳐 적는다.</param>
        /// <exception cref="ArgumentNullException">memory가 null인 경우.</exception>
        public void Add(int relicId, MemoryEntry memory, DateTime today, bool deviceDated = false)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));

            DateTime savedOn = today.Date.AddDays(-Math.Max(0, memory.DaysAgo));
            Append(relicId, new NpcMemoryRecord(savedOn, memory.ActionId, memory.Summary, memory.Recalled, deviceDated));
        }

        /// <summary>
        /// 기기 시계의 날짜로 남긴 기억을 서버 날짜 기준으로 고쳐 적는다. 서버 날짜를 받은 뒤에 부른다.
        /// 기기 시계가 서버보다 앞서거나 뒤처진 만큼을 남긴 날에 더한다. 기기 시계가 두 달 뒤처져 있으면 방금 남긴 기억도
        /// 두 달 전의 날짜로 적혀 있어, 고쳐 적지 않으면 서버 날짜 기준의 정리에서 오래된 기억으로 지워진다.
        /// </summary>
        /// <remarks>
        /// 앞선 실행에서 남긴 기억에도 이번에 서버 날짜를 받을 때의 차이를 쓴다. 그때의 차이는 알 수 없지만 기기 시계의 어긋남은 보통 그대로다.
        /// 고쳐 적은 날이 오늘보다 뒤가 되면 오늘로 둔다.
        /// </remarks>
        /// <param name="offsetDays">
        /// 서버 날짜를 받은 순간에 서버의 오늘이 기기 시계의 오늘보다 며칠 앞서 있었는지(<c>GameClock.DeviceOffsetDays</c>).
        /// 지금의 차이를 쓰지 않는다. 받은 뒤에 기기 시계를 바로잡으면 지금의 차이는 0이다.
        /// </param>
        /// <param name="today">서버 날짜로 본 오늘의 한국 달력 날짜.</param>
        /// <returns>고쳐 적은 기억의 수.</returns>
        public int Redate(int offsetDays, DateTime today)
        {
            int redated = 0;
            foreach (List<NpcMemoryRecord> list in _records.Values)
            {
                foreach (NpcMemoryRecord record in list)
                {
                    if (!record.DeviceDated) continue;
                    record.Redate(Shifted(record.SavedOn, offsetDays, today.Date));
                    redated++;
                }
            }
            return redated;
        }

        /// <summary>저장 기억에 꺼냈음 표시를 남긴다.</summary>
        /// <param name="memory">NpcContext.MemoryToMark. <see cref="For"/>가 내준 목록 안의 객체여야 한다.</param>
        /// <returns>이 정령의 기억을 찾아 표시했거나 이미 표시돼 있으면 true. 이 저장소가 내준 객체가 아니면 false.</returns>
        public bool MarkRecalled(int relicId, MemoryEntry memory)
        {
            if (memory == null) return false;
            if (!_handedOut.TryGetValue(memory, out NpcMemoryRecord record)) return false;
            if (!_records.TryGetValue(relicId, out List<NpcMemoryRecord> list) || !list.Contains(record)) return false;

            record.MarkRecalled();
            return true;
        }

        /// <summary>
        /// 남긴 날을 offsetDays만큼 옮긴다. 오늘보다 뒤가 되면 오늘로 둔다. 파일의 날짜나 시계의 차이가 터무니없어
        /// DateTime이 담을 수 있는 범위를 벗어나도 예외를 내지 않고 그 끝의 날짜로 둔다(여기서 예외가 나면 대사 요청과 저장이 매번 막힌다).
        /// </summary>
        private static DateTime Shifted(DateTime savedOn, int offsetDays, DateTime today)
        {
            if (offsetDays < 0 && (savedOn - DateTime.MinValue).TotalDays < -(double)offsetDays) return DateTime.MinValue.Date;
            if (offsetDays > 0 && (DateTime.MaxValue - savedOn).TotalDays < offsetDays) return today;
            DateTime shifted = savedOn.AddDays(offsetDays);
            return shifted > today ? today : shifted;
        }

        /// <summary>
        /// 오래된 기억을 버린다. 저장한 날이 today에서 keepDays일보다 더 지난 기억을 지운다. 남은 기억의 순서는 그대로다.
        /// 구성기가 꺼내 쓰는 것은 7일 안의 기억뿐이라, 그보다 넉넉한 기간을 주면 대사에는 영향이 없고 파일만 끝없이 커지지 않는다.
        /// </summary>
        /// <remarks>기기 시계의 날짜로 남긴 기억(<see cref="NpcMemoryRecord.DeviceDated"/>)은 날짜를 믿을 수 없어 버리지 않는다.</remarks>
        /// <param name="today">오늘의 한국 달력 날짜.</param>
        /// <param name="keepDays">남겨 둘 날 수. 딱 이만큼 지난 기억은 남긴다.</param>
        /// <returns>버린 기억의 수.</returns>
        /// <exception cref="ArgumentOutOfRangeException">keepDays가 음수인 경우.</exception>
        public int RemoveOlderThan(DateTime today, int keepDays)
        {
            if (keepDays < 0) throw new ArgumentOutOfRangeException(nameof(keepDays), "남겨 둘 날 수는 0 이상이어야 합니다.");

            DateTime oldest = today.Date.AddDays(-keepDays);
            int removed = 0;
            var emptied = new List<int>();
            foreach (KeyValuePair<int, List<NpcMemoryRecord>> pair in _records)
            {
                removed += pair.Value.RemoveAll(record => !record.DeviceDated && record.SavedOn < oldest);
                if (pair.Value.Count == 0) emptied.Add(pair.Key);
            }
            foreach (int relicId in emptied) _records.Remove(relicId);
            return removed;
        }

        /// <summary>파일에서 읽은 기억을 저장돼 있던 순서대로 되살릴 때 쓴다.</summary>
        internal void Append(int relicId, NpcMemoryRecord record)
        {
            if (!_records.TryGetValue(relicId, out List<NpcMemoryRecord> list))
            {
                list = new List<NpcMemoryRecord>();
                _records.Add(relicId, list);
            }
            list.Add(record);
        }
    }
}
