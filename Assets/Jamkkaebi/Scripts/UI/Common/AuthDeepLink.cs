using System;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 소셜 로그인을 마친 브라우저가 앱으로 돌아올 때의 주소(<c>jamkkaebi://auth?code=…</c> 또는 <c>?error=…</c>)를 읽은 결과.
    /// 인계 코드는 한 번만 쓰는 값이라 기록하지 않는다.
    /// </summary>
    public sealed class AuthDeepLink
    {
        public const string Scheme = "jamkkaebi";
        public const string Host = "auth";

        /// <summary>서버가 로그인 세션을 찾지 못했거나 10분을 넘겼을 때 보내는 오류 값.</summary>
        public const string InvalidSessionError = "invalid_login_session";

        /// <summary>우리 주소인데 인계 코드도 오류 값도 없을 때 <see cref="Error"/>에 넣는 값. 서버가 보내는 값이 아니다.</summary>
        public const string MalformedError = "malformed_link";

        /// <summary>토큰으로 바꿀 일회용 인계 코드. 오류로 돌아왔으면 null.</summary>
        public string Code { get; }

        /// <summary>서버가 알린 실패 사유(<c>login_failed</c>, <c>invalid_login_session</c> 등). 인계 코드를 받았으면 null.</summary>
        public string Error { get; }

        public bool IsError => Error != null;

        private AuthDeepLink(string code, string error)
        {
            Code = code;
            Error = error;
        }

        /// <summary>주소가 로그인에서 돌아온 것이면 읽는다. 다른 스킴·호스트·경로의 주소는 우리 것이 아니므로 무시한다.</summary>
        /// <param name="url">앱을 깨운 주소. null이어도 된다.</param>
        /// <param name="link">읽은 결과. 오류 값이 있으면 인계 코드가 함께 있어도 오류로 본다.</param>
        /// <returns>로그인에서 돌아온 주소였으면 true.</returns>
        public static bool TryParse(string url, out AuthDeepLink link)
        {
            link = null;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri)) return false;
            if (!string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort) return false;
            string path = uri.AbsolutePath;
            if (!string.IsNullOrEmpty(path) && path != "/") return false;

            string code = null, error = null;
            foreach (string pair in uri.Query.TrimStart('?').Split('&'))
            {
                int split = pair.IndexOf('=');
                if (split <= 0) continue;
                string key = pair.Substring(0, split);
                string value = Decode(pair.Substring(split + 1));
                if (string.IsNullOrEmpty(value)) continue;
                // 같은 이름이 두 번 오면 처음 것만 본다.
                if (key == "code") code = code ?? value;
                else if (key == "error") error = error ?? value;
            }

            if (error != null) link = new AuthDeepLink(null, error);
            else if (code != null) link = new AuthDeepLink(code, null);
            else link = new AuthDeepLink(null, MalformedError);
            return true;
        }

        private static string Decode(string value)
        {
            try { return Uri.UnescapeDataString(value); }
            catch (UriFormatException) { return null; }
        }
    }
}
