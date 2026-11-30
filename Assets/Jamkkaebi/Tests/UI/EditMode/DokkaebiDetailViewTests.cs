using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Exhibition;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 도깨비 상세 화면의 말풍선이 대사 길이에 맞춰 늘어나고 글자를 줄이는지 확인한다.
    /// 홈 캔버스의 기준 크기(540×960)로 판을 세우고 글자 배치를 직접 계산시켜 본다. 실제 기기의 글꼴 렌더링을 대신하지 않는다.
    /// </summary>
    public sealed class DokkaebiDetailViewTests
    {
        // 패키지 자료에서 가장 긴 종류의 대사: 고정 이야기는 최대 64자다.
        private const string LongestStory = "어흠, 처음엔 나무, 1434년부턴 철, 그 뒤엔 구리로 만들었어. 지금은 국립중앙박물관에 있지. 어때, 대단하지?";
        private const string ShortLine = "어흠, 왔구나.";
        private const float ScreenWidth = 540, ScreenHeight = 960;

        private GameObject _canvas;
        private DokkaebiDetailView _view;
        private RectTransform _bubble;

        [SetUp]
        public void SetUp()
        {
            Assume.That(LongestStory.Length, Is.EqualTo(64));
            _canvas = new GameObject("Canvas", typeof(RectTransform));
            var rect = (RectTransform)_canvas.transform;
            rect.sizeDelta = new Vector2(ScreenWidth, ScreenHeight);
            _view = new DokkaebiDetailView(rect, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            _view.Render(new DokkaebiDetailData(2, "달빛", Clarity.Clear, "선명", "요약", true, true, false));
            _bubble = (RectTransform)_view.BubbleLabel.transform.parent;
            Assume.That(_bubble.rect.height, Is.EqualTo(ScreenHeight * DokkaebiDetailView.BubbleHeight).Within(.5f), "판 크기가 잡혀 있어야 한다");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_canvas);

        /// <summary>말풍선 글자를 지금 칸 크기에 실제로 배치해 본 결과.</summary>
        private TextGenerator Generate()
        {
            Text label = _view.BubbleLabel;
            var generator = new TextGenerator();
            Assert.That(generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)), Is.True);
            return generator;
        }

        [Test]
        public void BubbleShowsPlainTextSoNicknamesAreNeverReadAsMarkup()
        {
            Assert.That(_view.BubbleLabel.supportRichText, Is.False);

            _view.ShowLine("<b>달토끼</b>, 왔구나.");

            Assert.That(_view.BubbleLabel.text, Is.EqualTo("<b>달토끼</b>, 왔구나."));
            Assert.That(Generate().characterCountVisible, Is.EqualTo(_view.BubbleLabel.text.Length), "꺾쇠도 글자로 그린다");
        }

        [Test]
        public void ShortLineKeepsTheBubbleAndTheFontAsTheyWere()
        {
            _view.ShowLine(ShortLine);

            Assert.That(_bubble.rect.height, Is.EqualTo(ScreenHeight * DokkaebiDetailView.BubbleHeight).Within(.5f));
            TextGenerator generator = Generate();
            Assert.That(generator.fontSizeUsedForBestFit, Is.EqualTo(DokkaebiDetailView.BubbleFontSize));
            Assert.That(generator.characterCountVisible, Is.EqualTo(ShortLine.Length));

            _view.ShowWaiting();
            Assert.That(_bubble.rect.height, Is.EqualTo(ScreenHeight * DokkaebiDetailView.BubbleHeight).Within(.5f));
        }

        [Test]
        public void LongestStoryGrowsTheBubbleFirstAndIsNotCutOff()
        {
            _view.ShowLine(LongestStory);

            float height = _bubble.rect.height;
            Assert.That(height, Is.GreaterThan(ScreenHeight * DokkaebiDetailView.BubbleHeight + 1), "먼저 말풍선을 늘린다");
            Assert.That(height, Is.LessThanOrEqualTo(ScreenHeight * DokkaebiDetailView.MaxBubbleHeight + .5f), "한도를 넘지 않는다");
            Assert.That(_bubble.anchorMax.y, Is.EqualTo(.92f).Within(.0001f), "위쪽(머리띠 아래)은 그대로 두고 아래로 늘린다");
            Assert.That(_bubble.offsetMax.y, Is.Zero);

            TextGenerator generator = Generate();
            Assert.That(generator.characterCountVisible, Is.EqualTo(LongestStory.Length), "가장 긴 고정 이야기 대사가 잘리지 않는다");
            Assert.That(generator.fontSizeUsedForBestFit,
                Is.InRange(DokkaebiDetailView.MinBubbleFontSize, DokkaebiDetailView.BubbleFontSize));
        }

        [Test]
        public void BubbleShrinksBackForTheNextShortLineAndWhenHidden()
        {
            _view.ShowLine(LongestStory);
            _view.ShowLine(ShortLine);
            Assert.That(_bubble.rect.height, Is.EqualTo(ScreenHeight * DokkaebiDetailView.BubbleHeight).Within(.5f));

            _view.ShowLine(LongestStory);
            _view.ShowLine(null);
            Assert.That(_view.BubbleVisible, Is.False);
            Assert.That(_bubble.offsetMin.y, Is.Zero);
        }
    }
}
