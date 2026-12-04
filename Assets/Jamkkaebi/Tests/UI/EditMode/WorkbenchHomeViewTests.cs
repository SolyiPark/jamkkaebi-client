using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>작업대 홈 화면이 데이터대로 슬롯·등록 버튼·탭·정령 카드를 만들고 선택을 알리는지 검사합니다.</summary>
    public sealed class WorkbenchHomeViewTests
    {
        private GameObject _canvas;
        private Font _font;
        private WorkbenchHomeView _view;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            _font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            _view = new WorkbenchHomeView((RectTransform)_canvas.transform, _font);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_canvas);
            Object.DestroyImmediate(_font);
        }

        private static WorkbenchHomeData Data(bool canRegister, params int[] spiritIds)
        {
            SlotCardData[] slots =
            {
                new SlotCardData(2, RevealLevel.Silhouette, "백제, 향이 스민 산맥", "삼국", Phase.Unseal, true),
                new SlotCardData(5, RevealLevel.Form, "고려, 살결에 새긴 구름", "고려", Phase.Recall, true)
            };
            SpiritCardData[] spirits = spiritIds
                .Select(id => new SpiritCardData(id, "정령" + id, "유물" + id, Clarity.Clear)).ToArray();
            return new WorkbenchHomeData(slots, spirits, canRegister, WorkbenchText.ChooseRelic, 3);
        }

        private Transform Find(string name) =>
            _canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>슬롯마다 카드를, 빈칸이 있으면 등록 버튼을 만드는지 검사합니다.</summary>
        [Test]
        public void Render_SlotsAndRegister()
        {
            _view.Render(Data(true));

            Assert.IsNotNull(Find("Slot_2"));
            Assert.IsNotNull(Find("Slot_5"));
            Assert.IsNotNull(Find("Register"));
            Assert.AreEqual(WorkbenchText.ChooseRelic, Find("Guide").GetComponent<Text>().text);
        }

        /// <summary>못 보낸 결과의 안내와 두 버튼을 홈을 그린 뒤에만 만들고, 누르면 알리며, 다시 그리면 사라지는지 검사합니다.</summary>
        [Test]
        public void ShowUnsent_AddsResendAndDiscard_UntilTheHomeIsRedrawn()
        {
            _view.RenderMessage("불러오는 중");
            _view.ShowUnsent("안내");
            Assert.IsNull(_view.ResendButton, "홈을 그리지 않았으면 만들지 않는다");

            int resent = 0, discarded = 0;
            _view.ResendClicked += () => resent++;
            _view.DiscardClicked += () => discarded++;
            _view.Render(Data(true));
            Assert.IsNull(Find("Unsent"));
            _view.ShowUnsent(WorkbenchText.UnsentCaption("백제, 향이 스민 산맥"));
            _view.ShowUnsent("두 번 불러도 하나만 둔다");

            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Unsent"));
            StringAssert.Contains("백제, 향이 스민 산맥", Find("Unsent").Find("Caption").GetComponent<Text>().text);
            _view.ResendButton.onClick.Invoke();
            _view.DiscardButton.onClick.Invoke();
            Assert.AreEqual(1, resent);
            Assert.AreEqual(1, discarded);

            // 목록 탭을 바꿔도 안내와 버튼은 남고 여전히 알린다.
            _view.SelectTab(WorkbenchHomeView.ListTab.Buildings);
            _view.SelectTab(WorkbenchHomeView.ListTab.Spirits);
            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Unsent"));
            StringAssert.Contains("백제, 향이 스민 산맥", Find("Unsent").Find("Caption").GetComponent<Text>().text);
            _view.ResendButton.onClick.Invoke();
            _view.DiscardButton.onClick.Invoke();
            Assert.AreEqual(2, resent);
            Assert.AreEqual(2, discarded);

            _view.Render(Data(true));
            Assert.IsNull(_view.ResendButton);
            Assert.IsNull(_view.DiscardButton);
            _view.SelectTab(WorkbenchHomeView.ListTab.Buildings);
            Assert.IsNull(_view.ResendButton, "새로 그려 거둔 안내는 탭을 바꿔도 돌아오지 않는다");
        }

        /// <summary>
        /// 화면 세로가 달라도 슬롯·기존 안내·못 보낸 결과의 안내가 서로 겹치지 않고, 안내가 없을 때의 슬롯·안내 자리는
        /// 전과 같은지 검사합니다. 캔버스 폭은 1080으로 고정이라 세로만 바뀝니다(1600은 기준, 1440은 4:3 세로, 1200은 덩어리를 위로 올려야 하는 더 짧은 화면).
        /// </summary>
        [TestCase(1600f)]
        [TestCase(1440f)]
        [TestCase(1200f)]
        [TestCase(1000f)]
        public void ShowUnsent_KeepsSlotsGuideAndBannerApart(float canvasHeight)
        {
            RectTransform screen = Screen(canvasHeight);
            var view = new WorkbenchHomeView(screen, _font);
            view.Render(Data(true));
            float top = Bounds(screen, "Backdrop").yMax;

            // 안내가 없을 때: 슬롯 중심은 상단 패널의 58% 높이, 기존 안내는 그 220 아래에서 시작한다(전과 같은 자리).
            Rect panel = Bounds(screen, "Backdrop");
            Assert.AreEqual(panel.yMin + panel.height * .58f, Bounds(screen, "Slot_2").center.y, .01f);
            Assert.AreEqual(Bounds(screen, "Slot_2").center.y - 220, Bounds(screen, "Guide").yMax, .01f);

            view.ShowUnsent("안내");
            Rect banner = Bounds(screen, "Unsent");
            Rect guide = Bounds(screen, "Guide");
            Rect slot = Bounds(screen, "Slot_2");

            Assert.GreaterOrEqual(banner.yMin, panel.yMin, "안내 상자는 상단 패널 안에 있다");
            Assert.GreaterOrEqual(guide.yMin, banner.yMax - .01f, "기존 안내가 안내 상자에 가려지지 않는다");
            Assert.GreaterOrEqual(slot.yMin, guide.yMax, "슬롯이 기존 안내와 겹치지 않는다");
            Assert.LessOrEqual(slot.yMax, top + .01f, "슬롯이 상단 패널 위로 넘치지 않는다");

            // 목록 탭을 바꿔 다시 그려도 같은 자리다.
            view.SelectTab(WorkbenchHomeView.ListTab.Buildings);
            Assert.AreEqual(guide.yMin, Bounds(screen, "Guide").yMin, .01f);
            Assert.AreEqual(banner.yMax, Bounds(screen, "Unsent").yMax, .01f);
        }

        /// <summary>
        /// 안내가 떠 있는 동안 화면 세로가 바뀌면(방향 전환, 창 크기) 그 크기에 맞춰 자리를 다시 잡는지 검사합니다.
        /// 줄어들면 겹치거나 넘치지 않고, 다시 늘어나면 처음 자리로 돌아옵니다.
        /// </summary>
        [Test]
        public void ShowUnsent_RefitsWhenTheScreenHeightChanges()
        {
            RectTransform screen = Screen(1600);
            var view = new WorkbenchHomeView(screen, _font);
            view.Render(Data(true));
            view.ShowUnsent("안내");
            Rect wideGuide = Bounds(screen, "Guide");
            Rect wideSlot = Bounds(screen, "Slot_2");

            foreach (float height in new[] { 1200f, 1000f, 1440f })
            {
                screen.sizeDelta = new Vector2(1080, height);
                Assert.GreaterOrEqual(Bounds(screen, "Guide").yMin, Bounds(screen, "Unsent").yMax - .01f, $"세로 {height}: 기존 안내");
                Assert.LessOrEqual(Bounds(screen, "Slot_2").yMax, Bounds(screen, "Backdrop").yMax + .01f, $"세로 {height}: 슬롯");
            }

            screen.sizeDelta = new Vector2(1080, 1600);
            Assert.AreEqual(wideGuide.yMin, Bounds(screen, "Guide").yMin, .01f);
            Assert.AreEqual(wideSlot.height, Bounds(screen, "Slot_2").height, .01f, "넉넉해지면 제 크기로 돌아온다");
        }

        /// <summary>안내가 없어도 영역이 슬롯과 기존 안내보다 낮으면 줄여서 상단 패널 안에 다 넣는지 검사합니다.</summary>
        [Test]
        public void Render_ShrinksSlotsAndGuideToFitAShortPanel()
        {
            RectTransform screen = Screen(700);
            var view = new WorkbenchHomeView(screen, _font);
            view.Render(Data(true));

            Rect panel = Bounds(screen, "Backdrop");
            Assert.LessOrEqual(Bounds(screen, "Slot_2").yMax, panel.yMax + .01f);
            Assert.GreaterOrEqual(Bounds(screen, "Guide").yMin, panel.yMin - .01f);
            Assert.Less(Bounds(screen, "Slot_2").height, 340f);
        }

        /// <summary>폭 1080에 세로가 주어진 화면. 작업대 캔버스는 폭 기준이라 세로만 바뀐다.</summary>
        private RectTransform Screen(float height)
        {
            var screen = (RectTransform)new GameObject("Screen", typeof(RectTransform)).transform;
            screen.SetParent(_canvas.transform, false);
            screen.anchorMin = screen.anchorMax = Vector2.zero;
            screen.pivot = Vector2.zero;
            screen.sizeDelta = new Vector2(1080, height);
            return screen;
        }

        /// <summary>그 이름의 사각형이 화면(screen) 좌표에서 차지하는 자리.</summary>
        private static Rect Bounds(RectTransform screen, string name)
        {
            var rect = (RectTransform)screen.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 min = screen.InverseTransformPoint(corners[0]);
            Vector3 max = screen.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>가득 차면 등록 버튼을 만들지 않는지 검사합니다.</summary>
        [Test]
        public void Render_FullHidesRegister()
        {
            _view.Render(Data(false));

            Assert.IsNull(Find("Register"));
        }

        /// <summary>정령 카드를 3열로 놓고, 행 수에 맞게 스크롤 내용 높이를 잡는지 검사합니다.</summary>
        [Test]
        public void Render_SpiritGrid()
        {
            _view.Render(Data(true, 1, 2, 3, 4));

            RectTransform first = (RectTransform)Find("Spirit_1");
            RectTransform fourth = (RectTransform)Find("Spirit_4");
            Assert.AreEqual(first.anchoredPosition.x, fourth.anchoredPosition.x, 0.01f);
            Assert.Less(fourth.anchoredPosition.y, first.anchoredPosition.y);
            Assert.IsNotNull(_view.Scroll);
            Assert.Greater(_view.Scroll.content.sizeDelta.y, 2 * 300);
        }

        /// <summary>건물 탭을 고르면 정령 카드 대신 준비 중 안내를 보이는지 검사합니다.</summary>
        [Test]
        public void SelectTab_Buildings_ShowsComingSoon()
        {
            _view.Render(Data(true, 1));

            _view.SelectTab(WorkbenchHomeView.ListTab.Buildings);

            Assert.IsNull(Find("Spirit_1"));
            Assert.IsNotNull(Find("ComingSoon"));
            Assert.IsNull(_view.Scroll);
        }

        /// <summary>슬롯·정령 카드·등록 버튼을 누르면 해당 이벤트가 relicId와 함께 오는지 검사합니다.</summary>
        [Test]
        public void Clicks_RaiseEvents()
        {
            int slot = 0, spirit = 0, register = 0;
            _view.SlotSelected += id => slot = id;
            _view.SpiritSelected += id => spirit = id;
            _view.RegisterClicked += () => register++;
            _view.Render(Data(true, 7));

            Find("Slot_5").GetComponent<Button>().onClick.Invoke();
            Find("Spirit_7").GetComponent<Button>().onClick.Invoke();
            Find("Register").GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(5, slot);
            Assert.AreEqual(7, spirit);
            Assert.AreEqual(1, register);
        }

        /// <summary>다시 그리면 이전 카드가 남지 않고, 그릴 때마다 Rebuilt를 알리는지 검사합니다.</summary>
        [Test]
        public void Render_Again_ReplacesChildren()
        {
            int rebuilt = 0;
            _view.Rebuilt += () => rebuilt++;
            _view.Render(Data(true, 1, 2));

            _view.Render(Data(true));

            Assert.IsNull(Find("Spirit_1"));
            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Slot_2"));
            Assert.AreEqual(2, rebuilt);
        }

        /// <summary>메시지 화면은 안내 문구만 보이고, 상태 문구를 바꿀 수 있는지 검사합니다.</summary>
        [Test]
        public void RenderMessage_ThenStatus()
        {
            _view.RenderMessage("불러오는 중");
            Assert.AreEqual("불러오는 중", Find("Message").GetComponent<Text>().text);

            _view.ShowStatus("실패");
            Assert.AreEqual("실패", Find("Message").GetComponent<Text>().text);
        }
    }
}
