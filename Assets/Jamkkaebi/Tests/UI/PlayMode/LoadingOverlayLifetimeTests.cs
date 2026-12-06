using System;
using System.Collections;
using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 공용 로딩 화면이 실제 프레임에서 입력과 화면 수명을 다루는 모습을 확인한다.
    /// 로딩을 시작하면 선택된 버튼을 비우고, 시작한 화면이 사라지면 늦게 도는 다음 화면 열기를 하지 않는다.
    /// </summary>
    public sealed class LoadingOverlayLifetimeTests
    {
        private const float Timeout = 8f;
        private GameObject _owner;
        private GameObject _events;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private static bool OverlayIs(LoadingOverlayStage stage) => LoadingOverlay.CurrentStage == stage;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "앞 테스트의 로딩 화면이 사라짐");
            _owner = new GameObject("Screen", typeof(RectTransform), typeof(CanvasGroup));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_owner) Object.Destroy(_owner);
            if (_events) Object.Destroy(_events);
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "로딩 화면이 사라짐");
        }

        [UnityTest]
        public IEnumerator NextScreenIsNotOpened_WhenTheScreenThatStartedItWentAwayWhileTheDokkaebiFills()
        {
            LoadingTicket ticket = LoadingOverlay.Begin(_owner.GetComponent<CanvasGroup>());
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Showing), "로딩 화면");

            bool opened = false;
            ticket.Complete(() => opened = true);
            Assert.That(OverlayIs(LoadingOverlayStage.Finishing), Is.True, "도깨비를 마저 채우는 중이다");
            _owner.SetActive(false);   // 채우는 사이 화면이 꺼짐(탭을 숨김 등)

            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Hidden), "로딩 화면이 사라짐");
            Assert.That(opened, Is.False, "꺼진 화면의 다음 화면은 열지 않는다");
        }

        [UnityTest]
        public IEnumerator NextScreenOpens_WhenTheScreenIsStillThere()
        {
            LoadingTicket ticket = LoadingOverlay.Begin(_owner.GetComponent<CanvasGroup>());
            yield return WaitFor(() => OverlayIs(LoadingOverlayStage.Showing), "로딩 화면");
            bool opened = false;
            ticket.Complete(() => opened = true);
            yield return WaitFor(() => opened, "다음 화면");
        }

        [UnityTest]
        public IEnumerator StartingALoading_ClearsTheSelectedButton()
        {
            if (!EventSystem.current) _events = new GameObject("EventSystem", typeof(EventSystem));
            yield return null;
            var button = new GameObject("Tab", typeof(RectTransform), typeof(Image), typeof(Button));
            button.transform.SetParent(_owner.transform, false);
            EventSystem.current.SetSelectedGameObject(button);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(button));

            LoadingTicket ticket = LoadingOverlay.Begin(null);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null,
                "선택된 버튼이 남으면 로딩 중에도 키보드 Submit·방향키로 눌린다");
            ticket.Cancel();
        }
    }
}
