using System.Collections.Generic;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>설정값을 메모리에만 둔다. 테스트가 기기의 PlayerPrefs를 건드리지 않게 쓴다.</summary>
    public sealed class MemoryPreferenceStore : IPreferenceStore
    {
        private readonly Dictionary<string, int> _ints = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _floats = new Dictionary<string, float>();

        /// <summary><see cref="Save"/>를 부른 횟수.</summary>
        public int SaveCount { get; private set; }

        public int GetInt(string key, int fallback) => _ints.TryGetValue(key, out int value) ? value : fallback;

        public float GetFloat(string key, float fallback) => _floats.TryGetValue(key, out float value) ? value : fallback;

        public void SetInt(string key, int value) => _ints[key] = value;

        public void SetFloat(string key, float value) => _floats[key] = value;

        public void Save() => SaveCount++;
    }
}
