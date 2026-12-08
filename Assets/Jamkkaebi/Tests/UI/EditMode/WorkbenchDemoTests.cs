using System;
using System.Collections;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>모의 백엔드의 빈 계정 시작이 새 계정처럼 보이는지 확인한다.</summary>
    public sealed class WorkbenchDemoTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc);

        [Test]
        public void EmptyBackendHasNoRelicsAndCanOpenTheFreeBox()
        {
            MockWorkbenchBackend backend = WorkbenchDemo.CreateEmptyBackend(() => Now, 0);

            WorkbenchSnapshot snapshot = Load(backend);
            Assert.That(snapshot.Slots, Is.Empty);
            Assert.That(snapshot.Spirits, Is.Empty);
            Assert.That(snapshot.IsFull, Is.False);
            Assert.That(snapshot.LockedCount, Is.EqualTo(WorkbenchRelicSeed.Instance.Count), "아직 아무 유물도 뽑지 않았다");
            Assert.That(backend.Jeongseong, Is.EqualTo(MockWorkbenchBackend.DefaultStartingJeongseong));

            BoxStatus status = null;
            Run(backend.GetBoxStatus(s => status = s, error => Assert.Fail(error)));
            Assert.That(status, Is.Not.Null);
            Assert.That(status.FreeAvailable, Is.True, "첫 상자는 무료로 바로 연다");
        }

        [Test]
        public void DemoBackendStillStartsWithSpirits()
        {
            WorkbenchSnapshot snapshot = Load(WorkbenchDemo.CreateBackend(() => Now, 0));

            Assert.That(snapshot.Spirits, Is.Not.Empty, "기본 모의 백엔드는 데모 상태 그대로다");
            Assert.That(snapshot.Slots, Is.Not.Empty);
        }

        private static WorkbenchSnapshot Load(IWorkbenchBackend backend)
        {
            WorkbenchSnapshot snapshot = null;
            Run(backend.GetWorkbench(s => snapshot = s, error => Assert.Fail(error)));
            Assert.That(snapshot, Is.Not.Null);
            return snapshot;
        }

        // 지연 0인 모의 백엔드의 코루틴을 끝까지 돌린다.
        private static void Run(IEnumerator routine)
        {
            int guard = 0;
            while (routine.MoveNext())
            {
                if (routine.Current is IEnumerator nested) Run(nested);
                if (++guard > 1000) Assert.Fail("코루틴이 끝나지 않습니다.");
            }
        }
    }
}
