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

namespace Jamkkaebi.Tests.UI.EditMode
{
    /// <summary>유물 상세·정화 중·결과·재전송 화면이 버튼을 만들고 선택을 이벤트로 알리는지 검사합니다.</summary>
    public sealed class WorkbenchDetailViewTests
    {
        private GameObject _canvas;
        private Font _font;
        private WorkbenchDetailView _view;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            _font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            _view = new WorkbenchDetailView((RectTransform)_canvas.transform, _font);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_canvas);
            UnityEngine.Object.DestroyImmediate(_font);
        }

        private Transform Find(string name) =>
            _canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static RelicDetailData Relic() => new RelicDetailData(2, RevealLevel.Form, "백제, 향이 스민 산맥", "삼국",
            WorkbenchViewDataBuilder.FirstRouteSteps(Phase.Recall), WorkbenchText.PurifyButton);

        /// <summary>유물 상세는 제목·시대·3단계 매듭과 이름·안내·정화 버튼·닫기 버튼을 만드는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_BuildsParts()
        {
            _view.RenderRelic(Relic());

            Assert.AreEqual("백제, 향이 스민 산맥", Find("Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual("삼국", Find("EraName").GetComponent<TMP_Text>().text);
            Assert.IsNotNull(Find("Step_Unseal"));
            Assert.IsNotNull(Find("Step_Recall"));
            Assert.IsNotNull(Find("Step_Guard"));
            Assert.AreEqual("봉인 해제", Find("Name_Unseal").GetComponent<TMP_Text>().text);
            Assert.AreEqual("기억 회복", Find("Name_Recall").GetComponent<TMP_Text>().text);
            Assert.AreEqual("오염 관리", Find("Name_Guard").GetComponent<TMP_Text>().text);
            Assert.AreEqual(WorkbenchText.PhaseReward(Phase.Recall), Find("Notice").GetComponent<TMP_Text>().text);
            Assert.AreEqual(WorkbenchText.PurifyButton, Find("PurifyCaption").GetComponent<TMP_Text>().text);
            Assert.AreEqual("닫기", Find("CloseCaption").GetComponent<TMP_Text>().text);
            Assert.IsTrue(_view.Buttons.ContainsKey("Purify"));
            Assert.IsTrue(_view.Buttons.ContainsKey("Close"));
        }

        /// <summary>상세의 정화·닫기 버튼이 이벤트를 알리는지 검사합니다(닫기는 뒤로가기).</summary>
        [Test]
        public void RenderRelic_ButtonsRaiseEvents()
        {
            int purify = 0, back = 0;
            _view.PurifyClicked += () => purify++;
            _view.BackClicked += () => back++;
            _view.RenderRelic(Relic());

            _view.Buttons["Purify"].onClick.Invoke();
            _view.Buttons["Close"].onClick.Invoke();

            Assert.AreEqual(1, purify);
            Assert.AreEqual(1, back);
        }

        /// <summary>정화 중 화면은 제목·설명만 보이고 버튼이 없는지 검사합니다(결과는 미니게임이 보고합니다).</summary>
        [Test]
        public void RenderPlaying_ShowsTextWithoutButtons()
        {
            _view.RenderPlaying("기억 회복", "백제, 향이 스민 산맥");

            Assert.AreEqual("기억 회복", Find("Title").GetComponent<Text>().text);
            Assert.AreEqual("백제, 향이 스민 산맥", Find("Detail").GetComponent<Text>().text);
            Assert.AreEqual(0, _view.Buttons.Count);
        }

        /// <summary>정화 중 화면에서도 보고 진행 문장을 보일 수 있는지 검사합니다.</summary>
        [Test]
        public void RenderPlaying_ShowStatus()
        {
            _view.RenderPlaying("기억 회복", "");
            _view.ShowStatus("결과를 보내는 중…");

            Assert.AreEqual("결과를 보내는 중…", Find("Status").GetComponent<Text>().text);
        }

        /// <summary>결과 화면은 제목과 문장을 보이고 확인을 알리는지 검사합니다.</summary>
        [Test]
        public void RenderResult_ShowsLinesAndConfirm()
        {
            int confirm = 0;
            _view.ConfirmClicked += () => confirm++;
            _view.RenderResult(new SettlementData(2, true, "정화 성공", new[] { "가", "나" }, false));

            Assert.AreEqual("정화 성공", Find("Title").GetComponent<Text>().text);
            Assert.AreEqual("가\n나", Find("Lines").GetComponent<Text>().text);
            _view.Buttons["Confirm"].onClick.Invoke();
            Assert.AreEqual(1, confirm);
        }

        /// <summary>재전송 화면은 다시 보내기와 홈으로 버튼을 만드는지 검사합니다.</summary>
        [Test]
        public void RenderRetry_Buttons()
        {
            int retry = 0, back = 0;
            _view.RetryClicked += () => retry++;
            _view.BackClicked += () => back++;
            _view.RenderRetry("실패");

            _view.Buttons["Retry"].onClick.Invoke();
            _view.Buttons["Home"].onClick.Invoke();

            Assert.AreEqual(1, retry);
            Assert.AreEqual(1, back);
        }

        /// <summary>다른 화면을 그리면 이전 버튼이 사라지는지 검사합니다.</summary>
        [Test]
        public void Render_ReplacesPreviousPage()
        {
            _view.RenderRelic(Relic());
            _view.RenderPlaying("기억 회복", "");

            Assert.IsFalse(_view.Buttons.ContainsKey("Purify"));
            Assert.IsNull(Find("Step_Unseal"));
            Assert.AreEqual(0, _view.Buttons.Count);
            Assert.AreEqual("기억 회복", Find("Title").GetComponent<Text>().text);
        }

        // ---------- 정령 상세 ----------

        private static readonly DateTime Now = new DateTime(2026, 12, 4, 3, 0, 0, DateTimeKind.Utc);
        private static readonly MinigameDifficulty[] AllDifficulties =
            { MinigameDifficulty.Easy, MinigameDifficulty.Normal, MinigameDifficulty.Hard };

        /// <summary>흐려진 정령. 난이도 버튼은 셋이고 <paramref name="enabled"/>만 고를 수 있다. 재봉인까지 2일 3시간 4분 5초.</summary>
        private static SpiritDetailData Spirit(params MinigameDifficulty[] enabled) => new SpiritDetailData(8, "말발굽", "마패", "조선",
            Clarity.Faded, new IntimacyGauge(2, 1, 4), WorkbenchViewDataBuilder.ClaritySteps(Clarity.Faded),
            "선명까지 한 단계 남았어요 · 3일 뒤 재봉인 상태가 돼요", "마지막 정화로부터 7일이 지났어요", WorkbenchText.PurifyButton,
            AllDifficulties.Select(d => new DifficultyOption(d,
                d == MinigameDifficulty.Easy ? RestoreEffect.RefreshOnly : RestoreEffect.OneStep, enabled.Contains(d))).ToList(),
            Now + new TimeSpan(2, 3, 4, 5));

        private TMP_Text Tmp(string name) => Find(name).GetComponent<TMP_Text>();

        /// <summary>
        /// 정령 상세는 이름·유물 이름·친밀도·선명도 매듭·남은 시간·경과일과 이름 바꾸기·정화·돌아가기 버튼,
        /// 난이도 버튼 셋을 만드는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_BuildsParts()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), MinigameDifficulty.Hard, Now);

            Assert.AreEqual("말발굽", Tmp("Title").text);
            Assert.AreEqual("<b>마패</b>의 도깨비", Tmp("RelicName").text);
            Assert.AreEqual("2단계", Tmp("IntimacyLevel").text);
            Assert.AreEqual("1/4", Tmp("IntimacyCount").text);
            Assert.AreEqual("재봉인까지 2일 03:04", Tmp("Countdown").text);
            Assert.AreEqual("마지막 정화로부터 7일이 지났어요", Tmp("Days").text);
            Assert.AreEqual("유물 정화하기", Tmp("PurifyCaption").text);
            Assert.AreEqual("돌아가기", Tmp("CloseCaption").text);
            Assert.IsNotNull(Find("Step_Resealed").Find("Stamp"), "지나온 재봉인에는 도장");
            Assert.AreEqual("흐려짐", Tmp("Name_Faded").text);
            Assert.IsNotNull(Find("Step_Clear"));
            foreach (string key in new[] { "Rename", "Purify", "Close", "Difficulty_Easy", "Difficulty_Normal", "Difficulty_Hard" })
                Assert.IsTrue(_view.Buttons.ContainsKey(key), key);
            Assert.IsNull(_view.Scroll, "시안처럼 한 화면에 그린다");
        }

        /// <summary>고를 수 있는 난이도가 하나뿐이어도 버튼은 셋 다 보이고, 시작할 때 고르지 않는 계획인지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_SingleDifficulty_StillShowsAllButtons()
        {
            SpiritDetailData spirit = Spirit(MinigameDifficulty.Normal);
            _view.RenderSpirit(spirit, MinigameDifficulty.Normal, Now);

            Assert.IsFalse(spirit.DifficultySelectable);
            Assert.AreEqual(3, _view.Buttons.Keys.Count(key => key.StartsWith("Difficulty_")));
        }

        /// <summary>난이도 버튼을 누르면 그 난이도를 알리는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_DifficultyRaisesEvent()
        {
            MinigameDifficulty? chosen = null;
            _view.DifficultySelected += d => chosen = d;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), MinigameDifficulty.Normal, Now);

            _view.Buttons["Difficulty_Hard"].onClick.Invoke();

            Assert.AreEqual(MinigameDifficulty.Hard, chosen);
        }

        /// <summary>
        /// 고를 수 없는 난이도를 누르면 알리지 않고 이유를 띄우며, 안내는 떠오르다 1.2초 뒤 사라지고
        /// 연달아 누르면 쌓이지 않는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_DisabledDifficultyShowsReason()
        {
            MinigameDifficulty? chosen = null;
            _view.DifficultySelected += d => chosen = d;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), MinigameDifficulty.Normal, Now);

            _view.Buttons["Difficulty_Easy"].onClick.Invoke();
            Assert.IsNull(chosen, "고를 수 없는 난이도는 알리지 않는다");
            Assert.AreEqual("복구 중에는 쉬움을 고를 수 없어요", _view.DifficultyNotice);
            float start = -((RectTransform)Find("DifficultyNotice")).anchoredPosition.y;

            _view.Buttons["Difficulty_Easy"].onClick.Invoke();
            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "DifficultyNotice"),
                "연달아 눌러도 하나만");

            _view.Tick(Now, .6f);
            Assert.AreEqual(start - 90 * .75f, -((RectTransform)Find("DifficultyNotice")).anchoredPosition.y, .01f, "절반 시간에 3/4만큼 떠오른다");
            Assert.AreEqual(1, Find("DifficultyNotice").GetComponent<CanvasGroup>().alpha, 1e-4f);

            _view.Tick(Now, .7f);
            Assert.IsNull(_view.DifficultyNotice);
            Assert.IsNull(Find("DifficultyNotice"));
        }

        /// <summary>남은 시간은 Tick이 지금 시각으로 고치고, 하루 안이면 초까지 보이는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_CountdownTicks()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal, Now);

            _view.Tick(Now + new TimeSpan(2, 3, 4, 0), 0);
            Assert.AreEqual("재봉인까지 00:00:05", Tmp("Countdown").text);

            _view.Tick(Now + TimeSpan.FromDays(3), 0);
            Assert.AreEqual("재봉인까지 00:00:00", Tmp("Countdown").text, "지나면 0에서 멈춘다");
        }

        /// <summary>이름 띠를 누르면 이름 바꾸기를 알리는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_NameBarOpensRename()
        {
            int clicked = 0;
            _view.RenameClicked += () => clicked++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal, Now);

            _view.Buttons["Rename"].onClick.Invoke();

            Assert.AreEqual(1, clicked);
        }

        /// <summary>돌아가기 버튼은 뒤로 가기를 알리는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_CloseGoesBack()
        {
            int back = 0;
            _view.BackClicked += () => back++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal, Now);

            _view.Buttons["Close"].onClick.Invoke();

            Assert.AreEqual(1, back);
        }

        /// <summary>이름 바꾸기 창은 현재 이름으로 열리고, 저장·취소를 알리는지 검사합니다.</summary>
        [Test]
        public void RenameSheet_SubmitAndCancel()
        {
            string submitted = null;
            int cancelled = 0;
            _view.RenameSubmitted += name => submitted = name;
            _view.RenameCancelled += () => cancelled++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal);

            _view.ShowRenameSheet("번개", "말발굽");
            Assert.AreEqual("번개", _view.RenameInput.text);
            // 비웠을 때 흐리게 보이는 글자는 저장하면 돌아갈 기본 이름이다.
            Assert.AreEqual("말발굽", ((Text)_view.RenameInput.placeholder).text);

            _view.RenameInput.text = "천둥";
            _view.Buttons["RenameSave"].onClick.Invoke();
            Assert.AreEqual("천둥", submitted);

            _view.Buttons["RenameCancel"].onClick.Invoke();
            Assert.AreEqual(1, cancelled);
        }

        /// <summary>규칙에 어긋난 이름을 입력하면 저장 버튼을 끄고 이유를 보이는지 검사합니다.</summary>
        [Test]
        public void RenameSheet_InvalidDisablesSave()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal);
            _view.ShowRenameSheet("번개", "말발굽");

            _view.RenameInput.text = "깨";
            Assert.IsFalse(_view.Buttons["RenameSave"].interactable);
            Assert.IsFalse(string.IsNullOrEmpty(Find("Error").GetComponent<Text>().text));

            _view.RenameInput.text = "";
            Assert.IsTrue(_view.Buttons["RenameSave"].interactable);
        }

        /// <summary>이름 바꾸기 창을 닫으면 입력칸과 버튼이 사라지고 상세는 남는지 검사합니다.</summary>
        [Test]
        public void HideRenameSheet_KeepsDetail()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal);
            _view.ShowRenameSheet("번개", "말발굽");

            _view.HideRenameSheet();

            Assert.IsNull(_view.RenameInput);
            Assert.IsNull(Find("Rename Shade"));
            Assert.IsTrue(_view.Buttons.ContainsKey("Purify"));
        }

        // ---------- 난이도 기본 선택 ----------

        /// <summary>이전 선택이 허용되면 유지하고, 아니면 보통, 보통도 없으면 첫 번째를 고르는지 검사합니다.</summary>
        [Test]
        public void ChooseDifficulty_Fallbacks()
        {
            Assert.AreEqual(MinigameDifficulty.Hard, WorkbenchScreenController.ChooseDifficulty(
                Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), MinigameDifficulty.Hard));
            Assert.AreEqual(MinigameDifficulty.Normal, WorkbenchScreenController.ChooseDifficulty(
                Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), MinigameDifficulty.Easy));
            Assert.AreEqual(MinigameDifficulty.Hard, WorkbenchScreenController.ChooseDifficulty(
                Spirit(MinigameDifficulty.Hard), MinigameDifficulty.Easy));
        }

        // ---------- 짧은 화면 ----------

        /// <summary>버튼과 안내 문구의 아래쪽이 스크롤 내용 높이 안에 들어오는지 확인합니다.</summary>
        private void AssertInsideScrollContent(params string[] names)
        {
            Assert.IsNotNull(_view.Scroll, "패널에 세로 스크롤이 있어야 합니다.");
            float height = _view.Scroll.content.sizeDelta.y;
            foreach (string name in names)
            {
                RectTransform rect = (RectTransform)Find(name);
                Assert.IsNotNull(rect, name);
                Assert.IsTrue(rect.IsChildOf(_view.Scroll.content), name + "은 스크롤 내용 안에 있어야 합니다.");
                float bottom = -rect.anchoredPosition.y + rect.sizeDelta.y * rect.pivot.y;
                Assert.LessOrEqual(bottom, height, name + "의 아래쪽이 스크롤 내용 밖으로 나갑니다.");
                Assert.IsFalse(_view.Scroll.horizontal);
                Assert.IsTrue(_view.Scroll.vertical);
            }
        }

        /// <summary>유물 상세는 시안처럼 한 화면에 그려 스크롤이 없고, 요청 결과 문장은 닫기 아래 알약에 보였다 감춰지는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_StatusWithoutScroll()
        {
            _view.RenderRelic(Relic());
            Assert.IsNull(_view.Scroll);
            Assert.IsFalse(Find("Status").gameObject.activeSelf, "처음에는 감춘다");

            _view.ShowStatus("정화를 준비하는 중…");
            Assert.IsTrue(Find("Status").gameObject.activeSelf);
            Assert.AreEqual("정화를 준비하는 중…", Find("Status").GetComponentInChildren<TMP_Text>(true).text);

            _view.ShowStatus("");
            Assert.IsFalse(Find("Status").gameObject.activeSelf);
        }

        /// <summary>정령 상세도 요청 결과 문장을 돌아가기 아래 알약에 보였다 감추는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_StatusPill()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), MinigameDifficulty.Normal, Now);
            Assert.IsFalse(Find("Status").gameObject.activeSelf, "처음에는 감춘다");

            _view.ShowStatus("저장하는 중…");
            Assert.IsTrue(Find("Status").gameObject.activeSelf);
            Assert.AreEqual("저장하는 중…", Find("Status").GetComponentInChildren<TMP_Text>(true).text);
        }

        /// <summary>결과 화면의 확인 버튼이 스크롤 안에 들어오고, 패널 없는 화면에서는 스크롤이 없는지 검사합니다.</summary>
        [Test]
        public void RenderResult_ConfirmInsideScroll()
        {
            _view.RenderResult(new SettlementData(2, true, "정화 성공", new[] { "가" }, false));
            AssertInsideScrollContent("Confirm");

            _view.RenderPlaying("기억 회복", "");
            Assert.IsNull(_view.Scroll);
        }
    }
}
