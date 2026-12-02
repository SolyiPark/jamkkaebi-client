using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>계정 창이 그리는 값(닉네임, 친구 코드, 복사·로그아웃을 보일지)을 만드는 규칙을 검사합니다.</summary>
    public sealed class AccountPanelDataTests
    {
        [Test]
        public void SignedIn_ShowsTheFriendCodeAndSignOut()
        {
            AccountPanelData data = AccountPanelData.Create("달토끼", new AccountIdentity("AAAA1111", "달토끼"), true);

            Assert.That(data.Nickname, Is.EqualTo("달토끼"));
            Assert.That(data.FriendCode, Is.EqualTo("AAAA1111"));
            Assert.That(data.CanCopy, Is.True);
            Assert.That(data.CanSignOut, Is.True);
            Assert.That(data.BestStreakDays, Is.Null, "연속 기록을 모르면 최고 기록 줄을 감춘다");
            Assert.That(data.BestStreak, Is.Empty);
        }

        [Test]
        public void KnownStreak_ShowsTheBestRecord()
        {
            var account = new AccountIdentity("AAAA1111", "달토끼", null, new SuccessStreak(0, 7, false));

            AccountPanelData data = AccountPanelData.Create("달토끼", account, true);

            Assert.That(data.BestStreakDays, Is.EqualTo(7), "지금은 끊겼어도 최고 기록은 보인다");
            Assert.That(data.BestStreak, Is.EqualTo("7일"));
        }

        [Test]
        public void MockMode_HidesCopyAndSignOut()
        {
            AccountPanelData data = AccountPanelData.Create("닉네임", null, false);

            Assert.That(data.Nickname, Is.EqualTo("닉네임"));
            Assert.That(data.FriendCode, Is.EqualTo(AccountPanelData.NoFriendCode));
            Assert.That(data.CanCopy, Is.False);
            Assert.That(data.CanSignOut, Is.False);
            Assert.That(data.BestStreakDays, Is.Null);
        }

        /// <summary>토큰에서 계정을 읽지 못했어도 로그인해 있으면 로그아웃은 보이고, 모르는 친구 코드는 복사하지 못하는지 검사합니다.</summary>
        [Test]
        public void SignedInWithoutAKnownAccount_ShowsSignOutOnly()
        {
            AccountPanelData data = AccountPanelData.Create(null, null, true);

            Assert.That(data.Nickname, Is.Empty);
            Assert.That(data.FriendCode, Is.EqualTo(AccountPanelData.NoFriendCode));
            Assert.That(data.CanCopy, Is.False);
            Assert.That(data.CanSignOut, Is.True);
        }
    }
}
