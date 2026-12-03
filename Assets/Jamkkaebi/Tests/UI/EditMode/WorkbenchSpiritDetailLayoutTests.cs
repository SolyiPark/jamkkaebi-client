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
    /// 난이도 버튼 상태(고름·어둡게·회색), 선명도별 도깨비 모습대로 그려지는지 검사합니다.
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

        private RectTransform Find(string name) =>
            (RectTransform)_root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>조선의 정령(relicId 2). 보통·어려움만 고를 수 있다. 다음 선명도까지 하루 넘게 남았다.</summary>
        private static SpiritDetailData Spirit(Clarity clarity, IntimacyGauge? gauge = null)
        {
            var enabled = clarity == Clarity.Clear
                ? new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }
                : new[] { MinigameDifficulty.Normal, MinigameDifficulty.Hard };
            var options = new[] { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard }
                .Select(d => new DifficultyOption(d, RestorePolicy.Default.EffectOf(d), enabled.Contains(d)))
                .ToList();
            return new SpiritDetailData(2, "거북이", "거북이 모양 연적", "조선", clarity, gauge ?? new IntimacyGauge(2, 1, 4),
                WorkbenchViewDataBuilder.ClaritySteps(clarity), null, "마지막 정화로부터 4일이 지났어요", WorkbenchText.PurifyButton,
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

        /// <summary>패널·시대 칩·이름 띠·연필·게이지·난이도 버튼·정화·돌아가기·결과 알약이 시안 자리에 있는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_PartsAtDesignPositions()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);

            AssertRect(new Rect(86, 329, 909, 642), Find("Panel"), "Panel");
            AssertRect(new Rect(478.5f, 421.5f, 123, 50), Find("Era"), "Era");
            AssertRect(new Rect(325, 484, 430, 68), Find("Rename"), "이름 띠");
            AssertRect(new Rect(700, 500, 36, 36), Find("Pencil"), "연필");
            AssertRect(new Rect(141, 625, 798, 44), Find("IntimacyFrame"), "게이지 테두리");
            // 1/4 → 792의 1/4
            AssertRect(new Rect(144, 628, 198, 39), Find("IntimacyFill"), "게이지 채움");
            AssertRect(new Rect(307, 1637, 467, 86), Find("DifficultyFrame"), "흰 캡슐");
            AssertRect(new Rect(309, 1639, 157, 82), Find("Difficulty_Easy"), "쉬움");
            AssertRect(new Rect(462, 1639, 157, 82), Find("Difficulty_Normal"), "보통");
            AssertRect(new Rect(615, 1639, 157, 82), Find("Difficulty_Hard"), "어려움");
            Assert.AreEqual(Color.white, Find("DifficultyFrame").GetComponent<Image>().color, "캡슐은 버튼 밝기와 상관없이 흰색");
            Assert.Less(Find("DifficultyFrame").GetSiblingIndex(), Find("Difficulty_Easy").GetSiblingIndex(), "캡슐은 버튼 뒤");
            AssertRect(new Rect(167, 1782, 747, 154), Find("Purify"), "Purify");
            AssertRect(new Rect(409, 1968, 261, 92), Find("Close"), "Close");
            AssertRect(new Rect(70, 2064, 940, 70), Find("Status"), "Status는 하단 바(2136) 위");
            Assert.IsFalse(Find("Pencil").GetComponent<Image>().raycastTarget, "연필은 이름 띠의 누름을 가로채지 않는다");
        }

        /// <summary>글자가 시안의 기준선·크기·색에 맞는지 검사합니다. 단계와 횟수는 막대 안 왼쪽·오른쪽 끝에 붙습니다.</summary>
        [Test]
        public void RenderSpirit_TextsOnDesignBaselines()
        {
            View().RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);

            AssertText("Title", 33.33f, TextInk, 539.2f, 527.9f);
            AssertText("EraName", 29.17f, Color.white, 539.2f, 456.8f);
            AssertText("RelicName", 29.17f, TextInk, 539.3f, 591.2f);
            AssertText("IntimacyLabel", 25, GaugeInk, 188.6f, 617.9f);
            AssertText("CareLabel", 25, GaugeInk, 852.5f, 617.9f);
            AssertText("Name_Resealed", 25, new Color32(112, 105, 105, 255), 391.5f, 837.4f);
            AssertText("Name_Faded", 33.33f, new Color32(161, 96, 96, 255), 540, 858.4f);
            AssertText("Countdown", 33.33f, new Color32(201, 65, 65, 255), 540.3f, 1570.2f);
            AssertText("Days", 33.33f, Color.white, 540.3f, 1613.2f);
            AssertText("PurifyCaption", 62.5f, Color.white, 543.2f, 1877.5f);
            AssertText("DifficultyEffect", 25, Color.white, 540.3f, 1756);
            Assert.AreEqual("한 단계 복구", Find("DifficultyEffect").GetComponent<TMP_Text>().text, "고른 보통의 효과");
            AssertText("CloseCaption", 41.67f, Color.white, 540.7f, 2026.8f);

            Rect level = DesignRect(Find("IntimacyLevel"));
            Assert.AreEqual(162, level.x, .05f, "단계는 왼쪽 162에서 시작");
            Assert.AreEqual(TextAlignmentOptions.BaselineLeft, Find("IntimacyLevel").GetComponent<TMP_Text>().alignment);
            Assert.AreEqual(Color.white, Find("IntimacyLevel").GetComponent<TMP_Text>().color, "채움 위의 단계는 흰색");
            Rect count = DesignRect(Find("IntimacyCount"));
            Assert.AreEqual(916, count.x + count.width, .05f, "횟수는 오른쪽 916에서 끝");
            Assert.AreEqual(TextAlignmentOptions.BaselineRight, Find("IntimacyCount").GetComponent<TMP_Text>().alignment);

            RectTransform hard = Find("Difficulty_Hard");
            var label = hard.Find("Label").GetComponent<TMP_Text>();
            Assert.AreEqual("어려움", label.text);
            Rect at = DesignRect((RectTransform)label.transform);
            Assert.AreEqual(689 - 615, at.x + at.width / 2, .05f, "어려움 글자 가운데");
            Rect easyAt = DesignRect((RectTransform)Find("Difficulty_Easy").Find("Label"));
            Assert.AreEqual(392 - 309, easyAt.x + easyAt.width / 2, .05f, "쉬움 글자 가운데");
            Assert.AreEqual(1689.6f - 1639, at.y + at.height / 2, .05f, "어려움 글자 기준선");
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
            View().RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);

            AssertRect(new Rect(335, 696, 113, 111), Find("Step_Resealed"), "지나온 재봉인");
            AssertRect(new Rect(473, 684.5f, 134, 134), Find("Step_Faded"), "지금 흐려짐");
            AssertRect(new Rect(634, 696, 112, 111), Find("Step_Clear"), "아직 선명 아님");
            Assert.IsNotNull(Find("Step_Resealed").Find("Stamp"));
            Assert.IsNull(Find("Step_Clear").Find("Stamp"));
            AssertRect(new Rect(437, 746, 46, 11), Find("Line_1"), "왼쪽 선");
            AssertRect(new Rect(596, 745, 46, 11), Find("Line_2"), "오른쪽 선");
        }

        /// <summary>
        /// 그림 묶음이 있으면 고른 난이도는 원래 색, 고르지 않은 것은 어둡게, 고를 수 없는 것은 흑백 재질과 회색 외곽선에
        /// 고르지 않은 것보다 더 어두운지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_DifficultyStates()
        {
            WorkbenchHomeArt art = Art();
            View(art).RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);

            Image easy = Find("Difficulty_Easy").GetComponent<Image>();
            Image normal = Find("Difficulty_Normal").GetComponent<Image>();
            Image hard = Find("Difficulty_Hard").GetComponent<Image>();
            Assert.AreSame(art.difficultyButtons[0], easy.sprite);
            Assert.AreSame(art.difficultyButtons[1], normal.sprite);
            Assert.AreSame(art.difficultyButtons[2], hard.sprite);

            Assert.AreSame(art.grayscale, easy.material, "고를 수 없으면 회색");
            Assert.AreSame(art.difficultyDisabledOutline, LabelOf(easy).fontSharedMaterial);
            Assert.Less(easy.color.r, hard.color.r, "고를 수 없는 버튼은 고르지 않은 버튼보다 더 어둡다");
            Assert.Less(LabelOf(easy).color.r, LabelOf(hard).color.r);

            Assert.AreEqual(Color.white, normal.color, "고른 난이도는 원래 색");
            Assert.AreNotSame(art.grayscale, normal.material);
            Assert.AreSame(art.difficultyOutlines[1], LabelOf(normal).fontSharedMaterial);
            Assert.AreEqual(Color.white, LabelOf(normal).color);

            Assert.Less(hard.color.r, 1, "고르지 않은 난이도는 어둡게");
            Assert.AreEqual(1, hard.color.a);
            Assert.AreSame(art.difficultyOutlines[2], LabelOf(hard).fontSharedMaterial);
            Assert.Less(LabelOf(hard).color.r, 1);
        }

        private static TMP_Text LabelOf(Image button) => button.transform.Find("Label").GetComponent<TMP_Text>();

        /// <summary>선명하면 쉬움도 고를 수 있어 회색 버튼이 없는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_Clear_AllDifficultiesEnabled()
        {
            WorkbenchHomeArt art = Art();
            View(art).RenderSpirit(Spirit(Clarity.Clear), MinigameDifficulty.Easy, Now);

            foreach (string name in new[] { "Difficulty_Easy", "Difficulty_Normal", "Difficulty_Hard" })
                Assert.AreNotSame(art.grayscale, Find(name).GetComponent<Image>().material, name);
            Assert.AreEqual(Color.white, Find("Difficulty_Easy").GetComponent<Image>().color);
            Assert.AreEqual("흐려짐까지 3일 00:00", Find("Countdown").GetComponent<TMP_Text>().text);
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

            view.RenderSpirit(Spirit(Clarity.Clear), MinigameDifficulty.Normal, Now);
            Image dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            // 그림 200×100, 발 너비 0.5(100px) → 1.867배
            AssertRect(new Rect(540 - 186.7f, 1501 - 186.7f, 373.4f, 186.7f), dokkaebi.rectTransform, "도깨비");
            Assert.AreSame(art.portraits[0].sprite, dokkaebi.sprite);
            Assert.AreEqual(Color.white, dokkaebi.color);
            Assert.IsNull(Find("Glow"), "정령에는 빛이 없다");

            view.RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);
            dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            Assert.AreEqual(.6f, dokkaebi.color.a, 1e-4f);
            Assert.AreNotSame(art.grayscale, dokkaebi.material);

            view.RenderSpirit(Spirit(Clarity.Resealed), MinigameDifficulty.Normal, Now);
            dokkaebi = Find("Dokkaebi").GetComponent<Image>();
            Assert.AreSame(art.grayscale, dokkaebi.material);
            Assert.AreEqual(.6f, dokkaebi.color.a, 1e-4f);
            Assert.IsNull(Find("Countdown"), "재봉인은 더 떨어지지 않아 남은 시간이 없다");
            Assert.IsNotNull(Find("Days"));
        }

        /// <summary>친밀도가 0이면 채움이 없고 단계 글자가 녹색이며, 최고 단계면 가득 채우고 "최고"라고 쓰는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_IntimacyEdges()
        {
            WorkbenchDetailView view = View();

            view.RenderSpirit(Spirit(Clarity.Faded, new IntimacyGauge(1, 0, 3)), MinigameDifficulty.Normal, Now);
            Assert.IsNull(Find("IntimacyFill"));
            Assert.AreEqual((Color32)GaugeInk, (Color32)Find("IntimacyLevel").GetComponent<TMP_Text>().color);
            Assert.AreEqual("0/3", Find("IntimacyCount").GetComponent<TMP_Text>().text);

            view.RenderSpirit(Spirit(Clarity.Faded, new IntimacyGauge(5, 0, 0)), MinigameDifficulty.Normal, Now);
            AssertRect(new Rect(144, 628, 792, 39), Find("IntimacyFill"), "최고 단계");
            Assert.AreEqual("최고", Find("IntimacyCount").GetComponent<TMP_Text>().text);
            Assert.AreEqual("5단계", Find("IntimacyLevel").GetComponent<TMP_Text>().text);
        }

        /// <summary>짧은 화면에서는 패널을 상단 바 아래(16)로 내리는지 검사합니다.</summary>
        [Test]
        public void SetInsets_ShortScreen_KeepsPanelBelowTopBar()
        {
            WorkbenchDetailView view = View();
            view.RenderSpirit(Spirit(Clarity.Faded), MinigameDifficulty.Normal, Now);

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
            art.difficultyButtons = new[] { NewSprite(), NewSprite(), NewSprite() };
            art.difficultyOutlines = new[] { NewMaterial(), NewMaterial(), NewMaterial() };
            art.difficultyDisabledOutline = NewMaterial();
            art.grayscale = NewMaterial();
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
