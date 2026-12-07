using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>소프트 키보드가 가리는 만큼 창을 올리는 거리 계산을 검사합니다.</summary>
    public sealed class KeyboardInsetTests
    {
        private const float Screen = 2400;
        private const float Margin = Screen * KeyboardInset.MarginRatio; // 48

        [Test]
        public void NoKeyboard_DoesNotLift()
        {
            Assert.That(KeyboardInset.Lift(0, 100, 600, Screen), Is.Zero);
            Assert.That(KeyboardInset.Lift(-10, 100, 600, Screen), Is.Zero);
        }

        [Test]
        public void KeyboardBelowTheWindow_DoesNotLift()
        {
            // 키보드 위 끝 900 + 틈 48 = 948. 창 아래 끝이 1000이면 가리지 않는다.
            Assert.That(KeyboardInset.Lift(900, 1000, 1400, Screen), Is.Zero);
        }

        [Test]
        public void CoveredWindow_LiftsJustAboveTheKeyboard()
        {
            // 창 아래 끝 800을 키보드 위 끝 1000 + 틈 48까지 올린다.
            Assert.That(KeyboardInset.Lift(1000, 800, 1300, Screen), Is.EqualTo(1000 + Margin - 800).Within(.001f));
        }

        [Test]
        public void TallWindow_StopsBeforeTheFieldLeavesTheScreen()
        {
            // 창을 다 보이려면 1200을 올려야 하지만, 입력 칸 위 끝(2000)은 2400 - 48까지만 올라갈 수 있다.
            float lift = KeyboardInset.Lift(1100, -52, 2000, Screen);
            Assert.That(lift, Is.EqualTo(Screen - Margin - 2000).Within(.001f));
        }

        [Test]
        public void FieldAlreadyAtTheTop_DoesNotLift()
        {
            Assert.That(KeyboardInset.Lift(1000, 100, Screen, Screen), Is.Zero, "더 올릴 자리가 없으면 그대로 둔다");
        }

        [Test]
        public void ToScreen_ScalesByTheRenderResolution()
        {
            // 기기 창 2400px, Unity 화면 1800px(해상도 배율 0.75)이면 키보드 1000px은 750px이다.
            Assert.That(KeyboardInset.ToScreen(1000, 2400, 1800), Is.EqualTo(750).Within(.001f));
            Assert.That(KeyboardInset.ToScreen(1000, 2400, 2400), Is.EqualTo(1000).Within(.001f));
        }

        [Test]
        public void ToScreen_IgnoresMissingValuesAndClampsToTheWindow()
        {
            Assert.That(KeyboardInset.ToScreen(0, 2400, 2400), Is.Zero);
            Assert.That(KeyboardInset.ToScreen(1000, 0, 2400), Is.Zero);
            Assert.That(KeyboardInset.ToScreen(3000, 2400, 2400), Is.EqualTo(2400).Within(.001f));
        }

        [Test]
        public void VisibleFrame_CountsOnlyAKeyboardSizedGap()
        {
            Assert.That(KeyboardInset.FromVisibleFrame(2400, 2400), Is.Zero, "가린 것이 없다");
            Assert.That(KeyboardInset.FromVisibleFrame(2400, 2280), Is.Zero, "내비게이션 바 정도는 키보드가 아니다");
            Assert.That(KeyboardInset.FromVisibleFrame(2400, 1400), Is.EqualTo(1000));
            Assert.That(KeyboardInset.FromVisibleFrame(0, 0), Is.Zero);
        }

        [Test]
        public void Approach_MovesTowardTheTargetAndSnaps()
        {
            float next = KeyboardInset.Approach(0, 300, 1f / 60);
            Assert.That(next, Is.GreaterThan(0).And.LessThan(300));
            Assert.That(KeyboardInset.Approach(299.8f, 300, 1f / 60), Is.EqualTo(300), "거의 닿으면 붙인다");
            Assert.That(KeyboardInset.Approach(120, 0, 10), Is.Zero);
            Assert.That(KeyboardInset.Approach(50, 50, 0), Is.EqualTo(50));
        }

        [Test]
        public void TextureDisplay_MapsTexturePixelsToTheShownScreenRect()
        {
            // 1440×3200 화면에 1080×2160 텍스처를 프로필 바(위 240px)·탭 줄(아래 400px)을 비운 자리에 보인다.
            var shown = Rect.MinMaxRect(0, 400, 1440, 2960);
            Assert.That(TextureDisplay.ToScreenY(0, 2160, shown), Is.EqualTo(400));
            Assert.That(TextureDisplay.ToScreenY(2160, 2160, shown), Is.EqualTo(2960));
            Assert.That(TextureDisplay.ToScreenY(1080, 2160, shown), Is.EqualTo(1680));
            // 거리 역변환: 화면 2560px은 텍스처 2160px이다.
            Assert.That(TextureDisplay.ToTextureDistance(2560, 2160, shown), Is.EqualTo(2160));
            Assert.That(TextureDisplay.ToTextureDistance(128, 2160, shown), Is.EqualTo(108));
        }
    }
}
