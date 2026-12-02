using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 서버 토큰에서 계정을 읽고, 계정마다 따로 두는 기기 파일의 이름에 쓸 열쇠를 만든다.
    /// </summary>
    /// <remarks>
    /// 서버는 토큰의 subject에 친구 코드를 담는다(access·refresh 모두). 여기서는 payload를 열어 보기만 하고 서명은 검증하지 않는다.
    /// 그래서 이 값은 "이 기기에서 어느 계정의 파일을 쓸지"를 가르는 데만 쓰고, 권한을 판단하는 데 쓰지 않는다.
    /// 토큰과 친구 코드는 기록하지 않는다.
    /// </remarks>
    public static class ServerAccount
    {
        /// <summary>파일 이름에 쓰는 열쇠의 글자 수(16진수).</summary>
        public const int FileKeyLength = 16;

        /// <summary>토큰(JWT)의 subject를 읽는다.</summary>
        /// <param name="token">access 또는 refresh 토큰.</param>
        /// <returns>subject. 토큰이 없거나 JWT 모양이 아니거나 subject가 비어 있으면 null.</returns>
        public static string SubjectOf(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            string[] parts = token.Split('.');
            if (parts.Length != 3) return null;
            try
            {
                JObject claims = JObject.Parse(Encoding.UTF8.GetString(FromBase64Url(parts[1])));
                JToken subject = claims["sub"];
                if (subject == null || subject.Type != JTokenType.String) return null;
                string value = (string)subject;
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
            catch (Exception error) when (error is FormatException || error is JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// 계정별 파일 이름에 쓸 열쇠. subject의 SHA-256을 16진수로 적은 앞 <see cref="FileKeyLength"/>글자다.
        /// 친구 코드가 파일 이름에 그대로 드러나지 않게 해시로 둔다.
        /// </summary>
        /// <returns>소문자 16진수 열쇠. subject가 비어 있으면 null.</returns>
        public static string FileKey(string subject)
        {
            if (string.IsNullOrWhiteSpace(subject)) return null;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(subject));
                var text = new StringBuilder(FileKeyLength);
                for (int i = 0; text.Length < FileKeyLength; i++) text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }

        private static byte[] FromBase64Url(string text)
        {
            string padded = text.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
                case 1: throw new FormatException("base64url 길이가 올바르지 않습니다.");
            }
            return Convert.FromBase64String(padded);
        }
    }
}
