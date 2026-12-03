using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>
    /// 최초 정화 중인 유물 상세가 시안(WorkbenchDetail_intergrated.psd)의 자리·색·글자 크기와
    /// 공개 단계별 도깨비 모습(실루엣과 흰 빛·흑백·원래 색)대로 그려지는지 검사합니다.
    /// </summary>
    public sealed class WorkbenchRelicDetailLayoutTests
    {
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

        private static RelicDetailData Relic(Phase current, RevealLevel reveal, string era = "조선", int relicId = 2) =>
            new RelicDetailData(relicId, reveal, "조선, 쪽머리에 내려앉은 봉황", era,
                WorkbenchViewDataBuilder.FirstRouteSteps(current), WorkbenchText.PurifyButton);

        /// <summary>부모 왼쪽 위 기준 시안 좌표(x, y)와 크기.</summary>
        private static Rect DesignRect(RectTransform rect) =>
            new Rect(rect.anchoredPosition.x, -rect.anchoredPosition.y, rect.sizeDelta.x, rect.sizeDelta.y);

        private static void AssertRect(Rect expected, RectTransform actual, string name)
        {
            Rect at = DesignRect(actual);
            Assert.AreEqual(expected.x, at.x, .05f, name + " x");
            Assert.AreEqual(expected.y, at.y, .05f, name + " y");
            Assert.AreEqual(expected.width, at.width, .05f, name + " 너비");
            Assert.AreEqual(expected.height, at.height, .05f, name + " 높이");
        }

        /// <summary>패널·시대 칩·제목 띠·정화 버튼·닫기 버튼·창문·책상이 시안 자리에 있는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_PartsAtDesignPositions()
        {
            View().RenderRelic(Relic(Phase.Recall, RevealLevel.Form));

            AssertRect(new Rect(86, 369, 909, 642), Find("Panel"), "Panel");
            AssertRect(new Rect(478, 471, 123, 50), Find("Era"), "Era");
            AssertRect(new Rect(273, 545, 535, 66), Find("TitleBar"), "TitleBar");
            AssertRect(new Rect(167, 1685, 747, 154), Find("Purify"), "Purify");
            AssertRect(new Rect(409, 1899, 261, 92), Find("Close"), "Close");
            AssertRect(new Rect(0, 122, 1080, 1052), Find("Window"), "Window");
            AssertRect(new Rect(0, 1350, 1080, 1050), Find("Desk"), "Desk");
            AssertRect(new Rect(0, 1201, 1080, 1199), Find("Shade"), "Shade");
        }

        /// <summary>
        /// 글자는 시안의 기준선에 놓이고(상자 가운데가 기준선), 크기·색이 시안과 같은지 검사합니다.
        /// 이번 단계 이름은 크고 붉으며, 나머지 단계 이름은 작고 회갈색입니다.
        /// </summary>
        [Test]
        public void RenderRelic_TextsOnDesignBaselines()
        {
            View().RenderRelic(Relic(Phase.Recall, RevealLevel.Form));

            AssertText("Title", 33.33f, new Color32(56, 56, 56, 255), 539.2f, 587.9f);
            AssertText("EraName", 29.17f, Color.white, 539.2f, 506.3f);
            AssertText("Notice", 29.17f, new Color32(56, 56, 56, 255), 540.3f, 887.2f);
            AssertText("Name_Unseal", 25, new Color32(112, 105, 105, 255), 391.5f, 793.4f);
            AssertText("Name_Recall", 33.33f, new Color32(161, 96, 96, 255), 540, 814.4f);
            AssertText("Name_Guard", 25, new Color32(112, 105, 105, 255), 690, 793.4f);
            AssertText("PurifyCaption", 62.5f, Color.white, 543.2f, 1780.5f);
            AssertText("CloseCaption", 41.67f, Color.white, 540.7f, 1957.8f);
            Assert.AreEqual("완료하면 도깨비의 색이 돌아와요", Find("Notice").GetComponent<TMP_Text>().text);
        }

        private void AssertText(string name, float size, Color color, float x, float baseline)
        {
            RectTransform rect = Find(name);
            var label = rect.GetComponent<TMP_Text>();
            Assert.AreEqual(size, label.fontSize, .01f, name + " 크기");
            Assert.AreEqual((Color32)color, (Color32)label.color, name + " 색");
            Assert.AreEqual(TextAlignmentOptions.Baseline, label.alignment, name + " 기준선 정렬");
            Assert.AreEqual(TextWrappingModes.NoWrap, label.textWrappingMode, name);
            // 줄 높이 때문에 글자가 지워지지 않도록 상자가 글자 크기보다 넉넉한지
            Assert.Greater(rect.sizeDelta.y, size * 2, name + " 상자 높이");
            Rect at = DesignRect(rect);
            Assert.AreEqual(x, at.x + at.width / 2, .05f, name + " 가운데");
            Assert.AreEqual(baseline, at.y + at.height / 2, .05f, name + " 기준선");
        }

        /// <summary>
        /// 단계 매듭은 상태별 크기로 같은 가운데에 놓이고, 마친 단계에만 도장이 찍히며,
        /// 사이 선은 다다른 단계 쪽이면 붉은색, 잠긴 단계 쪽이면 회색인지 검사합니다.
        /// </summary>
        [Test]
        public void RenderRelic_StepsFollowState()
        {
            View().RenderRelic(Relic(Phase.Recall, RevealLevel.Form));

            AssertRect(new Rect(335, 652, 113, 111), Find("Step_Unseal"), "마친 단계");
            AssertRect(new Rect(473, 640.5f, 134, 134), Find("Step_Recall"), "이번 단계");
            AssertRect(new Rect(634, 652, 112, 111), Find("Step_Guard"), "잠긴 단계");
            Assert.IsNotNull(Find("Step_Unseal").Find("Stamp"), "마친 단계에는 도장");
            AssertRect(new Rect(5, 5, 65, 65), (RectTransform)Find("Step_Unseal").Find("Stamp"), "도장");
            Assert.IsNull(Find("Step_Recall").Find("Stamp"));
            Assert.IsNull(Find("Step_Guard").Find("Stamp"));

            Assert.AreEqual((Color32)new Color32(161, 96, 96, 255), (Color32)Find("Line_1").GetComponent<Image>().color);
            Assert.AreEqual((Color32)new Color32(211, 209, 209, 255), (Color32)Find("Line_2").GetComponent<Image>().color);
            AssertRect(new Rect(437, 702, 46, 11), Find("Line_1"), "왼쪽 선");
            AssertRect(new Rect(596, 701, 46, 11), Find("Line_2"), "오른쪽 선");
        }

        /// <summary>첫 단계(봉인 해제)를 할 차례면 도장이 없고 두 선이 모두 회색인지 검사합니다.</summary>
        [Test]
        public void RenderRelic_FirstStep_NothingDone()
        {
            View().RenderRelic(Relic(Phase.Unseal, RevealLevel.Silhouette));

            AssertRect(new Rect(324.5f, 640.5f, 134, 134), Find("Step_Unseal"), "이번 단계");
            Assert.IsFalse(_root.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Stamp"));
            Assert.AreEqual((Color32)new Color32(211, 209, 209, 255), (Color32)Find("Line_1").GetComponent<Image>().color);
            Assert.AreEqual((Color32)new Color32(211, 209, 209, 255), (Color32)Find("Line_2").GetComponent<Image>().color);
        }

        /// <summary>그림 묶음의 매듭·도장·칩 그림과 외곽선 재질을 쓰고, 시대 칩은 유물의 시대를 따르는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_UsesArtAndOutlines()
        {
            WorkbenchHomeArt art = Art();
            View(art).RenderRelic(Relic(Phase.Recall, RevealLevel.Form, "고려"));

            Assert.AreSame(art.stepDone, Find("Step_Unseal").GetComponent<Image>().sprite);
            Assert.AreSame(art.stepCurrent, Find("Step_Recall").GetComponent<Image>().sprite);
            Assert.AreSame(art.stepLocked, Find("Step_Guard").GetComponent<Image>().sprite);
            Assert.AreSame(art.stepStamp, Find("Stamp").GetComponent<Image>().sprite);
            Assert.AreSame(art.eraChips[1], Find("Era").GetComponent<Image>().sprite, "고려 칩");
            Assert.AreSame(art.purifyButton, Find("Purify").GetComponent<Image>().sprite);
            Assert.AreSame(art.closeButton, Find("Close").GetComponent<Image>().sprite);

            foreach (string name in new[] { "Name_Unseal", "Name_Recall", "Name_Guard" })
                Assert.AreSame(art.stepOutline, Find(name).GetComponent<TMP_Text>().fontSharedMaterial, name);
            Assert.AreSame(art.purifyOutline, Find("PurifyCaption").GetComponent<TMP_Text>().fontSharedMaterial);
        }

        /// <summary>
        /// 봉인을 풀기 전에는 도깨비를 검게 칠하고 뒤에 흰 빛(불투명도 0.6)을 두르며, 빛은 같은 배율로 사방이 넓은지 검사합니다.
        /// 도깨비는 발 너비 178로 발 가운데가 (540, 1541)에 옵니다.
        /// </summary>
        [Test]
        public void RenderRelic_Silhouette_BlackWithGlow()
        {
            WorkbenchHomeArt art = Art();
            View(art).RenderRelic(Relic(Phase.Unseal, RevealLevel.Silhouette));

            RectTransform dokkaebi = Find("Dokkaebi");
            Assert.AreEqual(Color.black, dokkaebi.GetComponent<Image>().color);
            Assert.AreSame(art.portraits[0].silhouette, dokkaebi.GetComponent<Image>().sprite, "틈을 메운 실루엣 그림");
            // 그림 200×100, 발 너비 0.5(100px) → 1.78배. 발 가운데 바닥 (0.5, 1)
            AssertRect(new Rect(540 - 178, 1541 - 178, 356, 178), dokkaebi, "도깨비");

            RectTransform glow = Find("Glow");
            Assert.IsNotNull(glow);
            Assert.AreEqual(.6f, glow.GetComponent<Image>().color.a, 1e-4f);
            float margin = WorkbenchHomeArt.GlowMargin * 1.78f;
            AssertRect(new Rect(540 - 178 - margin, 1541 - 178 - margin, 356 + margin * 2, 178 + margin * 2), glow, "빛");
            Assert.Less(glow.GetSiblingIndex(), dokkaebi.GetSiblingIndex(), "빛은 도깨비 뒤");
        }

        /// <summary>봉인을 풀면 원본 그림에 흑백 재질, 기억을 되찾으면 원래 색이고, 둘 다 빛이 없는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_FormIsGrayscale_NamedIsColor()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);

            view.RenderRelic(Relic(Phase.Recall, RevealLevel.Form));
            Assert.AreSame(art.grayscale, Find("Dokkaebi").GetComponent<Image>().material);
            Assert.AreSame(art.portraits[0].sprite, Find("Dokkaebi").GetComponent<Image>().sprite, "봉인을 풀면 원본 그림");
            Assert.IsNull(Find("Glow"));

            view.RenderRelic(Relic(Phase.Guard, RevealLevel.Named));
            Assert.AreEqual(Color.white, Find("Dokkaebi").GetComponent<Image>().color);
            Assert.AreNotSame(art.grayscale, Find("Dokkaebi").GetComponent<Image>().material);
            Assert.IsNull(Find("Glow"));
        }

        /// <summary>
        /// 화면이 시안보다 짧아 패널이 상단 바 밑으로 들어가면 바 아래(16)로 내리고, 시안 높이에서는 그대로 두는지 검사합니다.
        /// </summary>
        [Test]
        public void SetInsets_ShortScreen_KeepsPanelBelowTopBar()
        {
            WorkbenchDetailView view = View();
            view.RenderRelic(Relic(Phase.Recall, RevealLevel.Form));

            view.SetInsets(250f / 2400, 264f / 2400);
            Assert.AreEqual(0, Find("Card").anchoredPosition.y, .01f, "시안 높이");

            _root.sizeDelta = new Vector2(1080, 1920);
            view.SetInsets(250f / 1920, 264f / 1920);
            // 패널 위 = 369 - 480 = -111, 바 아래 = 250 + 16 → 377 내린다
            Assert.AreEqual(-377, Find("Card").anchoredPosition.y, .01f, "짧은 화면");
        }

        private WorkbenchHomeArt Art()
        {
            var art = Track(ScriptableObject.CreateInstance<WorkbenchHomeArt>());
            art.stepDone = NewSprite();
            art.stepCurrent = NewSprite();
            art.stepLocked = NewSprite();
            art.stepStamp = NewSprite();
            art.purifyButton = NewSprite();
            art.closeButton = NewSprite();
            art.eraChips = new[] { NewSprite(), NewSprite(), NewSprite() };
            art.stepOutline = Track(new Material(Shader.Find("UI/Default")));
            art.purifyOutline = Track(new Material(Shader.Find("UI/Default")));
            art.grayscale = Track(new Material(Shader.Find("UI/Default")));
            art.portraits.Add(new WorkbenchHomeArt.Portrait
            {
                relicId = 2, sprite = NewSprite(200, 100), feet = new Vector2(.5f, 1), feetWidth = .5f,
                glow = NewSprite(200 + WorkbenchHomeArt.GlowMargin * 2, 100 + WorkbenchHomeArt.GlowMargin * 2),
                silhouette = NewSprite(200, 100)
            });
            return art;
        }

        private Sprite NewSprite(int width = 4, int height = 4)
        {
            Texture2D texture = Track(new Texture2D(width, height));
            return Track(Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f)));
        }
    }
}
