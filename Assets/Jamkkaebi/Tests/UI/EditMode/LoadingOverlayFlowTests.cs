using System;
using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 공용 로딩 화면의 진행 규칙을 확인한다: 넘어가기 전 화면 위에 떴다가, 로딩이 끝나면 도깨비를 마저 채우고 다음 화면으로 넘긴 뒤 사라지는지.
    /// 짧은 로딩은 띄우지 않는지, 여러 로딩은 모두 끝나야 넘기는지, 실패하면 넘기지 않는지도 본다.
    /// </summary>
    public sealed class LoadingOverlayFlowTests
    {
        private const float Frame = 0.01f;
        private List<string> _log;

        [SetUp]
        public void SetUp() => _log = new List<string>();

        // 보이기 전 0.2초, 나타나기·사라지기 0.1초. 도깨비: 차오르기 1초, 머물기 0.5초, 되돌리기 0.25초, 끝내기 0.4초
        private static LoadingOverlayFlow Create() =>
            new LoadingOverlayFlow(new LoadingFillMotion(1f, 0.5f, 0.25f, 0.4f, 1f), 0.2f, 0.1f);

        private Action ShowNext(string name) => () => _log.Add(name);

        // 프레임마다 시간을 흘리고, 차례가 된 다음 화면 열기를 실행한다(LoadingOverlay.Update와 같은 순서)
        private void Run(LoadingOverlayFlow flow, float seconds)
        {
            int frames = (int)Math.Round(seconds / Frame);
            for (int i = 0; i < frames; i++)
            {
                flow.Tick(Frame);
                RunReady(flow);
            }
        }

        // 다음 화면을 열 때까지 프레임을 흘리고, 걸린 시간(초)을 돌려준다. 1초 안에 열지 않으면 실패
        private float RunUntilSwitched(LoadingOverlayFlow flow)
        {
            int before = _log.Count;
            for (int i = 1; i <= 100; i++)
            {
                flow.Tick(Frame);
                RunReady(flow);
                if (_log.Count > before) return i * Frame;
            }
            Assert.Fail("1초 안에 다음 화면을 열지 않았다");
            return 0f;
        }

        private static void RunReady(LoadingOverlayFlow flow)
        {
            foreach (Action action in flow.TakeReadyActions()) action();
        }

        [Test]
        public void StartsHiddenWithoutBlockingInput()
        {
            LoadingOverlayFlow flow = Create();
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Hidden));
            Assert.That(flow.BlocksInput, Is.False);
            Assert.That(flow.Opacity, Is.EqualTo(0f));
        }

        [Test]
        public void ShortLoadingSwitchesAtOnceWithoutShowing()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Waiting));
            Assert.That(flow.BlocksInput, Is.True, "보이기 전에도 아래 화면이 눌리면 안 된다");

            Run(flow, 0.1f);
            Assert.That(flow.Opacity, Is.EqualTo(0f));

            flow.End(ShowNext("next"));
            RunReady(flow);
            Assert.That(_log, Is.EqualTo(new[] { "next" }), "다음 프레임을 기다리지 않고 바로 넘긴다");
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Hidden));
            Assert.That(flow.BlocksInput, Is.False);
        }

        [Test]
        public void LongLoadingShowsOverThePreviousScreenAndSwitchesOnlyWhenFull()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            Run(flow, 0.5f);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Showing));
            Assert.That(flow.Opacity, Is.EqualTo(1f), "넘어가기 전 화면 위에 떠 있다");

            flow.End(ShowNext("next"));
            RunReady(flow);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Finishing));
            Assert.That(_log, Is.Empty, "도깨비가 가득 차기 전에는 넘기지 않는다");
            Assert.That(flow.Motion.IsFull, Is.False);

            float waited = RunUntilSwitched(flow);
            Assert.That(waited, Is.LessThanOrEqualTo(0.41f), "빈 실루엣을 다 채우는 시간(0.4초)보다 오래 걸리지 않는다");
            Assert.That(_log, Is.EqualTo(new[] { "next" }));
            Assert.That(flow.Motion.IsFull, Is.True);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Leaving));
            Assert.That(flow.Opacity, Is.EqualTo(1f), "다음 화면을 연 뒤 그 위에서 사라진다");
            Assert.That(flow.BlocksInput, Is.True);

            Run(flow, 0.15f);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Hidden));
            Assert.That(flow.Opacity, Is.EqualTo(0f));
            Assert.That(flow.BlocksInput, Is.False);
            Assert.That(_log, Has.Count.EqualTo(1), "다음 화면은 한 번만 연다");
        }

        [Test]
        public void CancelLeavesWithoutFillingOrSwitching()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            Run(flow, 0.5f);
            flow.End(null);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Leaving));

            Run(flow, 0.15f);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Hidden));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void SeveralLoadingsSwitchAfterAllEndInOrder()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            flow.Begin();
            Run(flow, 0.5f);

            flow.End(ShowNext("first"));
            Run(flow, 1f);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Showing), "하나가 남아 있으면 계속 차오르기를 반복한다");
            Assert.That(_log, Is.Empty);

            flow.End(ShowNext("second"));
            Run(flow, 0.45f);
            Assert.That(_log, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void SwitchesEvenIfOnlySomeLoadingsHaveANextScreen()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            flow.Begin();
            Run(flow, 0.5f);
            flow.End(ShowNext("next"));
            flow.End(null);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Finishing));

            Run(flow, 0.45f);
            Assert.That(_log, Is.EqualTo(new[] { "next" }));
        }

        [Test]
        public void NewLoadingWhileFinishingKeepsWaitingWithoutSwitching()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            Run(flow, 0.5f);
            flow.End(ShowNext("first"));
            Run(flow, 0.05f);

            flow.Begin();
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Showing));
            Run(flow, 1f);
            Assert.That(_log, Is.Empty, "새 로딩이 끝나기 전에는 넘기지 않는다");

            flow.End(ShowNext("second"));
            Run(flow, 0.45f);
            Assert.That(_log, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void NewLoadingWhileLeavingShowsAgainFromEmpty()
        {
            LoadingOverlayFlow flow = Create();
            flow.Begin();
            Run(flow, 0.5f);
            flow.End(ShowNext("first"));
            RunUntilSwitched(flow);
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Leaving));

            flow.Begin();
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Showing));
            Assert.That(flow.Motion.Progress, Is.EqualTo(0f));
            Run(flow, 0.2f);
            Assert.That(flow.Opacity, Is.EqualTo(1f));
        }

        [Test]
        public void ExtraEndIsIgnored()
        {
            LoadingOverlayFlow flow = Create();
            flow.End(ShowNext("stray"));
            RunReady(flow);
            Assert.That(flow.ActiveCount, Is.EqualTo(0));
            Assert.That(flow.Stage, Is.EqualTo(LoadingOverlayStage.Hidden));
            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void TicketEndsOnlyOnce()
        {
            var ends = new List<Action>();
            var ticket = new LoadingTicket(ends.Add);
            ticket.Complete(ShowNext("next"));
            ticket.Cancel();
            ticket.Complete(ShowNext("again"));

            Assert.That(ticket.IsEnded, Is.True);
            Assert.That(ends, Has.Count.EqualTo(1));
            ends[0]();
            Assert.That(_log, Is.EqualTo(new[] { "next" }));
        }

        [Test]
        public void TicketCompleteWithoutNextScreenStillFills()
        {
            var ends = new List<Action>();
            new LoadingTicket(ends.Add).Complete();
            new LoadingTicket(ends.Add).Cancel();
            Assert.That(ends[0], Is.Not.Null, "다음 화면이 없어도 끝까지 채우도록 빈 일을 넘긴다");
            Assert.That(ends[1], Is.Null, "실패·취소는 채우지 않는다");
        }

        [Test]
        public void TicketNoticesWhenTheScreenThatStartedItIsGone()
        {
            var screen = new GameObject("Screen");
            try
            {
                Behaviour owner = screen.AddComponent<CanvasGroup>();
                var ticket = new LoadingTicket(_ => { }, owner);
                Assert.That(ticket.OwnerGone, Is.False);

                owner.enabled = false;
                Assert.That(ticket.OwnerGone, Is.True, "화면을 끄면");
                owner.enabled = true;
                screen.SetActive(false);
                Assert.That(ticket.OwnerGone, Is.True, "탭을 숨겨 오브젝트가 꺼지면");
                screen.SetActive(true);
                Assert.That(ticket.OwnerGone, Is.False);

                UnityEngine.Object.DestroyImmediate(screen);
                Assert.That(ticket.OwnerGone, Is.True, "씬이 바뀌어 사라지면");
            }
            finally
            {
                if (screen != null) UnityEngine.Object.DestroyImmediate(screen);
            }
        }

        [Test]
        public void TicketWithoutAScreenIsNeverAbandoned()
        {
            Assert.That(new LoadingTicket(_ => { }).OwnerGone, Is.False);
            Assert.That(new LoadingTicket(_ => { }, null).OwnerGone, Is.False);
        }

        [Test]
        public void BeginOutsidePlayModeOpensTheNextScreenAtOnceWithoutCreatingTheOverlay()
        {
            LoadingTicket ticket = LoadingOverlay.Begin(null);
            ticket.Complete(ShowNext("next"));
            Assert.That(_log, Is.EqualTo(new[] { "next" }));

            LoadingOverlay.Begin(null).Cancel();
            Assert.That(_log, Has.Count.EqualTo(1), "취소하면 넘기지 않는다");
            Assert.That(UnityEngine.Object.FindObjectsByType<LoadingOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                Is.Empty, "에디터 테스트의 씬에 로딩 화면을 남기지 않는다");
        }
    }
}
