using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ExhibitionCameraTests
    {
        [TestCase(480f / 1040, 1f)]
        [TestCase(768f / 1024, 1f)]
        [TestCase(.5625f, 2f)]
        public void DefaultFramingMatchesExistingCalculation(float aspect, float zoom)
        {
            Assert.AreEqual(Mathf.Max(3.84f, 2.32f / Mathf.Max(.1f, aspect)) / zoom,
                ExhibitionCameraController.CalculateOrthographicSize(aspect, zoom), .00001f);
        }

        [Test]
        public void FocusTracksWorldContactAndClearingRestoresBaseline()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            try
            {
                var camera = root.AddComponent<Camera>();
                var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
                JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);
                controller.SetView(new Vector2(.2f, -.1f), 1.2f); controller.Apply();
                Vector3 baseline = camera.transform.localPosition; float size = camera.orthographicSize;
                controller.SetFocus(target.transform); target.transform.position = new Vector3(2, 3, 0); controller.Apply();
                Assert.AreEqual(new Vector3(2, 3, -10), camera.transform.localPosition);
                Assert.Less(camera.orthographicSize, size);
                target.transform.position = Vector3.one; controller.Apply();
                Assert.AreEqual(new Vector3(1, 1, -10), camera.transform.localPosition);
                controller.ClearFocus(); controller.Apply();
                Assert.AreEqual(baseline, camera.transform.localPosition); Assert.AreEqual(size, camera.orthographicSize);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); }
        }

        [Test]
        public void AnchoredFocusPlacesTheTargetOffCenterAndIgnoresTheViewZoomLimit()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            try
            {
                var camera = root.AddComponent<Camera>(); camera.orthographic = true;
                var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
                JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);
                controller.Apply();
                Vector3 baseline = camera.transform.localPosition; float baseSize = camera.orthographicSize;
                target.transform.position = new Vector3(1, 2, 0);

                controller.SetFocus(target.transform, 5, new Vector2(.5f, .53f)); controller.Apply();

                Assert.AreEqual(baseSize / 5, camera.orthographicSize, .0001f, "지정한 배율은 2배 상한에 걸리지 않는다");
                Vector3 viewport = camera.WorldToViewportPoint(target.transform.position);
                Assert.AreEqual(.5f, viewport.x, .0001f); Assert.AreEqual(.53f, viewport.y, .0001f);

                // 대상이 움직이면 같은 화면 자리에 계속 둔다.
                target.transform.position = new Vector3(-2, 1, 0); controller.Apply();
                viewport = camera.WorldToViewportPoint(target.transform.position);
                Assert.AreEqual(.5f, viewport.x, .0001f); Assert.AreEqual(.53f, viewport.y, .0001f);

                controller.ClearFocus(); controller.Apply();
                Assert.AreEqual(baseline, camera.transform.localPosition); Assert.AreEqual(baseSize, camera.orthographicSize);

                // 배율을 지정하지 않는 기존 포커스는 그대로 가운데에 두고 2배 상한 안에서 확대한다.
                // 정책 배율을 3배로 올려도 2배에서 멈춰야 한다.
                JsonUtility.FromJsonOverwrite("{\"_focusZoom\":3}", controller);
                controller.SetFocus(target.transform); controller.Apply();
                Assert.AreEqual(new Vector3(-2, 1, -10), camera.transform.localPosition);
                Assert.AreEqual(baseSize / ExhibitionCameraController.MaximumViewZoom, camera.orthographicSize, .0001f);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); }
        }

        [Test]
        public void ZoomToFitMakesTheTargetFillTheRequestedShareOfTheScreen()
        {
            const float aspect = .5625f, height = .45f, share = .29f;
            float zoom = ExhibitionCameraController.ZoomToFit(aspect, height, share);
            float size = ExhibitionCameraController.CalculateFocusOrthographicSize(aspect, zoom);

            Assert.AreEqual(share, height / (size * 2), .0001f);
            Assert.Greater(zoom, ExhibitionCameraController.MaximumViewZoom);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ExhibitionCameraController.ZoomToFit(aspect, 0, share));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ExhibitionCameraController.ZoomToFit(aspect, height, 0));
        }

        [Test]
        public void AnchoredFocusRejectsANonPositiveZoom()
        {
            var root = new GameObject("Camera root");
            try
            {
                var controller = root.AddComponent<ExhibitionCameraController>();
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.SetFocus(root.transform, 0, Vector2.one * .5f));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.SetFocus(root.transform, float.NaN, Vector2.one * .5f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void RepeatedCaptureKeepsOriginalVisitCamera()
        {
            var root = new GameObject("Camera root");
            try
            {
                var camera = root.AddComponent<Camera>(); var controller = root.AddComponent<ExhibitionCameraController>();
                controller.Configure(camera); camera.transform.localPosition = new Vector3(2, 4, -12); camera.orthographicSize = 6;
                controller.CaptureView(); controller.ResetView(); controller.Apply(); controller.CaptureView(); controller.RestoreView();
                Assert.AreEqual(new Vector3(2, 4, -12), camera.transform.localPosition); Assert.AreEqual(6, camera.orthographicSize);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
