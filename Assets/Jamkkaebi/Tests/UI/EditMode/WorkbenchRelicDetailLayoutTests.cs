using System.Collections.Generic;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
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

        /// <summary>회상 단계의 안내 문구를 검사합니다. 시안 자리·크기는 화면을 보고 확인합니다.</summary>
        [Test]
        public void RenderRelic_RecallShowsTheNotice()
        {
            View().RenderRelic(Relic(Phase.Recall, RevealLevel.Form));

            Assert.AreEqual("완료하면 도깨비의 색이 돌아와요", Find("Notice").GetComponent<TMP_Text>().text);
        }

        /// <summary>
        /// 받는 정성을 알면 정화 버튼 글자 오른쪽에 난이도 카드와 같은 "+N" 칸을 두고, 글자와 칸 덩어리를 버튼 가운데에 놓는지,
        /// 칸은 누르기를 받지 않는지, 모르면 칸 없이 글자만 가운데인지 검사합니다.
        /// </summary>
        [Test]
        public void RenderRelic_ShowsTheJeongseongRewardBesideThePurifyCaption()
        {
            WorkbenchHomeArt art = Art();
            art.levelUpCostPill = NewSprite();
            WorkbenchDetailView view = View(art);
            view.RenderRelic(new RelicDetailData(2, RevealLevel.Form, "조선, 쪽머리에 내려앉은 봉황", "조선",
                WorkbenchViewDataBuilder.FirstRouteSteps(Phase.Recall), WorkbenchText.PurifyButton, 5));

            RectTransform pill = Find("PurifyReward");
            Assert.IsNotNull(pill);
            Assert.AreSame(art.levelUpCostPill, pill.GetComponent<Image>().sprite, "난이도 카드와 같은 하트 알약");
            Assert.IsFalse(pill.GetComponent<Image>().raycastTarget, "눌러도 정화 버튼이 눌린다");
            TMP_Text amount = pill.Find("Amount").GetComponent<TMP_Text>();
            Assert.AreEqual("+5", System.Text.RegularExpressions.Regex.Replace(amount.text, "<[^>]*>", ""));
            StringAssert.StartsWith("<voffset=", amount.text, "\"+\"만 숫자 가운데 높이로 올린다");
            // 숫자 가운데(기준선에서 0.353em 위)가 칸 세로 가운데에 온다. 글자 상자 가운데가 기준선이다.
            RectTransform amountRect = amount.rectTransform;
            float digitMiddle = -amountRect.anchoredPosition.y + amountRect.sizeDelta.y / 2 - amount.fontSize * 11.3f / 32;
            Assert.AreEqual(pill.sizeDelta.y / 2, digitMiddle, .05f, "숫자 가운데가 칸 가운데");
            Assert.AreEqual((Color32)new Color32(43, 128, 110, 255), (Color32)amount.color);

            Rect caption = DesignRect(Find("PurifyCaption"));
            Rect reward = DesignRect(pill);
            // 강화 버튼(113 높이) 안의 비용 칸(133×52)과 같은 비율로 정화 버튼(154 높이)에 맞춘다
            float scale = 154f / 113f;
            Assert.AreEqual(133 * scale, reward.width, .05f);
            Assert.AreEqual(52 * scale, reward.height, .05f);
            Assert.AreEqual(1762, reward.y + reward.height / 2, .05f, "칸의 세로 가운데가 버튼 가운데");
            Assert.AreEqual(29.17f * scale, amount.fontSize, .05f, "숫자도 같은 비율로 키운다");
            Assert.Less(caption.x + caption.width, reward.x, "칸은 글자 오른쪽");
            float groupCenter = (caption.x + 4 + reward.x + reward.width) / 2;
            Assert.AreEqual(543.2f, groupCenter, .05f, "글자와 칸 덩어리가 버튼 가운데");
            Assert.LessOrEqual(reward.x + reward.width, 167 + 747, "칸이 버튼 안에 들어간다");

            view.RenderRelic(Relic(Phase.Recall, RevealLevel.Form));
            Assert.IsNull(Find("PurifyReward"), "모르면 칸이 없다");
            Rect alone = DesignRect(Find("PurifyCaption"));
            Assert.AreEqual(543.2f, alone.x + alone.width / 2, .05f, "글자만 가운데");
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
        /// 성공 화면은 방을 검은 반투명으로 가리고, 가운데 도깨비가 실루엣(빛 포함)에서 흑백으로 서서히 바뀐 뒤
        /// 제목(박물관체, 닉네임과 같은 색의 외곽선)·변화 문장이 나타나는지, 확인 버튼 자리의 건너뛰기 안내가 끝 모습에서도 깜빡이는지,
        /// 연출 중에 누르면 끝 모습으로 건너뛰고 끝 모습에서 누르면 <see cref="WorkbenchDetailView.SuccessFinished"/>를 알리는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_MorphsBeforeToAfter()
        {
            WorkbenchHomeArt art = Art();
            art.successTitleOutline = Track(new Material(Shader.Find("UI/Default")));
            // 「정화 성공」은 박물관체로 쓴다. 글꼴 에셋이 없는 클론이면 글꼴만 건너뛴다.
            art.successTitleFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/Jamkkaebi/Fonts/TMP/MuseumCulturalFoundationClassic-Bold SDF.asset");
            WorkbenchDetailView view = View(art);
            int finished = 0;
            view.SuccessFinished += () => finished++;

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Silhouette, DokkaebiLook.Form, "도깨비의 모습이 나타났어요"));
            CanvasGroup info = Find("SuccessInfo").GetComponent<CanvasGroup>();
            Assert.AreEqual(0, info.alpha, 1e-4f, "글자는 연출이 끝나야 나타난다");
            Assert.IsFalse(info.blocksRaycasts, "누르기는 화면 전체의 판이 받는다");
            AssertText("SuccessTitle", 62.5f, Color.white, 540, 1675);
            Assert.AreEqual("정화 성공", Find("SuccessTitle").GetComponent<TMP_Text>().text);
            Assert.AreSame(art.successTitleOutline, Find("SuccessTitle").GetComponent<TMP_Text>().fontSharedMaterial);
            if (art.successTitleFont)
                Assert.AreSame(art.successTitleFont, Find("SuccessTitle").GetComponent<TMP_Text>().font, "제목은 박물관체");
            AssertText("SuccessLine", 33.33f, Color.white, 540, 1752);
            Assert.AreEqual("도깨비의 모습이 나타났어요", Find("SuccessLine").GetComponent<TMP_Text>().text);
            Assert.IsNull(Find("SuccessConfirm"), "확인 버튼이 없다");
            Image dim = Find("SuccessDim").GetComponent<Image>();
            Image before = Find("SuccessBefore").GetComponent<Image>();
            Image after = Find("SuccessAfter").GetComponent<Image>();
            Image glow = Find("SuccessGlow").GetComponent<Image>();
            Assert.IsNotNull(Find("Wall"), "뒤에 작업대 방");
            Assert.IsNull(Find("Panel"), "패널이 없다");
            Assert.AreEqual(0, dim.color.a, 1e-4f, "처음에는 가리지 않음");
            TMP_Text hint = Find("SuccessSkipHint").GetComponent<TMP_Text>();
            Assert.AreEqual("화면을 터치하면 넘어가요", hint.text);
            AssertText("SuccessSkipHint", 41, new Color(1, 1, 1, 0), 540, 1909); // 확인 버튼이 있던 자리
            Assert.AreSame(art.portraits[0].silhouette, before.sprite);
            Assert.AreEqual(Color.black, before.color);
            Assert.AreSame(art.portraits[0].sprite, after.sprite);
            Assert.AreSame(art.grayscale, after.material);
            Assert.AreEqual(0, after.color.a, 1e-4f);
            // 발 너비 0.5(100px)를 260으로 → 2.6배, 발 가운데 (540, 1560)
            Assert.AreEqual(520, before.rectTransform.rect.width, .01f);
            Assert.AreEqual(260, before.rectTransform.rect.height, .01f);

            view.Tick(System.DateTime.UtcNow, 1f); // 가리기·멈춤이 끝나고 바뀌기 직전
            Assert.AreEqual(.72f, dim.color.a, 1e-4f);
            // 1.2초 주기의 코사인: 1초 지점은 0.4 + 0.6 × (0.5 + 0.5 cos(5π/3)) = 0.85
            Assert.AreEqual(.85f, hint.color.a, 1e-3f, "연출 중에는 건너뛰기 안내가 깜빡인다");
            Assert.AreEqual("화면을 터치하면 넘어가요", hint.text, "연출 중에는 건너뛰기를 알린다");
            Assert.AreEqual(0, after.color.a, 1e-4f);
            Assert.IsFalse(view.SuccessDone);

            view.Tick(System.DateTime.UtcNow, .8f); // 바뀌는 중간
            Assert.AreEqual(.5f, after.color.a, 1e-3f);
            Assert.IsTrue(before.gameObject.activeSelf, "다 바뀌기 전에는 이전 모습을 남긴다");

            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.IsTrue(view.SuccessDone, "바뀌는 중에 누르면 끝 모습");
            Assert.IsTrue(hint.gameObject.activeSelf, "끝 모습에서도 안내가 남는다");
            Assert.AreEqual("화면을 터치하세요", hint.text, "끝 모습에서는 닫기를 알린다");
            Assert.AreEqual(1, after.color.a, 1e-4f);
            Assert.AreEqual(0, glow.color.a, 1e-4f);
            Assert.IsFalse(before.gameObject.activeSelf);
            Assert.AreEqual(1, info.alpha, 1e-4f);
            Assert.AreEqual(0, finished, "건너뛰는 누르기는 닫지 않는다");

            view.Tick(System.DateTime.UtcNow, .3f); // 끝 모습에서도 깜빡임은 이어진다(2.1초: 0.4 + 0.6 × (0.5 + 0.5 cos(7π/2)) = 0.7)
            Assert.AreEqual(.7f, hint.color.a, 1e-3f);
            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.AreEqual(1, finished, "끝 모습에서 화면을 누르면 알린다");
        }

        /// <summary>
        /// 가진 정성을 알면 마지막 문장 아래에 하트 알약을 두고, 글이 다 나타난 뒤 처음 값에서 끝 값까지 세어 올린 다음 알약이 한 번 튀는지,
        /// 받은 정성 "+N"이 알약 오른쪽에서 세기와 함께 떠올랐다 사라지는지(고정된 "정성 +N" 줄은 없다),
        /// 건너뛰기 안내를 알약 아래로 내리는지, 누르면 끝 값으로 건너뛰는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_CountsJeongseongUp()
        {
            WorkbenchDetailView view = View(Art());

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Silhouette, DokkaebiLook.Form, "도깨비의 모습이 나타났어요",
                gained: 36, jeongseong: (120, 156)));
            RectTransform pill = Find("SuccessJeongseong");
            Assert.IsNotNull(pill);
            Assert.AreSame(Find("SuccessInfo"), pill.parent, "글과 함께 나타난다");
            TMP_Text amount = pill.Find("Amount").GetComponent<TMP_Text>();
            Assert.AreEqual("120", amount.text, "처음 값에서 시작한다");
            // 문장(기준선 1752) 아래 30에 133×52의 1.5배(위 끝 1782), 안내는 알약 아래 끝(1860)에서 70 아래.
            // 튀도록 pivot을 가운데로 옮겨 위치는 알약 가운데(540, 1821)다.
            AssertRect(new Rect(540, 1821, 199.5f, 78), pill, "SuccessJeongseong");
            AssertText("SuccessSkipHint", 41, new Color(1, 1, 1, 0), 540, 1930);
            Assert.IsNull(Find("SuccessReward"), "고정된 \"정성 +N\" 줄은 없다");
            TMP_Text gain = Find("SuccessGain").Find("Gain").GetComponent<TMP_Text>();
            Assert.AreEqual("+36", gain.text);
            Assert.IsFalse(gain.gameObject.activeSelf, "세기 전에는 숨는다");
            Assert.AreEqual(TextAlignmentOptions.BaselineLeft, gain.alignment);
            Assert.AreEqual(JeongseongGainFloat.Size, gain.fontSize, .01f);
            // 왼쪽 끝은 알약 오른쪽 끝(540 + 99.75)에서 18, 기준선은 알약 숫자 기준선(1782 + 38 × 1.5)과 같다.
            Rect at = DesignRect(gain.rectTransform);
            Assert.AreEqual(657.75f, at.x, .05f, "+N 왼쪽 끝");

            view.Tick(System.DateTime.UtcNow, 3f); // 글이 다 나타난 순간
            Assert.AreEqual("120", amount.text);
            Assert.IsFalse(gain.gameObject.activeSelf);
            view.Tick(System.DateTime.UtcNow, .45f); // 세는 중간: 1 - (1 - 0.5)³ = 0.875 → 120 + 36 × 0.875 = 151.5
            Assert.AreEqual("152", amount.text);
            Assert.AreEqual(1, pill.localScale.x, 1e-4f, "세는 동안은 튀지 않는다");
            Assert.IsTrue(gain.gameObject.activeSelf, "세는 동안 떠오른다");
            Assert.AreEqual(1, gain.color.a, 1e-4f);
            at = DesignRect(gain.rectTransform);
            Assert.Less(at.y + at.height / 2, 1839, "기준선 1839에서 위로 떠오른다");
            view.Tick(System.DateTime.UtcNow, .575f); // 다 세고 튀는 중간
            Assert.AreEqual("156", amount.text);
            Assert.Greater(pill.localScale.x, 1.1f);
            Assert.IsFalse(view.SuccessDone);
            view.Tick(System.DateTime.UtcNow, 1f);
            Assert.IsTrue(view.SuccessDone);
            Assert.AreEqual(1, pill.localScale.x, 1e-4f);
            Assert.IsFalse(gain.gameObject.activeSelf, "끝 모습에서는 사라져 있다");

            // 연출 중에 건너뛰어도 "+N"은 떠오른다.
            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Silhouette, DokkaebiLook.Form, "도깨비의 모습이 나타났어요",
                gained: 36, jeongseong: (120, 156)));
            gain = Find("SuccessGain").Find("Gain").GetComponent<TMP_Text>();
            view.Tick(System.DateTime.UtcNow, .5f);
            view.Buttons["SuccessTap"].onClick.Invoke();
            view.Tick(System.DateTime.UtcNow, .3f);
            Assert.IsTrue(gain.gameObject.activeSelf, "건너뛴 뒤에도 +N이 떠오른다");

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Silhouette, DokkaebiLook.Form, jeongseong: (9990, 10026)));
            Assert.IsNull(Find("SuccessGain"), "받은 정성이 없으면 +N도 없다");
            TMP_Text skipped = Find("SuccessJeongseong").Find("Amount").GetComponent<TMP_Text>();
            Assert.AreEqual("9,990", skipped.text);
            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.AreEqual("9,990", skipped.text, "처음 누르기는 세기 시작까지만 건너뛴다");
            Assert.AreEqual(1, Find("SuccessInfo").GetComponent<CanvasGroup>().alpha, 1e-4f, "글은 다 나타나 있다");
            Assert.IsFalse(view.SuccessDone);
            view.Tick(System.DateTime.UtcNow, .45f);
            Assert.AreNotEqual("9,990", skipped.text, "건너뛰어도 세어 올린다");
            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.AreEqual("10k", skipped.text, "세는 중에 누르면 끝 값. 프로필 바와 같은 표기");
            Assert.IsTrue(view.SuccessDone);

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Silhouette, DokkaebiLook.Form));
            Assert.IsNull(Find("SuccessJeongseong"), "모르면 그리지 않는다");
            AssertText("SuccessSkipHint", 41, new Color(1, 1, 1, 0), 540, 1909);
        }

        /// <summary>
        /// 도장 연출이 있어도 도깨비 모습이 그대로인 판(최초 정화의 마지막 오염 관리: 원래 색 → 원래 색)은
        /// 모습이 바뀌는 시간을 기다리지 않아, 모습이 바뀌는 판보다 그만큼 빨리 끝나는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_SameLookSkipsTheMorph()
        {
            IReadOnlyList<IReadOnlyList<KnotStep>> knots = new List<IReadOnlyList<KnotStep>>
            {
                new List<KnotStep>
                {
                    new KnotStep("Unseal", "봉인 해제", PhaseStepState.Done),
                    new KnotStep("Recall", "기억 회복", PhaseStepState.Done),
                    new KnotStep("Guard", "오염 관리", PhaseStepState.Current)
                },
                new List<KnotStep>
                {
                    new KnotStep("Unseal", "봉인 해제", PhaseStepState.Done),
                    new KnotStep("Recall", "기억 회복", PhaseStepState.Done),
                    new KnotStep("Guard", "오염 관리", PhaseStepState.Done)
                }
            };

            float Length(DokkaebiLook before, DokkaebiLook after)
            {
                WorkbenchDetailView view = View(Art());
                view.RenderSuccess(new SuccessShowData(2, before, after, WorkbenchText.PhaseDone(Phase.Guard), knots));
                float elapsed = 0;
                while (!view.SuccessDone && elapsed < 30)
                {
                    view.Tick(System.DateTime.UtcNow, .05f);
                    elapsed += .05f;
                }
                Assert.IsTrue(view.SuccessDone);
                return elapsed;
            }

            float changing = Length(DokkaebiLook.Form, DokkaebiLook.Color);
            float same = Length(DokkaebiLook.Color, DokkaebiLook.Color);
            Assert.That(changing - same, Is.EqualTo(2.2f).Within(.11f), "멈춤 0.6초와 바뀌기 1.6초를 건너뛴다");
            Assert.That(same, Is.GreaterThan(1), "도장 연출과 도깨비가 나타나는 시간은 그대로다");
        }

        /// <summary>변화 문장이 두 줄(오염 관리 완료)이면 줄마다 기준선을 50씩 내려 놓는지 검사합니다.</summary>
        [Test]
        public void RenderSuccess_TwoLineMessage_StacksLines()
        {
            WorkbenchDetailView view = View(Art());

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Color, DokkaebiLook.Color,
                WorkbenchText.PhaseDone(Phase.Guard)));

            AssertText("SuccessLine", 33.33f, Color.white, 540, 1752);
            AssertText("SuccessLine2", 33.33f, Color.white, 540, 1802);
            Assert.AreEqual("도깨비가 완전히 깨어났어요!", Find("SuccessLine").GetComponent<TMP_Text>().text);
            Assert.AreEqual("이제 도깨비를 전시관에 놓을 수 있어요", Find("SuccessLine2").GetComponent<TMP_Text>().text);
            Assert.IsNull(Find("SuccessLine3"));
        }

        /// <summary>
        /// 재봉인(흑백 반투명)에서 흐려짐(반투명)으로 오르면 두 장을 겹치지 않고 한 장의 채도만 흑백에서 원래 색으로 바꾸며
        /// 투명도는 0.6을 그대로 지키는지, 흐려짐에서 선명으로 오르면 채도는 그대로 두고 투명도만 오르는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_SameSpriteBlendsSaturationAndKeepsAlpha()
        {
            WorkbenchHomeArt art = Art();
            Shader shader = Shader.Find("Jamkkaebi/UI/Grayscale");
            Assert.IsNotNull(shader, "흑백 셰이더");
            art.grayscale = Track(new Material(shader));
            WorkbenchDetailView view = View(art);

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Resealed, DokkaebiLook.Faded));
            Image before = Find("SuccessBefore").GetComponent<Image>();
            Assert.IsFalse(Find("SuccessAfter").gameObject.activeSelf, "겹치는 두 번째 그림을 쓰지 않는다");
            Assert.AreNotSame(art.grayscale, before.material, "공용 재질을 바꾸지 않도록 따로 만든 재질");
            Assert.AreEqual(0, before.material.GetFloat("_Saturation"), 1e-4f);
            Assert.AreEqual(.6f, before.color.a, 1e-4f);

            view.Tick(System.DateTime.UtcNow, 1f);
            view.Tick(System.DateTime.UtcNow, .8f); // 바뀌는 중간
            Assert.AreEqual(.5f, before.material.GetFloat("_Saturation"), 1e-3f);
            Assert.AreEqual(.6f, before.color.a, 1e-4f, "흐려짐까지는 투명도가 그대로");

            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.AreEqual(1, before.material.GetFloat("_Saturation"), 1e-4f);
            Assert.AreEqual(.6f, before.color.a, 1e-4f);
            Assert.IsTrue(before.gameObject.activeSelf);
            Assert.AreEqual(0, art.grayscale.GetFloat("_Saturation"), 1e-4f, "공용 재질은 흑백 그대로");

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Faded, DokkaebiLook.Color));
            before = Find("SuccessBefore").GetComponent<Image>();
            view.Tick(System.DateTime.UtcNow, 1.8f);
            Assert.AreEqual(1, before.material.GetFloat("_Saturation"), 1e-4f, "색은 그대로");
            Assert.AreEqual(.8f, before.color.a, 1e-3f, "투명도만 0.6에서 1로");
        }

        /// <summary>
        /// 선명할 때의 관리 플레이처럼 도장 연출도 없고 도깨비 모습도 그대로면 글이 다 나타난 모습에서 시작해 가진 정성만 세어 올리고,
        /// 모습이 바뀌면 처음부터 연출하는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_NothingChanges_StartsAtTheEnd()
        {
            WorkbenchDetailView view = View(Art());

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Color, DokkaebiLook.Color, "도깨비가 다시 반짝여요",
                gained: 3, jeongseong: (40, 43)));
            TMP_Text amount = Find("SuccessJeongseong").Find("Amount").GetComponent<TMP_Text>();
            Assert.AreEqual(1, Find("SuccessInfo").GetComponent<CanvasGroup>().alpha, 1e-4f, "글은 처음부터 다 보인다");
            Assert.AreEqual("40", amount.text, "정성은 처음 값에서 센다");
            Assert.IsFalse(view.SuccessDone, "정성을 세는 동안은 끝이 아니다");
            view.Tick(System.DateTime.UtcNow, 2f);
            Assert.AreEqual("43", amount.text);
            Assert.IsTrue(view.SuccessDone);
            Assert.AreEqual(WorkbenchText.TapHint, Find("SuccessSkipHint").GetComponent<TMP_Text>().text);

            view.RenderSuccess(new SuccessShowData(2, DokkaebiLook.Faded, DokkaebiLook.Color, "도깨비가 다시 반짝여요"));
            Assert.IsFalse(view.SuccessDone, "모습이 바뀌면 처음부터");
        }

        /// <summary>
        /// 봉인 해제 성공의 도장 연출: 따로 그린 매듭 줄이 나타나 봉인 해제 매듭을 화면 가운데로 1.8배 확대하고,
        /// 도장을 내려찍어 끝난 매듭으로 바꾼 뒤 기억 회복 매듭으로 옮겨 가 진행 중 크기로 키우고 진행 중 그림으로 바꾸고,
        /// 줄이 사라진 다음에야 도깨비가 나타나는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSuccess_StampsKnotBeforeDokkaebi()
        {
            WorkbenchHomeArt art = Art();
            WorkbenchDetailView view = View(art);
            SuccessShowData data = WorkbenchViewDataBuilder.SuccessShow(2, EntryRoute.First, DokkaebiLook.Silhouette,
                new SettlementResult(PlayResult.Success, NextAction.NextPhase,
                    new PlayPlan(EntryRoute.First, new[] { Phase.Recall, Phase.Guard }, new[] { MinigameDifficulty.Normal }, null),
                    false, RevealLevel.Form));
            view.RenderSuccess(data);

            RectTransform rig = Find("KnotRig");
            CanvasGroup layer = Find("SuccessKnots").GetComponent<CanvasGroup>();
            CanvasGroup first = Find("Knots_0").GetComponent<CanvasGroup>();
            CanvasGroup stamped = Find("Knots_0_Stamped").GetComponent<CanvasGroup>();
            CanvasGroup last = Find("Knots_1").GetComponent<CanvasGroup>();
            CanvasGroup dokkaebi = Find("SuccessStage").GetComponent<CanvasGroup>();
            Image flying = Find("StampDrop_0").GetComponent<Image>();
            Assert.AreEqual(1, first.alpha, 1e-4f, "처음에는 플레이 전 줄");
            Assert.AreEqual(0, stamped.alpha, 1e-4f);
            Assert.AreEqual(0, last.alpha, 1e-4f);
            Assert.AreSame(art.stepCurrent, first.transform.Find("Step_Unseal").GetComponent<Image>().sprite);
            Assert.AreSame(art.stepLocked, first.transform.Find("Step_Recall").GetComponent<Image>().sprite);
            Assert.AreEqual(1, rig.localScale.x, 1e-4f, "처음에는 줄 전체");
            Assert.AreEqual(0, rig.anchoredPosition.x, .01f);
            Assert.AreEqual(-1200 + 707.5f, rig.anchoredPosition.y, .01f, "매듭 가운데가 보이는 화면의 가운데");
            Assert.IsFalse(flying.gameObject.activeSelf);

            view.Tick(System.DateTime.UtcNow, .9f); // 확대가 끝남
            Assert.AreEqual(1.8f, rig.localScale.x, 1e-3f);
            Assert.AreEqual(540 - 1.8f * 391.5f, rig.anchoredPosition.x, .1f, "봉인 해제 매듭이 가운데");
            Assert.AreEqual(-1200 + 1.8f * 707.5f, rig.anchoredPosition.y, .1f);

            view.Tick(System.DateTime.UtcNow, .125f); // 도장이 내려오는 중간
            Assert.IsTrue(flying.gameObject.activeSelf);
            Assert.AreSame(art.stepStamp, flying.sprite);
            Assert.AreEqual(2.2f, flying.rectTransform.localScale.x, 1e-2f, "2.6배에서 점점 빨리 작아진다");
            Assert.AreEqual(.5f, flying.color.a, 1e-2f);

            view.Tick(System.DateTime.UtcNow, .325f); // 찍고 멈춤
            Assert.IsFalse(flying.gameObject.activeSelf, "찍힌 뒤에는 끝난 매듭의 도장이 남는다");
            Assert.AreEqual(0, first.alpha, 1e-4f);
            Assert.AreEqual(1, stamped.alpha, 1e-4f);
            Assert.AreSame(art.stepDone, stamped.transform.Find("Step_Unseal").GetComponent<Image>().sprite);
            Assert.IsNotNull(stamped.transform.Find("Step_Unseal/Stamp"));
            Assert.AreSame(art.stepLocked, stamped.transform.Find("Step_Recall").GetComponent<Image>().sprite,
                "옮겨 가기 전에는 다음 매듭이 그대로");
            RectTransform lineFill = (RectTransform)stamped.transform.Find("LineFill_1");
            Assert.AreEqual(0, lineFill.sizeDelta.x, 1e-3f, "옮겨 가기 전에는 사이 줄이 비어 있다");
            Assert.AreEqual(stamped.transform.Find("Line_1").GetSiblingIndex() + 1, lineFill.GetSiblingIndex(),
                "차오르는 줄은 매듭보다 아래, 사이 줄 바로 위");
            AssertRect(new Rect(437, 702, 0, 11), lineFill, "차오르는 줄");

            view.Tick(System.DateTime.UtcNow, .5f); // 다음 매듭으로 옮겨 가는 중간(1.85초)
            Assert.AreEqual(540 - 1.8f * (391.5f + 540) / 2, rig.anchoredPosition.x, .5f);
            Assert.AreEqual(23, lineFill.sizeDelta.x, .1f, "옮겨 가는 만큼 왼쪽부터 차오른다");
            Assert.AreEqual(437, DesignRect(lineFill).x, .01f, "왼쪽 끝은 그대로");
            Assert.AreEqual(1, stamped.alpha, 1e-4f);

            RectTransform grow = (RectTransform)stamped.transform.Find("Step_Recall");
            Assert.AreEqual(Vector3.one, grow.localScale, "옮겨 가는 동안에는 잠긴 크기");
            view.Tick(System.DateTime.UtcNow, .35f); // 다음 매듭이 커지는 중간(2.2초)
            Assert.AreEqual(540 - 1.8f * 540, rig.anchoredPosition.x, .1f, "기억 회복 매듭이 가운데");
            Assert.AreEqual((1 + 134f / 112) / 2, grow.localScale.x, 1e-3f, "가운데를 기준으로 진행 중 크기로 커진다");
            Assert.AreEqual((1 + 134f / 111) / 2, grow.localScale.y, 1e-3f);
            Assert.AreEqual(new Vector2(.5f, .5f), grow.pivot);
            TMP_Text growName = stamped.transform.Find("Name_Recall").GetComponent<TMP_Text>();
            Assert.AreEqual((1 + 33.33f / 25) / 2, growName.rectTransform.localScale.x, 1e-3f, "이름도 같이 커진다");
            Assert.AreEqual((112 + 161) / 2f / 255, growName.color.r, 2e-3f, "회색에서 진행 중 붉은색으로");
            Assert.AreEqual((793.4f + 814.4f) / 2, DesignRect(growName.rectTransform).y, .05f, "기준선이 진행 중 이름 쪽으로 내려간다");
            Assert.AreEqual(1, stamped.alpha, 1e-4f, "다 커지기 전에는 바꾸지 않는다");
            Assert.AreEqual(0, last.alpha, 1e-4f);

            view.Tick(System.DateTime.UtcNow, .4f); // 바꾸고 멈춤(2.6초)
            Assert.AreEqual(134f / 112, grow.localScale.x, 1e-3f);
            Assert.AreEqual(33.33f / 25, growName.rectTransform.localScale.x, 1e-3f);
            Assert.AreEqual(814.4f, DesignRect(growName.rectTransform).y, .05f);
            Assert.AreEqual(0, stamped.alpha, 1e-4f);
            Assert.AreEqual(1, last.alpha, 1e-4f);
            Assert.AreSame(art.stepCurrent, last.transform.Find("Step_Recall").GetComponent<Image>().sprite);
            Assert.AreEqual(0, dokkaebi.alpha, 1e-4f, "매듭 줄이 있는 동안 도깨비는 없다");

            view.Tick(System.DateTime.UtcNow, .55f); // 줄이 사라지는 중간(3.15초)
            Assert.AreEqual(.5f, layer.alpha, 1e-2f);
            Assert.AreEqual(0, dokkaebi.alpha, 1e-4f);

            view.Tick(System.DateTime.UtcNow, .4f); // 줄이 사라지고 도깨비가 나타나는 중(3.55초)
            Assert.IsFalse(layer.gameObject.activeSelf);
            Assert.Greater(dokkaebi.alpha, 0);
            Assert.IsFalse(view.SuccessDone);

            view.Buttons["SuccessTap"].onClick.Invoke();
            Assert.IsTrue(view.SuccessDone, "누르면 끝 모습");
            Assert.AreEqual(1, dokkaebi.alpha, 1e-4f);
        }

        /// <summary>
        /// 정화 실패 문장은 보이는 높이의 가운데에 양 끝이 반원인 흰 캡슐로 뜨고, 떠오르지 않고 그 자리에서 투명해지다
        /// 1.2초 뒤 사라지는지 검사합니다(시안 높이와 짧은 화면).
        /// </summary>
        [Test]
        public void ShowCenterNotice_FloatsAtScreenCenterAndFades()
        {
            WorkbenchDetailView view = View();
            view.RenderRelic(Relic(Phase.Recall, RevealLevel.Form));
            view.ShowCenterNotice(WorkbenchText.PurifyFailed);

            var notice = (RectTransform)Find("CenterNotice");
            Assert.AreEqual(WorkbenchText.PurifyFailed, notice.GetComponentInChildren<TMP_Text>(true).text);
            Assert.AreEqual(540, notice.anchoredPosition.x, .01f);
            // 아래쪽 = 화면 가운데 1200 + 캡슐 높이 절반 48
            Assert.AreEqual(-1248, notice.anchoredPosition.y, .01f);
            Image box = notice.GetComponent<Image>();
            Assert.AreEqual(48, box.sprite.border.x / box.pixelsPerUnitMultiplier, .01f, "둥근 끝의 반지름이 높이의 절반");

            view.Tick(System.DateTime.UtcNow, .9f);
            Assert.AreEqual(-1248, notice.anchoredPosition.y, .01f, "떠오르지 않는다");
            Assert.Less(notice.GetComponent<CanvasGroup>().alpha, 1, "절반 뒤부터 투명해진다");

            view.Tick(System.DateTime.UtcNow, .4f);
            Assert.IsNull(Find("CenterNotice"), "1.2초 뒤 사라진다");

            _root.sizeDelta = new Vector2(1080, 1920);
            view.ShowCenterNotice(WorkbenchText.PurifyFailed);
            // 보이는 곳은 시안 y 480~2400 → 가운데 1440
            Assert.AreEqual(-(1440 + 48), ((RectTransform)Find("CenterNotice")).anchoredPosition.y, .01f, "짧은 화면");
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
