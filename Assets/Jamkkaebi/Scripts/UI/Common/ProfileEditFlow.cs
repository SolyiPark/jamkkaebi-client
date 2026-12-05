using System;
using System.Collections;
using Newtonsoft.Json.Linq;

namespace Jamkkaebi.Scripts.UI.Common
{
    /// <summary>
    /// 로그인한 뒤 내 닉네임과 프로필 도깨비를 바꾸는 흐름. 요청을 보내고 진행·실패 사유를 들고 있다. 화면은 <see cref="Changed"/>를 듣고 그린다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>바뀐 값의 주인은 서버 세션의 지금 계정이다(<see cref="ServerSession.ChangeProfile"/>). 여기에 닉네임이나 그림을 따로 두지 않는다.</item>
    /// <item>요청은 한 번만 보낸다. 실패하면 스스로 다시 보내지 않고 사유를 남긴다. 다시 보낼지는 사용자가 정한다.</item>
    /// <item>한 번에 하나만 보낸다. 앞 요청이 진행 중이면 새 요청은 무시한다.</item>
    /// <item>지금 값과 같으면 바꿀 것이 없어 보내지 않고 끝낸다.</item>
    /// <item>서버가 없는 모의 모드에는 세션의 계정이 없어 아무것도 바꾸지 않는다.</item>
    /// </list>
    /// </remarks>
    public sealed class ProfileEditFlow
    {
        public const string NicknamePath = "/api/users/me/nickname";
        public const string AvatarPath = "/api/users/me/avatar";

        /// <summary>요청의 응답을 기다리는 중인지.</summary>
        public bool Busy { get; private set; }

        /// <summary>닉네임을 바꾸지 못한 사유. 없으면 <see cref="Common.NicknameFailure.None"/>.</summary>
        public NicknameFailure NicknameFailure { get; private set; }

        /// <summary>서버가 적은 닉네임 거절 사유. <see cref="Common.NicknameFailure.Rejected"/>일 때만 있다.</summary>
        public string NicknameFailureMessage { get; private set; }

        /// <summary>프로필 도깨비를 바꾸지 못한 사유. 없으면 <see cref="ProfileEditFailure.None"/>.</summary>
        public ProfileEditFailure AvatarFailure { get; private set; }

        /// <summary>서버가 적은 프로필 도깨비 거절 사유. <see cref="ProfileEditFailure.Rejected"/>일 때만 있다.</summary>
        public string AvatarFailureMessage { get; private set; }

        /// <summary>진행(<see cref="Busy"/>)이나 실패 사유가 바뀌었다.</summary>
        public event Action Changed;

        /// <summary>남은 실패 사유를 지운다. 화면을 새로 열 때 부른다. 진행 중인 요청은 그대로 둔다.</summary>
        public void ClearFailures()
        {
            NicknameFailure = NicknameFailure.None;
            NicknameFailureMessage = null;
            AvatarFailure = ProfileEditFailure.None;
            AvatarFailureMessage = null;
            Changed?.Invoke();
        }

        /// <summary>닉네임을 바꾼다. 규칙(<see cref="NicknameRule"/>)에 걸리면 보내지 않는다.</summary>
        /// <param name="nickname">입력한 닉네임. 앞뒤 공백은 뗀다.</param>
        /// <param name="saved">바꿨거나 지금 이름과 같아 바꿀 것이 없을 때 부른다. 실패하면 부르지 않는다.</param>
        public IEnumerator SubmitNickname(string nickname, Action saved = null)
        {
            if (Busy) yield break;
            NicknameFailure problem = NicknameRule.Check(nickname, out string normalized);
            if (problem != NicknameFailure.None)
            {
                SetNickname(problem, null);
                yield break;
            }

            AccountIdentity account = SignedInAccount();
            if (account == null)
            {
                SetNickname(NicknameFailure.Unreachable, null);
                yield break;
            }

            if (string.Equals(normalized, account.Nickname, StringComparison.Ordinal))
            {
                SetNickname(NicknameFailure.None, null);
                saved?.Invoke();
                yield break;
            }

            Busy = true;
            SetNickname(NicknameFailure.None, null);
            ServerApiResult result = null;
            bool applied = false;
            yield return ServerSession.ChangeProfile(NicknamePath, new JObject { ["nickname"] = normalized },
                (value, entered) => { result = value; applied = entered; });
            Busy = false;
            if (applied)
            {
                SetNickname(NicknameFailure.None, null);
                saved?.Invoke();
            }
            else if (Unreachable(result))
                SetNickname(NicknameFailure.Unreachable, null);
            else
                SetNickname(NicknameFailure.Rejected, result.FieldReason("nickname") ?? result.Message);
        }

