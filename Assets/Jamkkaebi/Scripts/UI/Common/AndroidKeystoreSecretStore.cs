using System;
using System.Text;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 값을 Android Keystore의 키로 암호화해 기기에 남기는 <see cref="ISecretStore"/>. Android 기기에서만 쓴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>
    /// 키는 Android Keystore 안에서 만들고(AES-256, GCM) 밖으로 나오지 않는다. 이 앱만 쓸 수 있다.
    /// 기기에 남는 것은 그 키로 암호화한 글뿐이고, 이 앱 전용 SharedPreferences 파일(<see cref="PreferencesName"/>)에 둔다.
    /// Unity의 PlayerPrefs 파일과는 다른 파일이고 평문은 어디에도 쓰지 않는다.
    /// </item>
    /// <item>
    /// 읽지 못하는 값(키가 사라짐, 다른 기기에서 복원한 파일, 깨진 글)은 없는 것으로 보고 지운다. 다시 로그인하면 된다.
    /// </item>
    /// <item>값과 열쇠를 기록하지 않는다. 실패는 예외로 알리고 예외의 글에도 값을 넣지 않는다.</item>
    /// <item>주 스레드에서 부른다(Unity의 Java 호출 규칙).</item>
    /// <item><b>실제 기기에서 확인하지 않은 코드다.</b> 에디터에서는 컴파일만 되고 실행되지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class AndroidKeystoreSecretStore : ISecretStore
    {
        /// <summary>암호문을 두는 SharedPreferences 파일의 이름.</summary>
        public const string PreferencesName = "jamkkaebi.secrets";

        private const string KeyAlias = "jamkkaebi.secrets.v1";
        private const string Provider = "AndroidKeyStore";
        private const string Transformation = "AES/GCM/NoPadding";
        private const int TagBits = 128;
        private const int EncryptMode = 1;
        private const int DecryptMode = 2;
        // KeyProperties.PURPOSE_ENCRYPT | PURPOSE_DECRYPT
        private const int Purposes = 3;

        /// <exception cref="ArgumentException">열쇠나 값이 비어 있는 경우.</exception>
        public void Save(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("열쇠가 필요합니다.", nameof(key));
            if (string.IsNullOrEmpty(value)) throw new ArgumentException("값이 필요합니다.", nameof(value));

            using (AndroidJavaObject secret = SecretKey(true))
            using (AndroidJavaObject cipher = NewCipher())
            {
                cipher.Call("init", EncryptMode, secret);
                sbyte[] iv = cipher.Call<sbyte[]>("getIV");
                sbyte[] sealedBytes = cipher.Call<sbyte[]>("doFinal", ToSigned(Encoding.UTF8.GetBytes(value)));
                Write(key, Convert.ToBase64String(ToUnsigned(iv)) + ":" + Convert.ToBase64String(ToUnsigned(sealedBytes)));
            }
        }

        public string Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string stored = Read(key);
            if (string.IsNullOrEmpty(stored)) return null;
            try
            {
                int split = stored.IndexOf(':');
                if (split <= 0) throw new FormatException();
                sbyte[] iv = ToSigned(Convert.FromBase64String(stored.Substring(0, split)));
                sbyte[] sealedBytes = ToSigned(Convert.FromBase64String(stored.Substring(split + 1)));
                using (AndroidJavaObject secret = SecretKey(false))
                {
                    if (secret == null) throw new InvalidOperationException();
                    using (AndroidJavaObject cipher = NewCipher())
                    using (var spec = new AndroidJavaObject("javax.crypto.spec.GCMParameterSpec", TagBits, iv))
                    {
                        cipher.Call("init", DecryptMode, secret, spec);
                        return Encoding.UTF8.GetString(ToUnsigned(cipher.Call<sbyte[]>("doFinal", sealedBytes)));
                    }
                }
            }
            catch (Exception)
            {
                // 읽지 못하는 값은 없는 것과 같다. 남겨 두면 켤 때마다 같은 실패를 되풀이한다.
                Delete(key);
                return null;
            }
        }

        public void Delete(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            using (AndroidJavaObject preferences = Preferences())
            using (AndroidJavaObject editor = preferences.Call<AndroidJavaObject>("edit"))
            using (AndroidJavaObject removed = editor.Call<AndroidJavaObject>("remove", key))
                removed.Call<bool>("commit");
        }

        private static string Read(string key)
        {
            using (AndroidJavaObject preferences = Preferences())
                return preferences.Call<string>("getString", key, "");
        }

        private static void Write(string key, string value)
        {
            using (AndroidJavaObject preferences = Preferences())
            using (AndroidJavaObject editor = preferences.Call<AndroidJavaObject>("edit"))
            using (AndroidJavaObject put = editor.Call<AndroidJavaObject>("putString", key, value))
            {
                if (!put.Call<bool>("commit")) throw new InvalidOperationException("기기에 값을 쓰지 못했습니다.");
            }
        }

        private static AndroidJavaObject Preferences()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                // 0 = Context.MODE_PRIVATE
                return activity.Call<AndroidJavaObject>("getSharedPreferences", PreferencesName, 0);
        }

        private static AndroidJavaObject NewCipher()
        {
            using (var cipher = new AndroidJavaClass("javax.crypto.Cipher"))
                return cipher.CallStatic<AndroidJavaObject>("getInstance", Transformation);
        }

        /// <summary>Keystore의 키를 꺼낸다.</summary>
        /// <param name="create">없으면 만든다. false이고 없으면 null.</param>
        private static AndroidJavaObject SecretKey(bool create)
        {
            using (var keyStoreClass = new AndroidJavaClass("java.security.KeyStore"))
            using (AndroidJavaObject keyStore = keyStoreClass.CallStatic<AndroidJavaObject>("getInstance", Provider))
            {
                LoadKeyStore(keyStore);
                // Android Keystore는 비밀번호를 보지 않는다. null 대신 빈 배열을 넘겨 호출할 메서드가 분명하게 한다.
                if (keyStore.Call<bool>("containsAlias", KeyAlias))
                    return keyStore.Call<AndroidJavaObject>("getKey", KeyAlias, new char[0]);
            }

            return create ? GenerateKey() : null;
        }

        /// <summary><c>KeyStore.load(null)</c>. 인자가 null이라 메서드를 서명으로 직접 고른다.</summary>
        private static void LoadKeyStore(AndroidJavaObject keyStore)
        {
            IntPtr method = AndroidJNIHelper.GetMethodID(keyStore.GetRawClass(), "load", "(Ljava/security/KeyStore$LoadStoreParameter;)V");
            AndroidJNI.CallVoidMethod(keyStore.GetRawObject(), method, new jvalue[1]);
            if (AndroidJNI.ExceptionOccurred() == IntPtr.Zero) return;
            AndroidJNI.ExceptionClear();
            throw new InvalidOperationException("기기의 키 보관소를 열지 못했습니다.");
        }

        private static AndroidJavaObject GenerateKey()
        {
            using (var builder = new AndroidJavaObject("android.security.keystore.KeyGenParameterSpec$Builder", KeyAlias, Purposes))
            using (AndroidJavaObject withModes = builder.Call<AndroidJavaObject>("setBlockModes", new object[] { new[] { "GCM" } }))
            using (AndroidJavaObject withPaddings = withModes.Call<AndroidJavaObject>("setEncryptionPaddings", new object[] { new[] { "NoPadding" } }))
            using (AndroidJavaObject withSize = withPaddings.Call<AndroidJavaObject>("setKeySize", 256))
            using (AndroidJavaObject spec = withSize.Call<AndroidJavaObject>("build"))
            using (var generatorClass = new AndroidJavaClass("javax.crypto.KeyGenerator"))
            using (AndroidJavaObject generator = generatorClass.CallStatic<AndroidJavaObject>("getInstance", "AES", Provider))
            {
                generator.Call("init", spec);
                return generator.Call<AndroidJavaObject>("generateKey");
            }
        }

        private static sbyte[] ToSigned(byte[] bytes)
        {
            var signed = new sbyte[bytes.Length];
            Buffer.BlockCopy(bytes, 0, signed, 0, bytes.Length);
            return signed;
        }

        private static byte[] ToUnsigned(sbyte[] bytes)
        {
            var unsigned = new byte[bytes.Length];
            Buffer.BlockCopy(bytes, 0, unsigned, 0, bytes.Length);
            return unsigned;
        }
    }
}
