using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>기기의 PlayerPrefs에 설정값을 남긴다.</summary>
    public sealed class PlayerPrefsStore : IPreferenceStore
    {
        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);

        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);

        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);

        public void Save() => PlayerPrefs.Save();
    }
}
