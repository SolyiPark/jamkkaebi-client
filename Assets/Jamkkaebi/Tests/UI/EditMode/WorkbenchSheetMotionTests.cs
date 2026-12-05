using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>작업대 홈 목록 패널을 꺾쇠로 펼치고 접는 움직임과, 말풍선이 떠다니는 거리를 검사합니다.</summary>
    public sealed class WorkbenchSheetMotionTests
    {
        private const float Frame = 1 / 60f;

        private WorkbenchSheetMotion _motion;

        [SetUp]
        public void SetUp()
        {
            _motion = new WorkbenchSheetMotion();
        }

        /// <summary>패널이 다 붙을 때까지(최대 10초) 시간을 보낸다.</summary>
        private void Settle()
        {
            for (int i = 0; i < 600 && _motion.Step(Frame); i++) { }
        }

        /// <summary>처음에는 접힌 채 멈춰 있는지 검사합니다.</summary>
        [Test]
        public void StartsCollapsed()
        {
            Assert.AreEqual(0, _motion.Progress);
            Assert.IsTrue(_motion.IsCollapsed);
            Assert.IsFalse(_motion.IsExpanded);
        }

        /// <summary>꺾쇠를 누른 뒤 시간이 지나면 목표에 닿아 멈추고, 멈춘 뒤에는 더 움직이지 않는지 검사합니다.</summary>
        [Test]
        public void Step_ConvergesAndStops()
        {
            _motion.Toggle();

            Assert.IsTrue(_motion.Step(Frame));
            Assert.Greater(_motion.Progress, 0);
            Settle();

            Assert.AreEqual(1, _motion.Progress);
            Assert.IsTrue(_motion.IsExpanded);
            Assert.IsFalse(_motion.Step(Frame), "멈춘 뒤에는 바뀌지 않는다");
        }

        /// <summary>끝에서 끝까지 붙는 데 FullDuration초가 걸리고, 처음 절반 시간에 거리의 대부분을 가는지(감속) 검사합니다.</summary>
        [Test]
        public void Step_FullTravelTakesFullDurationAndDecelerates()
        {
            _motion.Toggle();

            _motion.Step(WorkbenchSheetMotion.FullDuration / 2);
            Assert.AreEqual(WorkbenchSheetMotion.Ease(0.5f), _motion.Progress, 1e-4f);
            Assert.Greater(_motion.Progress, 0.8f, "서랍처럼 앞쪽에서 대부분 간다");

            _motion.Step(WorkbenchSheetMotion.FullDuration / 2 - 0.01f);
            Assert.Less(_motion.Progress, 1);
            _motion.Step(0.02f);
            Assert.AreEqual(1, _motion.Progress);
            Assert.IsTrue(_motion.IsExpanded);
        }

        /// <summary>움직이는 중에 다시 누르면 그 자리에서 돌아서고, 남은 거리가 짧아 더 빨리(그래도 MinDuration 이상 걸려) 붙는지 검사합니다.</summary>
        [Test]
        public void Toggle_MidwayTurnsBackQuicker()
        {
            _motion.Toggle();
            _motion.Step(WorkbenchSheetMotion.FullDuration * .02f);
            float turnedAt = _motion.Progress;
            Assert.That(turnedAt, Is.GreaterThan(0).And.LessThan(.2f));

            _motion.Toggle();
            Assert.AreEqual(0, _motion.Target, "펼치는 중에 누르면 접는다");
            _motion.Step(WorkbenchSheetMotion.MinDuration - 0.01f);
            Assert.Greater(_motion.Progress, 0);
            _motion.Step(WorkbenchSheetMotion.FullDuration - WorkbenchSheetMotion.MinDuration);
            Assert.AreEqual(0, _motion.Progress, "남은 거리가 짧으면 FullDuration보다 일찍 닿는다");
            Assert.IsTrue(_motion.IsCollapsed);
        }

        /// <summary>감속 곡선이 0에서 시작해 1에 닿고, 끝에서 기울기가 0(부드럽게 도착)인지 검사합니다.</summary>
        [Test]
        public void Ease_StartsFastArrivesSoftly()
        {
            Assert.AreEqual(0, WorkbenchSheetMotion.Ease(0), 1e-6f);
            Assert.AreEqual(1, WorkbenchSheetMotion.Ease(1), 1e-6f);
            Assert.Greater(WorkbenchSheetMotion.Ease(0.1f), 0.25f, "출발은 빠르다");
            Assert.Less(1 - WorkbenchSheetMotion.Ease(0.99f), 1e-5f, "도착 직전에는 거의 멈춘다");
            for (float u = 0; u < 1; u += 0.05f)
                Assert.LessOrEqual(WorkbenchSheetMotion.Ease(u), WorkbenchSheetMotion.Ease(u + 0.05f), "되돌아가지 않는다");
        }

        /// <summary>시간이 0 이하면 움직이지 않는지 검사합니다.</summary>
        [Test]
        public void Step_HoldsWithoutTime()
        {
            _motion.SetExpanded(true, false);
            Assert.IsFalse(_motion.Step(0));
            Assert.IsFalse(_motion.Step(-1));
            Assert.AreEqual(0, _motion.Progress);
        }

        /// <summary>꺾쇠를 누를 때마다 펼침·접힘이 바뀌는지 검사합니다.</summary>
        [Test]
        public void Toggle_FlipsTarget()
        {
            _motion.Toggle();
            Assert.AreEqual(1, _motion.Target);
            Settle();
            Assert.IsTrue(_motion.IsExpanded);

            _motion.Toggle();
            Assert.AreEqual(0, _motion.Target, "펼친 상태에서 누르면 접는다");
        }

        /// <summary>바로 정하면 움직이지 않고 그 자리에 두는지 검사합니다.</summary>
        [Test]
        public void SetExpanded_Immediate()
        {
            _motion.SetExpanded(true, true);

            Assert.AreEqual(1, _motion.Progress);
            Assert.IsTrue(_motion.IsExpanded);
        }

        /// <summary>말풍선 높이가 처음에 0이고, 4분의 1 주기에 가장 높고, 한 주기마다 되풀이되는지 검사합니다.</summary>
        [Test]
        public void FloatOffset_FollowsSine()
        {
            const float amplitude = 6, period = 2.6f;

            Assert.AreEqual(0, WorkbenchFloat.OffsetAt(0, amplitude, period, 0), 1e-4f);
            Assert.AreEqual(amplitude, WorkbenchFloat.OffsetAt(period / 4, amplitude, period, 0), 1e-4f);
            Assert.AreEqual(-amplitude, WorkbenchFloat.OffsetAt(period * 3 / 4, amplitude, period, 0), 1e-4f);
            Assert.AreEqual(WorkbenchFloat.OffsetAt(0.7f, amplitude, period, 0),
                WorkbenchFloat.OffsetAt(0.7f + period, amplitude, period, 0), 1e-3f);
            Assert.AreEqual(amplitude, WorkbenchFloat.OffsetAt(0, amplitude, period, 0.25f), 1e-4f, "phase만큼 앞서 시작한다");
        }

        /// <summary>말풍선이 진폭을 넘어 움직이지 않고, 주기가 0 이하면 움직이지 않는지 검사합니다.</summary>
        [Test]
        public void FloatOffset_BoundedAndStillWithoutPeriod()
        {
            for (float t = 0; t < 10; t += 0.05f)
                Assert.LessOrEqual(UnityEngine.Mathf.Abs(WorkbenchFloat.OffsetAt(t, 6, 2.6f, 0.37f)), 6 + 1e-4f);

            Assert.AreEqual(0, WorkbenchFloat.OffsetAt(1, 6, 0, 0));
            Assert.AreEqual(0, WorkbenchFloat.OffsetAt(1, 6, -1, 0));
        }
    }
}
