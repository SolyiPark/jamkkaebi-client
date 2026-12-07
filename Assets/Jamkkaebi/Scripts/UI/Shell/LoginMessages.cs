using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로그인 화면의 안내 글. 화면 기획이 나오기 전의 초안이며, 문구는 여기 한곳에서 고친다.
    /// </summary>
    public static class LoginMessages
    {
        /// <summary>평소에는 안내 글 없이 버튼만 보인다(2026-12-07). 진행·오류 안내만 글로 띄운다.</summary>
        public const string Prompt = "";
        public const string Starting = "로그인을 준비하는 중이에요…";
        public const string AwaitingReturn = "브라우저에서 로그인을 마치면 돌아와요.";
        public const string Exchanging = "로그인하는 중이에요…";
        public const string Entering = "불러오는 중…";
        public const string NoServer = "서버 주소가 없어 로그인할 수 없어요.";
        /// <summary>게임을 하던 중에 서버가 로그인을 더 받아 주지 않아 이 화면으로 돌아왔을 때의 안내.</summary>
        public const string SignedOutByServer = "로그인이 풀렸어요.\n다시 로그인해 주세요.";
        public const string Google = "구글 로그인";
        public const string Kakao = "카카오 로그인";

        public const string NicknameTitle = "이름 정하기";
        // 앞 두 줄은 문단을 나누지 않는 줄바꿈(\v)으로 잇고, 마지막 줄만 문단을 나눠(\n) 문단 간격만큼 떨어뜨린다(LoginScreen).
        public const string NicknamePrompt = "게임에서 쓸 이름을 정해 주세요.\v2~10자로 지을 수 있어요.\n이름은 언제든지 바꿀 수 있어요.";
        public const string NicknameSaving = "이름을 정하는 중이에요…";
        public const string NicknamePlaceholder = "이름";
        public const string NicknameConfirm = "시작하기";

        /// <summary>닉네임을 정하지 못한 사유에 맞는 안내 글. 고쳐서 다시 누르면 된다.</summary>
        /// <param name="failure">사유.</param>
        /// <param name="serverMessage">서버가 적은 사유. <see cref="NicknameFailure.Rejected"/>일 때만 쓴다.</param>
        public static string ForNickname(NicknameFailure failure, string serverMessage)
        {
            switch (failure)
            {
                case NicknameFailure.TooShort:
                    return "이름은 " + NicknameRule.MinLength + "자 이상이어야 해요.";
                case NicknameFailure.TooLong:
                    return "이름은 " + NicknameRule.MaxLength + "자를 넘을 수 없어요.";
                case NicknameFailure.DisallowedCharacter:
                    return "줄바꿈이나 꺾쇠(<, >)는 쓸 수 없어요.";
                case NicknameFailure.Unreachable:
                    return "서버에 연결하지 못했어요.\n잠시 뒤에 다시 시도해 주세요.";
                case NicknameFailure.Rejected:
                    return string.IsNullOrWhiteSpace(serverMessage) ? "이 이름은 쓸 수 없어요.\n다른 이름을 지어 주세요." : serverMessage;
                default:
                    return NicknamePrompt;
            }
        }

        /// <summary>실패 사유에 맞는 안내 글. 어느 것이든 버튼을 다시 누르면 처음부터 다시 로그인한다.</summary>
        /// <param name="failure">실패 사유.</param>
        /// <param name="serverMessage">서버가 준 안내 문장. <see cref="LoginFailure.Rejected"/>일 때만 쓴다.</param>
        public static string For(LoginFailure failure, string serverMessage)
        {
            switch (failure)
            {
                case LoginFailure.Unreachable:
                    return "서버에 연결하지 못했어요.\n잠시 뒤에 다시 시도해 주세요.";
                case LoginFailure.ProviderFailed:
                    return "로그인을 마치지 못했어요.\n다시 로그인해 주세요.";
                case LoginFailure.SessionExpired:
                    return "로그인 시간이 지났어요.\n다시 로그인해 주세요.";
                case LoginFailure.HandoffRejected:
                    return "로그인 확인 시간이 지났어요.\n다시 로그인해 주세요.";
                case LoginFailure.PendingLost:
                    return "로그인이 중간에 끊겼어요.\n다시 로그인해 주세요.";
                case LoginFailure.InvalidResponse:
                    return "서버 응답을 읽지 못했어요.\n잠시 뒤에 다시 시도해 주세요.";
                case LoginFailure.AccountMismatch:
                    return "로그인 정보가 맞지 않아요.\n다시 로그인해 주세요.";
                case LoginFailure.SessionLost:
                    return "로그인이 풀렸어요.\n다시 로그인해 주세요.";
                case LoginFailure.Rejected:
                    return string.IsNullOrWhiteSpace(serverMessage) ? "로그인하지 못했어요.\n다시 로그인해 주세요." : serverMessage;
                default:
                    return Prompt;
            }
        }
    }
}
