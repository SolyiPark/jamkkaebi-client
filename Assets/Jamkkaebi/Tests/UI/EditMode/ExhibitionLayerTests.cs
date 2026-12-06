using System.Reflection;
using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>배경 레이어의 등장 연출 생략(홈의 하늘·달)과 기존 등장 연출을 확인한다.</summary>
    public sealed class ExhibitionLayerTests
    {
        private GameObject _parent;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("Artwork space");
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.orthographic = true; _camera.orthographicSize = 3.84f; _camera.aspect = 1080f / 2400;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_parent);
            Object.DestroyImmediate(_camera.gameObject);
        }

        private ExhibitionLayer NewLayer(float opacity, bool skipIntro)
        {
            var go = new GameObject("Layer", typeof(SpriteRenderer), typeof(ExhibitionLayer));
            go.transform.SetParent(_parent.transform, false);
            var layer = go.GetComponent<ExhibitionLayer>();
            layer.Configure(.015f, 0, opacity, false, false, skipIntro);
            // 편집 모드에서는 Unity가 Awake를 부르지 않는다.
            typeof(ExhibitionLayer).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(layer, null);
            return layer;
        }

        [Test]
        public void SkippedIntroShowsTheLayerInPlaceFromTheStartWithoutScaling()
        {
            ExhibitionLayer layer = NewLayer(.8f, true);

            layer.Apply(0, 0, _camera);

            Assert.That(layer.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(.8f).Within(.0001f));
            Assert.That(layer.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(layer.transform.localScale, Is.EqualTo(Vector3.one), "화면 덮기가 아니면 배율을 바꾸지 않는다");
        }

        [Test]
        public void OtherLayersStillAppearOverTheIntro()
        {
            ExhibitionLayer layer = NewLayer(1, false);

            layer.Apply(0, 0, _camera);
            Assert.That(layer.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(0).Within(.0001f));
            Assert.That(layer.transform.localPosition.y, Is.EqualTo(-.18f).Within(.0001f));

            layer.Apply(10, 0, _camera);
            Assert.That(layer.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(1).Within(.0001f));
            Assert.That(layer.transform.localPosition, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void SkippedIntroStillFollowsTheTransitionParallax()
        {
            ExhibitionLayer layer = NewLayer(1, true);

            layer.Apply(0, 2, _camera);

            Assert.That(layer.transform.localPosition.x, Is.EqualTo(2 * .015f).Within(.0001f));
        }
    }
}
