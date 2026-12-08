using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class PopInTests
    {
        [Test]
        public void ScaleStartsSmallPeaksAndSettlesAtOne()
        {
            Assert.AreEqual(PopIn.StartScale, PopIn.ScaleAt(0, PopIn.StartScale, PopIn.PeakScale), .0001f);
            Assert.AreEqual(PopIn.PeakScale, PopIn.ScaleAt(.6f, PopIn.StartScale, PopIn.PeakScale), .0001f, "앞 60%에서 가장 크다");
            Assert.AreEqual(1, PopIn.ScaleAt(1, PopIn.StartScale, PopIn.PeakScale), .0001f);
            Assert.AreEqual(1, PopIn.ScaleAt(2, PopIn.StartScale, PopIn.PeakScale), .0001f, "끝을 넘으면 1이다");
        }

        [TestCase(0f, 1f)]   // 왼쪽 위(설정 판)
        [TestCase(.5f, .5f)] // 가운데(공용 팝업)
        [TestCase(1f, 0f)]
        public void PopKeepsTheFrameCenteredWhateverItsPivot(float pivotX, float pivotY)
        {
            var parent = new GameObject("Parent", typeof(RectTransform));
            try
            {
                var frame = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
                frame.SetParent(parent.transform, false);
                frame.pivot = new Vector2(pivotX, pivotY);
                frame.sizeDelta = new Vector2(900, 2000);
                frame.localPosition = new Vector3(-450, 1000, 0);
                frame.localScale = new Vector3(.5f, .5f, 1);
                Vector3 center = Center(frame);

                Vector3 basePosition = frame.localPosition, baseScale = frame.localScale;
                const float scale = .9f;
                frame.localScale = new Vector3(baseScale.x * scale, baseScale.y * scale, 1);
                frame.localPosition = basePosition + PopIn.CenterShift(frame, baseScale, scale);
                Vector3 popped = Center(frame);
                Assert.AreEqual(center.x, popped.x, .001f, "가운데를 중심으로 줄어든다");
                Assert.AreEqual(center.y, popped.y, .001f);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        private static Vector3 Center(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        [Test]
        public void CommonPopupPopsUnlessRedrawn()
        {
            var parent = new GameObject("Parent", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)parent.transform;
                CommonPopup popup = CommonPopup.Open(rect, null, "Popped", "제목", CommonPopup.MessageHeight, () => { },
                    openSound: false);
                Assert.IsTrue(popup.Panel.GetComponent<PopIn>(), "새로 뜨는 팝업은 팝 연출을 한다");
                Assert.AreEqual(Vector3.one, popup.Panel.localScale, "실행 중이 아니면 크기를 건드리지 않는다");

                CommonPopup redrawn = CommonPopup.Open(rect, null, "Redrawn", "제목", CommonPopup.MessageHeight, () => { },
                    openSound: false, pop: false);
                Assert.IsFalse(redrawn.Panel.GetComponent<PopIn>());
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
