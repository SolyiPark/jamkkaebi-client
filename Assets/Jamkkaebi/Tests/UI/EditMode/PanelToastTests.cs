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
        public void LongTextBreaksAtTheSentenceEndKeepingItsSize()
        {
            const string notice = "추가 파일을 받기 시작했어요. 다음에 앱을 켤 때부터 써요.";
            var toast = Create();
            toast.Show(notice);
            TMP_Text text = toast.Rect.GetComponentInChildren<TMP_Text>();
            Assert.That(text.text, Is.EqualTo("추가 파일을 받기 시작했어요.\n다음에 앱을 켤 때부터 써요."), "문장 끝에서 두 줄로 나눈다");
            Assert.That(toast.ShownText, Is.EqualTo(notice), "보여 주는 글은 원래 안내 그대로다");
            Assert.That(text.enableAutoSizing, Is.False, "글자를 줄이지 않는다");
            Assert.That(text.fontSize, Is.EqualTo(40));
            Assert.That(toast.Rect.sizeDelta.y, Is.GreaterThan(PanelToast.Height), "두 줄만큼 캡슐이 높아진다");
            Assert.That(toast.Rect.sizeDelta.x, Is.LessThan(DesignUI.Width - 96), "두 줄로 나누면 캡슐이 화면보다 좁다");
            text.ForceMeshUpdate();
            Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + .5f), "긴 줄도 글자 칸 안에 들어간다");
            Assert.That(text.textBounds.size.y, Is.LessThanOrEqualTo(toast.Rect.sizeDelta.y), "두 줄이 캡슐 높이 안에 들어간다");

            // 다음 안내가 짧으면 한 줄 캡슐로 돌아온다
            toast.Show("저장했어요");
            Assert.That(text.text, Is.EqualTo("저장했어요"));
            Assert.That(toast.Rect.sizeDelta.y, Is.EqualTo(PanelToast.Height));
        }

        [Test]
        public void LongTextWithoutSentenceEndBreaksAtASpace()
        {
            var toast = Create();
            toast.Show("추가 파일을 받기 시작했으니 다음에 앱을 켤 때부터 새 대사 모델로 바뀌어요");
            TMP_Text text = toast.Rect.GetComponentInChildren<TMP_Text>();
            Assert.That(text.text, Does.Contain("\n"), "띄어쓰기에서 두 줄로 나눈다");
            Assert.That(text.text.Replace("\n", " "), Is.EqualTo(toast.ShownText), "단어 중간을 끊지 않는다");
            Assert.That(text.enableAutoSizing, Is.False);
        }

        [Test]
        public void TextThatCannotBreakShrinksInsideTheWidestCapsule()
        {
            var toast = Create();
            toast.Show(new string('가', 40));
            TMP_Text text = toast.Rect.GetComponentInChildren<TMP_Text>();
            Assert.That(toast.Rect.sizeDelta.x, Is.EqualTo(DesignUI.Width - 96), "캡슐은 화면 양옆 여백 안에서 가장 넓다");
            Assert.That(text.enableAutoSizing, Is.True, "나눌 자리가 없으면 글자를 줄여 맞춘다");
        }
    }
}
