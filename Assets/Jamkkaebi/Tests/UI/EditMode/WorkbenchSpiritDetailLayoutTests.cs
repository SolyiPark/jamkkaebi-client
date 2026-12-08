using System;
using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.Gameplay.Relic;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 최초 정화를 마친 정령의 상세가 시안(WorkbenchRelicDetail_integrated.psd)의 자리·색·글자 크기와
    /// 선명도별 도깨비 모습대로 그려지는지, 난이도 선택 팝업의 자리와 카드 상태(고를 수 있음·회색)를 검사합니다.
    /// </summary>
    public sealed class WorkbenchSpiritDetailLayoutTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc);
        private static readonly Color GaugeInk = new Color32(61, 115, 108, 255);

        private readonly List<Object> _created = new List<Object>();
        private RectTransform _root;
        private Font _font;

        [SetUp]
        public void SetUp()
        {
            _root = Track(new GameObject("Root", typeof(RectTransform))).GetComponent<RectTransform>();
            _root.sizeDelta = new Vector2(1080, 2400);
            _font = Track(Font.CreateDynamicFontFromOSFont("Arial", 16));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                if (created) Object.DestroyImmediate(created);
            _created.Clear();
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private WorkbenchDetailView View(WorkbenchHomeArt art = null) => new WorkbenchDetailView(_root, _font, _root, art);

        private RectTransform Find(string name) => FindIn(_root, name);

        private static RectTransform FindIn(Transform root, string name) =>
            (RectTransform)root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>조선의 정령(relicId 2). 보통·어려움만 고를 수 있다. 다음 선명도까지 하루 넘게 남았다.</summary>
        private static SpiritDetailData Spirit(Clarity clarity, IntimacyGauge? gauge = null)
        {
            var enabled = clarity == Clarity.Clear
                ? new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }
                : new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard };
            var options = new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }
                .Select(d => new DifficultyOption(d, RestorePolicy.Default.EffectOf(d), enabled.Contains(d),
                    DifficultyClearRewards.JeongseongOf(d)))
                .ToList();
            return new SpiritDetailData(2, "거북이", "거북이 모양 연적", "조선", clarity, gauge ?? new IntimacyGauge(2, 1, 4),
                WorkbenchViewDataBuilder.ClaritySteps(clarity), null, WorkbenchText.PurifyButton,
                options, Now + TimeSpan.FromDays(3));
        }

        /// <summary>부모 왼쪽 위 기준 시안 좌표(x, y)와 크기. 피벗과 배율을 따져 보이는 사각형을 낸다.</summary>
        private static Rect DesignRect(RectTransform rect)
        {
            float width = rect.sizeDelta.x * rect.localScale.x;
            float height = rect.sizeDelta.y * rect.localScale.y;
            return new Rect(rect.anchoredPosition.x - rect.pivot.x * width,
                -rect.anchoredPosition.y - (1 - rect.pivot.y) * height, width, height);
        }

        private static void AssertRect(Rect expected, RectTransform actual, string name)
        {
            Assert.IsNotNull(actual, name);
            Rect at = DesignRect(actual);
            Assert.AreEqual(expected.x, at.x, .05f, name + " x");
            Assert.AreEqual(expected.y, at.y, .05f, name + " y");
            Assert.AreEqual(expected.width, at.width, .05f, name + " 너비");
            Assert.AreEqual(expected.height, at.height, .05f, name + " 높이");
        }

        /// <summary>
        /// 난이도는 상세가 아니라 팝업에서 고르고, 연필은 이름 띠의 누름을 가로채지 않으며,
        /// 친밀도 단계·횟수는 막대 안 왼쪽·오른쪽 끝에 붙는지 검사합니다. 시안 자리·크기는 화면을 보고 확인합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_LeavesDifficultyToThePopup()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), Now);

            Assert.IsNull(Find("DifficultyFrame"), "난이도는 팝업에서 고른다");
            Assert.IsNull(Find("Difficulty_Normal"));
            Assert.IsNull(Find("DifficultyPopup"), "팝업은 정화 버튼을 눌러야 뜬다");
            Assert.IsNull(Find("DifficultyEffect"), "효과는 팝업 카드에 쓴다");
            Assert.IsNull(Find("Days"), "마지막 정화로부터 지난 날은 쓰지 않는다");
            Assert.IsFalse(Find("Pencil").GetComponent<Image>().raycastTarget, "연필은 이름 띠의 누름을 가로채지 않는다");
            Assert.AreEqual(TextAlignmentOptions.BaselineLeft, Find("IntimacyLevel").GetComponent<TMP_Text>().alignment);
            Assert.AreEqual(TextAlignmentOptions.BaselineRight, Find("IntimacyCount").GetComponent<TMP_Text>().alignment);
        }

        /// <summary>선명도 매듭에서 지나온 재봉인에만 도장이 찍히는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_ClarityKnots()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), Now);

            Assert.IsNotNull(Find("Step_Resealed").Find("Stamp"));
            Assert.IsNull(Find("Step_Clear").Find("Stamp"));
        }

        /// <summary>
        /// 난이도 선택 팝업이 상세 화면 맨 위에 뜨고, 막이 화면 전체를 덮으며, 틀은 막의 자식이 아니라(틀을 눌러도 닫히지 않게)
        /// 제목과 카드 셋이 있는지 검사합니다. 시안 자리·크기는 화면을 보고 확인합니다.
        /// </summary>
        [Test]
        public void DifficultyPopup_CoversTheDetailWithItsCards()
        {
            WorkbenchDetailView view = View();
            view.RenderSpirit(Spirit(Clarity.Faded), Now);
            view.ShowDifficultyPopup(Spirit(Clarity.Faded));

            RectTransform popup = Find("DifficultyPopup");
            Assert.IsNotNull(popup);
            Assert.AreEqual(_root.childCount - 1, popup.GetSiblingIndex(), "상세 화면 맨 위");
            Assert.IsTrue(view.DifficultyPopupShowing);
            RectTransform dim = FindIn(popup, "Dim");
            Assert.AreEqual(Vector2.zero, dim.anchorMin);
            Assert.AreEqual(Vector2.one, dim.anchorMax);
            RectTransform frame = FindIn(popup, "Frame");
            Assert.AreNotSame(dim, frame.parent, "틀은 바탕의 자식이 아니다(틀을 눌러도 닫히지 않게)");
            Assert.AreEqual("난이도 선택", FindIn(frame, "Title").GetComponent<TMP_Text>().text);
            Assert.IsNull(FindIn(frame, "Notice"), "남은 단계 안내는 쓰지 않는다");
            Assert.IsNotNull(FindIn(frame, "DifficultyCard_Easy"));
            Assert.IsNotNull(FindIn(frame, "DifficultyCard_Normal"));
            Assert.IsNotNull(FindIn(frame, "DifficultyCard_Hard"));
        }

        /// <summary>
        /// 흐릿일 때: 쉬움(시간 초기화)은 고를 수 없어 흑백 재질·회색 이름·이유를 쓰고, 보통·어려움은 원래 색에
        /// 효과와 바뀔 선명도("흐릿 → 반짝")를 쓰는지 검사합니다.
        /// </summary>
        [Test]
        public void DifficultyPopup_CardStates()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);
            view.RenderSpirit(Spirit(Clarity.Faded), Now);
            view.ShowDifficultyPopup(Spirit(Clarity.Faded));

            Image easy = Find("DifficultyCard_Easy").GetComponent<Image>();
            Image normal = Find("DifficultyCard_Normal").GetComponent<Image>();
            Image hard = Find("DifficultyCard_Hard").GetComponent<Image>();
            Assert.AreSame(art.difficultyCards[0], easy.sprite);
            Assert.AreSame(art.difficultyCards[1], normal.sprite);
            Assert.AreSame(art.difficultyCards[2], hard.sprite);

            Assert.AreSame(art.grayscale, easy.material, "고를 수 없으면 흑백");
            Assert.Less(easy.color.r, 1, "고를 수 없으면 어둡게");
            Assert.AreSame(art.difficultyDisabledOutline, Text(easy, "Name").fontSharedMaterial);
            Assert.AreEqual("복구 중에는\n고를 수 없어요", Text(easy, "Locked").text);
            Assert.IsNull(easy.transform.Find("Effect"));
            Assert.IsNull(easy.GetComponent<Button>(), "고를 수 없는 카드는 버튼이 아니다");

            Assert.AreEqual(Color.white, normal.color);
            Assert.AreNotSame(art.grayscale, normal.material);
            Assert.AreSame(art.difficultyOutlines[1], Text(normal, "Name").fontSharedMaterial);
            Assert.AreEqual("보통", Text(normal, "Name").text);
            Assert.AreEqual("한 단계 복구", Text(normal, "Effect").text);
            Assert.AreEqual("흐릿 → <color=#a16060><b>반짝</b></color>", Text(normal, "Result").text);
            Assert.AreEqual("전체 복구", Text(hard, "Effect").text);
            Assert.AreSame(art.difficultyOutlines[2], Text(hard, "Name").fontSharedMaterial);
        }

        private static TMP_Text Text(Image card, string name) => card.transform.Find(name).GetComponent<TMP_Text>();

        /// <summary>
        /// 카드마다 아래쪽 가운데(카드 기준 69.5, 334)에 강화 비용 칸과 같은 하트 알약(133×52)이 있고 받는 정성(+2·+5·+8)을 쓰는지,
        /// 고를 수 있는 카드는 초록 숫자, 고를 수 없는 카드는 흑백으로 어두운 알약에 회색 숫자인지 검사합니다.
        /// </summary>
        [Test]
        public void DifficultyPopup_CardRewards()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);
            view.RenderSpirit(Spirit(Clarity.Faded), Now);
            view.ShowDifficultyPopup(Spirit(Clarity.Faded));

            var expected = new[] { ("DifficultyCard_Easy", "+2"), ("DifficultyCard_Normal", "+5"), ("DifficultyCard_Hard", "+8") };
            foreach ((string card, string amount) in expected)
            {
                RectTransform reward = FindIn(Find(card), "Reward");
                AssertRect(new Rect(69.5f, 334, 133, 52), reward, card + " 보상 칸");
                Assert.AreSame(art.levelUpCostPill, reward.GetComponent<Image>().sprite, card + " 강화 비용 칸 그림");
                Assert.AreEqual(amount, System.Text.RegularExpressions.Regex.Replace(FindIn(reward, "Amount").GetComponent<TMP_Text>().text, "<[^>]*>", ""), card);
            }

            Image easy = FindIn(Find("DifficultyCard_Easy"), "Reward").GetComponent<Image>();
            Assert.AreSame(art.grayscale, easy.material, "고를 수 없으면 흑백");
            Assert.Less(easy.color.r, 1, "고를 수 없으면 어둡게");
            Assert.AreEqual((Color32)new Color32(110, 110, 110, 255),
                (Color32)FindIn(easy.rectTransform, "Amount").GetComponent<TMP_Text>().color, "고를 수 없으면 회색 숫자");

            Image normal = FindIn(Find("DifficultyCard_Normal"), "Reward").GetComponent<Image>();
            Assert.AreNotSame(art.grayscale, normal.material);
            Assert.AreEqual(Color.white, normal.color);
            Assert.AreEqual((Color32)new Color32(43, 128, 110, 255),
                (Color32)FindIn(normal.rectTransform, "Amount").GetComponent<TMP_Text>().color, "얻는 정성은 초록");
            Assert.IsFalse(normal.raycastTarget, "보상 칸은 카드의 누름을 가로채지 않는다");
        }

        /// <summary>반짝이면 쉬움도 고를 수 있어 회색 카드가 없고, 쉬움은 "시간 초기화"·"반짝 → 반짝"인지 검사합니다.</summary>
        [Test]
        public void DifficultyPopup_Clear_AllCardsEnabled()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);
            view.RenderSpirit(Spirit(Clarity.Clear), Now);
            view.ShowDifficultyPopup(Spirit(Clarity.Clear));

            foreach (string name in new[] { "DifficultyCard_Easy", "DifficultyCard_Normal", "DifficultyCard_Hard" })
                Assert.AreNotSame(art.grayscale, Find(name).GetComponent<Image>().material, name);
            Image easy = Find("DifficultyCard_Easy").GetComponent<Image>();
            Assert.AreEqual("시간 초기화", Text(easy, "Effect").text);
            Assert.AreEqual("반짝 → <color=#a16060><b>반짝</b></color>", Text(easy, "Result").text);
            Assert.AreEqual("흐릿 상태까지 3일 00:00", Find("Countdown").GetComponent<TMP_Text>().text);
        }

        /// <summary>
        /// 도깨비는 발 너비 186.7로 발 가운데가 (540, 1501)에 오고, 선명이면 원래 색, 흐려짐이면 반투명,
        /// 재봉인이면 흑백 반투명이며 남은 시간을 감추는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_DokkaebiByClarity()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);

            view.RenderSpirit(Spirit(Clarity.Clear), Now);
            Image dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            // 그림 200×100, 발 너비 0.5(100px) → 1.867배
            AssertRect(new Rect(540 - 186.7f, 1501 - 186.7f, 373.4f, 186.7f), dokkaebi.rectTransform, "도깨비");
            Assert.AreSame(art.portraits[0].sprite, dokkaebi.sprite);
            Assert.AreEqual(Color.white, dokkaebi.color);
            Assert.IsNull(Find("Glow"), "정령에는 빛이 없다");

            view.RenderSpirit(Spirit(Clarity.Faded), Now);
            dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            Assert.AreEqual(.6f, dokkaebi.color.a, 1e-4f);
            Assert.AreNotSame(art.grayscale, dokkaebi.material);

            view.RenderSpirit(Spirit(Clarity.Resealed), Now);
            dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            Assert.AreSame(art.grayscale, dokkaebi.material);
            Assert.AreEqual(.6f, dokkaebi.color.a, 1e-4f);
            Assert.IsNull(Find("Countdown"), "재봉인은 더 떨어지지 않아 남은 시간이 없다");
            Assert.IsNull(Find("Days"), "깜깜이면 책상 앞에 아무 글자도 없다");
        }

        /// <summary>친밀도가 0이면 채움이 없고 단계 글자가 녹색이며, 최고 단계면 가득 채우고 "최고"라고 쓰는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_IntimacyEdges()
        {
            WorkbenchDetailView view = View();

            view.RenderSpirit(Spirit(Clarity.Faded, new IntimacyGauge(1, 0, 3)), Now);
            Assert.IsNull(Find("IntimacyFill"));
            Assert.AreEqual((Color32)GaugeInk, (Color32)Find("IntimacyLevel").GetComponent<TMP_Text>().color);
            Assert.AreEqual("0/3", Find("IntimacyCount").GetComponent<TMP_Text>().text);

            view.RenderSpirit(Spirit(Clarity.Faded, new IntimacyGauge(5, 0, 0)), Now);
            AssertRect(new Rect(144, 628, 792, 39), Find("IntimacyFill"), "최고 단계");
            Assert.AreEqual("최고", Find("IntimacyCount").GetComponent<TMP_Text>().text);
            Assert.AreEqual("5단계", Find("IntimacyLevel").GetComponent<TMP_Text>().text);
        }

        /// <summary>짧은 화면에서는 패널을 상단 바 아래(16)로 내리는지 검사합니다.</summary>
        [Test]
        public void SetInsets_ShortScreen_KeepsPanelBelowTopBar()
        {
            WorkbenchDetailView view = View();
            view.RenderSpirit(Spirit(Clarity.Faded), Now);

            view.SetInsets(250f / 2400, 264f / 2400);
            Assert.AreEqual(0, Find("Card").anchoredPosition.y, .01f, "시안 높이");

            _root.sizeDelta = new Vector2(1080, 1920);
            view.SetInsets(250f / 1920, 264f / 1920);
            // 패널 위 = 329 - 480 = -151, 바 아래 = 250 + 16 → 417 내린다
            Assert.AreEqual(-417, Find("Card").anchoredPosition.y, .01f, "짧은 화면");
        }

        private WorkbenchHomeArt Art()
        {
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.difficultyCards = new[] { NewSprite(), NewSprite(), NewSprite() };
            art.difficultyOutlines = new[] { NewMaterial(), NewMaterial(), NewMaterial() };
            art.difficultyDisabledOutline = NewMaterial();
            art.grayscale = NewMaterial();
            art.levelUpCostPill = NewSprite();
            art.portraits.Add(new WorkbenchHomeArt.Portrait
            {
                relicId = 2, sprite = NewSprite(200, 100), feet = new Vector2(.5f, 1), feetWidth = .5f
            });
            return art;
        }

        private Material NewMaterial() => Track(new Material(Shader.Find("UI/Default")));

        private Sprite NewSprite(int width = 4, int height = 4)
        {
            Texture2D texture = Track(new Texture2D(width, height));
            return Track(Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f)));
        }
    }
}
