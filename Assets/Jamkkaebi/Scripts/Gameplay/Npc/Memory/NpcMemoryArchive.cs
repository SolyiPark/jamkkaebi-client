using System;
using System.Collections.Generic;
using System.Globalization;
using Jamkkaebi.Npc;
using Jamkkaebi.Scripts.Gameplay.Data;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Memory
{
    /// <summary>
    /// 대화 기억과 들려준 이야기 순서를 글 한 덩이(JSON)로 남기고 되읽는다. 파일에 쓸 때는 대사 패키지의 NpcLineFileStore를 넘긴다
    /// (임시 파일에 다 쓴 뒤 바꿔 넣는다). 경로는 Application.persistentDataPath 아래로 준다.
    /// </summary>
    public sealed class NpcMemoryArchive
    {
        private const string DateFormat = "yyyy-MM-dd";

        /// <summary>관리 플레이의 감사를 가리키는 kind 값.</summary>
        public const string CareKind = "care";

        private static readonly IReadOnlyDictionary<int, IReadOnlyList<int>> NoStories = new Dictionary<int, IReadOnlyList<int>>();
        private static readonly IReadOnlyDictionary<int, NpcCareThanks> NoThanks = new Dictionary<int, NpcCareThanks>();
        private static readonly IReadOnlyCollection<int> NoAwakenings = new List<int>();
        private static readonly IReadOnlyDictionary<int, NpcNamingReaction> NoNamings = new Dictionary<int, NpcNamingReaction>();

        private readonly INpcLineStore _file;

        /// <exception cref="ArgumentNullException">file이 null인 경우.</exception>
        public NpcMemoryArchive(INpcLineStore file)
        {
            _file = file ?? throw new ArgumentNullException(nameof(file));
        }

        /// <summary>남겨 둔 기억을 읽는다. 들려준 이야기 순서는 읽지 않는다.</summary>
        /// <param name="store">읽은 저장소. 남긴 것이 없거나 읽지 못했으면 빈 저장소.</param>
        /// <returns>
        /// 남긴 것이 없거나 제대로 읽었으면 true. 글이 깨져 읽지 못했으면 false —
        /// 이때 빈 저장소를 그대로 <see cref="Save(NpcMemoryStore)"/>하면 남아 있던 파일을 덮어쓴다.
        /// </returns>
        public bool TryLoad(out NpcMemoryStore store) => TryLoad(out store, out _);

        /// <summary>남겨 둔 기억과 들려준 이야기 순서를 읽는다.</summary>
        /// <param name="store">읽은 저장소. 남긴 것이 없거나 읽지 못했으면 빈 저장소.</param>
        /// <param name="toldStories">
        /// 정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 들려준 것이 없는 정령은 들어 있지 않다.
        /// version 1 파일이거나 읽지 못했으면 비어 있다.
        /// </param>
        /// <returns>남긴 것이 없거나 제대로 읽었으면 true. 글이 깨져 읽지 못했으면 false.</returns>
        public bool TryLoad(out NpcMemoryStore store, out IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories) =>
            TryLoad(out store, out toldStories, out _);

        /// <summary>남겨 둔 기억, 들려준 이야기 순서, 아직 전하지 못한 관리 감사를 읽는다.</summary>
        /// <param name="store">읽은 저장소. 남긴 것이 없거나 읽지 못했으면 빈 저장소.</param>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 들려준 것이 없는 정령은 들어 있지 않다.</param>
        /// <param name="thanks">
        /// 정령(relicId)마다 아직 전하지 못한 관리 감사. 전할 것이 없는 정령은 들어 있지 않다.
        /// version 1·2 파일이거나 읽지 못했으면 비어 있다. 종류를 모르는 감사는 버린다.
        /// </param>
        /// <returns>남긴 것이 없거나 제대로 읽었으면 true. 글이 깨져 읽지 못했으면 false.</returns>
        public bool TryLoad(out NpcMemoryStore store, out IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            out IReadOnlyDictionary<int, NpcCareThanks> thanks) =>
            TryLoad(out store, out toldStories, out thanks, out _);

        /// <summary>남겨 둔 기억, 들려준 이야기 순서, 아직 전하지 못한 관리 감사와 처음 깨어남의 감사를 읽는다.</summary>
        /// <param name="store">읽은 저장소. 남긴 것이 없거나 읽지 못했으면 빈 저장소.</param>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 들려준 것이 없는 정령은 들어 있지 않다.</param>
        /// <param name="thanks">정령(relicId)마다 아직 전하지 못한 관리 감사. 전할 것이 없는 정령은 들어 있지 않다.</param>
        /// <param name="awakenings">
        /// 처음 깨어남의 감사를 아직 전하지 못한 정령(relicId). version 1~3 파일이거나 읽지 못했으면 비어 있다.
        /// </param>
        /// <returns>남긴 것이 없거나 제대로 읽었으면 true. 글이 깨져 읽지 못했으면 false.</returns>
        public bool TryLoad(out NpcMemoryStore store, out IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            out IReadOnlyDictionary<int, NpcCareThanks> thanks, out IReadOnlyCollection<int> awakenings) =>
            TryLoad(out store, out toldStories, out thanks, out awakenings, out _);

        /// <summary>남겨 둔 기억, 들려준 이야기 순서, 아직 전하지 못한 두 감사와 이름 짓기 반응을 읽는다.</summary>
        /// <param name="store">읽은 저장소. 남긴 것이 없거나 읽지 못했으면 빈 저장소.</param>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 들려준 것이 없는 정령은 들어 있지 않다.</param>
        /// <param name="thanks">정령(relicId)마다 아직 전하지 못한 관리 감사. 전할 것이 없는 정령은 들어 있지 않다.</param>
        /// <param name="awakenings">처음 깨어남의 감사를 아직 전하지 못한 정령(relicId).</param>
        /// <param name="namings">
        /// 정령(relicId)마다 아직 보이지 못한 이름 짓기 반응. 보일 것이 없는 정령은 들어 있지 않다.
        /// version 1~4 파일이거나 읽지 못했으면 비어 있다.
        /// </param>
        /// <returns>남긴 것이 없거나 제대로 읽었으면 true. 글이 깨져 읽지 못했으면 false.</returns>
        public bool TryLoad(out NpcMemoryStore store, out IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            out IReadOnlyDictionary<int, NpcCareThanks> thanks, out IReadOnlyCollection<int> awakenings,
            out IReadOnlyDictionary<int, NpcNamingReaction> namings)
        {
            store = new NpcMemoryStore();
            var named = new Dictionary<int, NpcNamingReaction>();
            namings = named;
            var awakened = new SortedSet<int>();
            awakenings = awakened;
            var stories = new Dictionary<int, IReadOnlyList<int>>();
            toldStories = stories;
            var owed = new Dictionary<int, NpcCareThanks>();
            thanks = owed;
            string text = _file.Read();
            if (string.IsNullOrWhiteSpace(text)) return true;

            NpcMemorySaveData data;
            try
            {
                data = JsonUtility.FromJson<NpcMemorySaveData>(text);
            }
            catch (ArgumentException)
            {
                return false;
            }
            if (data == null || data.spirits == null) return false;

            foreach (NpcMemorySaveData.Spirit spirit in data.spirits)
            {
                if (spirit == null) continue;
                if (spirit.toldStories != null && spirit.toldStories.Count > 0)
                {
                    // 같은 정령이 두 번 적혀 있으면 뒤의 것을 쓴다.
                    stories[spirit.relicId] = new List<int>(spirit.toldStories).AsReadOnly();
                }
                if (TryReadThanks(spirit.thanks, out NpcCareThanks read)) owed[spirit.relicId] = read;
                if (spirit.awakenThanks) awakened.Add(spirit.relicId);
                if (spirit.naming != null && spirit.naming.pending)
                {
                    named[spirit.relicId] = new NpcNamingReaction(spirit.naming.previousName, spirit.naming.name,
                        spirit.naming.defaultName, spirit.naming.reset);
                }
                if (spirit.memories == null) continue;
                foreach (NpcMemorySaveData.Entry entry in spirit.memories)
                {
                    // 날짜를 읽을 수 없는 기억은 며칠 전인지 셀 수 없어 버린다.
                    if (entry == null || !TryParseDate(entry.savedOn, out DateTime savedOn)) continue;
                    store.Append(spirit.relicId, new NpcMemoryRecord(savedOn, entry.actionId, entry.summary, entry.recalled,
                        entry.deviceDated));
                }
            }
            return true;
        }

        /// <summary>저장소 전체를 남긴다. 들려준 이야기 순서는 남기지 않는다.</summary>
        /// <exception cref="ArgumentNullException">store가 null인 경우.</exception>
        public void Save(NpcMemoryStore store) => Save(store, NoStories);

        /// <summary>저장소 전체와 들려준 이야기 순서를 남긴다. 기억을 붙이거나 꺼냈음 표시를 바꾼 뒤에 부른다.</summary>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 기억이 없는 정령의 것도 남긴다.</param>
        /// <exception cref="ArgumentNullException">store나 toldStories가 null인 경우.</exception>
        public void Save(NpcMemoryStore store, IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories) =>
            Save(store, toldStories, NoThanks);

        /// <summary>저장소 전체, 들려준 이야기 순서, 아직 전하지 못한 관리 감사를 남긴다.</summary>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="thanks">정령(relicId)마다 아직 전하지 못한 관리 감사. 기억이 없는 정령의 것도 남긴다.</param>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public void Save(NpcMemoryStore store, IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            IReadOnlyDictionary<int, NpcCareThanks> thanks) =>
            Save(store, toldStories, thanks, NoAwakenings);

        /// <summary>저장소 전체, 들려준 이야기 순서, 아직 전하지 못한 관리 감사와 처음 깨어남의 감사를 남긴다.</summary>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="thanks">정령(relicId)마다 아직 전하지 못한 관리 감사. 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="awakenings">처음 깨어남의 감사를 아직 전하지 못한 정령(relicId). 기억이 없는 정령의 것도 남긴다.</param>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public void Save(NpcMemoryStore store, IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            IReadOnlyDictionary<int, NpcCareThanks> thanks, IReadOnlyCollection<int> awakenings) =>
            Save(store, toldStories, thanks, awakenings, NoNamings);

        /// <summary>저장소 전체, 들려준 이야기 순서, 아직 전하지 못한 두 감사와 이름 짓기 반응을 남긴다.</summary>
        /// <param name="toldStories">정령(relicId)마다 들려준 이야기 번호(오래된 것부터). 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="thanks">정령(relicId)마다 아직 전하지 못한 관리 감사. 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="awakenings">처음 깨어남의 감사를 아직 전하지 못한 정령(relicId). 기억이 없는 정령의 것도 남긴다.</param>
        /// <param name="namings">정령(relicId)마다 아직 보이지 못한 이름 짓기 반응. 기억이 없는 정령의 것도 남긴다.</param>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public void Save(NpcMemoryStore store, IReadOnlyDictionary<int, IReadOnlyList<int>> toldStories,
            IReadOnlyDictionary<int, NpcCareThanks> thanks, IReadOnlyCollection<int> awakenings,
            IReadOnlyDictionary<int, NpcNamingReaction> namings)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            if (toldStories == null) throw new ArgumentNullException(nameof(toldStories));
            if (thanks == null) throw new ArgumentNullException(nameof(thanks));
            if (awakenings == null) throw new ArgumentNullException(nameof(awakenings));
            if (namings == null) throw new ArgumentNullException(nameof(namings));

            var relicIds = new SortedSet<int>(store.RelicIds);
            foreach (KeyValuePair<int, IReadOnlyList<int>> told in toldStories)
                if (told.Value != null && told.Value.Count > 0) relicIds.Add(told.Key);
            foreach (KeyValuePair<int, NpcCareThanks> owed in thanks)
                if (owed.Value != null) relicIds.Add(owed.Key);
            var awakened = new HashSet<int>(awakenings);
            relicIds.UnionWith(awakened);
            foreach (KeyValuePair<int, NpcNamingReaction> named in namings)
                if (named.Value != null) relicIds.Add(named.Key);

            var data = new NpcMemorySaveData();
            foreach (int relicId in relicIds)
            {
                var spirit = new NpcMemorySaveData.Spirit { relicId = relicId };
                foreach (NpcMemoryRecord record in store.RecordsOf(relicId))
                {
                    spirit.memories.Add(new NpcMemorySaveData.Entry
                    {
                        savedOn = record.SavedOn.ToString(DateFormat, CultureInfo.InvariantCulture),
                        actionId = record.ActionId,
                        summary = record.Summary,
                        recalled = record.Recalled,
                        deviceDated = record.DeviceDated
                    });
                }
                if (toldStories.TryGetValue(relicId, out IReadOnlyList<int> indices) && indices != null)
                    spirit.toldStories.AddRange(indices);
                bool owes = thanks.TryGetValue(relicId, out NpcCareThanks toThank) && toThank != null;
                if (owes) spirit.thanks = WriteThanks(toThank);
                spirit.awakenThanks = awakened.Contains(relicId);
                bool named = namings.TryGetValue(relicId, out NpcNamingReaction naming) && naming != null;
                if (named)
                {
                    spirit.naming = new NpcMemorySaveData.Naming
                    {
                        pending = true,
                        previousName = naming.PreviousName ?? "",
                        name = naming.Name ?? "",
                        defaultName = naming.DefaultName ?? "",
                        reset = naming.Reset
                    };
                }
                // 정리로 기억이 모두 빠지고 들려준 이야기도, 전할 감사도, 보일 반응도 없는 정령은 적지 않는다.
                if (spirit.memories.Count == 0 && spirit.toldStories.Count == 0 && !owes && !spirit.awakenThanks && !named)
                    continue;
                data.spirits.Add(spirit);
            }
            _file.Write(JsonUtility.ToJson(data));
        }

        private static NpcMemorySaveData.Thanks WriteThanks(NpcCareThanks thanks)
        {
            return new NpcMemorySaveData.Thanks
            {
                pending = true,
                kind = CareKind,
                clarityBefore = ClarityName(thanks.ClarityBefore),
                lastPurifiedAtBefore = thanks.LastPurifiedAtBefore.HasValue
                    ? thanks.LastPurifiedAtBefore.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture)
                    : "",
                clarityAfter = ClarityName(thanks.ClarityAfter)
            };
        }

        /// <summary>남겨 둔 감사를 읽는다. 읽지 못한 값은 모르는 값으로 두고 감사 자체는 잃지 않는다.</summary>
        private static bool TryReadThanks(NpcMemorySaveData.Thanks saved, out NpcCareThanks thanks)
        {
            thanks = null;
            // 종류를 모르는 감사는 어떤 대사로 전할지 알 수 없어 버린다. 처음 깨어남의 감사는 여기가 아니라 awakenThanks에 있다.
            if (saved == null || !saved.pending || saved.kind != CareKind) return false;

            DateTime? lastPurifiedAt = null;
            if (DateTime.TryParse(saved.lastPurifiedAtBefore, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
                    out DateTime parsed))
                lastPurifiedAt = parsed.ToUniversalTime();
            thanks = new NpcCareThanks(ParseClarity(saved.clarityBefore), lastPurifiedAt, ParseClarity(saved.clarityAfter));
            return true;
        }

        private static string ClarityName(Clarity? clarity)
        {
            switch (clarity)
            {
                case Clarity.Clear: return "CLEAR";
                case Clarity.Faded: return "FADED";
                case Clarity.Resealed: return "RESEALED";
                default: return "";
            }
        }

        private static Clarity? ParseClarity(string name)
        {
            switch (name)
            {
                case "CLEAR": return Clarity.Clear;
                case "FADED": return Clarity.Faded;
                case "RESEALED": return Clarity.Resealed;
                default: return null;
            }
        }

        private static bool TryParseDate(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }
    }
}
