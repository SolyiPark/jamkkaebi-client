using System;
using Jamkkaebi.Scripts.Gameplay.Purification;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>정산 보상 그릇이 음수를 받지 않는지 검사합니다.</summary>
    public sealed class SettlementRewardTests
    {
        [Test]
        public void NegativeValues_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SettlementReward(-1, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SettlementReward(0, true, -1));
            var reward = new SettlementReward(0, false);
            Assert.AreEqual(0, reward.Jeongseong);
            Assert.IsNull(reward.PerfectStreak);
        }
    }
}
