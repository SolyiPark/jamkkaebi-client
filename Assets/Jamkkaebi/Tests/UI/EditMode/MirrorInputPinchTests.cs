using System.Collections.Generic;
using System.Reflection;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>첫 손가락의 끌기 대상이 두 손가락 제스처를 받으면 두 번째 손가락을 잡아 가운데·거리 비를 알리는지 확인한다.</summary>
    public sealed class MirrorInputPinchTests
    {
        private sealed class Pinchable : MonoBehaviour, IMirrorPinchHandler, IDragHandler
        {
            public readonly List<(Vector2 previous, Vector2 center, float scale)> Pinches = new List<(Vector2, Vector2, float)>();
            public int Drags;
            public void OnMirrorPinch(Vector2 previousCenter, Vector2 center, float scale) => Pinches.Add((previousCenter, center, scale));
            public void OnDrag(PointerEventData eventData) => Drags++;
        }

        private sealed class DragOnly : MonoBehaviour, IDragHandler
        {
            public void OnDrag(PointerEventData eventData) { }
        }

        private GameObject _bridge, _scene, _target;
        private RenderTexture _texture;
        private MirrorInput _input;
        private PointerEventData _first;

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        // 입력 표면 108×240(가운데가 원점)과 같은 크기의 렌더 텍스처라 텍스처 좌표 = 화면 좌표 + (54, 120)이다.
        private static PointerEventData Finger(int id, float x, float y) =>
            new PointerEventData(null) { pointerId = id, position = new Vector2(x - 54, y - 120), button = PointerEventData.InputButton.Left };

        private void Build<T>() where T : MonoBehaviour
        {
            _bridge = new GameObject("Bridge", typeof(RectTransform));
            ((RectTransform)_bridge.transform).sizeDelta = new Vector2(108, 240);
            _input = _bridge.AddComponent<MirrorInput>();
            _scene = new GameObject("Scene");
            var camera = _scene.AddComponent<Camera>();
            _texture = new RenderTexture(108, 240, 0);
            camera.targetTexture = _texture;
            var root = _scene.AddComponent<MirrorSceneRoot>();
            root.sceneCamera = camera;
            root.uiRaycasters = new GraphicRaycaster[0];
            _input.Bind(root);
            _target = new GameObject("Target");
            _target.AddComponent<T>();
            // 첫 손가락은 (50, 100)을 누른 채다.
            _first = new PointerEventData(null) { pointerId = 0, position = new Vector2(50, 100), eligibleForClick = true };
            SetField(_input, "pointer", (int?)0);
            SetField(_input, "forwarded", _first);
            SetField(_input, "dragged", _target);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_bridge);
            Object.DestroyImmediate(_scene);
            Object.DestroyImmediate(_target);
            if (_texture) Object.DestroyImmediate(_texture);
        }

        [Test]
        public void ASecondFingerTurnsDragsIntoPinches()
        {
            Build<Pinchable>();
            var pinchable = _target.GetComponent<Pinchable>();

            _input.OnPointerDown(Finger(1, 50, 140));
            Assert.That(_first.eligibleForClick, Is.False, "두 번째 손가락이 닿으면 누르기는 취소된다");

            _input.OnDrag(Finger(1, 50, 180));

            Assert.That(pinchable.Pinches, Has.Count.EqualTo(1));
            var pinch = pinchable.Pinches[0];
            Assert.AreEqual(new Vector2(50, 120), pinch.previous);
            Assert.AreEqual(new Vector2(50, 140), pinch.center);
            Assert.AreEqual(2, pinch.scale, .0001f, "거리 40 → 80");
            Assert.That(pinchable.Drags, Is.Zero, "두 손가락 동안 끌기는 보내지 않는다");

            // 두 번째 손가락을 떼면 그 손가락은 더 알리지 않는다.
            _input.OnPointerUp(Finger(1, 50, 180));
            _input.OnDrag(Finger(1, 50, 200));
            Assert.That(pinchable.Pinches, Has.Count.EqualTo(1));
        }

        [Test]
        public void TargetsWithoutPinchKeepIgnoringOtherFingers()
        {
            Build<DragOnly>();

            _input.OnPointerDown(Finger(1, 50, 140));

            Assert.That(_first.eligibleForClick, Is.True, "두 손가락을 받지 않는 대상은 그대로다");
            Assert.That(typeof(MirrorInput).GetField("second", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_input), Is.Null);
        }
    }
}
