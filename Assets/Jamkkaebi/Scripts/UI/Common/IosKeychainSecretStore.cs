using System;
using System.Text;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 값을 iOS Keychain에 남기는 <see cref="ISecretStore"/>. iOS 기기에서만 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 값은 이 앱의 Keychain 항목으로 두고 평문 파일·PlayerPrefs에는 쓰지 않는다(Plugins/iOS/JamkkaebiKeychain.mm).
    /// 접근 범위는 "처음 잠금 해제한 뒤, 이 기기에서만"이라 백업이나 다른 기기로 옮겨지지 않는다.
    /// </item>
    /// <item>
    /// Keychain 항목은 앱을 지워도 남는다. Android처럼 다시 설치하면 처음부터 로그인하도록,
    /// 이 설치에서 처음 쓸 때 이 앱의 항목을 모두 지우고 표시(<see cref="InstalledKey"/>)를 PlayerPrefs에 남긴다.
    /// PlayerPrefs는 앱을 지우면 함께 사라진다. 표시는 비밀값이 아니다.
    /// </item>
    /// <item>
    /// 항목이 없으면 null이다. 그 밖의 실패(기기를 켠 뒤 아직 잠금 해제하지 않음 등)는 예외로 알리고 값을 지우지 않는다.
    /// 잠깐의 실패로 로그인 정보를 잃지 않게 하기 위해서다.
    /// </item>
    /// <item>값과 열쇠를 기록하지 않는다. 예외의 글에는 OSStatus 숫자만 넣는다.</item>
    /// <item><b>실제 기기에서만 동작한다.</b> 에디터와 다른 플랫폼에서는 컴파일만 되고, 부르면 <see cref="PlatformNotSupportedException"/>을 던진다.</item>
    /// </list>
    /// </remarks>
    public sealed class IosKeychainSecretStore : ISecretStore
    {
        /// <summary>이 설치에서 Keychain을 정리했다는 표시를 두는 PlayerPrefs 열쇠.</summary>
        public const string InstalledKey = "jamkkaebi.secrets.installed";

        // Security 프레임워크의 OSStatus
        private const int Success = 0;
        private const int ItemNotFound = -25300;

        private static bool _installChecked;

        /// <exception cref="ArgumentException">열쇠나 값이 비어 있는 경우.</exception>
        /// <exception cref="InvalidOperationException">Keychain에 넣지 못한 경우.</exception>
        public void Save(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("열쇠가 필요합니다.", nameof(key));
            if (string.IsNullOrEmpty(value)) throw new ArgumentException("값이 필요합니다.", nameof(value));
            EnsureFreshInstall();

            byte[] bytes = Encoding.UTF8.GetBytes(value);
            int status = NativeSave(key, bytes, bytes.Length);
            if (status != Success) throw Failure("Keychain에 값을 넣지 못했습니다.", status);
        }

        /// <exception cref="InvalidOperationException">항목이 없는 것 말고 다른 이유로 읽지 못한 경우.</exception>
        public string Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureFreshInstall();

            byte[] bytes = NativeLoad(key, out int status);
            if (status == ItemNotFound) return null;
            if (status != Success) throw Failure("Keychain의 값을 읽지 못했습니다.", status);
            return bytes == null || bytes.Length == 0 ? null : Encoding.UTF8.GetString(bytes);
        }

        /// <exception cref="InvalidOperationException">Keychain에서 지우지 못한 경우.</exception>
        public void Delete(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            EnsureFreshInstall();

            int status = NativeDelete(key);
            if (status != Success && status != ItemNotFound) throw Failure("Keychain의 값을 지우지 못했습니다.", status);
        }

        /// <summary>이 설치에서 처음 쓰는 것이면 앞 설치가 남긴 이 앱의 항목을 모두 지운다.</summary>
        /// <remarks>
        /// 생성자가 아니라 처음 쓸 때 한다. 보관소는 앱이 시작할 때 아주 일찍 만들어져 그때는 PlayerPrefs를 부르지 않는다.
        /// 지우지 못하면 표시를 남기지 않아 다음에 다시 해 본다.
        /// </remarks>
        private static void EnsureFreshInstall()
        {
            if (_installChecked) return;
            if (PlayerPrefs.GetInt(InstalledKey, 0) == 1)
            {
                _installChecked = true;
                return;
            }

            int status = NativeDelete(null);
            if (status != Success && status != ItemNotFound) throw Failure("앞 설치의 Keychain 항목을 지우지 못했습니다.", status);
            PlayerPrefs.SetInt(InstalledKey, 1);
            PlayerPrefs.Save();
            _installChecked = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _installChecked = false;

        private static InvalidOperationException Failure(string message, int status) =>
            new InvalidOperationException(message + " (OSStatus " + status + ")");

#if UNITY_IOS && !UNITY_EDITOR
        private static int NativeSave(string key, byte[] bytes, int length) => JamkkaebiKeychainSave(key, bytes, length);

        private static byte[] NativeLoad(string key, out int status)
        {
            IntPtr pointer = JamkkaebiKeychainLoad(key, out int length, out status);
            if (pointer == IntPtr.Zero) return null;
            try
            {
                var bytes = new byte[length];
                Marshal.Copy(pointer, bytes, 0, length);
                return bytes;
            }
            finally
            {
                JamkkaebiKeychainFree(pointer);
            }
        }

        private static int NativeDelete(string key) => JamkkaebiKeychainDelete(key);

        [DllImport("__Internal")]
        private static extern int JamkkaebiKeychainSave(string key, byte[] bytes, int length);

        [DllImport("__Internal")]
        private static extern IntPtr JamkkaebiKeychainLoad(string key, out int length, out int status);

        [DllImport("__Internal")]
        private static extern void JamkkaebiKeychainFree(IntPtr bytes);

        [DllImport("__Internal")]
        private static extern int JamkkaebiKeychainDelete(string key);
#else
        private static int NativeSave(string key, byte[] bytes, int length) => throw NotSupported();

        private static byte[] NativeLoad(string key, out int status) => throw NotSupported();

        private static int NativeDelete(string key) => throw NotSupported();

        private static PlatformNotSupportedException NotSupported() =>
            new PlatformNotSupportedException("iOS Keychain은 iOS 기기에서만 쓸 수 있습니다.");
#endif
    }
}
