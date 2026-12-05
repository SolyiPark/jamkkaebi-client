using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>프로필 바의 정성 숫자 표기를 확인한다. 네 자리까지는 그대로, 넘으면 k로 줄이며 내림한다.</summary>
    public sealed class ProfileBarFormatTests
    {
        [TestCase(-5, "0")]
        [TestCase(0, "0")]
        [TestCase(50, "50")]
        [TestCase(1234, "1,234")]
        [TestCase(9999, "9,999")]
        [TestCase(10000, "10k")]
        [TestCase(10099, "10k")]
        [TestCase(12345, "12.3k")]
        [TestCase(12399, "12.3k")]
        [TestCase(99999, "99.9k")]
        [TestCase(100000, "100k")]
        [TestCase(999999, "999k")]
        [TestCase(1234567, "1,234k")]
        public void FormatJeongseong(int amount, string expected)
        {
            Assert.That(ProfileBar.FormatJeongseong(amount), Is.EqualTo(expected));
        }
    }
}
