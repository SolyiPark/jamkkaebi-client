using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common.Audio
{
    /// <summary>
    /// 효과음·배경음 이름마다 실제 소리 파일을 잇는 에셋(Audio/Resources/SoundLibrary). <see cref="SoundManager"/>가 처음 소리를 낼 때 읽는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><see cref="SoundEffect"/>·<see cref="MusicTrack"/>의 이름마다 한 줄씩 있다. 이름을 덧붙이면 에셋을 열거나 메뉴
    /// Jamkkaebi/Audio/Setup Sound Library를 실행할 때 줄이 저절로 생긴다(<see cref="EnsureEntries"/>).</item>
    /// <item>소리 파일을 넣지 않은 줄은 불러도 소리가 나지 않는다. 코드는 파일이 오기 전에 미리 불러 둘 수 있다.</item>
    /// <item>코드에서 지운 이름의 줄은 파일이 들어 있으면 잃지 않게 맨 아래에 "(없는 이름 n)"으로 남기고, 비어 있으면 지운다.</item>
    /// </list>
    /// </remarks>
    [CreateAssetMenu(fileName = "SoundLibrary", menuName = "Jamkkaebi/Audio/Sound Library")]
    public sealed class SoundLibrary : ScriptableObject
    {
        /// <summary>Resources.Load로 읽는 이름.</summary>
        public const string ResourcePath = "SoundLibrary";

        [Tooltip("효과음. 이름마다 한 줄이다.")]
        [SerializeField] private List<SoundEffectEntry> _effects = new List<SoundEffectEntry>();

        [Tooltip("배경음. 이름마다 한 줄이다.")]
        [SerializeField] private List<MusicEntry> _music = new List<MusicEntry>();

        private Dictionary<SoundEffect, SoundEffectEntry> _effectIndex;
        private Dictionary<MusicTrack, MusicEntry> _musicIndex;

        public IReadOnlyList<SoundEffectEntry> Effects => _effects;
        public IReadOnlyList<MusicEntry> Music => _music;

        /// <summary>효과음 줄. 없으면 null.</summary>
        public SoundEffectEntry Find(SoundEffect id)
        {
            if (_effectIndex == null)
            {
                _effectIndex = new Dictionary<SoundEffect, SoundEffectEntry>();
                foreach (SoundEffectEntry entry in _effects)
                    if (entry != null && !_effectIndex.ContainsKey(entry.Id)) _effectIndex.Add(entry.Id, entry);
            }
            return _effectIndex.TryGetValue(id, out SoundEffectEntry found) ? found : null;
        }

        /// <summary>배경음 줄. 없으면 null.</summary>
        public MusicEntry Find(MusicTrack id)
        {
            if (_musicIndex == null)
            {
                _musicIndex = new Dictionary<MusicTrack, MusicEntry>();
                foreach (MusicEntry entry in _music)
                    if (entry != null && !_musicIndex.ContainsKey(entry.Id)) _musicIndex.Add(entry.Id, entry);
            }
            return _musicIndex.TryGetValue(id, out MusicEntry found) ? found : null;
        }

        /// <summary>
        /// 이름마다 한 줄이 있게 맞춘다. 없는 줄은 덧붙이고, 겹친 줄은 앞의 것만 남기며, 이름 순서(숫자 순)로 늘어놓는다.
        /// </summary>
        /// <returns>바뀐 것이 있으면 true(에디터가 저장할지 정한다).</returns>
        public bool EnsureEntries()
        {
            bool changed = Arrange(_effects, e => e?.Id ?? SoundEffect.None, id => new SoundEffectEntry(id), e => e.RefreshName(),
                e => e.HasClip, SoundEffect.None);
            changed |= Arrange(_music, e => e?.Id ?? MusicTrack.None, id => new MusicEntry(id), e => e.RefreshName(),
                e => e.Clip != null, MusicTrack.None);
            _effectIndex = null;
            _musicIndex = null;
            return changed;
        }

        private static bool Arrange<TId, TEntry>(List<TEntry> entries, Func<TEntry, TId> idOf, Func<TId, TEntry> create,
            Action<TEntry> refresh, Func<TEntry, bool> hasClip, TId none) where TId : struct, Enum where TEntry : class
        {
            var before = new List<TEntry>(entries);
            var seen = new HashSet<TId>();
            var known = new List<TEntry>();
            var unknown = new List<TEntry>();
            foreach (TEntry entry in entries)
            {
                if (entry == null) continue;
                TId id = idOf(entry);
                if (id.Equals(none) || !seen.Add(id)) continue;   // "없음" 줄과 겹친 줄은 버린다
                if (Enum.IsDefined(typeof(TId), id)) known.Add(entry);
                else if (hasClip(entry)) unknown.Add(entry);   // 파일이 없는 지운 이름 줄은 버린다
            }
            foreach (TId id in (TId[])Enum.GetValues(typeof(TId)))
                if (!id.Equals(none) && seen.Add(id)) known.Add(create(id));
            known.Sort((a, b) => Convert.ToInt32(idOf(a)).CompareTo(Convert.ToInt32(idOf(b))));

            entries.Clear();
            entries.AddRange(known);
            entries.AddRange(unknown);
            foreach (TEntry entry in entries) refresh(entry);

            if (before.Count != entries.Count) return true;
            for (int i = 0; i < before.Count; i++)
                if (!ReferenceEquals(before[i], entries[i])) return true;
            return false;
        }

        private void OnValidate()
        {
            // 인스펙터에서 고치면 찾기 표를 다시 만든다. 줄 맞추기는 에디터 메뉴와 에셋을 열 때(SoundLibraryEditor) 한다.
            _effectIndex = null;
            _musicIndex = null;
        }
    }
}
