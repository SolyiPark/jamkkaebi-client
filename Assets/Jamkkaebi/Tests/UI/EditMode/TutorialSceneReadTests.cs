using System;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 튜토리얼이 화면에서 읽는 상황이 실제로 그린 화면을 따르는지 검사합니다.
    /// </summary>
    public sealed class TutorialSceneReadTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);

        private GameObject _canvas;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 2400);
        }

        [TearDown]
        public void TearDown()
        {
            if (_canvas) Object.DestroyImmediate(_canvas);
        }

        private RectTransform Root => (RectTransform)_canvas.transform;

        private static WorkbenchHomeData Home(bool canRegister) =>
            new WorkbenchHomeData(new SlotCardData[0], new SpiritCardData[0], canRegister, null, 0, 3);

        [Test]
        public void UnsentResultBoxHoldsTheWorkbench()
        {
            var view = new WorkbenchHomeView(Root);
            Assert.That(TutorialGuide.HoldsUnsent(null), Is.False);

            view.Render(Home(canRegister: true));
            Assert.That(TutorialGuide.HoldsUnsent(view), Is.False, "보내지 못한 결과가 없는 홈");

            view.ShowUnsent("보내지 못한 결과");
            Assert.That(view.ResendButton, Is.Not.Null);
            Assert.That(TutorialGuide.HoldsUnsent(view), Is.True, "다시 보내기·버리기 상자가 뜬 홈");

            _canvas.SetActive(false);
            Assert.That(view.ResendButton, Is.Not.Null);
            Assert.That(TutorialGuide.HoldsUnsent(view), Is.False, "다시 보낸 뒤 숨긴 홈에 남은 상자는 세지 않는다");
            _canvas.SetActive(true);

            view.Render(Home(canRegister: true));
            Assert.That(TutorialGuide.HoldsUnsent(view), Is.False, "결과를 처리해 다시 그린 홈");
        }

        [Test]
        public void WorkbenchFullFollowsTheDrawnHome()
        {
            var view = new WorkbenchHomeView(Root);
            Assert.That(TutorialGuide.WorkbenchShowsFull(null), Is.False);
            Assert.That(TutorialGuide.WorkbenchShowsFull(view), Is.False, "아직 그리지 않은 홈");

            view.Render(Home(canRegister: false));
            Assert.That(TutorialGuide.WorkbenchShowsFull(view), Is.True, "빈칸이 없는 홈");

            view.Render(Home(canRegister: true));
            Assert.That(TutorialGuide.WorkbenchShowsFull(view), Is.False, "최종 정화로 칸이 빈 홈");

            view.Render(Home(canRegister: false));
            view.RenderMessage(null);
            Assert.That(TutorialGuide.WorkbenchShowsFull(view), Is.False, "다시 불러오는 중에는 옛 목록을 믿지 않는다");
        }

        [Test]
        public void GachaChoicesNeedRealOptions()
        {
            RectTransform slot = UIFactory.Rect("Gacha Slot", Root, Vector2.one, Vector2.one);
            slot.sizeDelta = new Vector2(GachaView.IconWidth, GachaView.IconHeight) / 2;
            var view = new GachaView(Root, null, slot);
            Assert.That(TutorialGuide.GachaChoicesShown(null), Is.False);
            Assert.That(TutorialGuide.GachaChoicesShown(view), Is.False, "닫힌 창");

            view.Render(GachaDataBuilder.Checking());
            Assert.That(view.WindowVisible, Is.True);
            Assert.That(TutorialGuide.GachaChoicesShown(view), Is.False, "상자 상태를 묻는 대기 창은 같은 제목이어도 선택지가 없다");

            var status = new BoxStatus(false, Now.AddHours(5), true, 50, 0, 3, false, null);
            view.Render(GachaDataBuilder.List(status, false, false, false, BoxSource.Free, Now));
            Assert.That(TutorialGuide.GachaChoicesShown(view), Is.True, "조회를 마친 선택지 창");
        }
    }
}
