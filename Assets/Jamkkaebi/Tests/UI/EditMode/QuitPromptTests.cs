using System.Linq;
using Jamkkaebi.Scripts.UI.Common;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>뒤로 가기로 뜨는 종료 묻기 창(<see cref="QuitPrompt"/>)의 모양과 열고 닫기를 검사합니다.</summary>
    public sealed class QuitPromptTests
    {
        private QuitPrompt _prompt;

        [SetUp]
        public void SetUp() => _prompt = QuitPrompt.Create(null);

        [TearDown]
        public void TearDown()
        {
            if (_prompt) Object.DestroyImmediate(_prompt.gameObject);
        }

        [Test]
        public void Create_PutsTheCanvasAboveEveryScreen()
        {
            var canvas = _prompt.GetComponent<Canvas>();

            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay), "셸 캔버스를 끈 미니게임에서도 보인다");
            Assert.That(canvas.sortingOrder, Is.EqualTo(QuitPrompt.SortingOrder));
            Assert.That(QuitPrompt.SortingOrder, Is.GreaterThan(2000), "타이틀(2000)보다 위");
            Assert.That(_prompt.GetComponent<GraphicRaycaster>(), Is.Not.Null, "뒤의 화면 누르기를 막는다");
            Assert.That(_prompt.IsOpen, Is.False, "처음에는 닫혀 있다");
        }

        [Test]
        public void Open_AsksWithCancelOnTheLeftAndQuitOnTheRight()
        {
            _prompt.Open();

            Transform popup = _prompt.transform.Find(QuitPrompt.PopupName);
            Assert.That(popup, Is.Not.Null);
            string[] texts = popup.GetComponentsInChildren<TMP_Text>(true).Select(text => text.text).ToArray();
            CollectionAssert.Contains(texts, QuitPrompt.Title);
            CollectionAssert.Contains(texts, QuitPrompt.Message);
            Button cancel = Find("Cancel").GetComponent<Button>();
            Button quit = Find("Quit").GetComponent<Button>();
            Assert.That(cancel.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(QuitPrompt.CancelCaption));
            Assert.That(quit.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(QuitPrompt.QuitCaption));
            TMP_Text message = Find("Message").GetComponent<TMP_Text>();
            Assert.That(message.fontSize, Is.EqualTo(cancel.GetComponentInChildren<TMP_Text>().fontSize), "본문은 버튼 글자와 같은 크기");
            Assert.That(message.fontSize, Is.EqualTo(CommonPopup.ButtonTextSize));
            Assert.That(((RectTransform)cancel.transform).anchoredPosition.x,
                Is.LessThan(((RectTransform)quit.transform).anchoredPosition.x), "그만두는 버튼이 왼쪽");
            Button close = popup.GetComponentsInChildren<Button>(true).First(button => button.name == "Close");
            Assert.That(close.gameObject.activeSelf, Is.False, "'취소'가 X와 같아 X는 두지 않는다");
        }

        [Test]
        public void Open_PutsTheMessageBelowTheSharedSpotButKeepsTheButtons()
        {
            _prompt.Open();

            var message = (RectTransform)Find("Message");
            var cancel = (RectTransform)Find("Cancel");
            Assert.That(message.anchoredPosition.y, Is.EqualTo(-(CommonPopup.MessageTop + QuitPrompt.MessageDrop)).Within(.01f),
                "본문은 공용 자리보다 20 아래");
            // 버튼 자리는 본문 길이로만 정해진다(내린 거리와 무관). 한 줄이라 공용 문장형 팝업의 자리와 같다.
            Assert.That(-cancel.anchoredPosition.y, Is.EqualTo(CommonPopup.ButtonTopBelow(message.GetComponent<TMP_Text>())).Within(.01f),
                "버튼 자리는 그대로");
            Assert.That(-message.anchoredPosition.y + message.sizeDelta.y, Is.LessThanOrEqualTo(-cancel.anchoredPosition.y + .01f),
                "글 상자가 버튼 위 끝을 넘지 않는다");
        }

        [Test]
        public void Toggle_ClosesWhenOpenAndOpensWhenClosed()
        {
            _prompt.Toggle();
            Assert.That(_prompt.IsOpen, Is.True, "한 번 누르면 연다");

            _prompt.Toggle();
            Assert.That(_prompt.IsOpen, Is.False, "열려 있을 때 다시 누르면 닫는다");
            Assert.That(_prompt.transform.Find(QuitPrompt.PopupName), Is.Null);
        }

        [Test]
        public void Cancel_ClosesThePopup()
        {
            _prompt.Open();

            Find("Cancel").GetComponent<Button>().onClick.Invoke();

            Assert.That(_prompt.IsOpen, Is.False);
        }

        [Test]
        public void Ensure_OutsidePlayMode_DoesNotCreateTheAppPrompt()
        {
            Assert.That(QuitPrompt.Ensure(null), Is.Null, "EditMode 테스트에서는 씬 밖에 남는 창을 만들지 않는다");
            Assert.That(QuitPrompt.Current, Is.Null);
        }

        private Transform Find(string name) =>
            _prompt.GetComponentsInChildren<Transform>(true).First(child => child.name == name);
    }
}
