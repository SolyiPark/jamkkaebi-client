using Jamkkaebi.Scripts.UI.Common;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>
    /// 로그인 화면의 안내 글. 화면 기획이 나오기 전의 초안이며, 문구는 여기 한곳에서 고친다.
    /// </summary>
    public static class LoginMessages
    {
        public const string Prompt = "로그인하고 시작해요.";
        public const string Starting = "로그인을 준비하는 중이에요…";
        public const string AwaitingReturn = "브라우저에서 로그인을 마치면 돌아와요.";
        public const string Exchanging = "로그인하는 중이에요…";
        public const string Entering = "불러오는 중…";
        public const string NoServer = "서버 주소가 없어 로그인할 수 없어요.";
        public const string Google = "Google로 로그인";
        public const string Kakao = "카카오로 로그인";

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
                case LoginFailure.Rejected:
                    return string.IsNullOrWhiteSpace(serverMessage) ? "로그인하지 못했어요.\n다시 로그인해 주세요." : serverMessage;
                default:
                    return Prompt;
            }
        }
    }
}
