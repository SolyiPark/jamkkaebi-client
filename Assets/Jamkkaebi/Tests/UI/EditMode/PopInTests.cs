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
