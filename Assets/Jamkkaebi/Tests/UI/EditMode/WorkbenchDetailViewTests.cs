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
            Assert.AreEqual("돌아가기", Find("CloseCaption").GetComponent<TMP_Text>().text);
            Assert.IsTrue(_view.Buttons.ContainsKey("Purify"));
            Assert.IsTrue(_view.Buttons.ContainsKey("Close"));
            Assert.IsFalse(_view.Buttons.ContainsKey("BackTap"), "빈 곳 누르기로는 돌아가지 않는다");
        }

        /// <summary>정화·돌아가기 버튼이 이벤트를 알리고, 바탕·방 그림은 누르기를 받지 않아 빈 곳을 눌러도 돌아가지 않는지 검사합니다.</summary>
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
            foreach (string room in new[] { "Backdrop", "Wall", "Window", "Desk", "Shade" })
            {
                Assert.IsFalse(Find(room).GetComponent<Image>().raycastTarget, room + "은 누르기를 받지 않는다");
                Assert.IsNull(Find(room).GetComponent<Button>(), room + "은 버튼이 아니다");
            }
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
            "반짝 상태까지 한 단계 남았어요 · 3일 뒤 깜깜해져요", WorkbenchText.PurifyButton,
            AllDifficulties.Select(d => new DifficultyOption(d,
                d == MinigameDifficulty.Easy ? RestoreEffect.RefreshOnly : RestoreEffect.OneStep, enabled.Contains(d))).ToList(),
            Now + new TimeSpan(2, 3, 4, 5));

        private TMP_Text Tmp(string name) => Find(name).GetComponent<TMP_Text>();

        /// <summary>
        /// 정령 상세는 이름·유물 이름·친밀도·선명도 매듭·남은 시간과 이름 바꾸기·정화 버튼,
        /// 돌아가기 버튼을 만들고 경과일·난이도 버튼·빈 곳 누르기는 없는지 검사합니다.
        /// </summary>
        [Test]
        public void RenderSpirit_BuildsParts()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard), Now);

            Assert.AreEqual("말발굽", Tmp("Title").text);
            Assert.AreEqual("<b>마패</b>의 도깨비", Tmp("RelicName").text);
            Assert.AreEqual("2단계", Tmp("IntimacyLevel").text);
            Assert.AreEqual("1/4", Tmp("IntimacyCount").text);
            Assert.AreEqual("깜깜 상태까지 2일 03:04", Tmp("Countdown").text);
            Assert.IsNull(Find("Days"), "경과일은 쓰지 않는다");
            Assert.AreEqual("유물 정화하기", Tmp("PurifyCaption").text);
            Assert.AreEqual("돌아가기", Tmp("CloseCaption").text);
            Assert.IsNotNull(Find("Step_Resealed").Find("Stamp"), "지나온 재봉인에는 도장");
            Assert.AreEqual("흐릿", Tmp("Name_Faded").text);
            Assert.IsNotNull(Find("Step_Clear"));
            foreach (string key in new[] { "Rename", "Purify", "Close" })
                Assert.IsTrue(_view.Buttons.ContainsKey(key), key);
            Assert.IsFalse(_view.Buttons.ContainsKey("BackTap"), "빈 곳 누르기로는 돌아가지 않는다");
            Assert.IsFalse(_view.Buttons.Keys.Any(key => key.StartsWith("Difficulty")), "난이도는 팝업에서 고른다");
        }

        /// <summary>고를 수 있는 난이도가 하나뿐이어도 팝업의 카드는 셋 다 보이고, 시작할 때 고르지 않는 계획인지 검사합니다.</summary>
        [Test]
        public void DifficultyPopup_SingleDifficulty_StillShowsAllCards()
        {
            SpiritDetailData spirit = Spirit(MinigameDifficulty.Normal);
            _view.RenderSpirit(spirit, Now);
            _view.ShowDifficultyPopup(spirit);

            Assert.IsFalse(spirit.DifficultySelectable);
            foreach (string name in new[] { "DifficultyCard_Easy", "DifficultyCard_Normal", "DifficultyCard_Hard" })
                Assert.IsNotNull(Find(name), name);
            Assert.AreEqual(1, _view.Buttons.Keys.Count(key => key.StartsWith("DifficultyCard_")), "누를 수 있는 카드는 하나");
        }

        /// <summary>고를 수 있는 카드를 누르면 그 난이도를 알리고, 고를 수 없는 카드는 버튼이 아닌지 검사합니다.</summary>
        [Test]
        public void DifficultyPopup_CardRaisesEvent()
        {
            MinigameDifficulty? chosen = null;
            _view.DifficultySelected += d => chosen = d;
            SpiritDetailData spirit = Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard);
            _view.RenderSpirit(spirit, Now);
            _view.ShowDifficultyPopup(spirit);

            Assert.IsFalse(_view.Buttons.ContainsKey("DifficultyCard_Easy"), "고를 수 없는 쉬움은 누를 수 없다");
            _view.Buttons["DifficultyCard_Hard"].onClick.Invoke();

            Assert.AreEqual(MinigameDifficulty.Hard, chosen);
        }

        /// <summary>X를 눌러야만 팝업이 닫히고(바깥은 누르기만 막는다) 난이도를 알리지 않으며, 팝업 버튼이 목록에서 빠지는지 검사합니다.</summary>
        [Test]
        public void DifficultyPopup_ClosesOnlyWithX()
        {
            MinigameDifficulty? chosen = null;
            bool back = false;
            _view.DifficultySelected += d => chosen = d;
            _view.BackClicked += () => back = true;
            SpiritDetailData spirit = Spirit(MinigameDifficulty.Normal, MinigameDifficulty.Hard);
            _view.RenderSpirit(spirit, Now);

            _view.ShowDifficultyPopup(spirit);
            _view.Buttons["PopupClose"].onClick.Invoke();
            Assert.IsFalse(_view.DifficultyPopupShowing);
            Assert.IsNull(Find("DifficultyPopup"));
            Assert.IsFalse(_view.Buttons.ContainsKey("PopupClose"));
            Assert.IsFalse(_view.Buttons.ContainsKey("DifficultyCard_Hard"));

            _view.ShowDifficultyPopup(spirit);
            _view.ShowDifficultyPopup(spirit);
            Assert.AreEqual(1, _canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "DifficultyPopup"),
                "다시 띄워도 하나만");
            _view.Buttons["PopupDim"].onClick.Invoke();
            Assert.IsTrue(_view.DifficultyPopupShowing, "바깥을 눌러도 닫히지 않는다(X로만 닫힌다)");
            Assert.IsTrue(Find("DifficultyPopup").Find("Dim").GetComponent<Image>().raycastTarget, "바깥은 누르기를 막아 뒤의 상세가 눌리지 않는다");
            _view.Buttons["PopupClose"].onClick.Invoke();
            Assert.IsFalse(_view.DifficultyPopupShowing);

            Assert.IsNull(chosen);
            Assert.IsFalse(back, "팝업을 닫아도 상세에서 나가지 않는다");
            Assert.IsNotNull(Find("Purify"), "상세는 그대로");
        }

        /// <summary>남은 시간은 Tick이 지금 시각으로 고치고, 하루 안이면 초까지 보이는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_CountdownTicks()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), Now);

            _view.Tick(Now + new TimeSpan(2, 3, 4, 0), 0);
            Assert.AreEqual("깜깜 상태까지 00:00:05", Tmp("Countdown").text);

            _view.Tick(Now + TimeSpan.FromDays(3), 0);
            Assert.AreEqual("깜깜 상태까지 00:00:00", Tmp("Countdown").text, "지나면 0에서 멈춘다");
        }

        /// <summary>이름 띠를 누르면 이름 바꾸기를 알리는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_NameBarOpensRename()
        {
            int clicked = 0;
            _view.RenameClicked += () => clicked++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), Now);

            _view.Buttons["Rename"].onClick.Invoke();

            Assert.AreEqual(1, clicked);
        }

        /// <summary>정령 상세의 돌아가기 버튼을 누르면 뒤로 가기를 알리는지 검사합니다.</summary>
        [Test]
        public void RenderSpirit_BackButtonGoesBack()
        {
            int back = 0;
            _view.BackClicked += () => back++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), Now);

            _view.Buttons["Close"].onClick.Invoke();

            Assert.AreEqual(1, back, "돌아가기를 누르면 돌아간다");
        }

        /// <summary>이름 바꾸기 창은 현재 이름으로 열리고, 저장과 X(취소)를 알리는지 검사합니다.</summary>
        [Test]
        public void RenameSheet_SubmitAndCancel()
        {
            string submitted = null;
            int cancelled = 0;
            _view.RenameSubmitted += name => submitted = name;
            _view.RenameCancelled += () => cancelled++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal));

            _view.ShowRenameSheet("번개", "말발굽");
            Assert.AreEqual("번개", _view.RenameInput.text);
            // 비웠을 때 흐리게 보이는 글자는 저장하면 돌아갈 기본 이름이다.
            Assert.AreEqual("말발굽", ((TMP_Text)_view.RenameInput.placeholder).text);

            _view.RenameInput.text = "천둥";
            _view.Buttons["RenameSave"].onClick.Invoke();
            Assert.AreEqual("천둥", submitted);

            _view.Buttons["RenameClose"].onClick.Invoke();
            Assert.AreEqual(1, cancelled, "X가 취소다");
        }

        /// <summary>규칙에 어긋난 이름을 입력하면 저장 버튼을 끄고 이유를 보이는지 검사합니다.</summary>
        [Test]
        public void RenameSheet_InvalidDisablesSave()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal));
            _view.ShowRenameSheet("번개", "말발굽");

            _view.RenameInput.text = "깨";
            Assert.IsFalse(_view.Buttons["RenameSave"].interactable);
            Assert.IsFalse(string.IsNullOrEmpty(Find("Error").GetComponent<TMP_Text>().text));

            _view.RenameInput.text = "";
            Assert.IsTrue(_view.Buttons["RenameSave"].interactable);
        }

        /// <summary>이름 바꾸기는 범용 팝업에 흰 이름 띠 입력칸과 공용 저장 버튼 하나를 놓고, X로만 닫히는지 검사합니다.</summary>
        [Test]
        public void RenamePopup_UsesSharedPopupParts()
        {
            int cancelled = 0;
            _view.RenameCancelled += () => cancelled++;
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal));
            _view.ShowRenameSheet("번개", "말발굽");

            Assert.IsTrue(_view.RenamePopupShowing);
            Transform frame = Find("RenamePopup").Find("Frame");
            Assert.AreEqual("새 별명 짓기", frame.Find("Title").GetComponent<TMP_Text>().text);
            Assert.AreEqual(new Vector2(WorkbenchPopup.Width, 700), ((RectTransform)frame).sizeDelta);

            var field = (RectTransform)frame.Find("Name Input");
            Assert.AreEqual(new Vector2(760, 120), field.sizeDelta, "상세 이름 띠(430×68)를 같은 비율로 키운다");
            Assert.AreEqual((WorkbenchPopup.Width - 760) / 2, field.anchoredPosition.x, .01f, "가운데");
            Assert.AreSame(_view.RenameInput.gameObject, field.gameObject);

            Assert.IsNull(frame.Find("RenameCancel"), "취소는 X와 같아 따로 두지 않는다");
            Assert.IsFalse(_view.Buttons.ContainsKey("RenameCancel"));
            var save = (RectTransform)frame.Find("RenameSave");
            Assert.AreEqual(new Vector2(325, 114), save.sizeDelta, "공용 버튼 크기");
            Assert.AreEqual(WorkbenchPopup.Width / 2, save.anchoredPosition.x + 325f / 2, .01f, "저장 버튼은 가운데");
            Assert.AreEqual(WorkbenchText.RenameSave, save.GetComponentInChildren<TMP_Text>().text);

            _view.Buttons["RenameDim"].onClick.Invoke();
            Assert.AreEqual(0, cancelled, "바깥을 눌러도 닫히지 않는다");
            Assert.IsTrue(_view.RenamePopupShowing);
            Assert.IsTrue(Find("RenamePopup").Find("Dim").GetComponent<Image>().raycastTarget, "바깥은 누르기를 막는다");

            _view.Buttons["RenameClose"].onClick.Invoke();
            Assert.AreEqual(1, cancelled, "X로만 닫는다");
        }

        /// <summary>이름 바꾸기 팝업이 떠 있으면 진행·실패 안내를 팝업 안의 이유 줄에 쓰는지 검사합니다.</summary>
        [Test]
        public void RenamePopup_ShowStatusWritesInsidePopup()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal));
            _view.ShowRenameSheet("번개", "말발굽");

            _view.ShowStatus("저장하는 중…");

            Assert.AreEqual("저장하는 중…", Find("RenamePopup").GetComponentsInChildren<TMP_Text>(true)
                .First(text => text.name == "Error").text);
        }

        /// <summary>이름 바꾸기 창을 닫으면 입력칸과 버튼이 사라지고 상세는 남는지 검사합니다.</summary>
        [Test]
        public void HideRenameSheet_KeepsDetail()
        {
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal));
            _view.ShowRenameSheet("번개", "말발굽");

            _view.HideRenameSheet();

            Assert.IsNull(_view.RenameInput);
            Assert.IsNull(Find("RenamePopup"));
            Assert.IsFalse(_view.RenamePopupShowing);
            Assert.IsFalse(_view.Buttons.ContainsKey("RenameSave"));
            Assert.IsTrue(_view.Buttons.ContainsKey("Rename"), "상세의 이름 띠 버튼은 남는다");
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

        /// <summary>유물 상세의 요청 결과 문장은 닫기 아래 알약에 보였다 감춰지는지 검사합니다.</summary>
        [Test]
        public void RenderRelic_StatusPill()
        {
            _view.RenderRelic(Relic());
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
            _view.RenderSpirit(Spirit(MinigameDifficulty.Normal), Now);
            Assert.IsFalse(Find("Status").gameObject.activeSelf, "처음에는 감춘다");

            _view.ShowStatus("저장하는 중…");
            Assert.IsTrue(Find("Status").gameObject.activeSelf);
            Assert.AreEqual("저장하는 중…", Find("Status").GetComponentInChildren<TMP_Text>(true).text);
        }
    }
}
