using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>로그인에서 돌아온 주소(<c>jamkkaebi://auth</c>)를 인계 코드와 오류로 가르는 규칙을 검사합니다.</summary>
    public sealed class AuthDeepLinkTests
    {
        [Test]
        public void Code_IsRead()
        {
            Assert.That(AuthDeepLink.TryParse("jamkkaebi://auth?code=abc-DEF_123", out AuthDeepLink link), Is.True);

            Assert.That(link.IsError, Is.False);
            Assert.That(link.Code, Is.EqualTo("abc-DEF_123"));
            Assert.That(link.Error, Is.Null);
        }

        [TestCase("jamkkaebi://auth?error=login_failed", "login_failed")]
        [TestCase("jamkkaebi://auth?error=invalid_login_session", AuthDeepLink.InvalidSessionError)]
        public void Error_IsRead(string url, string error)
        {
            Assert.That(AuthDeepLink.TryParse(url, out AuthDeepLink link), Is.True);

            Assert.That(link.IsError, Is.True);
            Assert.That(link.Error, Is.EqualTo(error));
            Assert.That(link.Code, Is.Null);
        }

        [Test]
        public void ErrorWinsOverCode()
        {
            Assert.That(AuthDeepLink.TryParse("jamkkaebi://auth?code=abc&error=login_failed", out AuthDeepLink link), Is.True);

            Assert.That(link.IsError, Is.True);
            Assert.That(link.Code, Is.Null);
        }

        [TestCase("JAMKKAEBI://AUTH?code=abc")]
        [TestCase("jamkkaebi://auth/?code=abc")]
        [TestCase("  jamkkaebi://auth?code=abc  ")]
        [TestCase("jamkkaebi://auth?state=x&code=abc")]
        [TestCase("jamkkaebi://auth?code=abc&code=second")]
        [TestCase("jamkkaebi://auth?code=abc#fragment")]
        public void Code_IsReadFromVariants(string url)
        {
            Assert.That(AuthDeepLink.TryParse(url, out AuthDeepLink link), Is.True);

            Assert.That(link.Code, Is.EqualTo("abc"));
        }

        [Test]
        public void EscapedValue_IsDecoded()
        {
            Assert.That(AuthDeepLink.TryParse("jamkkaebi://auth?code=a%2Db", out AuthDeepLink link), Is.True);

            Assert.That(link.Code, Is.EqualTo("a-b"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("not a url")]
        [TestCase("https://auth?code=abc")]
        [TestCase("jamkkaebi://other?code=abc")]
        [TestCase("jamkkaebi://auth/extra?code=abc")]
        [TestCase("jamkkaebi://user@auth?code=abc")]
        [TestCase("jamkkaebi://auth:8080?code=abc")]
        [TestCase("otherapp://auth?code=abc")]
        public void OtherAddresses_AreIgnored(string url)
        {
            Assert.That(AuthDeepLink.TryParse(url, out AuthDeepLink link), Is.False);
            Assert.That(link, Is.Null);
        }

        [TestCase("jamkkaebi://auth")]
        [TestCase("jamkkaebi://auth?")]
        [TestCase("jamkkaebi://auth?code=")]
        [TestCase("jamkkaebi://auth?other=1")]
        public void OursWithoutCodeOrError_IsAnError(string url)
        {
            Assert.That(AuthDeepLink.TryParse(url, out AuthDeepLink link), Is.True);

            Assert.That(link.IsError, Is.True);
            Assert.That(link.Error, Is.EqualTo(AuthDeepLink.MalformedError));
        }
    }
}
