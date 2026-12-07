using System;
using System.IO;
using Jamkkaebi.Scripts.UI.Common;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Jamkkaebi.Editor.Build
{
    /// <summary>
    /// 빌드가 바라볼 서버 주소를 빌드할 때 넣는다. 빌드하는 쪽의 환경 변수 <c>JAMKKAEBI_SERVER_URL</c>을,
    /// 없으면 이 PC에 저장해 둔 주소(<c>Jamkkaebi/Build/Server Address…</c>)를 Resources의 글 자산으로 써 넣고,
    /// 빌드가 끝나면 지운다. 씬과 저장소에는 주소를 두지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>환경 변수가 저장한 주소보다 먼저다. 터미널에서 켠 Unity는 지금처럼 환경 변수를 쓴다.</item>
    /// <item>저장한 주소는 EditorPrefs에 있어 PC마다 따로이고 git에 올라가지 않는다. Hub에서 켠 Unity도 이 값을 쓴다.</item>
    /// <item>둘 다 없으면 아무것도 넣지 않는다. 그 빌드는 서버 주소가 없는 모의 모드다(실행할 때 환경 변수를 주면 그 주소를 쓴다).</item>
    /// <item>주소가 올바르지 않으면 빌드를 멈춘다. 틀린 주소가 든 빌드를 만들지 않는다.</item>
    /// <item>
    /// 빌드가 실패하면 뒤처리가 돌지 않아 글 자산이 남을 수 있다. 다음 빌드가 시작할 때 다시 쓰거나 지우고,
    /// 에디터의 Play는 이 자산을 읽지 않으며, git도 이 폴더를 무시한다.
    /// </item>
    /// <item>운영 주소가 로그에 남지 않게 값은 기록하지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class ServerAddressBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>글 자산을 두는 폴더. 빌드할 때만 생긴다.</summary>
        public const string ResourcesFolder = "Assets/Jamkkaebi/Resources";

        /// <summary>글 자산의 경로.</summary>
        public static string AssetPath => ResourcesFolder + "/" + ServerConnection.BuiltInAddressResource + ".txt";

        /// <summary>이 PC에 저장한 서버 주소의 EditorPrefs 키.</summary>
        public const string SavedAddressKey = "Jamkkaebi.Build.ServerAddress";

        /// <summary>저장한 주소가 올바르지 않을 때의 사유. 주소 값은 넣지 않는다.</summary>
        public const string SavedAddressError =
            "저장된 서버 주소가 올바르지 않습니다. Jamkkaebi/Build/Server Address… 에서 고치거나 지우세요.";

        /// <summary>빌드에 넣을 주소를 어디서 가져왔는지.</summary>
        public enum AddressSource
        {
            None,
            Environment,
            Saved,
        }

        /// <summary>이 PC에 저장한 서버 주소. 없으면 빈 문자열.</summary>
        public static string SavedAddress
        {
            get => EditorPrefs.GetString(SavedAddressKey, string.Empty);
            set
            {
                if (string.IsNullOrWhiteSpace(value)) EditorPrefs.DeleteKey(SavedAddressKey);
                else EditorPrefs.SetString(SavedAddressKey, value.Trim());
            }
        }

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string value = Pick(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable), SavedAddress, out AddressSource source);
            string address = Normalize(value, out string error);
            if (error != null) throw new BuildFailedException(source == AddressSource.Saved ? SavedAddressError : error);
            Remove();
            if (address == null)
            {
                Debug.Log("[Build] " + ServerConnection.UrlVariable + "도 저장된 서버 주소도 없어 서버 주소를 넣지 않습니다. 이 빌드는 모의 모드입니다.");
                return;
            }

            Directory.CreateDirectory(ResourcesFolder);
            File.WriteAllText(AssetPath, address);
            AssetDatabase.Refresh();
            Debug.Log(source == AddressSource.Environment
                ? "[Build] 환경 변수의 서버 주소를 빌드에 넣었습니다."
                : "[Build] 이 PC에 저장된 서버 주소를 빌드에 넣었습니다.");
        }

        /// <summary>환경 변수와 저장한 주소 중 빌드에 쓸 값을 고른다. 비어 있지 않은 환경 변수가 먼저다.</summary>
        /// <param name="environmentValue">환경 변수의 값.</param>
        /// <param name="savedValue">이 PC에 저장한 주소.</param>
        /// <param name="source">고른 값이 어디서 왔는지. 둘 다 비어 있으면 <see cref="AddressSource.None"/>.</param>
        /// <returns>고른 값(다듬기 전). 둘 다 비어 있으면 null.</returns>
        public static string Pick(string environmentValue, string savedValue, out AddressSource source)
        {
            if (!string.IsNullOrWhiteSpace(environmentValue))
            {
                source = AddressSource.Environment;
                return environmentValue;
            }

            if (!string.IsNullOrWhiteSpace(savedValue))
            {
                source = AddressSource.Saved;
                return savedValue;
            }

            source = AddressSource.None;
            return null;
        }

        public void OnPostprocessBuild(BuildReport report) => Remove();

        /// <summary>환경 변수의 값을 빌드에 넣을 주소로 다듬는다.</summary>
        /// <param name="value">환경 변수의 값.</param>
        /// <param name="error">주소가 올바르지 않으면 그 사유. 올바르거나 비어 있으면 null.</param>
        /// <returns>넣을 주소(끝의 <c>/</c>는 뗀다). 값이 비어 있거나 올바르지 않으면 null.</returns>
        public static string Normalize(string value, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(value)) return null;
            try
            {
                // 실행 중에 클라이언트가 받는 것과 같은 규칙으로 본다.
                return new JamkkaebiApiClient(value.Trim()).BaseUrl;
            }
            catch (ArgumentException)
            {
                error = ServerConnection.UrlVariable + "의 서버 주소가 올바르지 않습니다. http(s)로 시작하고 계정·질의·조각이 없어야 합니다.";
                return null;
            }
        }

        /// <summary>글 자산과, 그것만 들어 있던 폴더를 지운다.</summary>
        public static void Remove()
        {
            bool removed = false;
            if (File.Exists(AssetPath))
            {
                if (!AssetDatabase.DeleteAsset(AssetPath))
                {
                    File.Delete(AssetPath);
                    File.Delete(AssetPath + ".meta");
                }
                removed = true;
            }

            if (Directory.Exists(ResourcesFolder) && Directory.GetFileSystemEntries(ResourcesFolder).Length == 0)
            {
                if (!AssetDatabase.DeleteAsset(ResourcesFolder))
                {
                    Directory.Delete(ResourcesFolder);
                    File.Delete(ResourcesFolder + ".meta");
                }
                removed = true;
            }

            if (removed) AssetDatabase.Refresh();
        }
    }
}
