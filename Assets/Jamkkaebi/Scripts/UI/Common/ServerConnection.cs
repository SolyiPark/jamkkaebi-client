using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 서버 주소·토큰을 찾아 공용 API 클라이언트를 만든다. 주소가 없으면 null이고, 부르는 쪽은 모의 모드로 동작한다.
    /// </summary>
    /// <remarks>
    /// 여기서 받는 토큰은 검증용이다(프로세스 환경 변수). 실제 로그인의 토큰은 이 클라이언트가 교환 응답에서 받고,
    /// 기기에 남긴 refresh 토큰은 <see cref="ServerSession.Resume"/>이 넣는다.
    /// 에디터에서는 환경 변수가 없으면 로컬 검증 서버 스크립트(Tools/serve-workbench-contract.sh)가 만든
    /// <see cref="DevSessionPath"/>를 읽는다. 이 파일은 UserSettings 아래에 있어 커밋되지 않고 스크립트가 끝나면 지운다.
    /// 토큰은 메모리에만 두고 기록하지 않는다.
    /// </remarks>
    public static class ServerConnection
    {
        public const string UrlVariable = "JAMKKAEBI_SERVER_URL";
        public const string AccessTokenVariable = "JAMKKAEBI_ACCESS_TOKEN";
        public const string RefreshTokenVariable = "JAMKKAEBI_REFRESH_TOKEN";

        /// <summary>
        /// 빌드할 때 넣은 서버 주소를 담는 Resources의 글 자산 이름. 빌드 단계(<c>ServerAddressBuildStep</c>)가 빌드 직전에 만들고
        /// 끝나면 지운다. 저장소에는 없다(씬과 자산에 운영 주소를 커밋하지 않는다).
        /// </summary>
        public const string BuiltInAddressResource = "JamkkaebiServerAddress";

        /// <summary>검증용. 빌드에 넣은 주소 대신 이것을 쓴다.</summary>
        internal static Func<string> BuiltInAddressOverride { get; set; }

        /// <summary>개발용 세션 파일의 경로를 따로 정하는 환경 변수. 비어 있으면 <see cref="DefaultDevSessionPath"/>를 쓴다.</summary>
        public const string DevSessionVariable = "JAMKKAEBI_WORKBENCH_CONTRACT";

        /// <summary>
        /// 로컬 검증 서버의 개발용 세션 파일(에디터 전용). 환경 변수 <see cref="DevSessionVariable"/>가 있으면 그 경로,
        /// 없으면 <see cref="DefaultDevSessionPath"/>다. 계약 테스트와 Play가 같은 파일을 본다.
        /// </summary>
        public static string DevSessionPath
        {
            get
            {
                string overridden = Environment.GetEnvironmentVariable(DevSessionVariable);
                return string.IsNullOrWhiteSpace(overridden) ? DefaultDevSessionPath : Path.GetFullPath(overridden.Trim());
            }
        }

        /// <summary>
        /// 검증 서버 스크립트가 세션 파일을 놓는 자리. Temp 아래에 두지 않는다: Unity가 시작할 때 Temp를 비워,
        /// 서버를 띄운 뒤에 배치 모드로 연 에디터는 파일을 찾지 못한다. UserSettings는 커밋되지 않고 Unity가 비우지 않는다.
        /// </summary>
        public static string DefaultDevSessionPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "UserSettings", "ServerContract", "workbench-session.json"));

        /// <summary>
        /// Inspector 주소, 없으면 환경 변수 주소, 그것도 없으면 빌드할 때 넣은 주소로 클라이언트를 만든다.
        /// 모두 없으면 에디터에서만 개발용 세션 파일을 본다.
        /// </summary>
        /// <param name="inspectorBaseUrl">Inspector에 넣은 주소. 비우면 환경 변수를 쓴다.</param>
        /// <returns>클라이언트. 서버 주소가 없거나 올바르지 않으면 null(모의 모드).</returns>
        public static JamkkaebiApiClient Create(string inspectorBaseUrl)
        {
            string baseUrl = string.IsNullOrWhiteSpace(inspectorBaseUrl)
                ? Environment.GetEnvironmentVariable(UrlVariable)
                : inspectorBaseUrl;
            if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = BuiltInAddress();
            string access = Environment.GetEnvironmentVariable(AccessTokenVariable);
            string refresh = Environment.GetEnvironmentVariable(RefreshTokenVariable);

#if UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(baseUrl) && TryReadDevSession(out string devUrl, out string devAccess, out string devRefresh))
            {
                baseUrl = devUrl;
                access = devAccess;
                refresh = devRefresh;
                Debug.Log("[Server] 로컬 검증 서버의 개발용 세션으로 연결합니다.");
            }
#endif

            if (string.IsNullOrWhiteSpace(baseUrl)) return null;

            try
            {
                return new JamkkaebiApiClient(baseUrl.Trim(), access, refresh);
            }
            catch (ArgumentException)
            {
                // 실행 중 실패가 아니라 설정 오류다. 주소를 바로잡을 때까지 모의 모드로 둔다.
                Debug.LogError("서버 기본 주소가 올바르지 않아 서버에 연결하지 않습니다.");
                return null;
            }
        }

        /// <summary>
        /// 빌드할 때 넣은 서버 주소. 없으면 null. 에디터에서는 읽지 않는다: 실패한 빌드가 남긴 파일 때문에
        /// 에디터의 Play가 말없이 운영 서버로 가지 않게 한다.
        /// </summary>
        internal static string BuiltInAddress()
        {
            if (BuiltInAddressOverride != null) return ParseBuiltInAddress(BuiltInAddressOverride());
#if UNITY_EDITOR
            return null;
#else
            var asset = Resources.Load<TextAsset>(BuiltInAddressResource);
            return asset ? ParseBuiltInAddress(asset.text) : null;
#endif
        }

        /// <summary>글 자산의 내용에서 주소를 읽는다. 앞뒤 공백과 BOM을 떼고, 비어 있으면 null.</summary>
        internal static string ParseBuiltInAddress(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string address = text.Trim().Trim('\uFEFF').Trim();
            return address.Length == 0 ? null : address;
        }

#if UNITY_EDITOR
        private static bool TryReadDevSession(out string baseUrl, out string access, out string refresh)
        {
            baseUrl = access = refresh = null;
            string path = DevSessionPath;
            if (!File.Exists(path)) return false;
            try
            {
                JObject session = JObject.Parse(File.ReadAllText(path));
                baseUrl = (string)session["baseUrl"];
                access = (string)session["playAccessToken"];
                refresh = (string)session["playRefreshToken"];
                return !string.IsNullOrWhiteSpace(baseUrl);
            }
            catch (Exception)
            {
                Debug.LogWarning("개발용 세션 파일을 읽지 못했습니다. 모의 모드로 둡니다.");
                return false;
            }
        }
#endif
    }
}
