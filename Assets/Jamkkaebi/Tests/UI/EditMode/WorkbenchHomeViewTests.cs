using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>작업대 홈 화면이 데이터대로 슬롯·빈 슬롯·목록 패널·정령 카드를 만들고, 패널을 펼치고 접으며, 선택을 알리는지 검사합니다.</summary>
    /// <remarks>
    /// 대부분 그림 묶음 없이(단색 상자·기본 글꼴) 그린다. 도깨비 배치·선명도는 테스트용 그림 묶음으로, 글자 높이는 실제 글꼴로 본다.
    /// 캔버스는 시안 크기(1080×2400)의 월드 공간 캔버스다.
    /// </remarks>
    public sealed class WorkbenchHomeViewTests
    {
        private const float CanvasHeight = 2400;

        // 셸 상단 바(250)·하단 탭 줄(264)이 시안 높이에서 덮는 비율.
        private const float TopInset = 250 / CanvasHeight;
        private const float BottomInset = 264 / CanvasHeight;

        private GameObject _canvas;
        private WorkbenchHomeView _view;
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, CanvasHeight);
            _view = new WorkbenchHomeView((RectTransform)_canvas.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_canvas);
            foreach (Object created in _created)
                if (created)
                    Object.DestroyImmediate(created);
            _created.Clear();
        }

        private RectTransform Root => (RectTransform)_canvas.transform;

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        /// <summary>
        /// 도깨비 그림 세 장과 흑백 재질만 든 그림 묶음. 크기와 발 자리는 실제 그림(Art/Characters/Portraits)에서 잰 값이다.
        /// 9번(고양이)은 장식이 거의 없고, 2번(향로)은 장식이 커서 그림이 크다. 모두 발 너비는 102다.
        /// </summary>
        private WorkbenchHomeArt ArtWithPortraits()
        {
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.portraits.Add(Portrait(9, 250, 249, 118, 248));
            art.portraits.Add(Portrait(2, 291, 283, 146, 282));
            art.portraits.Add(Portrait(3, 236, 249, 118, 248));
            art.grayscale = Track(new Material(Shader.Find("UI/Default")));
            return art;
        }

        private WorkbenchHomeArt.Portrait Portrait(int relicId, int width, int height, float feetX, float feetY) =>
            new WorkbenchHomeArt.Portrait
            {
                relicId = relicId,
                sprite = NewSprite(width, height),
                feet = new Vector2(feetX / width, feetY / height),
                feetWidth = 102f / width
            };

        private Sprite NewSprite(int width, int height)
        {
            Texture2D texture = Track(new Texture2D(width, height));
            return Track(Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f)));
        }

        /// <summary>그림 사각형 안의 발 가운데 바닥 점(부모 왼쪽 위 기준, 아래가 +)과 그려진 발 너비.</summary>
        private static (Vector2 feet, float feetWidth) FeetOf(RectTransform image, WorkbenchHomeArt.Portrait portrait)
        {
            Vector2 size = image.sizeDelta;
            Vector2 topLeft = new Vector2(image.anchoredPosition.x, -image.anchoredPosition.y);
            return (topLeft + Vector2.Scale(portrait.feet, size), portrait.feetWidth * size.x);
        }

        private static WorkbenchHomeData Data(int capacity, params int[] spiritIds)
        {
            SlotCardData[] slots =
            {
                new SlotCardData(2, RevealLevel.Silhouette, "백제, 향이 스민 산맥", "삼국", Phase.Unseal, true),
                new SlotCardData(5, RevealLevel.Form, "고려, 살결에 새긴 구름", "고려", Phase.Recall, true)
            };
            SpiritCardData[] spirits = spiritIds
                .Select(id => new SpiritCardData(id, "정령" + id, "유물" + id, Clarity.Clear, "조선")).ToArray();
            return new WorkbenchHomeData(slots, spirits, false, WorkbenchText.ChooseRelic, 3, capacity);
        }

        private Transform Find(string name) => FindIn(_canvas.transform, name);

        private static Transform FindIn(Transform parent, string name) =>
            parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Color Hex(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        /// <summary>진행 중 유물마다 슬롯을, 남은 칸에는 빈 슬롯을 만들고, 빈 슬롯을 누르면 뽑기(전시관의 상자)로 가자고 알리는지 검사합니다.</summary>
        [Test]
        public void Render_SlotsAndEmptySlots()
        {
            int registered = 0;
            _view.RegisterClicked += () => registered++;
            _view.Render(Data(3));

            Assert.IsNotNull(Find("Slot_2").GetComponent<Button>());
            Assert.IsNotNull(Find("Slot_5").GetComponent<Button>());
            Transform empty = Find("EmptySlot_2");
            Assert.IsNotNull(empty, "슬롯 3칸 중 남은 1칸");
            Assert.IsNull(Find("EmptySlot_1"));
            Assert.IsNull(Find("Register"));

            empty.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, registered, "빈 슬롯을 누르면 뽑기로 가자고 알린다");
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
            _view.Render(Data(3));
            Assert.IsNull(Find("Unsent"));
            _view.ShowUnsent(WorkbenchText.UnsentCaption("백제, 향이 스민 산맥"));
            _view.ShowUnsent("두 번 불러도 하나만 둔다");

            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Unsent"));
            StringAssert.Contains("백제, 향이 스민 산맥", Find("Unsent").Find("Caption").GetComponent<TMP_Text>().text);
            _view.ResendButton.onClick.Invoke();
            _view.DiscardButton.onClick.Invoke();
            Assert.AreEqual(1, resent);
            Assert.AreEqual(1, discarded);

            _view.Render(Data(3));
            Assert.IsNull(_view.ResendButton);
            Assert.IsNull(_view.DiscardButton);
            Assert.IsNull(Find("Unsent"));
        }

        /// <summary>못 보낸 결과의 안내 상자가 상단 바 아래, 안내 문구 자리보다 아래에 놓여 둘이 겹치지 않는지 검사합니다.</summary>
        [Test]
        public void ShowUnsent_SitsBelowTheStatus()
        {
            _view.SetInsets(TopInset, BottomInset);
            _view.Render(Data(3));
            _view.ShowStatus("안내");
            _view.ShowUnsent("못 보낸 결과");

            var status = (RectTransform)Find("Status");
            var unsent = (RectTransform)Find("Unsent");
            float statusBottom = status.anchoredPosition.y - status.sizeDelta.y;
            Assert.LessOrEqual(unsent.anchoredPosition.y, statusBottom, "안내 문구 아래에 둔다");
            Assert.LessOrEqual(unsent.anchoredPosition.y, -TopInset * CanvasHeight, "상단 바 밑으로 들어가지 않는다");
        }

        /// <summary>말풍선에 유물 이름을 적고, 슬롯마다 다른 박자로 떠다니게 하는지 검사합니다.</summary>
        [Test]
        public void Render_BubbleFloats()
        {
            _view.Render(Data(3));

            Transform first = FindIn(Find("Slot_2"), "Bubble");
            Transform second = FindIn(Find("Slot_5"), "Bubble");
            Assert.AreEqual("백제, 향이 스민 산맥", FindIn(first, "Title").GetComponent<TMP_Text>().text);
            WorkbenchFloat a = first.GetComponent<WorkbenchFloat>();
            WorkbenchFloat b = second.GetComponent<WorkbenchFloat>();
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.AreNotEqual(a.phase, b.phase, "말풍선이 함께 오르내리지 않는다");
        }

        /// <summary>말풍선의 세 칸이 마친 단계·이번 단계·잠긴 단계 색으로 칠해지는지 검사합니다.</summary>
        [Test]
        public void Render_PhasePips()
        {
            _view.Render(Data(3));

            Transform slot = Find("Slot_5"); // 이번 단계: 기억(Recall)
            Assert.AreEqual(Hex(56, 56, 56), FindIn(slot, "Pip_0").GetComponent<Image>().color, "마친 단계");
            Assert.AreEqual(Hex(133, 171, 166), FindIn(slot, "Pip_1").GetComponent<Image>().color, "이번 단계");
            Assert.AreEqual(Hex(163, 163, 163), FindIn(slot, "Pip_2").GetComponent<Image>().color, "잠긴 단계");
        }

        /// <summary>봉인 중인 도깨비는 검은 실루엣으로, 봉인을 푼 도깨비는 흑백(그림이 없으면 회색)으로 그리는지 검사합니다.</summary>
        [Test]
        public void Render_RevealLevels()
        {
            _view.Render(Data(3));

            Assert.AreEqual(Color.black, FindIn(Find("Slot_2"), "Dokkaebi").GetComponent<Image>().color);
            Assert.AreEqual(new Color(.6f, .6f, .6f), FindIn(Find("Slot_5"), "Dokkaebi").GetComponent<Image>().color);
        }

        /// <summary>정령 카드를 3열로 놓고, 카드 줄 수와 하단 탭 줄이 덮는 높이에 맞게 목록 높이를 잡는지 검사합니다.</summary>
        [Test]
        public void Render_SpiritGrid()
        {
            _view.Render(Data(3, 1, 2, 3, 4));

            RectTransform first = (RectTransform)Find("Spirit_1");
            RectTransform fourth = (RectTransform)Find("Spirit_4");
            Assert.AreEqual(first.anchoredPosition.x, fourth.anchoredPosition.x, 0.01f);
            Assert.AreEqual(first.anchoredPosition.y - 395, fourth.anchoredPosition.y, 0.01f);
            Assert.IsNotNull(_view.Scroll);
            // 위 여백 16 + 두 줄(395 + 370) + 아래 여백 32
            Assert.AreEqual(813, _view.Scroll.content.sizeDelta.y, 0.01f);

            _view.SetInsets(TopInset, BottomInset);

            Assert.AreEqual(813 + 264, _view.Scroll.content.sizeDelta.y, 0.01f, "마지막 줄이 하단 탭 줄에 가리지 않게 늘린다");
        }

        /// <summary>
        /// 시안보다 넓은 캔버스(1800, 3:4 태블릿)에서 슬롯 칸과 도깨비는 방 그림과 함께 커지고 말풍선 글자는 그대로이며,
        /// 패널이 캔버스 너비로 넓어지고 정령 카드가 5칸으로 늘어 패널 가운데에 놓이는지 검사합니다.
        /// </summary>
        [Test]
        public void Render_WideCanvas_GrowsSlotsKeepsTextAndAddsColumns()
        {
            Root.sizeDelta = new Vector2(1800, CanvasHeight);
            _view.Render(Data(3, 1, 2, 3, 4, 5, 6));
            float zoom = 1800f / 1080;

            Assert.AreEqual(zoom, Find("Slots").localScale.x, 1e-4f, "슬롯 층은 방 그림과 같은 배율로 커진다");
            Assert.AreEqual(zoom, Find("Room").localScale.x, 1e-4f);
            Assert.AreEqual(1 / zoom, Find("Bubble").localScale.x, 1e-4f, "말풍선(글자)은 크기를 지킨다");
            Assert.AreEqual(Vector2.one * .5f, ((RectTransform)Find("Caption")).pivot, "빈 슬롯 안내 글자는 가운데를 중심으로 크기를 지킨다");
            Assert.AreEqual(1 / zoom, Find("Caption").localScale.x, 1e-4f);

            RectTransform panel = (RectTransform)Find("Panel");
            Assert.AreEqual(1800 - 29, panel.rect.width, .01f, "패널은 양옆 여백만 두고 캔버스 너비다");

            RectTransform first = (RectTransform)Find("Spirit_1");
            RectTransform fifth = (RectTransform)Find("Spirit_5");
            RectTransform sixth = (RectTransform)Find("Spirit_6");
            Assert.AreEqual(first.anchoredPosition.y, fifth.anchoredPosition.y, .01f, "한 줄에 5칸");
            Assert.AreEqual(first.anchoredPosition.x, sixth.anchoredPosition.x, .01f, "6번째 카드는 다음 줄 첫 칸");
            Assert.AreEqual(first.anchoredPosition.y - 395, sixth.anchoredPosition.y, .01f);
            float left = first.anchoredPosition.x;
            float right = panel.rect.width - (fifth.anchoredPosition.x + 278);
            // 시안의 패널 안 여백은 왼쪽 92·오른쪽 86(1051 - 92 - 873)이다. 넓어져도 그 차이(6)만큼만 치우친다.
            Assert.AreEqual(6, left - right, .01f, "카드 줄은 패널 가운데(시안의 좌우 여백 차이는 그대로)");
            Assert.AreEqual(first.anchoredPosition.x - 10, ((RectTransform)Find("Tab_Spirits")).anchoredPosition.x - 15, .01f,
                "탭은 첫 칸 위에 둔다(시안 97 = 패널 15 + 첫 카드 92 - 10)");
        }

        /// <summary>
        /// 빈 슬롯 그림에 박힌 안내 글자는 넓은 화면에서 커지지 않도록, 그림을 글자 자리만 빼고 조각으로 그리고
        /// 글자는 원래 크기 TMP로 다시 쓰는지 검사합니다. 누름 색은 조각에 넘깁니다.
        /// </summary>
        [Test]
        public void Render_WideCanvas_EmptySlotArtKeepsCaptionSize()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            art.slotEmpty = NewSprite(331, 420);
            var view = new WorkbenchHomeView(Root, art);
            Root.sizeDelta = new Vector2(1800, CanvasHeight);
            view.Render(Data(3, 1));
            float zoom = 1800f / 1080;

            Transform card = _canvas.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.StartsWith("EmptySlot_", System.StringComparison.Ordinal));
            Assert.IsNotNull(card);
            Assert.AreEqual(0, card.GetComponent<Image>().color.a, "원본 그림은 누르는 자리로만 남는다");
            Transform pieces = FindIn(card, "Pieces");
            Assert.AreSame(pieces.GetComponent<Graphic>(), card.GetComponent<Button>().targetGraphic, "누름 색은 조각 묶음이 받는다");
            Assert.AreEqual(5, pieces.GetComponentsInChildren<RawImage>().Length, "위·아래·왼쪽·오른쪽·빈 바탕");

            RawImage blank = FindIn(pieces, "Blank").GetComponent<RawImage>();
            Assert.AreEqual(new Vector2(238, 93), ((RectTransform)blank.transform).sizeDelta, "글자 자리를 빈 바탕으로 메운다");
            Assert.AreEqual((420 - 359) / 420f, blank.uvRect.y, 1e-4f, "빈 바탕은 글자 자리 바로 아래(266~359)에서 가져온다");

            TMP_Text caption = FindIn(pieces, "Caption").GetComponent<TMP_Text>();
            Assert.AreEqual("새로운 유물을\n뽑아보세요", caption.text);
            Assert.AreEqual(1 / zoom, caption.transform.localScale.x, 1e-4f, "글자는 크기를 지킨다");
        }

        /// <summary>캔버스 너비가 바뀌면 시트만 다시 지어 칸 수를 맞추는지 검사합니다.</summary>
        [Test]
        public void Advance_RebuildsTheSheetWhenTheCanvasWidens()
        {
            _view.Render(Data(3, 1, 2, 3, 4));
            Assert.AreEqual(((RectTransform)Find("Spirit_1")).anchoredPosition.x, ((RectTransform)Find("Spirit_4")).anchoredPosition.x, .01f, "시안은 3칸");

            Root.sizeDelta = new Vector2(1800, CanvasHeight);
            _view.Advance(0);

            Transform[] firsts = Root.GetComponentsInChildren<Transform>(false).Where(t => t.name == "Spirit_1").ToArray();
            Assert.AreEqual(1, firsts.Length, "예전 시트는 꺼진다");
            RectTransform fourth = (RectTransform)Root.GetComponentsInChildren<Transform>(false).First(t => t.name == "Spirit_4");
            Assert.AreEqual(((RectTransform)firsts[0]).anchoredPosition.y, fourth.anchoredPosition.y, .01f, "넓어지면 4번째도 첫 줄");
            Assert.IsNotNull(Find("Slot_2"), "슬롯은 그대로다");
        }

        /// <summary>정령이 없으면 목록에 안내 문구를 보이는지 검사합니다.</summary>
        [Test]
        public void Render_NoSpirits_ShowsEmpty()
        {
            _view.Render(Data(3));

            Assert.IsNotNull(Find("Empty"));
            Assert.IsNull(Find("Spirit_1"));
        }

        /// <summary>정령 카드에 정령·유물 이름과 선명도 칩을 그리고, 칩 색이 선명도를 따르는지 검사합니다.</summary>
        [Test]
        public void Render_SpiritCardContents()
        {
            SpiritCardData faded = new SpiritCardData(4, "석류동이", "청자 석류 모양 연적", Clarity.Faded, "고려");
            _view.Render(new WorkbenchHomeData(new SlotCardData[0], new[] { faded }, false, null, 0, 3));

            Transform card = Find("Spirit_4");
            Assert.AreEqual("석류동이", FindIn(card, "SpiritName").GetComponent<TMP_Text>().text);
            Assert.AreEqual("청자 석류 모양 연적", FindIn(card, "RelicName").GetComponent<TMP_Text>().text);
            Transform chip = FindIn(card, "Clarity");
            Assert.AreEqual(Hex(255, 182, 0), chip.GetComponent<Image>().color);
            TMP_Text label = FindIn(chip, "Label").GetComponent<TMP_Text>();
            Assert.AreEqual(WorkbenchText.ClarityName(Clarity.Faded), label.text);
            Assert.AreEqual(Hex(51, 51, 51), label.color, "노란 칩은 어두운 글자");
            Assert.AreEqual(Hex(80, 144, 147), FindIn(card, "Banner").GetComponent<Image>().color, "그림이 없으면 고려 띠 색");
        }

        /// <summary>
        /// 이름표 글자가 시안대로 카드 가로 가운데에 놓이고(정령 이름 45pt·유물 이름 30pt),
        /// 글자 가운데선이 카드 위에서 281·331인지 검사합니다.
        /// </summary>
        [Test]
        public void Render_SpiritCardNamesCentered()
        {
            _view.Render(Data(3, 1));
            Transform card = Find("Spirit_1");
            RectTransform spiritName = (RectTransform)FindIn(card, "SpiritName");
            RectTransform relicName = (RectTransform)FindIn(card, "RelicName");

            Assert.AreEqual(281, -spiritName.anchoredPosition.y + spiritName.sizeDelta.y / 2, 0.01f);
            Assert.AreEqual(331, -relicName.anchoredPosition.y + relicName.sizeDelta.y / 2, 0.01f);
            Assert.AreEqual(139, spiritName.anchoredPosition.x + spiritName.sizeDelta.x / 2, 0.01f, "카드 가로 가운데");
            Assert.AreEqual(139, relicName.anchoredPosition.x + relicName.sizeDelta.x / 2, 0.01f);
            TMP_Text name = spiritName.GetComponent<TMP_Text>();
            Assert.AreEqual(45, name.fontSize);
            Assert.AreEqual(TextAlignmentOptions.Midline, name.alignment);
            Assert.AreEqual(30, relicName.GetComponent<TMP_Text>().fontSize);
        }

        /// <summary>
        /// 선명도 칩 그림이 있으면 선명도에 맞는 그림을 물들이지 않고 시대 칩 비율(123×50을 높이 44로)로 놓는지,
        /// 글자색은 노란 칩만 어둡고 한 단계 굵은지 검사합니다.
        /// </summary>
        [Test]
        public void Render_ClarityChip_UsesChipArt()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            art.clarityChips = new[] { NewSprite(4, 4), NewSprite(4, 4), NewSprite(4, 4) };
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(9, Clarity.Resealed), Spirit(2, Clarity.Faded), Spirit(3, Clarity.Clear) }, false, null,
                0, 3));

            (int relicId, Clarity clarity, Color ink)[] cases =
            {
                (3, Clarity.Clear, Color.white), (2, Clarity.Faded, Hex(51, 51, 51)), (9, Clarity.Resealed, Color.white)
            };
            foreach ((int relicId, Clarity clarity, Color ink) in cases)
            {
                Image chip = FindIn(Find("Spirit_" + relicId), "Clarity").GetComponent<Image>();
                Assert.AreSame(art.clarityChips[(int)clarity], chip.sprite, clarity.ToString());
                Assert.AreEqual(Color.white, chip.color, "그림에 색이 칠해져 있어 물들이지 않는다");
                Assert.AreEqual(Image.Type.Simple, chip.type);
                Assert.AreEqual(123f * 44 / 50, chip.rectTransform.rect.width, 1e-3f);
                Assert.AreEqual(44, chip.rectTransform.rect.height, 1e-3f);
                TMP_Text label = FindIn(chip.transform, "Label").GetComponent<TMP_Text>();
                Assert.AreEqual(WorkbenchText.ClarityName(clarity), label.text);
                Assert.AreEqual(ink, label.color, clarity.ToString());
                Assert.AreEqual(clarity == Clarity.Faded ? FontWeight.Bold : FontWeight.SemiBold, label.fontWeight,
                    "어두운 글자는 가늘어 보여 한 단계 굵게");
            }
        }

        /// <summary>시대 이름을 띠 순서(삼국·고려·조선)로 바꾸고, 모르는 시대는 -1인지 검사합니다.</summary>
        [Test]
        public void EraIndexOf_KnownAndUnknown()
        {
            Assert.AreEqual(0, WorkbenchHomeView.EraIndexOf("삼국"));
            Assert.AreEqual(1, WorkbenchHomeView.EraIndexOf("고려"));
            Assert.AreEqual(2, WorkbenchHomeView.EraIndexOf("조선"));
            Assert.AreEqual(-1, WorkbenchHomeView.EraIndexOf(WorkbenchText.UnknownEra));
            Assert.AreEqual(-1, WorkbenchHomeView.EraIndexOf(null));
        }

        /// <summary>접혀 있으면 목록 스크롤을 꺼 끌기가 패널로 가고, 펼치면 스크롤을 켜고 패널을 올리는지 검사합니다.</summary>
        [Test]
        public void Sheet_ScrollOnlyWhenExpanded()
        {
            _view.Render(Data(3, 1, 2, 3, 4, 5, 6, 7));
            RectTransform sheet = (RectTransform)Find("Sheet");

            Assert.IsFalse(_view.Scroll.enabled, "접혀 있으면 스크롤하지 않는다");
            Assert.AreEqual(-(2400 - 160 - 101), sheet.offsetMax.y, 0.01f, "하단 바가 없으면 화면 아래에서 꺾쇠까지만 보인다");

            _view.Sheet.SetExpanded(true, true);
            _view.Advance(0);

            Assert.IsTrue(_view.Scroll.enabled);
            Assert.AreEqual(-(88 + 783 - 24 - 101), sheet.offsetMax.y, 0.01f, "패널 윗변이 말풍선 위로 와 책상과 슬롯을 가린다");
            Assert.AreEqual(-1, Find("Chevron").localScale.y, 0.001f, "펼치면 꺾쇠가 아래를 가리킨다");

            _view.Scroll.content.anchoredPosition = new Vector2(0, 300);
            _view.Sheet.SetExpanded(false, true);
            _view.Advance(0);

            Assert.IsFalse(_view.Scroll.enabled);
            Assert.AreEqual(Vector2.zero, _view.Scroll.content.anchoredPosition, "접으면 첫 줄로 돌아간다");
        }

        /// <summary>
        /// 펼쳐도 무대(책상과 슬롯)는 움직이지 않고, 패널이 말풍선 위까지 올라와 가리는지 검사합니다.
        /// 화면이 짧으면 탭이 상단 바 밑으로 들어가지 않을 만큼만 올라가는지도 봅니다.
        /// </summary>
        [Test]
        public void Sheet_CoversStageWithoutMovingIt()
        {
            _view.SetInsets(TopInset, BottomInset);
            _view.Render(Data(3));
            _view.Sheet.SetExpanded(true, true);
            _view.Advance(0);

            Assert.AreEqual(-88, ((RectTransform)Find("Stage")).anchoredPosition.y, 0.01f, "책상은 시안 자리(88 내림)에서 움직이지 않는다");
            // 책상은 방 그림 층(넓은 화면에서 함께 커짐)에 있고, 무대와 같은 시안 자리(88 + 1140)다.
            Assert.AreEqual(Find("Room"), Find("Desk").parent);
            Assert.AreEqual(-(88 + 1140), ((RectTransform)Find("Desk")).anchoredPosition.y, 0.01f);
            // 슬롯은 방 그림과 함께 커지는 층(Slots)에 있다. 순서: 방(책상) → 슬롯 → 그림자, 그 위에 시트 자리.
            Assert.AreEqual(Find("Slots"), Find("Stage").parent);
            Assert.Less(Find("Room").GetSiblingIndex(), Find("Slots").GetSiblingIndex(), "책상은 슬롯 뒤에 있다");
            Assert.AreEqual(-1201, ((RectTransform)Find("Shade")).anchoredPosition.y, 0.01f);
            Assert.Greater(Find("Shade").parent.GetSiblingIndex(), Find("Slots").GetSiblingIndex(), "그림자는 슬롯 위에 덮인다");
            Assert.Greater(Find("Sheet Area").GetSiblingIndex(), Find("Design").GetSiblingIndex(), "패널이 책상 위에 덮인다");
            Assert.AreEqual(-746, ((RectTransform)Find("Sheet")).offsetMax.y, 0.01f);

            // 화면이 2000이면 시안 위 400이 잘린다. 상단 바가 400이면 시안 y 800이 상단 바 아래 끝이고, 여백 16을 둔다.
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 2000);
            _view.SetInsets(400 / 2000f, 264 / 2000f);

            Assert.AreEqual(-816, ((RectTransform)Find("Sheet")).offsetMax.y, 0.01f);
            Assert.AreEqual(-88, ((RectTransform)Find("Stage")).anchoredPosition.y, 0.01f);
        }

        /// <summary>
        /// 숨김에서는 패널이 하단 바 위로 꺾쇠까지만 보이고, 탭은 패널 뒤로 내려가고, 목록은 투명한지 검사합니다.
        /// 펼치는 동안에도 책상은 제자리이고, 펼치면 탭·목록이 제자리로 오는지도 봅니다.
        /// </summary>
        [Test]
        public void Sheet_HiddenTucksTabsAndKeepsDesk()
        {
            _view.SetInsets(TopInset, BottomInset);
            _view.Render(Data(3, 1, 2));
            RectTransform sheet = (RectTransform)Find("Sheet");
            RectTransform stage = (RectTransform)Find("Stage");
            RectTransform tab = (RectTransform)Find("Tab_Spirits");
            CanvasGroup list = _view.Scroll.GetComponent<CanvasGroup>();
            float tabTop = -tab.anchoredPosition.y - 125;

            // 하단 바 윗변 2400 - 264 = 2136에서 꺾쇠까지 160만큼 보이고, 시트 위는 패널보다 101 위다.
            Assert.AreEqual(-(2136 - 160 - 101), sheet.offsetMax.y, 0.01f);
            Assert.AreEqual(-88, stage.anchoredPosition.y, 0.01f, "숨김에서는 책상이 그대로다");
            Assert.AreEqual(0, list.alpha, 1e-4f);

            // 꺾쇠를 눌러 올라가는 중에도 책상은 움직이지 않는다.
            _view.Sheet.Toggle();
            _view.Advance(WorkbenchSheetMotion.FullDuration * .1f);
            float progress = _view.Sheet.Progress;
            Assert.That(progress, Is.GreaterThan(0).And.LessThan(.6f), "탭이 튀어나오기 전");
            Assert.AreEqual(-(1875 - progress * (1875 - 746)), sheet.offsetMax.y, 0.01f);
            Assert.AreEqual(-88, stage.anchoredPosition.y, 0.01f, "올라가는 중에도 책상은 그대로다");
            Assert.Greater(list.alpha, 0.5f, "목록은 앞쪽에서 먼저 나타난다");
            Assert.AreEqual(-(tabTop + 125), tab.anchoredPosition.y, 0.01f, "탭은 끝 무렵에야 튀어나온다");

            _view.Sheet.SetExpanded(true, true);
            _view.Advance(0);
            Assert.AreEqual(-746, sheet.offsetMax.y, 0.01f);
            Assert.AreEqual(-88, stage.anchoredPosition.y, 0.01f, "펼쳐도 책상은 그대로다");
            Assert.AreEqual(-tabTop, tab.anchoredPosition.y, 0.01f);
        }

        /// <summary>탭이 진행도 끝 무렵부터 튀어나와 살짝 넘쳤다가 제자리에 붙는지 검사합니다.</summary>
        [Test]
        public void TabPop_HiddenThenOvershootsThenSettles()
        {
            Assert.AreEqual(0, WorkbenchHomeView.TabPop(0), 1e-5f);
            Assert.AreEqual(0, WorkbenchHomeView.TabPop(0.6f), 1e-5f);
            Assert.Greater(WorkbenchHomeView.TabPop(0.9f), 1, "넘쳤다가 돌아온다");
            Assert.AreEqual(1, WorkbenchHomeView.TabPop(1), 1e-5f);
        }

        /// <summary>꺾쇠를 누르면 패널이 펼쳐지고, 시간이 지나면 끝까지 펼쳐지는지 검사합니다.</summary>
        [Test]
        public void Chevron_TogglesSheet()
        {
            _view.Render(Data(3, 1));

            Find("Chevron Hit").GetComponent<Button>().onClick.Invoke();
            _view.Advance(1);

            Assert.IsTrue(_view.Sheet.IsExpanded);
            Assert.IsTrue(_view.Scroll.enabled);
        }

        /// <summary>건물 탭을 고르면 정령 카드 대신 건물 목록(여기서는 모르는 목록의 안내)을 보이고, 펼친 상태는 그대로인지 검사합니다.</summary>
        [Test]
        public void SelectTab_Buildings_ShowsBuildingList()
        {
            _view.Render(Data(3, 1));
            _view.Sheet.SetExpanded(true, true);

            Find("Tab_Buildings").GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(WorkbenchHomeView.ListTab.Buildings, _view.Tab);
            Assert.IsNull(Find("Spirit_1"));
            Assert.AreEqual(WorkbenchText.BuildingsUnknown, Find("Empty").GetComponent<TMPro.TMP_Text>().text);
            Assert.IsNotNull(_view.Scroll);
            Assert.IsTrue(_view.Sheet.IsExpanded, "탭을 바꿔도 패널은 펼친 채로 둔다");
            Assert.AreEqual(-746, ((RectTransform)Find("Sheet")).offsetMax.y, 0.01f);
        }

        /// <summary>슬롯·정령 카드를 누르면 해당 이벤트가 relicId와 함께 오는지 검사합니다.</summary>
        [Test]
        public void Clicks_RaiseEvents()
        {
            int slot = 0, spirit = 0;
            _view.SlotSelected += id => slot = id;
            _view.SpiritSelected += id => spirit = id;
            _view.Render(Data(3, 7));

            Find("Slot_5").GetComponent<Button>().onClick.Invoke();
            Find("Spirit_7").GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(5, slot);
            Assert.AreEqual(7, spirit);
        }

        /// <summary>다시 그리면 이전 카드가 남지 않고, 그릴 때마다 Rebuilt를 알리는지 검사합니다.</summary>
        [Test]
        public void Render_Again_ReplacesChildren()
        {
            int rebuilt = 0;
            _view.Rebuilt += () => rebuilt++;
            _view.Render(Data(3, 1, 2));

            _view.Render(Data(3));

            Assert.IsNull(Find("Spirit_1"));
            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Slot_2"));
            Assert.AreEqual(2, rebuilt);
        }

        /// <summary>메시지 화면은 안내 문구만 보이고, 상태 문구를 바꾸거나 감출 수 있는지 검사합니다.</summary>
        [Test]
        public void RenderMessage_ThenStatus()
        {
            _view.RenderMessage("불러오는 중");
            Assert.IsTrue(_view.HasContent);
            Assert.AreEqual("불러오는 중", Find("Message").GetComponent<TMP_Text>().text);
            Assert.IsNull(Find("Sheet"));

            _view.ShowStatus("실패");
            Assert.AreEqual("실패", Find("Message").GetComponent<TMP_Text>().text);

            _view.ShowStatus(string.Empty);
            Assert.IsFalse(Find("Status").gameObject.activeSelf);
        }

        /// <summary>안내 문구가 상단 바 바로 아래에 놓이는지 검사합니다.</summary>
        [Test]
        public void Status_SitsBelowTopBar()
        {
            _view.SetInsets(TopInset, BottomInset);
            _view.Render(Data(3));
            _view.ShowStatus("유물을 고를 수 없어요");

            RectTransform status = (RectTransform)Find("Status");
            Assert.IsTrue(status.gameObject.activeSelf);
            Assert.AreEqual(-(250 + 24), status.anchoredPosition.y, 0.01f);
        }

        /// <summary>
        /// 그림 크기가 달라도 발 너비를 98로 맞춰 몸통을 같은 크기로 그리고, 발 가운데를 카드 가로 가운데·위에서 295에 두는지 검사합니다.
        /// 큰 장식은 카드 밖으로 나가 카드 모양(Mask)에 잘린다.
        /// </summary>
        [Test]
        public void Render_SpiritCards_SameBodyAtCardCenter()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(9, Clarity.Clear), Spirit(2, Clarity.Clear) }, false, null, 0, 3));

            foreach (int id in new[] { 9, 2 })
            {
                Assert.IsTrue(art.TryGetPortrait(id, out WorkbenchHomeArt.Portrait portrait));
                RectTransform dokkaebi = (RectTransform)FindIn(Find("Spirit_" + id), "Dokkaebi");
                Assert.AreSame(portrait.sprite, dokkaebi.GetComponent<Image>().sprite);
                (Vector2 feet, float feetWidth) = FeetOf(dokkaebi, portrait);
                Assert.AreEqual(98, feetWidth, 0.01f, $"{id}번 몸통 크기");
                Assert.AreEqual(139, feet.x, 0.01f, $"{id}번은 카드 가로 가운데");
                Assert.AreEqual(295, feet.y, 0.01f, $"{id}번 발 바닥");
            }

            Assert.IsNotNull(Find("Spirit_2").GetComponent<Mask>(), "카드 밖으로 나간 장식은 카드 모양에 잘린다");
        }

        /// <summary>슬롯 도깨비도 원래 크기(발 너비 102)로, 발 가운데를 슬롯 가운데·슬롯 위에서 441에 두는지 검사합니다. 그림이 없으면 시안 자리를 상자로 채운다.</summary>
        [Test]
        public void Render_Slots_SameBodyAtSlotCenter()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            var view = new WorkbenchHomeView(Root, art);
            view.Render(Data(3));

            Assert.IsTrue(art.TryGetPortrait(2, out WorkbenchHomeArt.Portrait portrait));
            (Vector2 feet, float feetWidth) = FeetOf((RectTransform)FindIn(Find("Slot_2"), "Dokkaebi"), portrait);
            Assert.AreEqual(102, feetWidth, 0.01f);
            Assert.AreEqual(159.5f, feet.x, 0.01f);
            Assert.AreEqual(441, feet.y, 0.01f);

            RectTransform missing = (RectTransform)FindIn(Find("Slot_5"), "Dokkaebi");
            Assert.AreEqual(new Vector2(13, -170), missing.anchoredPosition, "5번은 그림이 없다");
            Assert.AreEqual(new Vector2(286, 272), missing.sizeDelta);
        }

        /// <summary>발을 재지 않은 그림은 가운데 아래를 발로, 발 너비를 102로 보고 같은 배율로 놓는지 검사합니다.</summary>
        [Test]
        public void PortraitRect_WithoutFeet_UsesBottomCenter()
        {
            var portrait = new WorkbenchHomeArt.Portrait { relicId = 1, sprite = NewSprite(204, 100) };

            Rect at = WorkbenchHomeView.PortraitRect(portrait, 139, 258, 51);

            Assert.AreEqual(new Rect(139 - 51, 258 - 50, 102, 50), at, "배율 51/102 = 0.5");
        }

        /// <summary>
        /// 선명도에 따라 도깨비는 선명이면 그대로, 흐려짐이면 조금 투명하게, 재봉인이면 조금 투명한 흑백으로 그리고,
        /// 카드 바탕은 재봉인·흐려짐·선명이 페이즈 1·2·3처럼 봉인된 배경과 깨어난 배경을 섞는지 검사합니다.
        /// </summary>
        [Test]
        public void Render_SpiritCards_FollowClarity()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            Sprite dormant = NewSprite(4, 4);
            Sprite awakened = NewSprite(4, 4);
            var fog = Track(ScriptableObject.CreateInstance<SealMediumData>());
            SetPrivateField(fog, "_sealMedium", SealMedium.Fog);
            SetPrivateField(fog, "_backgroundSprite", dormant);
            SetPrivateField(fog, "_awakenedBackgroundSprite", awakened);
            var mediums = Track(ScriptableObject.CreateInstance<SealMediumCatalog>());
            SetPrivateField(mediums, "_sealMediums", new[] { fog });
            art.sealMediums = mediums;
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(9, Clarity.Resealed), Spirit(2, Clarity.Faded), Spirit(3, Clarity.Clear) }, false, null,
                0, 3));

            Image resealed = FindIn(Find("Spirit_9"), "Dokkaebi").GetComponent<Image>();
            Assert.AreSame(art.grayscale, resealed.material, "재봉인은 흑백");
            Assert.AreEqual(new Color(1, 1, 1, .6f), resealed.color, "재봉인은 조금 투명");
            Image faded = FindIn(Find("Spirit_2"), "Dokkaebi").GetComponent<Image>();
            Assert.AreNotSame(art.grayscale, faded.material, "흐려짐은 색을 지킨다");
            Assert.AreEqual(new Color(1, 1, 1, .6f), faded.color, "흐려짐은 조금 투명");
            Image clear = FindIn(Find("Spirit_3"), "Dokkaebi").GetComponent<Image>();
            Assert.AreNotSame(art.grayscale, clear.material);
            Assert.AreEqual(Color.white, clear.color);

            Image back = FindIn(Find("Spirit_9"), "Backdrop").GetComponent<Image>();
            Assert.AreSame(dormant, back.sprite);
            Assert.AreEqual(new Color(.82f, .82f, .84f), back.color, "재봉인은 페이즈 1처럼 봉인된 배경을 어둡게");
            Assert.IsNull(FindIn(Find("Spirit_9"), "AwakenedBackdrop"), "깨어난 배경은 섞지 않는다");
            Assert.AreEqual(Color.white, FindIn(Find("Spirit_2"), "Backdrop").GetComponent<Image>().color);
            Image half = FindIn(Find("Spirit_2"), "AwakenedBackdrop").GetComponent<Image>();
            Assert.AreSame(awakened, half.sprite);
            Assert.AreEqual(.5f, half.color.a, 1e-4f, "흐려짐은 페이즈 2처럼 반쯤 섞는다");
            Assert.AreEqual(1f, FindIn(Find("Spirit_3"), "AwakenedBackdrop").GetComponent<Image>().color.a, 1e-4f,
                "선명은 페이즈 3처럼 깨어난 배경");
            Assert.Less(FindIn(Find("Spirit_3"), "AwakenedBackdrop").GetSiblingIndex(),
                FindIn(Find("Spirit_3"), "Dokkaebi").GetSiblingIndex(), "바탕은 도깨비 뒤에 깔린다");
        }

        /// <summary>
        /// 카드 가장자리 연출이 선명이면 없고, 흐려짐이면 비네트만, 재봉인이면 검은 반투명 오버레이 위에 더 진한 비네트인지,
        /// 둘 다 도깨비 위·시대 띠 아래에 놓이고 누름을 막지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void Render_SpiritCards_ShadeByClarity()
        {
            WorkbenchHomeArt art = ArtWithPortraits();
            art.cardVignette = NewSprite(4, 4);
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(9, Clarity.Resealed), Spirit(2, Clarity.Faded), Spirit(3, Clarity.Clear) }, false, null,
                0, 3));

            Assert.IsNull(FindIn(Find("Spirit_3"), "Vignette"), "선명은 비네트가 없다");
            Assert.IsNull(FindIn(Find("Spirit_3"), "Overlay"), "선명은 오버레이가 없다");

            Image faded = FindIn(Find("Spirit_2"), "Vignette").GetComponent<Image>();
            Assert.AreSame(art.cardVignette, faded.sprite);
            Assert.AreEqual(.6f, faded.color.a, 1e-4f);
            Assert.IsFalse(faded.raycastTarget, "누름은 카드가 받는다");
            Assert.IsNull(FindIn(Find("Spirit_2"), "Overlay"), "흐려짐은 오버레이가 없다");

            Transform resealedCard = Find("Spirit_9");
            Image overlay = FindIn(resealedCard, "Overlay").GetComponent<Image>();
            Image resealed = FindIn(resealedCard, "Vignette").GetComponent<Image>();
            Assert.AreEqual(new Color(0, 0, 0, .6f), overlay.color, "검은 반투명");
            Assert.IsNull(overlay.sprite);
            Assert.IsFalse(overlay.raycastTarget);
            Assert.AreEqual(1f, resealed.color.a, 1e-4f, "재봉인은 흐려짐보다 진한 비네트");
            Assert.AreEqual(new Vector2(278, 370), overlay.rectTransform.rect.size, "카드 전체를 덮는다");
            Assert.AreEqual(new Vector2(278, 370), resealed.rectTransform.rect.size);

            int dokkaebi = FindIn(resealedCard, "Dokkaebi").GetSiblingIndex();
            Assert.Less(dokkaebi, overlay.transform.GetSiblingIndex(), "도깨비 위");
            Assert.Less(overlay.transform.GetSiblingIndex(), resealed.transform.GetSiblingIndex(), "오버레이 위에 비네트");
            Assert.Less(resealed.transform.GetSiblingIndex(), FindIn(resealedCard, "Banner").GetSiblingIndex(),
                "시대 띠·이름·칩은 어둡게 하지 않는다");
        }

        /// <summary>비네트 그림이 없으면 재봉인은 오버레이만 깔고 흐려짐은 아무것도 얹지 않는지 검사합니다.</summary>
        [Test]
        public void Render_SpiritCards_ShadeWithoutVignette()
        {
            var view = new WorkbenchHomeView(Root, ArtWithPortraits());
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(9, Clarity.Resealed), Spirit(2, Clarity.Faded) }, false, null, 0, 2));

            Assert.IsNotNull(FindIn(Find("Spirit_9"), "Overlay"));
            Assert.IsNull(FindIn(Find("Spirit_9"), "Vignette"));
            Assert.IsNull(FindIn(Find("Spirit_2"), "Vignette"));
        }

        /// <summary>
        /// 한 줄 글자는 상자가 글꼴의 줄 높이보다 낮으면 TMP가 글자를 모두 줄임표로 지운다(정령 이름이 보이지 않던 원인).
        /// 실제 글꼴로 그린 화면의 한 줄 글자마다 상자 높이가 줄 높이 이상인지 검사합니다.
        /// </summary>
        [Test]
        public void Render_SingleLineLabels_FitTheirFonts()
        {
            const string folder = "Assets/Jamkkaebi/Fonts/TMP/";
            var title = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "KingSejongInstitute-Bold SDF.asset");
            var bubble = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "KingSejongInstitute-Regular SDF.asset");
            var body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "Pretendard-Medium SDF.asset");
            if (!title || !bubble || !body) Assert.Ignore("작업대 글꼴 에셋이 없습니다: " + folder);
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.titleFont = title;
            art.bubbleFont = bubble;
            art.bodyFont = body;
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(new SlotCardData[0],
                new[] { Spirit(1, Clarity.Clear), Spirit(2, Clarity.Faded), Spirit(3, Clarity.Resealed) }, false, null,
                0, 3));

            int checkedLabels = 0;
            foreach (TMP_Text label in _canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!label.font || label.enableAutoSizing ||
                    label.textWrappingMode != TextWrappingModes.NoWrap) continue;
                var face = label.font.faceInfo;
                float line = Mathf.Max(face.lineHeight, face.ascentLine - face.descentLine) * face.scale
                    * label.fontSize / face.pointSize;
                int lines = string.IsNullOrEmpty(label.text) ? 1 : label.text.Split('\n').Length;
                Assert.LessOrEqual(line * lines, label.rectTransform.rect.height,
                    $"{label.transform.parent.name}/{label.name}({label.fontSize}pt)의 상자가 줄 높이보다 낮다");
                checkedLabels++;
            }

            Assert.IsNotNull(FindIn(Find("Spirit_1"), "SpiritName"));
            Assert.Greater(checkedLabels, 6, "정령 이름·유물 이름·선명도 칩을 모두 본다");
        }

        /// <summary>슬롯 말풍선 제목은 굵은 세종학당체(titleFont)로, 굵은 글꼴이 없으면 말풍선 글꼴로 쓰는지 검사합니다.</summary>
        [Test]
        public void Render_SlotBubbleTitle_UsesBoldFont()
        {
            const string folder = "Assets/Jamkkaebi/Fonts/TMP/";
            var bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "KingSejongInstitute-Bold SDF.asset");
            var regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(folder + "KingSejongInstitute-Regular SDF.asset");
            if (!bold || !regular) Assert.Ignore("작업대 글꼴 에셋이 없습니다: " + folder);
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.titleFont = bold;
            art.bubbleFont = regular;
            var slots = new[]
            {
                new SlotCardData(4, RevealLevel.Silhouette, "고려, 석류를 끌어안은 원숭이", "고려", Phase.Unseal, true)
            };
            var view = new WorkbenchHomeView(Root, art);
            view.Render(new WorkbenchHomeData(slots, new SpiritCardData[0], false, null, 1, 3));
            Assert.AreSame(bold, FindIn(Find("Slot_4"), "Title").GetComponent<TMP_Text>().font);

            art.titleFont = null;
            view.Render(new WorkbenchHomeData(slots, new SpiritCardData[0], false, null, 1, 3));
            Assert.AreSame(regular, FindIn(Find("Slot_4"), "Title").GetComponent<TMP_Text>().font, "굵은 글꼴이 없을 때");
        }

        private static SpiritCardData Spirit(int relicId, Clarity clarity) =>
            new SpiritCardData(relicId, "정령" + relicId, "유물" + relicId, clarity, "조선", SealMedium.Fog);

        /// <summary>ScriptableObject의 직렬화 필드를 채운다(SealMediumCatalogTests와 같은 방식).</summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"{target.GetType().Name}에 '{fieldName}' 필드가 없습니다.");
            field.SetValue(target, value);
        }
    }
}
