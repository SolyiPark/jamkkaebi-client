using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Minigame;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 미니게임 진동: 진동 종류마다의 박자·세기 표, 판의 일마다 고르는 진동, 몰린 진동 거르기를 확인한다.
    /// 실제 기기의 떨림(Android Vibrator·iOS 햅틱)은 여기서 알 수 없다.
    /// </summary>
    public sealed class MinigameHapticsTests
    {
        private static IEnumerable<HapticPattern> AllPatterns => Enum.GetValues(typeof(HapticPattern)).Cast<HapticPattern>();

        [Test]
        public void Waveforms_AreWellFormedAndDistinct()
        {
            var shapes = new HashSet<string>();
            foreach (HapticPattern pattern in AllPatterns)
            {
                long[] timings = HapticWaveform.Timings(pattern);
                int[] amplitudes = HapticWaveform.Amplitudes(pattern);
                Assert.That(amplitudes.Length, Is.EqualTo(timings.Length), pattern + ": 박자와 세기의 길이가 같다");
                Assert.That(timings.Length % 2, Is.EqualTo(0), pattern + ": 쉼과 떨림이 짝을 이룬다");
                Assert.That(timings[0], Is.EqualTo(0), pattern + ": 바로 떤다");
                for (int i = 0; i < timings.Length; i++)
                {
                    Assert.That(timings[i], Is.GreaterThanOrEqualTo(0));
                    if (i % 2 == 0) Assert.That(amplitudes[i], Is.EqualTo(0), pattern + ": 쉼은 세기가 0이다");
                    else Assert.That(amplitudes[i], Is.InRange(1, 255), pattern + ": 떨림의 세기는 1~255다");
                }
                Assert.That(HapticWaveform.DurationSeconds(pattern), Is.InRange(0.01f, 0.6f), pattern + ": 게임을 방해하지 않게 짧다");
                Assert.That(shapes.Add(string.Join(",", timings) + "/" + string.Join(",", amplitudes)), Is.True,
                    pattern + ": 다른 종류와 느낌이 다르다");
            }
            Assert.That(HapticWaveform.DurationSeconds(HapticPattern.Light),
                Is.LessThan(HapticWaveform.DurationSeconds(HapticPattern.Failure)), "실패가 가장 길게 떤다");
        }

        [Test]
        public void TileBreaks_PickAPatternByContent()
        {
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Empty)), Is.EqualTo(HapticPattern.Light));
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Target)), Is.EqualTo(HapticPattern.Light));
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Bonus)), Is.EqualTo(HapticPattern.Light));
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Threat)), Is.EqualTo(HapticPattern.Warning));
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Helper)), Is.EqualTo(HapticPattern.Success));
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Threat, isFullBreak: false)), Is.EqualTo(HapticPattern.Light),
                "강화만 벗겨지면 내용물이 보이지 않으므로 가볍게만 떤다");
            Assert.That(MinigameHaptics.ForBreak(Break(TileContent.Threat, isEndReveal: true)), Is.Null,
                "판이 끝난 뒤 정답을 보여 주는 타일은 떨지 않는다");
        }

        [Test]
        public void SessionEnd_VibratesOnlyOnFailure()
        {
            Assert.That(MinigameHaptics.ForSessionEnd(SessionState.Failed), Is.EqualTo(HapticPattern.Failure));
            Assert.That(MinigameHaptics.ForSessionEnd(SessionState.Succeeded), Is.Null);
            Assert.That(MinigameHaptics.ForSessionEnd(SessionState.InProgress), Is.Null);
        }

        [Test]
        public void Throttle_KeepsLightTicksFromCuttingOtherPatterns()
        {
            var throttle = new HapticThrottle();

            Assert.That(throttle.TryPass(HapticPattern.Light, 0f), Is.True);
            Assert.That(throttle.TryPass(HapticPattern.Light, 0.05f), Is.False, "연쇄로 0.05초마다 깨지는 톡은 솎는다");
            Assert.That(throttle.TryPass(HapticPattern.Light, 0.08f), Is.True);

            Assert.That(throttle.TryPass(HapticPattern.Success, 1f), Is.True);
            float successEnd = 1f + HapticWaveform.DurationSeconds(HapticPattern.Success);
            Assert.That(throttle.TryPass(HapticPattern.Light, successEnd - 0.01f), Is.False, "도움 타일 진동을 톡이 끊지 않는다");
            Assert.That(throttle.TryPass(HapticPattern.Warning, 1.05f), Is.True, "중요한 진동은 언제나 떤다");
            Assert.That(throttle.TryPass(HapticPattern.Failure, 1.06f), Is.True, "실패는 위협 진동을 끊고 떤다");

            throttle.Reset();
            Assert.That(throttle.TryPass(HapticPattern.Light, 1.07f), Is.True, "새 판에서는 기록을 지운다");
        }

        private static TileBreakInfo Break(TileContent content, bool isFullBreak = true, bool isEndReveal = false) =>
            new TileBreakInfo(null, null, Color.white, isFullBreak, ToolMode.SafeDestroy, content, isEndReveal);
    }
}
