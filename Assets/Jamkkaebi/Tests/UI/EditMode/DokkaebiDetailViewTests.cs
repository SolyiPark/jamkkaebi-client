using System;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 도깨비 상세 화면의 배치를 확인한다: 말풍선이 대사 길이에 맞춰 위로 늘고 꼬리 비율을 지키는지, 판이 사용자가 짚은 높이까지 올라오고
    /// 판 안의 내용이 판의 회색 장식선에 닿지 않는지, 도깨비 자리가 칩과 판 사이에 있는지, 게이지·남은 시간 줄이 작업대와 같은 글인지.
    /// 9:16 캔버스(540×960)로 판을 세우고 글자 배치를 직접 계산시켜 본다. 실제 기기의 글꼴 렌더링을 대신하지 않는다.
    /// </summary>
    public sealed class DokkaebiDetailViewTests
    {
        // 패키지 자료에서 가장 긴 종류의 대사: 고정 이야기는 최대 64자다.
        private const string LongestStory = "어흠, 처음엔 나무, 1434년부턴 철, 그 뒤엔 구리로 만들었어. 지금은 국립중앙박물관에 있지. 어때, 대단하지?";
        private const string ShortLine = "어흠, 왔구나.";
        private const float ScreenWidth = 540, ScreenHeight = 960;
        // 작업대 패널(WorkbenchPanel)의 회색 장식선은 판 왼쪽·오른쪽 끝에서 안으로 54~64px, 위에서 55~64px에 있다. 판은 x 15, 너비 1051.
        private const float GrayLineInner = 64;
        private const float PanelLeft = 15, PanelWidth = 1051;
        private static readonly DateTime Now = new DateTime(2026, 12, 6, 3, 0, 0, DateTimeKind.Utc);

        private GameObject _canvas;
        private DokkaebiDetailView _view;
        private RectTransform _bubble;
        private RectTransform _design;
        private Material _outline;
        private readonly System.Collections.Generic.List<Object> _created = new System.Collections.Generic.List<Object>();

        private static DokkaebiDetailData Data(Clarity? clarity = Clarity.Clear, DateTime? changesAt = null, bool ask = true,
            bool listen = true) =>
            new DokkaebiDetailData(2, "달빛", 0, clarity, clarity.HasValue ? WorkbenchText.ClarityName(clarity.Value) : "–",
                clarity.HasValue ? new IntimacyGauge(1, 2, 3) : (IntimacyGauge?)null, changesAt, ask, listen, clarity != Clarity.Clear);

        [SetUp]
        public void SetUp()
        {
            Assume.That(LongestStory.Length, Is.EqualTo(64));
            _canvas = new GameObject("Canvas", typeof(RectTransform));
            var rect = (RectTransform)_canvas.transform;
            rect.sizeDelta = new Vector2(ScreenWidth, ScreenHeight);
            Build(null);
        }

        [TearDown]
        public void TearDown()
        {
            _view?.Destroy();
            Object.DestroyImmediate(_canvas);
            foreach (var item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        private void Build(HomeHudArt art)
        {
            _view?.Destroy();
            _view = new DokkaebiDetailView((RectTransform)_canvas.transform, art);
            _view.Render(Data(), Now);
            _bubble = _view.Bubble;
            _design = (RectTransform)_view.Panel.parent;
        }

        /// <summary>시안 px 판(왼쪽 위 원점, 아래로 +)에서 그 사각형이 차지하는 범위.</summary>
        private Rect DesignRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 min = _design.InverseTransformPoint(corners[0]), max = _design.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, -max.y, max.x, -min.y);
        }

        /// <summary>말풍선 아래 끝(꼬리 끝, 시안 px).</summary>
        private float BubbleBottom => DesignRect(_bubble).yMax;

        // ---------- 말풍선 ----------

        [Test]
        public void BubbleShowsPlainTextSoNicknamesAreNeverReadAsMarkup()
        {
            Assert.That(_view.BubbleLabel.richText, Is.False);

            _view.ShowLine("<b>달토끼</b>, 왔구나.");

            Assert.That(_view.BubbleLabel.text, Is.EqualTo("<b>달토끼</b>, 왔구나."));
            // TMP는 위에 Canvas가 있어야 글자를 배치한다. 크기를 바꾸지 않는 월드 공간 Canvas를 이 검사에서만 붙인다.
            _canvas.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _view.BubbleLabel.ForceMeshUpdate(true, true);
            Assert.That(_view.BubbleLabel.textInfo.characterCount, Is.EqualTo(_view.BubbleLabel.text.Length), "꺾쇠도 글자로 그린다");
        }

        [Test]
        public void ShortLineKeepsTheSmallestBubbleAndTheFont()
        {
            _view.ShowLine(ShortLine);

            Assert.That(_bubble.rect.height, Is.EqualTo(DokkaebiDetailView.BubbleMinHeight).Within(.5f));
            Assert.That(_view.BubbleLabel.enableAutoSizing, Is.False);
            Assert.That(_view.BubbleLabel.fontSize, Is.EqualTo(DokkaebiDetailView.BubbleFontSize));

            _view.ShowWaiting();
            Assert.That(_bubble.rect.height, Is.EqualTo(DokkaebiDetailView.BubbleMinHeight).Within(.5f));
        }

        [Test]
        public void LongLineGrowsTheBubbleUpwardAndKeepsTheTailOverTheHead()
        {
            _view.ShowLine(ShortLine);
            float bottom = BubbleBottom;

            _view.ShowLine(LongestStory + " " + LongestStory);

            Assert.That(_bubble.rect.height, Is.GreaterThan(DokkaebiDetailView.BubbleMinHeight + 1), "긴 대사는 말풍선을 늘린다");
            Assert.That(_bubble.rect.height, Is.LessThanOrEqualTo(_view.MaxBubbleHeight + .5f), "칩 아래 한도를 넘지 않는다");
            Assert.That(BubbleBottom, Is.EqualTo(bottom).Within(.5f), "꼬리 끝(머리 위)은 그대로이고 위로 늘어난다");
        }

        [Test]
        public void LineTooLongForTheLimitShrinksTheFontInsteadOfSpilling()
        {
            string tooLong = string.Concat(LongestStory, LongestStory, LongestStory, LongestStory, LongestStory, LongestStory);

            _view.ShowLine(tooLong);

            Assert.That(_bubble.rect.height, Is.EqualTo(_view.MaxBubbleHeight).Within(.5f));
            Assert.That(_view.BubbleLabel.enableAutoSizing, Is.True);
            Assert.That(_view.BubbleLabel.fontSizeMin, Is.EqualTo(DokkaebiDetailView.MinBubbleFontSize));
        }

        [Test]
        public void BubbleShrinksBackForTheNextShortLineAndHidesWhenSilent()
        {
            _view.ShowLine(string.Concat(LongestStory, LongestStory, LongestStory));
            _view.ShowLine(ShortLine);
            Assert.That(_bubble.rect.height, Is.EqualTo(DokkaebiDetailView.BubbleMinHeight).Within(.5f));
            Assert.That(_view.BubbleLabel.enableAutoSizing, Is.False);

            _view.ShowLine(null);
            Assert.That(_view.BubbleVisible, Is.False);
        }

        [Test]
        public void BubbleArtIsSplitAtTheTailSoOnlyTheBodyStretches()
        {
            Build(Art());
            _view.ShowLine(LongestStory);

            Image left = _bubble.Find("Left").GetComponent<Image>();
            Image right = _bubble.Find("Right").GetComponent<Image>();
            Assert.That(left.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(right.type, Is.EqualTo(Image.Type.Sliced));
            // 테두리 순서 (왼, 아래, 오른, 위). 꼬리 쪽 21px과 아래 44px(모서리와 꼬리)은 늘지 않는다.
            Assert.That(left.sprite.border, Is.EqualTo(new Vector4(30, 44, 21, 30)));
            Assert.That(right.sprite.border, Is.EqualTo(new Vector4(21, 44, 30, 30)));
            Assert.That(left.sprite.rect.width + right.sprite.rect.width, Is.EqualTo(274), "그림 전체를 둘로 나눈다");
            Assert.That(left.sprite.rect.width, Is.EqualTo(131), "꼬리 가운데에서 나눈다");
            Assert.That(left.pixelsPerUnitMultiplier, Is.EqualTo(1 / DokkaebiDetailView.BubbleArtScale));
            Assert.That(right.pixelsPerUnitMultiplier, Is.EqualTo(1 / DokkaebiDetailView.BubbleArtScale),
                "꼬리와 모서리는 같은 배율로 커져 원래 비율을 지킨다");
            Assert.That(DesignRect(left.rectTransform).xMax, Is.EqualTo(540).Within(.5f), "꼬리가 화면 가운데(도깨비 머리 위)에 온다");
            Assert.That(DesignRect(right.rectTransform).xMin, Is.EqualTo(540).Within(.5f));
        }

        // ---------- 판과 도깨비 자리 ----------

        [Test]
        public void PanelAndItsRowsSitWhereTheUserPlacedThemOnATallPhone()
        {
            // 2026-12-06 사용자가 캡처로 정한 자리(1080×2400, 위에서 시안 px): 판 위 끝 약 1536, 도깨비 발 약 1363,
            // 게이지 테두리 1786~1843, 선택지 1905~2010, 남은 시간 기준선 약 2104, 작업대 버튼 가운데 약 2200.
            Assume.That(Screen.safeArea.yMin, Is.Zero, "아래 안전 영역이 없는 에디터 화면 기준");
            Assume.That(Screen.safeArea.yMax, Is.EqualTo(Screen.height), "위 안전 영역이 없는 에디터 화면 기준");
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(ScreenWidth, ScreenWidth * 2400 / 1080);
            _view.Render(Data(Clarity.Clear, Now + TimeSpan.FromDays(2)), Now);
            _view.SetReveal(1);

            Assert.That(_design.rect.height, Is.EqualTo(2400).Within(.5f));
            Assert.That(DesignRect(_view.Panel).yMin, Is.EqualTo(1536).Within(10));
            Assert.That(_view.FeetFromTop * 2400, Is.EqualTo(1363).Within(30), "도깨비는 판을 올리기 전 자리 그대로다");
            Rect frame = DesignRect((RectTransform)_view.Panel.Find("Intimacy/IntimacyFrame"));
            Assert.That(frame.yMin, Is.EqualTo(1786).Within(5));
            Assert.That(frame.yMax, Is.EqualTo(1843).Within(5));
            Rect ask = DesignRect((RectTransform)_view.AskStatusButton.transform);
            Assert.That(ask.yMin, Is.EqualTo(1905).Within(5));
            Assert.That(ask.height, Is.EqualTo(105).Within(3));
            Assert.That(DesignRect(_view.CountdownLabel.rectTransform).center.y, Is.EqualTo(2104).Within(5));
            Assert.That(_view.CountdownLabel.fontSize, Is.EqualTo(33.33f).Within(.01f), "작업대와 같은 크기");
            Assert.That(DesignRect((RectTransform)_view.WorkbenchButton.transform).center.y, Is.EqualTo(2200).Within(5));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PanelContentStaysClearOfTheGrayBorder(bool withArt)
        {
            if (withArt) Build(Art());
            _view.Render(Data(Clarity.Faded, Now + TimeSpan.FromDays(2)), Now);

            Rect panel = DesignRect(_view.Panel);
            float left = PanelLeft + GrayLineInner, right = PanelLeft + PanelWidth - GrayLineInner, top = panel.yMin + GrayLineInner;
            var parts = new[]
            {
                (RectTransform)_view.Panel.Find("Intimacy/IntimacyFrame"), (RectTransform)_view.AskStatusButton.transform,
                (RectTransform)_view.ListenStoryButton.transform, (RectTransform)_view.WorkbenchButton.transform
            };
            foreach (var part in parts)
            {
                Rect rect = DesignRect(part);
                Assert.That(rect.xMin, Is.GreaterThan(left + 40), part.name + "의 왼쪽이 회색선에서 떨어져 있다");
                Assert.That(rect.xMax, Is.LessThan(right - 40), part.name + "의 오른쪽이 회색선에서 떨어져 있다");
                Assert.That(rect.yMin, Is.GreaterThan(top + 40), part.name + "이 위 회색선 아래에 있다");
                Assert.That(rect.yMax, Is.LessThan(panel.yMax), part.name + "이 판 안에 있다");
            }
            // 게이지 위 글자 줄: 글자 상자는 기준선이 가운데다. 기준선에서 글자 크기만큼 위도 회색선에서 떨어져 있어야 한다.
            foreach (string label in new[] { "IntimacyLabel", "CareLabel" })
            {
                var text = _view.Panel.Find("Intimacy/" + label).GetComponent<TMPro.TMP_Text>();
                Assert.That(DesignRect(text.rectTransform).center.y - text.fontSize, Is.GreaterThan(top + 40), label + "이 위 회색선 아래에 있다");
            }
            Rect choices = DesignRect((RectTransform)_view.AskStatusButton.transform);
            Rect workbench = DesignRect((RectTransform)_view.WorkbenchButton.transform);
            Rect frame = DesignRect((RectTransform)_view.Panel.Find("Intimacy/IntimacyFrame"));
            float countdown = DesignRect(_view.CountdownLabel.rectTransform).center.y;
            Assert.That(workbench.yMin, Is.GreaterThan(choices.yMax), "작업대 버튼은 선택지 아래 줄이다");
            Assert.That(choices.yMin, Is.GreaterThan(frame.yMax), "선택지는 게이지 아래 줄이다");
            Assert.That(countdown, Is.GreaterThan(choices.yMax).And.LessThan(workbench.yMin), "남은 시간은 작업대처럼 작업대 버튼 바로 위 줄이다");
            Assert.That(workbench.yMax, Is.LessThan(panel.yMin + _view.Panel.rect.height - 40), "작업대 버튼은 판 아래 여백 위에 있다");
        }

        [Test]
        public void SpiritStandsBetweenTheChipAndThePanelWithTheBubbleAboveItsHead()
        {
            _view.ShowLine(ShortLine);
            float height = _design.rect.height;
            float feet = _view.FeetFromTop * height;
            float head = feet - DokkaebiDetailView.BodyFraction * height;
            Rect panel = DesignRect(_view.Panel);
            Rect chip = DesignRect((RectTransform)_view.ClarityLabel.transform.parent);

            Assert.That(feet, Is.LessThan(panel.yMin), "발이 판보다 위에 있어 가려지지 않는다");
            Assert.That(BubbleBottom, Is.LessThanOrEqualTo(head + .5f), "꼬리 끝은 머리 위에 있다");
            Assert.That(DesignRect(_bubble).yMin, Is.GreaterThan(chip.yMax), "말풍선은 칩 아래에 있다");
            // 짧은 대사의 말풍선과 몸통을 한 덩이로 보고, 칩 아래 무대(칩 아래 30)와 판 사이 가운데에 둔다.
            float groupTop = DesignRect(_bubble).yMin;
            Assert.That((groupTop + feet) / 2, Is.EqualTo((chip.yMax + 30 + panel.yMin) / 2).Within(5),
                "말풍선과 도깨비가 칩과 판 사이 가운데에 선다");
        }

        // ---------- 글 ----------

        [Test]
        public void CountdownIsTheWorkbenchLineAndTicks()
        {
            DateTime changesAt = Now + new TimeSpan(2, 3, 15, 0);
            _view.Render(Data(Clarity.Clear, changesAt), Now);
            Assert.That(_view.CountdownLabel.text, Is.EqualTo(WorkbenchText.ClarityCountdown(Clarity.Faded, changesAt - Now)));
            Assert.That(_view.CountdownLabel.text, Is.EqualTo("흐릿 상태까지 2일 03:15"));

            _view.Tick(Now + TimeSpan.FromDays(2), 1);
            Assert.That(_view.CountdownLabel.text, Is.EqualTo("흐릿 상태까지 03:15:00"));

            _view.Render(Data(Clarity.Resealed, changesAt, ask: false, listen: false), Now);
            Assert.That(_view.CountdownLabel.text, Is.Empty, "재봉인은 작업대처럼 쓰지 않는다");
        }

        [Test]
        public void GaugeShowsTheWorkbenchLevelAndCountOrUnknown()
        {
            Assert.That(_view.IntimacyLevelLabel.text, Is.EqualTo("1단계"));
            Assert.That(_view.IntimacyCountLabel.text, Is.EqualTo("2/3"));

            _view.Render(Data(null), Now);
            Assert.That(_view.IntimacyLevelLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown), "모르는 값을 0으로 채우지 않는다");
            Assert.That(_view.IntimacyCountLabel.text, Is.EqualTo(DokkaebiDetailData.Unknown));
            Assert.That(_view.Panel.Find("Intimacy/IntimacyFill"), Is.Null, "모르면 막대를 채우지 않는다");
            Assert.That(_view.Panel.GetComponentsInChildren<Transform>(true), Has.Exactly(1).Matches<Transform>(t => t.name == "Intimacy"),
                "다시 그리면 앞의 게이지를 지운다");
        }

        [Test]
        public void GaugeIsTallerWithLargerTextAndKeepsItsRoundEnds()
        {
            Build(Art());

            // 작업대 게이지(798×44, 글자 25pt)를 높이·글자만 키운다: 높이 57, 글자 25 × 57/44 ≈ 32pt, 너비 755.
            const float scale = 57f / 44;
            Rect frame = DesignRect((RectTransform)_view.Panel.Find("Intimacy/IntimacyFrame"));
            Assert.That(frame.height, Is.EqualTo(57).Within(.5f));
            Assert.That(frame.width, Is.EqualTo(755).Within(.5f));
            Assert.That(frame.center.x, Is.EqualTo(540).Within(.5f));
            foreach (TMPro.TMP_Text text in new[] { _view.IntimacyLevelLabel, _view.IntimacyCountLabel })
                Assert.That(text.fontSize, Is.EqualTo(25 * scale).Within(.01f), text.name + "의 글자를 키운다");
            Assert.That(_view.Panel.Find("Intimacy/IntimacyLabel").GetComponent<TMPro.TMP_Text>().fontSize, Is.EqualTo(25 * scale).Within(.01f));

            // 테두리와 채움은 양 끝 반원을 높이와 같은 배율로 키우고 가운데만 늘인다.
            Image border = _view.Panel.Find("Intimacy/IntimacyFrame").GetComponent<Image>();
            Assert.That(border.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(border.sprite.border, Is.EqualTo(new Vector4(22, 0, 22, 0)));
            Assert.That(border.pixelsPerUnitMultiplier, Is.EqualTo(1 / scale).Within(.0001f));
            Image fill = _view.Panel.Find("Intimacy/IntimacyFill").GetComponent<Image>();
            Assert.That(fill.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(fill.pixelsPerUnitMultiplier, Is.EqualTo(1 / scale).Within(.0001f));
            Assert.That(DesignRect(fill.rectTransform).height, Is.EqualTo(39 * scale).Within(.5f));
            Assert.That(DesignRect(fill.rectTransform).width, Is.EqualTo((755 - 6 * scale) * 2 / 3).Within(.5f), "2/3만큼 채운다");
        }

        [Test]
        public void CountdownHasNoOutlineOnTheLightPanel()
        {
            Build(Art());
            _view.Render(Data(Clarity.Clear, Now + TimeSpan.FromDays(2)), Now);

            Assert.That(_view.CountdownLabel.text, Is.Not.Empty);
            Assert.That(_view.CountdownLabel.fontSharedMaterial, Is.Not.SameAs(_outline), "작업대 책상 위의 어두운 외곽선은 두르지 않는다");
        }

        [Test]
        public void LoneChoiceIsCentered()
        {
            _view.Render(Data(listen: false), Now);

            Rect ask = DesignRect((RectTransform)_view.AskStatusButton.transform);
            Assert.That(_view.ListenStoryButton.gameObject.activeSelf, Is.False);
            Assert.That(ask.center.x, Is.EqualTo(540).Within(.5f));
        }

        /// <summary>
        /// 말풍선(작업대 WorkbenchBubble과 같은 274×156), 판, 게이지 테두리(798×44)·채움(493×39, 양 끝 20), 남은 시간 외곽선만 든 홈 그림 묶음.
        /// </summary>
        private HomeHudArt Art()
        {
            var texture = new Texture2D(274, 156);
            var bubble = Sprite.Create(texture, new Rect(0, 0, 274, 156), new Vector2(.5f, .5f), 100);
            var panelTexture = new Texture2D(1051, 859);
            var panel = Sprite.Create(panelTexture, new Rect(0, 0, 1051, 859), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(160, 10, 160, 160));
            var frameTexture = new Texture2D(798, 44);
            var frame = Sprite.Create(frameTexture, new Rect(0, 0, 798, 44), new Vector2(.5f, .5f), 100);
            var fillTexture = new Texture2D(493, 39);
            var fill = Sprite.Create(fillTexture, new Rect(0, 0, 493, 39), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(20, 0, 20, 0));
            _outline = new Material(Shader.Find("UI/Default"));
            var workbench = ScriptableObject.CreateInstance<WorkbenchHomeArt>();
            workbench.bubble = bubble;
            workbench.panel = panel;
            workbench.intimacyFrame = frame;
            workbench.intimacyFill = fill;
            workbench.noticeOutline = _outline;
            var arrange = ScriptableObject.CreateInstance<ArrangeModeArt>();
            arrange.ConfigureWorkbench(workbench);
            var art = ScriptableObject.CreateInstance<HomeHudArt>();
            art.ConfigureArrange(arrange);
            _created.AddRange(new Object[] { texture, bubble, panelTexture, panel, frameTexture, frame, fillTexture, fill, _outline, workbench,
                arrange, art });
            return art;
        }
    }
}
