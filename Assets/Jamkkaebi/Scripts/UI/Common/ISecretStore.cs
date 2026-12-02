namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 남에게 보이면 안 되는 작은 값(로그인 도중의 verifier, refresh 토큰)을 두는 곳.
    /// </summary>
    /// <remarks>
    /// 구현은 값을 평문으로 기기에 남기지 않는다(PlayerPrefs·파일·자산에 그대로 쓰지 않는다). 값과 열쇠를 기록하지 않는다.
    /// 기기에 남기는 구현이 실패하면 예외를 던질 수 있고, 부르는 쪽이 받아 처리한다.
    /// </remarks>
    public interface ISecretStore
    {
        /// <summary>값을 넣는다. 같은 열쇠의 앞 값은 덮어쓴다.</summary>
        /// <param name="key">비어 있지 않은 열쇠.</param>
        /// <param name="value">비어 있지 않은 값. 지우려면 <see cref="Delete"/>를 쓴다.</param>
        void Save(string key, string value);

        /// <summary>값을 읽는다.</summary>
        /// <returns>넣은 값. 없으면 null.</returns>
        string Load(string key);

        /// <summary>값을 지운다. 없어도 된다.</summary>
        void Delete(string key);
    }
}
