using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>창 아래 토스트가 긴 안내도 화면 안의 캡슐에 담는지 확인한다.</summary>
    public sealed class PanelToastTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private const string FontPath = "Assets/Jamkkaebi/Fonts/TMP/Pretendard-Medium SDF.asset";

        // 실제 앱 글꼴로 너비를 잰다
        private PanelToast Create() =>
            new PanelToast((RectTransform)_root.transform, UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath));

        [Test]
        public void ShortTextKeepsItsSizeAndFitsTheCapsule()
        {
            var toast = Create();
            toast.Show("저장했어요");
            TMP_Text text = toast.Rect.GetComponentInChildren<TMP_Text>();
            Assert.That(text.enableAutoSizing, Is.False);
            Assert.That(text.fontSize, Is.EqualTo(40));
            Assert.That(toast.Rect.sizeDelta.x, Is.LessThan(DesignUI.Width - 96));
        }

        [Test]
        public void LongTextShrinksInsideTheWidestCapsule()
        {
            var toast = Create();
            toast.Show("추가 파일을 받기 시작했어요. 다음에 앱을 켤 때부터 써요.");
            TMP_Text text = toast.Rect.GetComponentInChildren<TMP_Text>();
            Assert.That(toast.Rect.sizeDelta.x, Is.EqualTo(DesignUI.Width - 96), "캡슐은 화면 양옆 여백 안에서 가장 넓다");
            Assert.That(text.enableAutoSizing, Is.True, "글자를 줄여 캡슐 안에 맞춘다");
            Assert.That(text.rectTransform.rect.width, Is.LessThan(toast.Rect.sizeDelta.x), "글자 칸은 캡슐 좌우 여백 안쪽이다");
            text.ForceMeshUpdate();
            Assert.That(text.fontSize, Is.LessThan(40).And.AtLeast(26), "줄인 글자 크기");
            Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + .5f), "글자가 글자 칸 안에 들어간다");

            // 다음 안내가 짧으면 원래 크기로 돌아온다.
            toast.Show("저장했어요");
            Assert.That(text.enableAutoSizing, Is.False);
            Assert.That(text.fontSize, Is.EqualTo(40));
        }
    }
}
