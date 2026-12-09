using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Minigame;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI
{
    public sealed class MinigameHelpIntroTests
    {
        [Test]
        public void ShowsOnlyUntilTheHelpIsSeen()
        {
            var store = new MemoryPreferenceStore();
            Assert.IsTrue(MinigameHelpIntro.ShouldShow(store), "처음 들어온 사용자에게는 띄운다");

            MinigameHelpIntro.MarkSeen(store);
            Assert.IsFalse(MinigameHelpIntro.ShouldShow(store), "한 번 본 뒤로는 띄우지 않는다");
            Assert.AreEqual(1, store.SaveCount, "본 것을 기기에 바로 쓴다");

            MinigameHelpIntro.MarkSeen(store);
            Assert.AreEqual(1, store.SaveCount, "이미 남겼으면 다시 쓰지 않는다");
        }

        [Test]
        public void EmptyMockAccountKeepsItsOwnRecordApartFromTheDevice()
        {
            // 빈 새 계정(개발용 모의 모드)은 기기에 본 기록이 있어도 처음처럼 띄우고, 본 것은 메모리에만 남긴다.
            IPreferenceStore empty = MinigameHelpIntro.StoreFor(true);
            Assert.That(empty, Is.InstanceOf<MemoryPreferenceStore>());
            Assert.That(MinigameHelpIntro.StoreFor(true), Is.SameAs(empty), "같은 Play 동안은 같은 기록");
            Assert.That(MinigameHelpIntro.StoreFor(false), Is.InstanceOf<PlayerPrefsStore>());
        }

        [Test]
        public void RejectsAMissingStore()
        {
            Assert.Throws<System.ArgumentNullException>(() => MinigameHelpIntro.ShouldShow(null));
            Assert.Throws<System.ArgumentNullException>(() => MinigameHelpIntro.MarkSeen(null));
        }
    }
}
