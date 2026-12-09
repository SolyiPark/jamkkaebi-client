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
    }
}
