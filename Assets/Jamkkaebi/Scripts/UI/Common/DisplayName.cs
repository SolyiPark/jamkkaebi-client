using System.Globalization;
using System.Text;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 다른 사용자가 지은 이름(닉네임, 도깨비 이름)을 화면에 그릴 수 있는 글자로 다듬는다.
    /// 서버 응답을 화면 데이터로 바꾸는 자리에서 부른다.
    /// </summary>
    /// <remarks>
    /// 이름은 UI Text에 그대로 들어간다. 줄바꿈 같은 제어 문자는 줄을 늘려 옆 글자와 겹치고,
    /// 꺾쇠(&lt;, &gt;)는 리치 텍스트 태그로 해석돼 굵기·크기·색을 바꾼다.
    /// 서버(NameCharacters)도 같은 글자를 거절하지만, 그 전에 저장된 이름이나 다른 경로로 들어온 값이 있을 수 있어 여기서도 막는다.
    /// </remarks>
    public static class DisplayName
    {
        /// <summary>다듬고 나니 남는 글자가 없을 때 대신 보이는 글자.</summary>
        public const string Fallback = "?";

        /// <summary>이름에 쓸 수 없는 글자(제어 문자, 줄·문단 구분자, 꺾쇠)가 있는지. 입력 검사에 쓴다.</summary>
        public static bool HasDisallowed(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
                if (IsAngleBracket(c) || IsBreakOrControl(c)) return true;
            return false;
        }

        /// <summary>제어 문자는 공백으로 바꾸고 꺾쇠는 지운 뒤 앞뒤 공백을 자른다.</summary>
        /// <returns>다듬은 이름. 입력이 null이면 null, 남는 글자가 없으면 <see cref="Fallback"/>.</returns>
        public static string Clean(string value)
        {
            if (value == null) return null;

            // 쓸 수 없는 글자가 없어도 공백 자르기와 빈 이름 대체는 똑같이 한다.
            var kept = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (IsBreakOrControl(c)) kept.Append(' ');
                else if (!IsAngleBracket(c)) kept.Append(c);
            }
            string cleaned = kept.ToString().Trim();
            return cleaned.Length == 0 ? Fallback : cleaned;
        }

        private static bool IsAngleBracket(char c) => c == '<' || c == '>';

        private static bool IsBreakOrControl(char c)
        {
            if (char.IsControl(c)) return true;
            UnicodeCategory category = char.GetUnicodeCategory(c);
            return category == UnicodeCategory.LineSeparator || category == UnicodeCategory.ParagraphSeparator;
        }
    }
}
