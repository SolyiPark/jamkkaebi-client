using System;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 홈 상자 아이콘과 상자 팝업(공용 팝업)이 <see cref="GachaData"/>를 시안 배치로 그리는지 검사합니다.
    /// 그림 묶음 없이(단색·기본 글꼴) 그리므로 모양은 보지 않고 자리·크기·보이기만 봅니다.
    /// </summary>
    public sealed class GachaViewTests
    {
        // 홈 캔버스처럼 시안(1080)의 절반 너비로 그려지는 곳.
        private const float CanvasWidth = 540;
        private const float CanvasHeight = 1200;
        private static readonly DateTime Now = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

        private GameObject _root;
        private RectTransform _slot;
        private GachaView _view;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Gacha Canvas", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var canvas = (RectTransform)_root.transform;
            canvas.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            _slot = UIFactory.Rect("Gacha Slot", canvas, Vector2.one, Vector2.one);
            _slot.sizeDelta = new Vector2(GachaView.IconWidth, GachaView.IconHeight) / 2;
            _view = new GachaView(canvas, null, _slot);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root) Object.DestroyImmediate(_root);
        }

        private static BoxStatus Status(bool free = false, bool gift = true, bool full = false) =>
            new BoxStatus(free, Now.AddHours(5), gift, 50, 0, 3, full, null);

        private static GachaData List(BoxStatus status) =>
            GachaDataBuilder.List(status, false, false, false, BoxSource.Free, Now);

        private static RectTransform RectOf(Component component) => (RectTransform)component.transform;

        // 틀 왼쪽 위 기준 시안 좌표의 왼쪽·위.
        private static Vector2 TopLeft(Component component)
        {
            RectTransform rect = RectOf(component);
            return new Vector2(rect.anchoredPosition.x, -rect.anchoredPosition.y);
        }

        /// <summary>
        /// 상자를 고르는 팝업이 시안(HomeGachaPopup_integrated.psd)처럼 제목 띠의 선물·정성 알약, 다음 무료 상자까지 남은 시간,
        /// 나란한 선물 열기·상자 구매 그림 버튼과 값 알약을 그리고, 틀이 캔버스 너비에 맞는지 확인한다.
        /// </summary>
        [Test]
        public void ChoicesSitSideBySideAndTheFrameFitsTheCanvasWidth()
        {
            _view.Render(GachaDataBuilder.List(Status(), false, false, false, BoxSource.Free, Now, null, 1234));

            Assert.That(_view.WindowVisible, Is.True);
            Assert.That(_view.TitleLabel.text, Is.EqualTo(GachaDataBuilder.Title));
            Assert.That(_view.RowTitle(0), Is.EqualTo(GachaDataBuilder.GiftChoice));
            Assert.That(_view.RowTitle(1), Is.EqualTo(GachaDataBuilder.PurchaseChoice));
            Assert.That(_view.FooterButton, Is.Null);
            Assert.That(_view.GiftCountLabel.text, Is.EqualTo("1"));
            Assert.That(_view.JeongseongLabel.text, Is.EqualTo("1,234"));
            Assert.That(_view.NoticeLabel.text, Is.EqualTo(GachaDataBuilder.NextFreeLabel));
            Assert.That(_view.CountdownLabel.text, Is.EqualTo("05:00"));
            Assert.That(_view.CostLabels[0].text, Is.EqualTo("1"));
            Assert.That(_view.CostLabels[1].text, Is.EqualTo("50"));
            Vector2 gift = TopLeft(_view.OptionButtons[0]), buy = TopLeft(_view.OptionButtons[1]);
            Assert.That(gift.y, Is.EqualTo(buy.y), "한 줄에 나란히");
            Assert.That(gift.x, Is.LessThan(buy.x), "선물이 왼쪽");
            Assert.That(gift.y, Is.EqualTo(325.5f).Within(.01f), "시안의 그림 위");
            Assert.That(TopLeft(_view.CountdownLabel).y, Is.GreaterThan(TopLeft(_view.NoticeLabel).y), "남은 시간은 안내 아래");
            Vector2 header = TopLeft(_view.GiftCountLabel.transform.parent);
            Assert.That(header.y + 54, Is.LessThanOrEqualTo(CommonPopup.HeaderHeight), "알약은 제목 띠 안");
            float right = buy.x + RectOf(_view.OptionButtons[1]).sizeDelta.x;
            Assert.That(gift.x, Is.GreaterThanOrEqualTo(CommonPopup.SideMargin), "틀의 테두리 안");
            Assert.That(right, Is.LessThanOrEqualTo(CommonPopup.Width - CommonPopup.SideMargin));
            Assert.That(gift.y + RectOf(_view.OptionButtons[0]).sizeDelta.y, Is.LessThan(_view.Panel.sizeDelta.y), "버튼이 틀 안에 든다");
            Assert.That(_view.Panel.sizeDelta.x, Is.EqualTo(CommonPopup.Width));
            Assert.That(_view.Panel.localScale.x, Is.EqualTo(CanvasWidth / 1080).Within(.0001f), "시안 px로 짓고 캔버스 너비에 맞춰 줄인다");
        }

        /// <summary>시안보다 넓은 캔버스(태블릿)에서도 팝업은 캔버스의 시안 맞춤 배율보다 커지지 않는지 검사합니다.</summary>
        [Test]
        public void TheFrameDoesNotGrowPastTheDesignScaleOnWideCanvases()
        {
            ((RectTransform)_root.transform).sizeDelta = new Vector2(900, CanvasHeight);
            _view.Render(List(Status()));
            _view.Relayout();

            // 맞춤 배율 = min(900/1080, 1200/2400) = 0.5. 너비 기준(900/1080)으로 키우지 않는다.
            Assert.That(_view.Panel.localScale.x, Is.EqualTo(.5f).Within(.0001f));
        }

        [Test]
        public void AThirdButtonGoesToItsOwnRowUnderTheChoices()
        {
            _view.Render(List(Status(full: true)));

            Assert.That(_view.FooterButton, Is.Not.Null);
            Vector2 footer = TopLeft(_view.FooterButton), gift = TopLeft(_view.OptionButtons[0]);
            Assert.That(footer.y, Is.GreaterThan(gift.y + RectOf(_view.OptionButtons[0]).sizeDelta.y), "아래 줄");
            Assert.That(footer.x + CommonPopup.ButtonWidth / 2, Is.EqualTo(CommonPopup.Width / 2).Within(.01f), "가운데");
            Assert.That(footer.y + CommonPopup.ButtonHeight, Is.LessThan(_view.Panel.sizeDelta.y), "틀 안");
            Assert.That(_view.OptionEnabled(0), Is.False);
            Assert.That(_view.CostLabels[0].color.a, Is.LessThan(1), "잠긴 선택지는 알약 숫자도 흐리다");
        }

        /// <summary>
        /// 잠긴 그림 선택지는 눌러도 열지 않고 그 위에 이유를 흰 알약으로 띄우며, 알약은 떠오르다 사라지는지 확인한다.
        /// 열 수 있는 선택지는 이유를 띄우지 않고 고른 것을 알린다.
        /// </summary>
        [Test]
        public void PressingALockedChoiceFloatsTheReason()
        {
            var picked = new System.Collections.Generic.List<int>();
            _view.OptionClicked += picked.Add;
            // 가격 50, 가진 정성 10: 구매가 잠긴다. 선물은 열 수 있다.
            _view.Render(GachaDataBuilder.List(Status(), false, false, false, BoxSource.Free, Now, null, 10));
            Assert.That(_view.OptionEnabled(0), Is.True);
            Assert.That(_view.OptionEnabled(1), Is.False);
            Assert.That(_view.OptionButtons[1].interactable, Is.True, "잠겨도 누르기는 받는다");

            _view.OptionButtons[1].onClick.Invoke();

            Assert.That(picked, Is.Empty, "잠긴 선택지는 고르지 않는다");
            Assert.That(_view.FloatingReason, Is.EqualTo(GachaDataBuilder.NotEnoughJeongseong));
            Transform reason = _view.Panel.Find("Reason");
            Vector2 at = TopLeft(reason), cart = TopLeft(_view.OptionButtons[1]);
            Assert.That(at.y, Is.LessThan(cart.y), "선택지 위에 뜬다");
            Assert.That(at.x, Is.GreaterThan(CommonPopup.Width / 2), "누른 선택지(오른쪽) 쪽");

            _view.Tick(.6f);
            Assert.That(TopLeft(reason).y, Is.LessThan(at.y), "떠오른다");
            _view.Tick(1);
            Assert.That(_view.FloatingReason, Is.Null, "시간이 지나면 사라진다");

            _view.OptionButtons[0].onClick.Invoke();
            Assert.That(picked, Is.EqualTo(new[] { 0 }));
            Assert.That(_view.FloatingReason, Is.Null);
        }

        [Test]
        public void ConfirmPutsBackOnTheLeftOfBuy()
        {
            _view.Render(GachaDataBuilder.Confirm(Status()));

            Assert.That(_view.OptionButtons[1], Is.Null);
            Vector2 back = TopLeft(_view.FooterButton), buy = TopLeft(_view.OptionButtons[0]);
            Assert.That(back.y, Is.EqualTo(buy.y));
            Assert.That(back.x, Is.LessThan(buy.x));
            Assert.That(_view.NoticeLabel.text, Is.EqualTo("정성 50을 써서 상자를 열까요?"));
        }

        [Test]
        public void ChoicesCloseWhenTheDimIsPressed()
        {
            int closed = 0;
            _view.CloseClicked += () => closed++;
            _view.Render(List(Status()));

            _view.DimButton.onClick.Invoke();

            Assert.That(closed, Is.EqualTo(1));
        }

        [Test]
        public void LongerNoticesMakeATallerPopup()
        {
            _view.Render(GachaDataBuilder.List(null, false, false, false, BoxSource.Free, Now, "서버에 연결할 수 없어요."));
            float threeLines = _view.Panel.sizeDelta.y;
            _view.Render(List(Status()));
            float oneLine = _view.Panel.sizeDelta.y;

            Assert.That(threeLines, Is.GreaterThan(oneLine));
            Assert.That(TopLeft(_view.NoticeLabel).y, Is.GreaterThanOrEqualTo(CommonPopup.HeaderHeight), "안내는 제목 띠 아래");
        }

        [Test]
        public void RenderingAgainReplacesThePopup()
        {
            _view.Render(List(Status()));
            _view.Render(GachaDataBuilder.Confirm(Status()));

            int popups = 0;
            foreach (Transform child in _root.transform.Find("Gacha Window")) popups += child.gameObject.activeSelf ? 1 : 0;
            Assert.That(popups, Is.EqualTo(1), "팝업은 하나만 떠 있다");

            _view.HideWindow();
            Assert.That(_view.WindowVisible, Is.False);
            Assert.That(_view.OptionButtons[0], Is.Null);
        }

        /// <summary>남은 시간은 준 분을 시:분으로 쓰고, 주지 않으면 숨기며, 아이콘 크기에 맞춰 줄어드는지 검사합니다.</summary>
        [Test]
        public void TimerShowsTheCountdownOnlyWhenGiven()
        {
            Assert.That(_view.IconButton.transform.parent, Is.SameAs(_slot));
            Assert.That(_view.TimerVisible, Is.False);

            _view.SetIcon(true, false, 24 * 60);
            _view.Relayout();

            Assert.That(_view.IconVisible, Is.True);
            Assert.That(_view.TimerVisible, Is.True);
            Assert.That(_view.Timer.text, Is.EqualTo("24:00"));
            Assert.That(_view.Timer.transform.parent.localScale.x, Is.EqualTo(.5f).Within(.0001f), "아이콘 자리가 시안의 절반");

            _view.SetIcon(true, true, 5);
            Assert.That(_view.Timer.text, Is.EqualTo("00:05"));
            Assert.That(_view.Dot.activeSelf, Is.True);

            _view.SetIcon(true, true, null);
            Assert.That(_view.TimerVisible, Is.False, "무료 상자가 있으면 숨긴다");
        }

        /// <summary>
        /// 열 것이 있으면 원래 색에 점을 붙이고, 없으면(구매만 남음) 꺼진 버튼처럼 흐리게 그리고 점을 떼되 누를 수는 있는지,
        /// 남은 시간 글자는 흐려지지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void IconDimsLikeADisabledButtonWhenNothingIsFree()
        {
            int clicked = 0;
            _view.IconClicked += () => clicked++;
            Color lit = _view.IconImage.color;

            _view.SetIcon(true, false, 24 * 60);
            Assert.That(_view.IconImage.color, Is.EqualTo(lit * DesignUI.DisabledTint), "구매만 남으면 꺼진 버튼의 색");
            Assert.That(_view.Dot.activeSelf, Is.False, "구매만 남으면 점이 없다");
            Assert.That(_view.IconButton.interactable, Is.True, "흐려도 누르면 팝업이 뜬다(구매)");
            _view.IconButton.onClick.Invoke();
            Assert.That(clicked, Is.EqualTo(1));
            Assert.That(_view.Timer.color.a, Is.EqualTo(1).Within(.0001f), "남은 시간은 흐리게 하지 않는다");

            _view.SetIcon(true, true, null);
            Assert.That(_view.IconImage.color, Is.EqualTo(lit), "무료·선물 상자가 있으면 원래 색");
            Assert.That(_view.Dot.activeSelf, Is.True);

            _view.SetIcon(true, false);
            Assert.That(_view.IconImage.color, Is.EqualTo(lit * DesignUI.DisabledTint), "다시 흐려진다");
        }

        [Test]
        public void IconButtonAnnouncesThePress()
        {
            int clicked = 0;
            _view.IconClicked += () => clicked++;
            _view.SetIcon(true, false);

            _view.IconButton.onClick.Invoke();

            Assert.That(clicked, Is.EqualTo(1));
            Assert.That(_view.IconButton, Is.InstanceOf<Button>());
        }
    }
}
