using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>시안(1080×2400) 전체가 화면 안에 들어오는 배율과, 넓은 화면에서 방 그림을 키워 양옆을 채우는 층을 확인한다.</summary>
    public sealed class DesignFitTests
    {
        [TestCase(1080, 2400, 1f, TestName = "20:9는 시안 그대로")]
        [TestCase(1080, 2520, 1f, TestName = "21:9처럼 길쭉하면 너비에 맞춘다")]
        [TestCase(1080, 1920, .8f, TestName = "16:9처럼 짧으면 높이에 맞춘다")]
        [TestCase(1536, 2048, 2048f / 2400, TestName = "3:4 태블릿은 높이에 맞춘다")]
        public void FitScaleKeepsTheWholeDesignOnScreen(int width, int height, float expected)
        {
            float scale = DesignUI.FitScale(width, height);

            Assert.That(scale, Is.EqualTo(expected).Within(.0001f));
            Assert.That(DesignUI.Width * scale, Is.LessThanOrEqualTo(width + .01f));
            Assert.That(DesignUI.Height * scale, Is.LessThanOrEqualTo(height + .01f));
        }

        [Test]
        public void FitDesignExpandsAroundTheDesign()
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            try
            {
                var scaler = go.GetComponent<CanvasScaler>();
                DesignUI.FitDesign(scaler);

                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1080, 2400)));
                Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(1350, 1.25f, TestName = "넓은 캔버스면 방 층이 캔버스 너비까지 커진다")]
        [TestCase(1080, 1f, TestName = "시안 너비면 그대로다")]
        public void ZoomLayerCoversTheCanvasWidthAroundTheFocus(float canvasWidth, float expected)
        {
            var screen = new GameObject("Canvas", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                screen.sizeDelta = new Vector2(canvasWidth, 2400);
                RectTransform design = UIFactory.Rect("Design", screen, new Vector2(.5f, 0), new Vector2(.5f, 0));
                design.pivot = new Vector2(.5f, 0);
                design.sizeDelta = new Vector2(1080, 2400);

                RectTransform layer = DesignUI.ZoomLayer("Room", design, new Vector2(540, 1230));

                Assert.That(layer.localScale.x, Is.EqualTo(expected).Within(1e-4f));
                Assert.That(layer.localScale.y, Is.EqualTo(expected).Within(1e-4f), "가로세로 같은 비율로 키운다");
                Assert.That(layer.pivot.x, Is.EqualTo(.5f).Within(1e-6f));
                Assert.That(layer.pivot.y, Is.EqualTo(1 - 1230f / 2400).Within(1e-6f), "키우는 중심은 시안 좌표의 초점이다");
                Assert.That(layer.rect.size, Is.EqualTo(new Vector2(1080, 2400)), "층 안의 좌표는 시안 그대로다");
            }
            finally { Object.DestroyImmediate(screen.gameObject); }
        }

        [TestCase(1080, 2400, 1080, 1f, TestName = "20:9는 렌더 텍스처 1px이 캔버스 1단위")]
        [TestCase(1080, 1920, 1080, .8f, TestName = "16:9는 셸과 같은 0.8배")]
        [TestCase(1600, 2560, 1440, 1440f / 1600 * 2560 / 2400, TestName = "텍스처가 화면보다 좁으면 그만큼 줄인다")]
        public void ShellScaledCanvasMatchesTheShellScale(int width, int height, int texture, float expected)
        {
            Assert.That(ShellScaledCanvas.ScaleFor(width, height, texture), Is.EqualTo(expected).Within(1e-4f));
        }

        [Test]
        public void SafeInsetsTurnNotchPixelsIntoShellUnits()
        {
            // 1170×2532, 위 노치 141px·아래 홈 표시줄 102px. 셸 배율은 높이가 정하는 맞춤 배율 2532/2400이다.
            float scale = DesignUI.FitScale(1170, 2532);
            Assert.That(scale, Is.EqualTo(2532f / 2400).Within(1e-5f));
            Vector2 insets = TabHost.SafeInsets(new Rect(0, 102, 1170, 2532 - 141 - 102), 2532, scale);

            Assert.That(insets.x, Is.EqualTo(141 / scale).Within(1e-3f), "위");
            Assert.That(insets.y, Is.EqualTo(102 / scale).Within(1e-3f), "아래");
            Assert.That(TabHost.SafeInsets(new Rect(0, 0, 1080, 2400), 2400, 1), Is.EqualTo(Vector2.zero), "노치가 없으면 0");
        }

        [Test]
        public void ColumnIsTheCenteredDesignWidth()
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                canvas.sizeDelta = new Vector2(1350, 2400);
                RectTransform column = DesignUI.Column("Column", canvas);

                Assert.That(column.rect.width, Is.EqualTo(1080));
                Assert.That(column.rect.height, Is.EqualTo(2400));
                Assert.That(column.anchoredPosition, Is.EqualTo(Vector2.zero));
            }
            finally { Object.DestroyImmediate(canvas.gameObject); }
        }
    }
}
