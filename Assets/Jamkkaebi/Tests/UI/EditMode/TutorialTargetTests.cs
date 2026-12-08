using Jamkkaebi.Scripts.UI.Tutorial;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>튜토리얼이 화면 안에서 누를 수 있는 곳만 가리키는지(<see cref="TutorialTarget.OnScreen(Rect?)"/>) 확인한다.</summary>
    public sealed class TutorialTargetTests
    {
        private static readonly Vector2 Screen = new Vector2(1080, 1920);

        [Test]
        public void UnknownStaysUnknown()
        {
            Assert.That(TutorialTarget.OnScreen(null, Screen), Is.Null);
        }

        [Test]
        public void InsideTheScreenIsKept()
        {
            var rect = new Rect(100, 200, 160, 160);
            Assert.That(TutorialTarget.OnScreen(rect, Screen), Is.EqualTo(rect));
        }

        [Test]
        public void PartlyOutsideButCenteredOnScreenIsKept()
        {
            // 가운데(1070, 980)가 화면 안이면 일부가 밖으로 나가도 누를 수 있다.
            var rect = new Rect(1000, 900, 140, 160);
            Assert.That(TutorialTarget.OnScreen(rect, Screen), Is.EqualTo(rect));
        }

        [TestCase(1200, 500)]
        [TestCase(-300, 500)]
        [TestCase(400, 2100)]
        [TestCase(400, -300)]
        public void CenteredOffScreenIsDropped(float x, float y)
        {
            var rect = new Rect(x, y, 160, 160);
            Assert.That(TutorialTarget.OnScreen(rect, Screen), Is.Null, "가운데가 화면 밖이면 가리키지 않는다");
        }
    }
}
