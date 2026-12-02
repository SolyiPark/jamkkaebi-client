using System;
using System.Collections.Generic;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 메모리에만 두는 <see cref="ISecretStore"/>. 앱이 꺼지면 사라진다.
    /// 에디터와, 기기 저장소 구현이 없는 플랫폼에서 쓴다.
    /// </summary>
    public sealed class MemorySecretStore : ISecretStore
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <exception cref="ArgumentException">열쇠나 값이 비어 있는 경우.</exception>
        public void Save(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("열쇠가 필요합니다.", nameof(key));
            if (string.IsNullOrEmpty(value)) throw new ArgumentException("값이 필요합니다.", nameof(value));
            _values[key] = value;
        }

        public string Load(string key) =>
            !string.IsNullOrEmpty(key) && _values.TryGetValue(key, out string value) ? value : null;

        public void Delete(string key)
        {
            if (!string.IsNullOrEmpty(key)) _values.Remove(key);
        }
    }
}