        /// <summary>프로필 도깨비를 바꾼다.</summary>
        /// <param name="spiritId">프로필 그림으로 쓸 도깨비의 유물 번호. null이면 기본 그림으로 되돌린다.</param>
        /// <param name="saved">바꿨거나 지금 그림과 같아 바꿀 것이 없을 때 부른다. 실패하면 부르지 않는다.</param>
        /// <exception cref="ArgumentOutOfRangeException">spiritId가 1보다 작은 경우.</exception>
        public IEnumerator SubmitAvatar(int? spiritId, Action saved = null)
        {
            if (spiritId < 1) throw new ArgumentOutOfRangeException(nameof(spiritId), "유물 번호는 1 이상이어야 합니다.");
            if (Busy) yield break;
            AccountIdentity account = SignedInAccount();
            if (account == null)
            {
                SetAvatar(ProfileEditFailure.Unreachable, null);
                yield break;
            }

            if (account.SpiritId == spiritId)
            {
                SetAvatar(ProfileEditFailure.None, null);
                saved?.Invoke();
                yield break;
            }

            Busy = true;
            SetAvatar(ProfileEditFailure.None, null);
            ServerApiResult result = null;
            bool applied = false;
            // 기본 그림은 spiritId를 null로 보낸다(서버는 키가 없어도 같게 읽는다).
            var body = new JObject { ["spiritId"] = spiritId.HasValue ? new JValue(spiritId.Value) : JValue.CreateNull() };
            yield return ServerSession.ChangeProfile(AvatarPath, body, (value, entered) => { result = value; applied = entered; });
            Busy = false;
            if (applied)
            {
                SetAvatar(ProfileEditFailure.None, null);
                saved?.Invoke();
            }
            else if (Unreachable(result))
                SetAvatar(ProfileEditFailure.Unreachable, null);
            else
                SetAvatar(ProfileEditFailure.Rejected, result.FieldReason("spiritId") ?? result.Message);
        }

        /// <summary>서버에 로그인해 있고 계정을 아는 경우의 지금 계정. 아니면 null.</summary>
        private static AccountIdentity SignedInAccount()
        {
            JamkkaebiApiClient api = ServerSession.Api;
            return api != null && api.Authenticated ? ServerSession.Account : null;
        }

        /// <summary>
        /// 서버의 답을 받지 못했는지. 성공했는데 세션에 넣지 못한 응답(기다리는 사이 로그인이 풀렸거나 계정이 바뀜)도 여기로 본다.
        /// 그 이름이나 그림이 지금 계정의 것이 됐다고 말할 수 없기 때문이다.
        /// </summary>
        private static bool Unreachable(ServerApiResult result) =>
            result == null || result.Success || result.Code == "NETWORK_ERROR" || result.Code == UnreadableResponseCode || result.Status >= 500;

        // 답은 왔지만 읽지 못했다(200이어도). 서버에는 반영됐을 수 있어 거절로 보지 않는다.
        private const string UnreadableResponseCode = "INVALID_RESPONSE";

        private void SetNickname(NicknameFailure failure, string message)
        {
            NicknameFailure = failure;
            NicknameFailureMessage = string.IsNullOrWhiteSpace(message) ? null : message;
            Changed?.Invoke();
        }

        private void SetAvatar(ProfileEditFailure failure, string message)
        {
            AvatarFailure = failure;
            AvatarFailureMessage = string.IsNullOrWhiteSpace(message) ? null : message;
            Changed?.Invoke();
        }
    }
}
