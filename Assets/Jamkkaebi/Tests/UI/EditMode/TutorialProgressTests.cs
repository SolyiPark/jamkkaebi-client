using System;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Tutorial;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>튜토리얼 단계를 작업대 상태와 기록에서 정하는지 확인한다.</summary>
    public sealed class TutorialProgressTests
    {
        private MemoryPreferenceStore _store;
        private TutorialRecord _record;

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryPreferenceStore();
            _record = new TutorialRecord(_store, "account-a");
        }

        [Test]
        public void FreshAccountStartsWithGreeting()
        {
            Assert.That(TutorialProgress.Decide(_record, 0, 0, 0), Is.EqualTo(TutorialStep.Greeting));
        }

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(2, 3)]
        public void AccountThatAlreadyPlayedIsNotGuided(int slots, int spirits)
        {
            Assert.That(TutorialProgress.Decide(_record, slots, spirits, 0), Is.EqualTo(TutorialStep.Done),
                "처음 만났을 때 이미 유물이나 도깨비가 있으면 안내하지 않는다");
        }

        [Test]
        public void BeganAccountKeepsGoingAfterItGetsARelic()
        {
            _record.Mark(TutorialMilestone.Began);
            _record.Mark(TutorialMilestone.GreetingSeen);

            Assert.That(TutorialProgress.Decide(_record, 0, 0, 0), Is.EqualTo(TutorialStep.OpenBox));
            Assert.That(TutorialProgress.Decide(_record, 1, 0, 0), Is.EqualTo(TutorialStep.Purify), "유물을 얻으면 정화로 넘어간다");
            Assert.That(TutorialProgress.Decide(_record, 3, 0, 0), Is.EqualTo(TutorialStep.Purify), "상자를 더 열어도 정화를 이끈다");
        }

        [Test]
        public void GreetingComesFirstEvenIfARelicArrivedMeanwhile()
        {
            _record.Mark(TutorialMilestone.Began);

            Assert.That(TutorialProgress.Decide(_record, 1, 0, 0), Is.EqualTo(TutorialStep.Greeting));
        }

        [Test]
        public void AwakenedSpiritLeadsToPlacingThenTalking()
        {
            _record.Mark(TutorialMilestone.Began);
            _record.Mark(TutorialMilestone.GreetingSeen);

            Assert.That(TutorialProgress.Decide(_record, 0, 1, 0), Is.EqualTo(TutorialStep.PlaceSpirit));
            Assert.That(TutorialProgress.Decide(_record, 0, 1, 1), Is.EqualTo(TutorialStep.TalkToSpirit));
            Assert.That(TutorialProgress.Decide(_record, 0, 1, 0), Is.EqualTo(TutorialStep.PlaceSpirit),
                "말을 걸기 전에 회수하면 다시 세우게 한다");
        }

        [Test]
        public void TalkingLeadsToCollectionIntroEvenAfterRecall()
        {
            _record.Mark(TutorialMilestone.Began);
            _record.Mark(TutorialMilestone.GreetingSeen);
            _record.Mark(TutorialMilestone.TalkedToSpirit);

            Assert.That(TutorialProgress.Decide(_record, 0, 1, 0), Is.EqualTo(TutorialStep.CollectionIntro),
                "말을 걸어 본 뒤에는 회수해도 배치로 돌아가지 않는다");

            _record.Mark(TutorialMilestone.CollectionIntroSeen);
            Assert.That(TutorialProgress.Decide(_record, 0, 1, 1), Is.EqualTo(TutorialStep.Done));
        }

        [Test]
        public void FinishedRecordEndsTheTutorial()
        {
            _record.Mark(TutorialMilestone.Finished);

            Assert.That(TutorialProgress.Decide(_record, 0, 0, 0), Is.EqualTo(TutorialStep.Done), "끝낸 계정은 빈 상태여도 다시 안내하지 않는다");
        }

        [Test]
        public void RecordsAreKeptPerAccount()
        {
            _record.Mark(TutorialMilestone.Began);
            _record.Mark(TutorialMilestone.Finished);
            var other = new TutorialRecord(_store, "account-b");

            Assert.That(other.Has(TutorialMilestone.Finished), Is.False);
            Assert.That(TutorialProgress.Decide(other, 0, 0, 0), Is.EqualTo(TutorialStep.Greeting), "다른 계정은 처음부터 안내한다");
        }

        [Test]
        public void MarkSavesOnlyOnce()
        {
            _record.Mark(TutorialMilestone.GreetingSeen);
            _record.Mark(TutorialMilestone.GreetingSeen);

            Assert.That(_record.Has(TutorialMilestone.GreetingSeen), Is.True);
            Assert.That(_store.SaveCount, Is.EqualTo(1));
            Assert.That(_record.KeyOf(TutorialMilestone.GreetingSeen), Is.EqualTo("Jamkkaebi.Tutorial.account-a.GreetingSeen"));
        }

        [Test]
        public void RejectsInvalidInput()
        {
            Assert.Throws<ArgumentNullException>(() => TutorialProgress.Decide(null, 0, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => TutorialProgress.Decide(_record, -1, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => TutorialProgress.Decide(_record, 0, -1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => TutorialProgress.Decide(_record, 0, 0, -1));
            Assert.Throws<ArgumentNullException>(() => new TutorialRecord(null, "a"));
            Assert.Throws<ArgumentException>(() => new TutorialRecord(_store, " "));
        }
    }
}
