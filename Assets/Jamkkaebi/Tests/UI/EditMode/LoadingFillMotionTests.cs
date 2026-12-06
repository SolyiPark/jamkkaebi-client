using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 공용 로딩 화면 도깨비의 물높이를 확인한다: 차오르기 → 머물기 → 검정으로 되돌리기의 반복과,
    /// 로딩이 끝났을 때 남은 만큼 채우기, 채우기를 그만두고 반복으로 돌아가기.
    /// </summary>
    public sealed class LoadingFillMotionTests
    {
        // 차오르기 1초, 머물기 0.5초, 되돌리기 0.25초, 끝내기 0.5초, 물결 1초에 0.5파장
        private static LoadingFillMotion Create() => new LoadingFillMotion(1f, 0.5f, 0.25f, 0.5f, 0.5f);

        // 0.01초 프레임으로 seconds만큼 흘린다. 실수를 더해 가며 세면 프레임 수가 하나씩 어긋날 수 있어 정수로 센다
        private static void Run(LoadingFillMotion motion, float seconds)
        {
            const float step = 0.01f;
            int frames = (int)System.Math.Round(seconds / step);
            for (int i = 0; i < frames; i++) motion.Advance(step);
        }

        [Test]
        public void StartsEmptyAndBlack()
        {
            LoadingFillMotion motion = Create();
            Assert.That(motion.Progress, Is.EqualTo(0f));
            Assert.That(motion.FillVisibility, Is.EqualTo(1f));
            Assert.That(motion.IsFull, Is.False);
            Assert.That(motion.CycleSeconds, Is.EqualTo(1.75f).Within(1e-5f));
        }

        [Test]
        public void FillsUpOnlyUpwardUntilFull()
        {
            LoadingFillMotion motion = Create();
            float previous = motion.Progress;
            for (int i = 0; i < 99; i++)
            {
                motion.Advance(0.01f);
                Assert.That(motion.Progress, Is.GreaterThanOrEqualTo(previous), $"{i + 1}번째 프레임에 물이 내려갔다");
                previous = motion.Progress;
            }
            Assert.That(motion.Progress, Is.LessThan(1f), "차오르는 시간이 다 지나기 전에는 가득 차지 않는다");

            motion.Advance(0.02f);
            Assert.That(motion.IsFull, Is.True);
        }

        [Test]
        public void HoldsFullThenFadesBackToBlackAndRepeats()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 1.25f);   // 머무는 중
            Assert.That(motion.IsFull, Is.True);

            Run(motion, 0.375f);   // 되돌리기의 절반쯤(1.625초)
            Assert.That(motion.Progress, Is.EqualTo(1f));
            Assert.That(motion.FillVisibility, Is.EqualTo(0.5f).Within(0.05f));

            Run(motion, 0.2f);   // 한 바퀴를 넘겨 다시 차오르는 중(1.825초 = 다음 바퀴 0.075초)
            Assert.That(motion.FillVisibility, Is.EqualTo(1f));
            Assert.That(motion.Progress, Is.GreaterThan(0f).And.LessThan(0.1f));
        }

        [Test]
        public void FinishFillsTheRestWithinFinishSeconds()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 0.3f);
            float before = motion.Progress;
            motion.BeginFinish();
            Assert.That(motion.IsFinishing, Is.True);

            // 남은 만큼만 채우므로 끝내기 시간(0.5초)보다 빨리 찬다
            Run(motion, 0.5f * (1f - before) + 0.02f);
            Assert.That(motion.IsFull, Is.True);

            // 가득 찬 뒤로는 반복으로 돌아가지 않고 머문다
            Run(motion, 2f);
            Assert.That(motion.IsFull, Is.True);
        }

        [Test]
        public void FinishWhileFadingToBlackBringsTheWhiteBack()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 1.6f);
            Assert.That(motion.FillVisibility, Is.LessThan(1f), "되돌리는 중이어야 한다");

            motion.BeginFinish();
            Run(motion, 0.26f);
            Assert.That(motion.IsFull, Is.True);
        }

        [Test]
        public void CancelFinishContinuesFromTheCurrentLevel()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 0.3f);
            motion.BeginFinish();
            Run(motion, 0.1f);
            float level = motion.Progress;

            motion.CancelFinish();
            Assert.That(motion.IsFinishing, Is.False);
            motion.Advance(0.01f);
            Assert.That(motion.Progress, Is.GreaterThanOrEqualTo(level - 1e-4f), "물이 갑자기 빠지면 안 된다");
            Assert.That(motion.Progress, Is.LessThan(level + 0.05f), "한 프레임에 크게 뛰면 안 된다");
        }

        [Test]
        public void RestartEmptiesButKeepsTheWaveMoving()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 0.5f);
            float phase = motion.WavePhase;
            Assert.That(phase, Is.EqualTo(0.25f).Within(0.01f));

            motion.Restart();
            Assert.That(motion.Progress, Is.EqualTo(0f));
            Assert.That(motion.WavePhase, Is.EqualTo(phase), "물결이 튀지 않게 위치는 이어 간다");
        }

        [Test]
        public void WavePhaseWrapsWithinOneWavelength()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 2.5f);   // 1.25파장
            Assert.That(motion.WavePhase, Is.EqualTo(0.25f).Within(0.01f));
        }

        [Test]
        public void IgnoresNonPositiveTime()
        {
            LoadingFillMotion motion = Create();
            Run(motion, 0.3f);
            float level = motion.Progress;
            motion.Advance(0f);
            motion.Advance(-1f);
            Assert.That(motion.Progress, Is.EqualTo(level));
        }

        [Test]
        public void EaseKeepsTheEndsAndOnlyRises()
        {
            Assert.That(LoadingFillMotion.Ease(0f), Is.EqualTo(0f));
            Assert.That(LoadingFillMotion.Ease(1f), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(LoadingFillMotion.Ease(-1f), Is.EqualTo(0f));
            Assert.That(LoadingFillMotion.Ease(2f), Is.EqualTo(1f).Within(1e-6f));
            float previous = 0f;
            for (int i = 1; i <= 100; i++)
            {
                float value = LoadingFillMotion.Ease(i / 100f);
                Assert.That(value, Is.GreaterThan(previous));
                previous = value;
            }
        }
    }
}
