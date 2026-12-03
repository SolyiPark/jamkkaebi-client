namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 닉네임을 서버에 보내기 전에 보는 규칙. 서버(NicknamePolicy)의 길이·글자 기준과 같게 둔다.
    /// </summary>
    /// <remarks>
    /// 금칙어는 서버만 안다. 여기를 통과해도 서버가 거절할 수 있다.
    /// 길이는 서버처럼 코드포인트로 센다(이모지는 UTF-16 두 칸이지만 한 글자다).
    /// </remarks>
    public static class NicknameRule
    {
        public const int MinLength = 2;
        public const int MaxLength = 10;

        /// <summary>앞뒤 공백을 떼고 규칙을 본다.</summary>
        /// <param name="value">입력한 글.</param>
        /// <param name="nickname">앞뒤 공백을 뗀 닉네임. 규칙에 걸려도 채운다.</param>
        /// <returns>걸린 규칙. 없으면 <see cref="NicknameFailure.None"/>.</returns>
        public static NicknameFailure Check(string value, out string nickname)
        {
            nickname = value == null ? "" : value.Trim();
            int length = CodePoints(nickname);
            if (length < MinLength) return NicknameFailure.TooShort;
            if (length > MaxLength) return NicknameFailure.TooLong;
            return DisplayName.HasDisallowed(nickname) ? NicknameFailure.DisallowedCharacter : NicknameFailure.None;
        }

        private static int CodePoints(string text)
        {
            int count = 0;
            foreach (char c in text)
                if (!char.IsLowSurrogate(c)) count++;
            return count;
        }
    }
}
