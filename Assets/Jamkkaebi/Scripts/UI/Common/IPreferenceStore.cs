namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 기기에 남기는 작은 설정값(음량, 켜기/끄기)을 읽고 쓰는 곳. 기기에서는 PlayerPrefs이고, 테스트는 메모리에 둔다.
    /// </summary>
    /// <remarks>토큰처럼 민감한 값은 여기에 두지 않는다(<see cref="ISecretStore"/>를 쓴다).</remarks>
    public interface IPreferenceStore
    {
        /// <summary>정수를 읽는다. 남긴 값이 없으면 fallback.</summary>
        int GetInt(string key, int fallback);

        /// <summary>실수를 읽는다. 남긴 값이 없으면 fallback.</summary>
        float GetFloat(string key, float fallback);

        void SetInt(string key, int value);

        void SetFloat(string key, float value);

        /// <summary>바꾼 값을 기기에 쓴다.</summary>
        void Save();
    }
}
