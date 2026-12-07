using Jamkkaebi.Scripts.Gameplay.Minigame.Core;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Minigame;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 미니게임 효과음: 판의 일마다 고르는 소리를 확인한다. 실제로 들리는지는 에디터 Play와 기기에서 확인한다.
    /// </summary>
    public sealed class MinigameSoundsTests
    {
        [Test]
        public void TileBreaks_PickASoundByContent()
        {
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Empty)), Is.EqualTo(SoundEffect.DigTile));
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Target)), Is.EqualTo(SoundEffect.DigFound));
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Bonus)), Is.EqualTo(SoundEffect.DigBonus));
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Threat)), Is.EqualTo(SoundEffect.None),
                "위협 타일은 손상 소리(DigDamage)만 내고 깨질 때는 소리가 없다");
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Helper)), Is.EqualTo(SoundEffect.DigTile),
                "도움 타일의 소리는 연쇄 시작에서 따로 낸다");
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Threat, isFullBreak: false)), Is.EqualTo(SoundEffect.DigTile),
                "강화만 벗겨지면 내용물이 보이지 않으므로 보통 깨짐 소리다");
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Target, isEndReveal: true)), Is.EqualTo(SoundEffect.DigTile),
                "판이 끝난 뒤 정답을 보여 주는 타일은 내용물과 상관없이 보통 깨짐 소리다");
            Assert.That(MinigameSounds.ForBreak(Break(TileContent.Threat, isEndReveal: true)), Is.EqualTo(SoundEffect.DigTile));
        }

        [Test]
        public void ResultPopup_OpensWithClearOrFailInsteadOfThePopupSound()
        {
            Assert.That(ResultPopup.SoundFor(true), Is.EqualTo(SoundEffect.MinigameClear));
            Assert.That(ResultPopup.SoundFor(false), Is.EqualTo(SoundEffect.MinigameFail));
        }

        private static TileBreakInfo Break(TileContent content, bool isFullBreak = true, bool isEndReveal = false) =>
            new TileBreakInfo(null, null, Color.white, isFullBreak, ToolMode.SafeDestroy, content, isEndReveal);
    }
}
