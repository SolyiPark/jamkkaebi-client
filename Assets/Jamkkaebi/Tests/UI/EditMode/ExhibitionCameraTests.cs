using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI
{
    public sealed class ExhibitionCameraTests
    {
        // 시안(1080×2400)은 높이에 맞추고 좌우를 자르고, 그림과 같은 9:16은 꼭 맞고, 태블릿은 너비에 맞추고 위아래를 자른다.
        [TestCase(1080f / 2400, 3.84f)]
        [TestCase(9f / 16, 3.84f)]
        [TestCase(768f / 1024, 2.16f / (768f / 1024))]
        public void CoverFramingKeepsTheArtworkOverTheWholeScreen(float aspect, float expected)
        {
            float size = ExhibitionCameraController.CalculateCoverOrthographicSize(aspect, 1);

            Assert.AreEqual(expected, size, .0001f);
            Assert.LessOrEqual(size * 2, ExhibitionCameraController.ArtworkHalfHeight * 2 + .0001f, "화면 높이가 그림 안에 든다");
            Assert.LessOrEqual(size * 2 * aspect, ExhibitionCameraController.ArtworkHalfWidth * 2 + .0001f, "화면 너비가 그림 안에 든다");
        }

        [Test]
        public void CoverArtworkChangesOnlyTheDefaultView()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            try
            {
                var camera = root.AddComponent<Camera>(); camera.orthographic = true; camera.aspect = 1080f / 2400;
                var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
                JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);

                controller.Apply();
                Assert.AreEqual(ExhibitionCameraController.CalculateOrthographicSize(camera.aspect, 1), camera.orthographicSize, .0001f,
                    "기본값은 상판 너비에 여유를 둔 기존 시점이다(친구 방문)");

                controller.SetCoverArtwork(true); controller.Apply();
                Assert.That(controller.CoverArtwork, Is.True);
                Assert.AreEqual(ExhibitionCameraController.CalculateCoverOrthographicSize(camera.aspect, 1), camera.orthographicSize, .0001f);

                controller.SetFocus(target.transform, 5, new Vector2(.5f, .5f)); controller.Apply();
                Assert.AreEqual(ExhibitionCameraController.CalculateFocusOrthographicSize(camera.aspect, 5), camera.orthographicSize, .0001f,
                    "배율을 지정한 포커스(상세 화면)는 덮기와 상관없다");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); }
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
        public void FocusWithItsOwnTransitionTimeOverridesTheDefault()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            try
            {
                var camera = root.AddComponent<Camera>(); camera.orthographic = true;
                var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
                // 기본 전환 시간을 아주 길게 두어, 정한 시간이 그것을 대신하는지 본다.
                JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":100}", controller);
                controller.Apply();
                Vector3 baseline = camera.transform.localPosition; float baseSize = camera.orthographicSize;
                target.transform.position = new Vector3(1, 2, 0);

                controller.SetFocus(target.transform, 4, new Vector2(.5f, .4f), 0); controller.Apply();
                Assert.AreEqual(baseSize / 4, camera.orthographicSize, .0001f, "0초면 바로 옮긴다");
                Assert.AreEqual(.4f, camera.WorldToViewportPoint(target.transform.position).y, .0001f);

                controller.ClearFocus(0); controller.Apply();
                Assert.AreEqual(baseline, camera.transform.localPosition, "0초면 바로 돌아간다");
                Assert.AreEqual(baseSize, camera.orthographicSize, .0001f);

                controller.SetFocus(target.transform, 4, new Vector2(.5f, .4f), 50); controller.Apply();
                Assert.AreEqual(baseSize, camera.orthographicSize, .01f, "긴 전환은 아직 거의 움직이지 않았다");

                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.SetFocus(target.transform, 4, Vector2.one * .5f, -1));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.SetFocus(target.transform, 4, Vector2.one * .5f, float.NaN));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.ClearFocus(-1));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.ClearFocus(float.NaN));
                Assert.Throws<System.ArgumentOutOfRangeException>(() => controller.ClearFocus(float.PositiveInfinity));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); }
        }

        [Test]
        public void FocusInsideArtworkNeverShowsBeyondTheArtwork()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            try
            {
                var camera = root.AddComponent<Camera>(); camera.orthographic = true; camera.aspect = .5f;
                var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
                // 그림 오른쪽 위 꼭짓점 가까이 선 대상.
                target.transform.position = new Vector3(2.1f, 3.8f, 0);

                controller.SetFocus(target.transform, 2, new Vector2(.5f, .3f), 0); controller.Apply();
                Assert.Greater(camera.transform.localPosition.y + camera.orthographicSize, ExhibitionCameraController.ArtworkHalfHeight,
                    "막지 않으면 그림 위 바깥이 보인다");

                controller.SetFocus(target.transform, 2, new Vector2(.5f, .3f), 0, insideArtwork: true); controller.Apply();
                Vector3 center = camera.transform.localPosition; float size = camera.orthographicSize;
                Assert.LessOrEqual(center.x + size * camera.aspect, ExhibitionCameraController.ArtworkHalfWidth + .0001f);
                Assert.LessOrEqual(center.y + size, ExhibitionCameraController.ArtworkHalfHeight + .0001f);

                // 가운데의 대상은 막을 일이 없어 정한 자리에 선다.
                target.transform.position = Vector3.zero; controller.Apply();
                Assert.AreEqual(.3f, camera.WorldToViewportPoint(target.transform.position).y, .0001f);

                // 상세 화면처럼 전환 시간을 정하지 않는 포커스도 같은 방식으로 막는다.
                target.transform.position = new Vector3(-2.1f, -3.8f, 0);
                JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);
                controller.SetFocus(target.transform, 3, new Vector2(.5f, .3f), insideArtwork: true); controller.Apply();
                center = camera.transform.localPosition; size = camera.orthographicSize;
                Assert.GreaterOrEqual(center.x - size * camera.aspect, -ExhibitionCameraController.ArtworkHalfWidth - .0001f);
                Assert.GreaterOrEqual(center.y - size, -ExhibitionCameraController.ArtworkHalfHeight - .0001f);

                // 긴 화면(0.375)에서는 최소 포커스 배율로도 화면이 그림보다 크다. 그림을 덮는 크기까지 줄인다.
                camera.aspect = .375f;
                target.transform.position = Vector3.zero;
                controller.SetFocus(target.transform, 1.5f, new Vector2(.5f, .3f), insideArtwork: true); controller.Apply();
                center = camera.transform.localPosition; size = camera.orthographicSize;
                Assert.LessOrEqual(Mathf.Abs(center.y) + size, ExhibitionCameraController.ArtworkHalfHeight + .0001f);
                Assert.LessOrEqual(Mathf.Abs(center.x) + size * camera.aspect, ExhibitionCameraController.ArtworkHalfWidth + .0001f);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); }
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

        // 홈(덮기 시점, 1080×2400 비율)의 카메라를 렌더 텍스처 108×240에 그리게 만든다.
        private static ExhibitionCameraController HomeCamera(GameObject root, out Camera camera, out RenderTexture texture)
        {
            camera = root.AddComponent<Camera>(); camera.orthographic = true;
            texture = new RenderTexture(108, 240, 0);
            camera.targetTexture = texture;
            camera.aspect = 108f / 240;
            var controller = root.AddComponent<ExhibitionCameraController>(); controller.Configure(camera);
            JsonUtility.FromJsonOverwrite("{\"_transitionSeconds\":0}", controller);
            controller.SetCoverArtwork(true);
            controller.Apply();
            return controller;
        }

        private static Vector2 WorldAt(Camera camera, Vector2 pixel) => camera.ScreenToWorldPoint(new Vector3(pixel.x, pixel.y, 10));

        [Test]
        public void ZoomingKeepsThePointUnderTheFingersAndStaysInTheGestureRange()
        {
            var root = new GameObject("Camera root");
            RenderTexture texture = null;
            try
            {
                var controller = HomeCamera(root, out var camera, out texture);
                float baseSize = camera.orthographicSize;
                var point = new Vector2(70, 150);
                Vector2 before = WorldAt(camera, point);

                Assert.That(controller.ZoomAt(point, 1.5f), Is.True);
                controller.Apply();

                Assert.AreEqual(1.5f, controller.Zoom, .0001f);
                Assert.AreEqual(baseSize / 1.5f, camera.orthographicSize, .0001f);
                Vector2 after = WorldAt(camera, point);
                Assert.AreEqual(before.x, after.x, .001f, "손가락 아래 자리는 그대로");
                Assert.AreEqual(before.y, after.y, .001f);

                controller.ZoomAt(point, 10); controller.Apply();
                Assert.AreEqual(ExhibitionCameraController.MaximumGestureZoom, controller.Zoom, .0001f, "상한");
                controller.ZoomAt(point, .01f); controller.Apply();
                Assert.AreEqual(ExhibitionCameraController.MinimumGestureZoom, controller.Zoom, .0001f, "하한은 기본 시점");
                Assert.AreEqual(baseSize, camera.orthographicSize, .0001f);
                Assert.That(controller.ZoomAt(point, 0), Is.False);
                Assert.That(controller.ZoomAt(point, float.NaN), Is.False);
            }
            finally { Object.DestroyImmediate(root); if (texture) Object.DestroyImmediate(texture); }
        }

        [Test]
        public void PanningFollowsTheFingerButNeverShowsPastTheArtwork()
        {
            var root = new GameObject("Camera root"); var target = new GameObject("Target");
            RenderTexture texture = null;
            try
            {
                var controller = HomeCamera(root, out var camera, out texture);
                controller.ZoomAt(new Vector2(54, 120), 2); controller.Apply();
                var from = new Vector2(50, 100); var to = new Vector2(60, 110);
                Vector2 grabbed = WorldAt(camera, from);

                Assert.That(controller.Pan(from, to), Is.True);
                controller.Apply();

                Vector2 now = WorldAt(camera, to);
                Assert.AreEqual(grabbed.x, now.x, .001f, "잡은 자리가 손가락을 따라온다");
                Assert.AreEqual(grabbed.y, now.y, .001f);

                // 멀리 끌어도 화면 가장자리가 그림 가장자리를 넘지 않는다.
                controller.Pan(Vector2.zero, new Vector2(-5000, 5000)); controller.Apply();
                float halfHeight = camera.orthographicSize, halfWidth = halfHeight * camera.aspect;
                Vector3 center = camera.transform.localPosition;
                Assert.AreEqual(ExhibitionCameraController.ArtworkHalfWidth, center.x + halfWidth, .001f, "오른쪽 끝");
                Assert.AreEqual(-ExhibitionCameraController.ArtworkHalfHeight, center.y - halfHeight, .001f, "아래쪽 끝");

                // 기본 배율에서는 그림이 화면 높이와 같아 위아래로는 움직이지 않고, 잘린 좌우만큼만 옮겨진다.
                controller.ZoomAt(new Vector2(54, 120), .1f); controller.Apply();
                Assert.AreEqual(0, camera.transform.localPosition.y, .001f);
                Assert.AreEqual(ExhibitionCameraController.ArtworkHalfWidth - camera.orthographicSize * camera.aspect,
                    camera.transform.localPosition.x, .001f);

                // 상세 화면의 포커스 중에는 움직이지 않는다.
                controller.SetFocus(target.transform, 3, Vector2.one * .5f);
                Assert.That(controller.Pan(from, to), Is.False);
                Assert.That(controller.ZoomAt(from, 2), Is.False);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(target); if (texture) Object.DestroyImmediate(texture); }
        }

        [Test]
        public void ClampCenterPutsAViewWiderThanTheArtworkInTheMiddle()
        {
            Vector2 clamped = ExhibitionCameraController.ClampCenter(new Vector2(3, -9), 10, 1);
            Assert.AreEqual(Vector2.zero, clamped);
            clamped = ExhibitionCameraController.ClampCenter(new Vector2(.1f, -.2f), 1, .5f);
            Assert.AreEqual(new Vector2(.1f, -.2f), clamped, "안쪽이면 그대로");
        }
    }
}
