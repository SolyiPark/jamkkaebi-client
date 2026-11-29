using System;
using System.Collections;
using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using NUnit.Framework;

namespace Jamkkaebi.Tests.EditMode
{
    /// <summary>생성기를 연결하기 전까지 쓰는 자리표시 대사 구현이 대사 요청 경계의 약속을 지키는지 확인한다.</summary>
    public class PlaceholderSpiritDialogueSourceTests
    {
        private float _now;
        private PlaceholderSpiritDialogueSource _source;

        [SetUp]
        public void SetUp()
        {
            _now = 0;
            _source = new PlaceholderSpiritDialogueSource(1f, () => _now);
        }

        /// <summary>시간을 조금씩 옮기며 코루틴을 끝까지 돌린다.</summary>
        private void Run(IEnumerator routine, float step = .5f)
        {
            while (routine.MoveNext()) _now += step;
        }

        [Test]
        public void EveryInputHasALine()
        {
            foreach (SpiritDialogueInput input in Enum.GetValues(typeof(SpiritDialogueInput)))
                Assert.That(PlaceholderSpiritDialogueSource.LineFor(input).IsSilent, Is.False, input.ToString());
        }

        [Test]
        public void LineArrivesOnceAfterTheDelay()
        {
            int calls = 0;
            SpiritDialogueLine received = null;
            IEnumerator routine = _source.Request(2, SpiritDialogueInput.AskStatus, line => { calls++; received = line; });

            Assert.That(routine.MoveNext(), Is.True, "기다리는 동안에는 끝나지 않는다");
            Assert.That(calls, Is.Zero);

            _now = 1f;
            Run(routine);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(received.Text, Is.EqualTo(PlaceholderSpiritDialogueSource.LineFor(SpiritDialogueInput.AskStatus).Text));
        }

        [Test]
        public void ZeroDelayAnswersOnTheFirstStep()
        {
            var source = new PlaceholderSpiritDialogueSource(0, () => _now);
            int calls = 0;
            IEnumerator routine = source.Request(2, SpiritDialogueInput.Tap, _ => calls++);

            Assert.That(routine.MoveNext(), Is.False);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void CancelledRequestNeverAnswers()
        {
            int calls = 0;
            IEnumerator routine = _source.Request(2, SpiritDialogueInput.Tap, _ => calls++);
            routine.MoveNext();

            _source.Cancel(2);
            _now = 5f;
            Run(routine);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void NewerRequestForTheSameSpiritReplacesTheOlderOne()
        {
            int first = 0, second = 0;
            IEnumerator older = _source.Request(2, SpiritDialogueInput.Tap, _ => first++);
            older.MoveNext();
            IEnumerator newer = _source.Request(2, SpiritDialogueInput.ListenStory, _ => second++);

            _now = 5f;
            Run(older);
            Run(newer);
            Assert.That(first, Is.Zero, "밀려난 요청은 대사를 돌려주지 않는다");
            Assert.That(second, Is.EqualTo(1));
        }

        [Test]
        public void CancelDoesNotTouchOtherSpirits()
        {
            int calls = 0;
            IEnumerator routine = _source.Request(8, SpiritDialogueInput.Tap, _ => calls++);
            routine.MoveNext();

            _source.Cancel(2);
            _now = 5f;
            Run(routine);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlaceholderSpiritDialogueSource(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _source.Request(0, SpiritDialogueInput.Tap, _ => { }));
            Assert.Throws<ArgumentNullException>(() => _source.Request(2, SpiritDialogueInput.Tap, null));
            Assert.Throws<ArgumentException>(() => PlaceholderSpiritDialogueSource.LineFor((SpiritDialogueInput)99));
            Assert.Throws<ArgumentException>(() => new SpiritDialogueLine("x", (SpiritDialogueAction)99));
            Assert.DoesNotThrow(() => _source.Cancel(77), "요청한 적 없는 정령의 취소는 아무 일도 하지 않는다");
        }

        [Test]
        public void LineWithoutTextIsSilent()
        {
            Assert.That(new SpiritDialogueLine(null, SpiritDialogueAction.Struggle).IsSilent, Is.True);
            Assert.That(new SpiritDialogueLine(null).Text, Is.EqualTo(""));
        }
    }
}
