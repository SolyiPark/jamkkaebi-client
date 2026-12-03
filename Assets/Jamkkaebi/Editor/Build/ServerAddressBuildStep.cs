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
    /// 빌드가 바라볼 서버 주소를 빌드할 때 넣는다. 빌드하는 쪽의 환경 변수 <c>JAMKKAEBI_SERVER_URL</c>을
    /// Resources의 글 자산으로 써 넣고, 빌드가 끝나면 지운다. 씬과 저장소에는 주소를 두지 않는다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>환경 변수가 없으면 아무것도 넣지 않는다. 그 빌드는 서버 주소가 없는 모의 모드다(실행할 때 환경 변수를 주면 그 주소를 쓴다).</item>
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

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string address = Normalize(Environment.GetEnvironmentVariable(ServerConnection.UrlVariable), out string error);
            if (error != null) throw new BuildFailedException(error);
            Remove();
            if (address == null)
            {
                Debug.Log("[Build] " + ServerConnection.UrlVariable + "이 없어 서버 주소를 넣지 않습니다. 이 빌드는 모의 모드입니다.");
                return;
            }

            Directory.CreateDirectory(ResourcesFolder);
            File.WriteAllText(AssetPath, address);
            AssetDatabase.Refresh();
            Debug.Log("[Build] 환경 변수의 서버 주소를 빌드에 넣었습니다.");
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
