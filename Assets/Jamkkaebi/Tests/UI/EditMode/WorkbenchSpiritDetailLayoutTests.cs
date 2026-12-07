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
        private static readonly Color TextInk = new Color32(56, 56, 56, 255);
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

        /// <summary>패널·시대 칩·이름 띠·연필·게이지·정화·결과 알약이 시안 자리에 있고, 난이도 버튼은 상세에 없는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_PartsAtDesignPositions()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), Now);

            AssertRect(new Rect(86, 329, 909, 642), Find("Panel"), "Panel");
            AssertRect(new Rect(478.5f, 421.5f, 123, 50), Find("Era"), "Era");
            AssertRect(new Rect(325, 484, 430, 68), Find("Rename"), "이름 띠");
            AssertRect(new Rect(700, 500, 36, 36), Find("Pencil"), "연필");
            AssertRect(new Rect(141, 625, 798, 44), Find("IntimacyFrame"), "게이지 테두리");
            // 1/4 → 792의 1/4
            AssertRect(new Rect(144, 628, 198, 39), Find("IntimacyFill"), "게이지 채움");
            Assert.IsNull(Find("DifficultyFrame"), "난이도는 팝업에서 고른다");
            Assert.IsNull(Find("Difficulty_Normal"));
            Assert.IsNull(Find("DifficultyPopup"), "팝업은 정화 버튼을 눌러야 뜬다");
            AssertRect(new Rect(167, 1685, 747, 154), Find("Purify"), "Purify는 유물 상세와 같은 자리");
            AssertRect(new Rect(409, 1899, 261, 92), Find("Close"), "돌아가기는 유물 상세와 같은 자리");
            AssertRect(new Rect(70, 2064, 940, 70), Find("Status"), "Status는 하단 바(2136) 위");
            Assert.IsFalse(Find("Pencil").GetComponent<Image>().raycastTarget, "연필은 이름 띠의 누름을 가로채지 않는다");
        }

        /// <summary>글자가 시안의 기준선·크기·색에 맞는지 검사합니다. 단계와 횟수는 막대 안 왼쪽·오른쪽 끝에 붙습니다.</summary>
        [Test]
        public void RenderSpirit_TextsOnDesignBaselines()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), Now);

            AssertText("Title", 33.33f, TextInk, 539.2f, 527.9f);
            AssertText("EraName", 29.17f, Color.white, 539.2f, 456.8f);
            AssertText("RelicName", 29.17f, TextInk, 539.3f, 591.2f);
            AssertText("IntimacyLabel", 25, GaugeInk, 188.6f, 617.9f);
            AssertText("CareLabel", 25, GaugeInk, 852.5f, 617.9f);
            AssertText("Name_Resealed", 25, new Color32(112, 105, 105, 255), 391.5f, 837.4f);
            AssertText("Name_Faded", 33.33f, new Color32(161, 96, 96, 255), 540, 858.4f);
            AssertText("Countdown", 33.33f, new Color32(201, 65, 65, 255), 540.3f, 1656);
            Assert.IsNull(Find("Days"), "마지막 정화로부터 지난 날은 쓰지 않는다");
            AssertText("PurifyCaption", 62.5f, Color.white, 543.2f, 1780.5f);
            Assert.IsNull(Find("DifficultyEffect"), "효과는 팝업 카드에 쓴다");

            Rect level = DesignRect(Find("IntimacyLevel"));
            Assert.AreEqual(162, level.x, .05f, "단계는 왼쪽 162에서 시작");
            Assert.AreEqual(TextAlignmentOptions.BaselineLeft, Find("IntimacyLevel").GetComponent<TMP_Text>().alignment);
            Assert.AreEqual(Color.white, Find("IntimacyLevel").GetComponent<TMP_Text>().color, "채움 위의 단계는 흰색");
            Rect count = DesignRect(Find("IntimacyCount"));
            Assert.AreEqual(916, count.x + count.width, .05f, "횟수는 오른쪽 916에서 끝");
            Assert.AreEqual(TextAlignmentOptions.BaselineRight, Find("IntimacyCount").GetComponent<TMP_Text>().alignment);
        }

        private void AssertText(string name, float size, Color color, float x, float baseline)
        {
            RectTransform rect = Find(name);
            Assert.IsNotNull(rect, name);
            var label = rect.GetComponent<TMP_Text>();
            Assert.AreEqual(size, label.fontSize, .01f, name + " 크기");
            Assert.AreEqual((Color32)color, (Color32)label.color, name + " 색");
            Rect at = DesignRect(rect);
            Assert.AreEqual(x, at.x + at.width / 2, .05f, name + " 가운데");
            Assert.AreEqual(baseline, at.y + at.height / 2, .05f, name + " 기준선");
        }

        /// <summary>선명도 매듭은 유물 상세의 단계 매듭보다 44 아래에 같은 크기로 놓이고, 지나온 재봉인에 도장이 찍히는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_ClarityKnots()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), Now);

            AssertRect(new Rect(335, 696, 113, 111), Find("Step_Resealed"), "지나온 재봉인");
            AssertRect(new Rect(473, 684.5f, 134, 134), Find("Step_Faded"), "지금 흐려짐");
            AssertRect(new Rect(634, 696, 112, 111), Find("Step_Clear"), "아직 선명 아님");
            Assert.IsNotNull(Find("Step_Resealed").Find("Stamp"));
            Assert.IsNull(Find("Step_Clear").Find("Stamp"));
            AssertRect(new Rect(437, 746, 46, 11), Find("Line_1"), "왼쪽 선");
            AssertRect(new Rect(596, 745, 46, 11), Find("Line_2"), "오른쪽 선");
        }

        /// <summary>
        /// 난이도 선택 팝업: 화면 전체를 어둡게 가리고, 틀(984×960)이 가운데에 있고, 제목 띠·제목·닫기(X)가 위쪽에,
        /// 선명도 매듭이 정령 상세와 같은 간격으로 띠 아래에, 카드 셋이 그 아래에 있는지 검사합니다.
        /// </summary>
        [Test]
        public void DifficultyPopup_PartsAtDesignPositions()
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
            Assert.AreEqual(new Vector2(984, 960), frame.sizeDelta);
            Assert.AreEqual(Vector2.zero, frame.anchoredPosition, "화면 가운데");
            Assert.AreNotSame(dim, frame.parent, "틀은 바탕의 자식이 아니다(틀을 눌러도 닫히지 않게)");

            AssertRect(new Rect(0, 0, 984, 150), FindIn(frame, "Header"), "제목 띠");
            AssertRect(new Rect(846, 13, 124, 124), FindIn(frame, "Close"), "닫기 누르는 자리");
            AssertRect(new Rect(26, 26, 72, 72), FindIn(frame, "X"), "X 그림");
            TMP_Text title = FindIn(frame, "Title").GetComponent<TMP_Text>();
            Assert.AreEqual("난이도 선택", title.text);
            Assert.AreEqual(62.5f, title.fontSize, .01f);
            Assert.AreEqual(Color.white, title.color);
            Rect titleAt = DesignRect((RectTransform)title.transform);
            Assert.AreEqual(492, titleAt.x + titleAt.width / 2, .05f, "제목 가운데");
            Assert.AreEqual(107.5f, titleAt.y + titleAt.height / 2, .05f, "제목 기준선");

            // 매듭 층은 정령 상세의 매듭 가운데(540, 707.5)를 틀의 (492, 260)으로 옮긴다.
            AssertRect(new Rect(-48, 260 - 707.5f, 1080, 1415), FindIn(frame, "Knots"), "매듭 층");
            AssertRect(new Rect(473, 640.5f, 134, 134), FindIn(frame, "Step_Faded"), "지금 흐릿");
            Assert.IsNull(FindIn(frame, "Notice"), "남은 단계 안내는 쓰지 않는다");

            AssertRect(new Rect(60, 430, 272, 452), FindIn(frame, "DifficultyCard_Easy"), "쉬움 카드");
            AssertRect(new Rect(356, 430, 272, 452), FindIn(frame, "DifficultyCard_Normal"), "보통 카드");
            AssertRect(new Rect(652, 430, 272, 452), FindIn(frame, "DifficultyCard_Hard"), "어려움 카드");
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
                Assert.AreEqual(amount, FindIn(reward, "Amount").GetComponent<TMP_Text>().text, card);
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
