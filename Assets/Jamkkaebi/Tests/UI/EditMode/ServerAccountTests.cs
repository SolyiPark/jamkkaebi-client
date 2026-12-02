using System;
using System.Linq;
using System.Text;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 서버 토큰에서 계정을 읽어 도깨비 대화 기억 파일을 계정마다 따로 두는지 검사합니다.
    /// 토큰은 테스트가 지어낸 것이고 서명은 아무 글자입니다(클라이언트는 서명을 검증하지 않습니다).
    /// </summary>
    public sealed class ServerAccountTests
    {
        private const string BaseUrl = "https://example.invalid";

        /// <summary>토큰 payload의 sub를 읽는지 검사합니다. 길이를 달리해 base64url의 채움 글자 셋 모두를 지납니다.</summary>
        [TestCase("A")]
        [TestCase("AB")]
        [TestCase("ABC")]
        [TestCase("K7Q2M9XD")]
        [TestCase("한글도-읽는다_?>")]
        public void SubjectOf_ReadsSub(string subject)
        {
            Assert.AreEqual(subject, ServerAccount.SubjectOf(Token(subject)));
        }

        /// <summary>토큰이 없거나 JWT 모양이 아니면 예외 없이 null인지 검사합니다.</summary>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("토큰아님")]
        [TestCase("a.b")]
        [TestCase("a.b.c.d")]
        [TestCase("a.!!!!.c")]
        [TestCase("a.abcde.c")]
        public void SubjectOf_ReturnsNullForMalformedToken(string token)
        {
            Assert.IsNull(ServerAccount.SubjectOf(token));
        }

        /// <summary>payload가 JSON 객체가 아니거나 sub가 없거나 글자가 아니거나 비어 있으면 null인지 검사합니다.</summary>
        [TestCase("JSON 아님")]
        [TestCase("[1,2]")]
        [TestCase("{\"exp\":1}")]
        [TestCase("{\"sub\":12}")]
        [TestCase("{\"sub\":null}")]
        [TestCase("{\"sub\":\"  \"}")]
        public void SubjectOf_ReturnsNullWithoutUsableSub(string payload)
        {
            Assert.IsNull(ServerAccount.SubjectOf(TokenWithPayload(payload)));
        }

        /// <summary>열쇠가 SHA-256의 앞 16글자(소문자 16진수)인지 알려진 값으로 검사합니다.</summary>
        [Test]
        public void FileKey_IsPrefixOfSha256()
        {
            Assert.AreEqual("ba7816bf8f01cfea", ServerAccount.FileKey("abc"));
            Assert.AreEqual(ServerAccount.FileKeyLength, ServerAccount.FileKey("abc").Length);
        }

        /// <summary>열쇠가 계정마다 다르고, 같은 계정이면 같고, 친구 코드를 그대로 담지 않는지 검사합니다.</summary>
        [Test]
        public void FileKey_SeparatesAccountsWithoutExposingCode()
        {
            string first = ServerAccount.FileKey("K7Q2M9XD"), second = ServerAccount.FileKey("K7Q2M9XE");

            Assert.AreNotEqual(first, second);
            Assert.AreEqual(first, ServerAccount.FileKey("K7Q2M9XD"));
            StringAssert.DoesNotContain("K7Q2M9XD", first);
            Assert.IsTrue(first.All(letter => "0123456789abcdef".IndexOf(letter) >= 0), first);
        }

        /// <summary>계정이 비어 있으면 열쇠도 없는지 검사합니다.</summary>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void FileKey_IsNullWithoutSubject(string subject)
        {
            Assert.IsNull(ServerAccount.FileKey(subject));
        }

        /// <summary>access 토큰이 없으면 refresh 토큰에서 계정을 읽고, 둘 다 없으면 null인지 검사합니다.</summary>
        [Test]
        public void AccountSubject_FallsBackToRefreshToken()
        {
            Assert.AreEqual("AAAA1111", new JamkkaebiApiClient(BaseUrl, Token("AAAA1111"), Token("BBBB2222")).AccountSubject);
            Assert.AreEqual("BBBB2222", new JamkkaebiApiClient(BaseUrl, null, Token("BBBB2222")).AccountSubject);
            Assert.AreEqual("BBBB2222", new JamkkaebiApiClient(BaseUrl, "깨진토큰", Token("BBBB2222")).AccountSubject);
            Assert.IsNull(new JamkkaebiApiClient(BaseUrl).AccountSubject);
        }

        /// <summary>모의 모드는 기존 파일 이름을 그대로 쓰는지 검사합니다.</summary>
        [Test]
        public void MemoryFileName_MockModeKeepsSharedFile()
        {
            Assert.AreEqual("npc_memory.json", SharedRecords.DialogueMemoryFileNameFor(null));
        }

        /// <summary>서버 모드는 계정마다 다른 파일을 쓰고, 모의 모드의 파일과도 다른지 검사합니다.</summary>
        [Test]
        public void MemoryFileName_ServerModeSeparatesAccounts()
        {
            string first = SharedRecords.DialogueMemoryFileNameFor(new JamkkaebiApiClient(BaseUrl, Token("AAAA1111")));
            string second = SharedRecords.DialogueMemoryFileNameFor(new JamkkaebiApiClient(BaseUrl, Token("BBBB2222")));

            Assert.AreEqual("npc_memory_" + ServerAccount.FileKey("AAAA1111") + ".json", first);
            Assert.AreNotEqual(first, second);
            Assert.AreNotEqual(SharedRecords.DialogueMemoryFileName, first);
            StringAssert.DoesNotContain("AAAA1111", first);
        }

        /// <summary>토큰이 새로 발급돼 글자가 달라져도 같은 계정이면 같은 파일인지 검사합니다.</summary>
        [Test]
        public void MemoryFileName_SameAccountKeepsFileAcrossTokens()
        {
            string issued = SharedRecords.DialogueMemoryFileNameFor(
                new JamkkaebiApiClient(BaseUrl, TokenWithPayload("{\"sub\":\"AAAA1111\",\"iat\":1}")));
            string reissued = SharedRecords.DialogueMemoryFileNameFor(
                new JamkkaebiApiClient(BaseUrl, TokenWithPayload("{\"iat\":2,\"sub\":\"AAAA1111\"}")));
            string refreshOnly = SharedRecords.DialogueMemoryFileNameFor(
                new JamkkaebiApiClient(BaseUrl, null, Token("AAAA1111")));

            Assert.AreEqual(issued, reissued);
            Assert.AreEqual(issued, refreshOnly);
        }

        /// <summary>서버 모드인데 계정을 알 수 없으면 파일 이름이 없어, 누구 것인지 모르는 기억을 파일에 남기지 않는지 검사합니다.</summary>
        [Test]
        public void MemoryFileName_ServerModeWithoutAccountHasNoFile()
        {
            Assert.IsNull(SharedRecords.DialogueMemoryFileNameFor(new JamkkaebiApiClient(BaseUrl)));
            Assert.IsNull(SharedRecords.DialogueMemoryFileNameFor(new JamkkaebiApiClient(BaseUrl, "깨진토큰", "이것도")));
        }

        private static string Token(string subject) =>
            TokenWithPayload("{\"sub\":\"" + subject + "\",\"type\":\"access\",\"exp\":4102444800}");

        private static string TokenWithPayload(string payload) =>
            Base64Url("{\"alg\":\"HS256\"}") + "." + Base64Url(payload) + ".signature";

        private static string Base64Url(string text) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
