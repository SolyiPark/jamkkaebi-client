using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>하단 탭 줄의 아이콘 자리(시안 Workbench.psd의 x 160·413·667·920)를 검사합니다.</summary>
    public sealed class TabHostLayoutTests
    {
        /// <summary>탭 4개가 시안의 아이콘 가운데에 놓이는지 검사합니다.</summary>
        [Test]
        public void TabCenter_FourTabs_MatchDesign()
        {
            float[] expected = { 160, 413.33f, 666.67f, 920 };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i] / 1080, TabHost.TabCenter(i, 4), 0.001f, $"탭 {i}");
        }

        /// <summary>탭 칸이 이웃 칸과 겹치지 않고 바 안에 들어가는지 검사합니다.</summary>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void TabSlots_DoNotOverlap(int count)
        {
            float width = TabHost.TabSlotWidth(count);
            for (int i = 0; i < count - 1; i++)
                Assert.LessOrEqual(TabHost.TabCenter(i, count) + width / 2, TabHost.TabCenter(i + 1, count) - width / 2 + 1e-5f);
            Assert.GreaterOrEqual(TabHost.TabCenter(0, count) - width / 2, -1e-5f);
            Assert.LessOrEqual(TabHost.TabCenter(count - 1, count) + width / 2, 1 + 1e-5f);
        }

        /// <summary>탭이 하나면 가운데에 바 전체 너비로 놓이는지 검사합니다.</summary>
        [Test]
        public void SingleTab_FillsBar()
        {
            Assert.AreEqual(0.5f, TabHost.TabCenter(0, 1));
            Assert.AreEqual(1, TabHost.TabSlotWidth(1));
        }
    }
}
