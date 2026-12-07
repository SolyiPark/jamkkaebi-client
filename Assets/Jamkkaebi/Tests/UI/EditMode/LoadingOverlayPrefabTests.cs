using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 공용 로딩 화면 프리팹(Resources/LoadingOverlay)이 런타임에 불러올 수 있는 자리에 있고, 화면 구성이 연결되어 있는지 확인한다.
    /// 프리팹은 메뉴 Jamkkaebi/Loading/Build Loading Overlay로 만든다.
    /// </summary>
    public sealed class LoadingOverlayPrefabTests
    {
        private LoadingOverlay _prefab;
        private SerializedObject _serialized;

        [SetUp]
        public void SetUp()
        {
            _prefab = Resources.Load<LoadingOverlay>(LoadingOverlay.ResourcePath);
            Assert.That(_prefab, Is.Not.Null, "Resources/LoadingOverlay 프리팹이 없다");
            _serialized = new SerializedObject(_prefab);
        }

        private T Field<T>(string name) where T : Object
        {
            var value = _serialized.FindProperty(name).objectReferenceValue as T;
            Assert.That(value, Is.Not.Null, $"{name}이 연결되어 있지 않다");
            return value;
        }

        [Test]
        public void DrawsAboveEveryOtherScreen()
        {
            var canvas = Field<Canvas>("_canvas");
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(canvas.sortingOrder, Is.GreaterThan(100), "미니게임 Overlay(100)보다 위여야 한다");
            Assert.That(canvas.GetComponent<GraphicRaycaster>(), Is.Not.Null, "입력을 막으려면 레이캐스터가 있어야 한다");
            Assert.That(Field<CanvasGroup>("_group").alpha, Is.EqualTo(0f), "처음에는 보이지 않는다");
        }

        [Test]
        public void DimCoversTheWholeScreenAndCatchesTouches()
        {
            Image dim = _prefab.transform.Find("Dim").GetComponent<Image>();
            Assert.That(dim.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(dim.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(dim.raycastTarget, Is.True, "뒤 화면으로 입력이 새지 않는다");
        }

        [Test]
        public void DokkaebiUsesTheWaveShader()
        {
            var dokkaebi = Field<Image>("_dokkaebi");
            Assert.That(dokkaebi.sprite, Is.Not.Null);
            Assert.That(dokkaebi.material, Is.Not.Null);
            Assert.That(dokkaebi.material.shader.name, Is.EqualTo("Jamkkaebi/UI/WaveFill"));
            Assert.That(dokkaebi.raycastTarget, Is.False);
        }

        [Test]
        public void MessageFontHasTheDefaultText()
        {
            var message = Field<TMP_Text>("_message");
            Assert.That(message.text, Is.EqualTo(LoadingOverlay.DefaultMessage));
            Assert.That(message.font, Is.Not.Null);
            Assert.That(message.font.name, Does.StartWith("KingSejongInstitute-Bold"));
            bool hasAll = message.font.HasCharacters(LoadingOverlay.DefaultMessage, out List<char> missing);
            Assert.That(hasAll, Is.True, "정적 아틀라스에 없는 글자: " + (missing == null ? "" : new string(missing.ToArray())));
        }
    }
}
