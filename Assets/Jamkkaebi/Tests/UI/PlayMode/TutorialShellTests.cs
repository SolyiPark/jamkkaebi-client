using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jamkkaebi.Scripts.Gameplay.Data;
using Jamkkaebi.Scripts.Gameplay.Purification;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 실제 셸 씬(UIPrototype)을 빈 새 계정 모의 모드로 띄워, 튜토리얼이 첫 인사부터 작업대의 정화 버튼까지 이끄는지 확인한다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>서버 주소가 없는 모의 모드에서만 돈다. 기록은 메모리에 두어 PlayerPrefs를 건드리지 않는다.</item>
    /// <item>오버레이의 누르기는 EventSystem의 레이캐스트로 확인한다. 구멍 안은 셸(미러 화면·탭 줄)에 닿고, 구멍 밖은 오버레이가 막는다.</item>
    /// <item>에디터에서 도는 테스트다. 실제 기기의 터치·화면 비율, 미니게임 한 판과 그 뒤의 배치·말 걸기 단계는 대신하지 않는다.</item>
    /// </list>
    /// </remarks>
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class TutorialShellTests
    {
        private const string ShellScene = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
        private const float Timeout = 15f;

        private TabHost _host;
        private MirrorSceneRoot _home;
        private ExhibitionHousing _housing;
        private TutorialGuide _guide;
        private MemoryPreferenceStore _store;
        private string _memoryPath;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        private IEnumerator LoadShell()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_NPC_LMSTUDIO_MODEL")))
                Assert.Ignore("LM Studio 환경 변수가 설정돼 있습니다. 이 테스트는 모델 없이 돕니다.");
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            SharedRecords.MockStartsEmptyOverride = true;
            TutorialAccount.StoreOverride = _store;

            yield return SceneManager.LoadSceneAsync(ShellScene, LoadSceneMode.Single);
            _host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(_host, Is.Not.Null, "셸에 TabHost가 있어야 한다");
            yield return WaitFor(() => _host.IsReady && !_host.IsBusy, "셸 준비");
            Assert.That(SharedRecords.Current.UsesServer, Is.False, "모의 모드여야 한다");
            Assert.That(SharedRecords.Current.StartsEmpty, Is.True, "빈 새 계정으로 시작해야 한다");

            _home = _host.ActiveRoot;
            _housing = _home.GetComponent<ExhibitionHousing>();
            Assert.That(_housing, Is.Not.Null, "시작 탭은 홈이어야 한다");
            _guide = _host.GetComponent<TutorialGuide>();
            Assert.That(_guide, Is.Not.Null, "셸이 튜토리얼 안내를 붙인다");
            yield return WaitFor(() => _housing.Gacha, "홈의 가챠 화면");
            _home.GetComponent<ExhibitionIntro>().Complete();
        }

        [SetUp]
        public void SetUp()
        {
            _store = new MemoryPreferenceStore();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            SharedRecords.MockStartsEmptyOverride = null;
            TutorialAccount.StoreOverride = null;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            _memoryPath = null;
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                camera.targetTexture = null;
            var empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var loaded = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i) != empty) loaded.Add(SceneManager.GetSceneAt(i));
            foreach (var scene in loaded)
                if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        // ---------- 입력 ----------

        /// <summary>그 화면 픽셀을 눌렀을 때 맨 위에서 받는 것.</summary>
        private static GameObject TopHit(Vector2 screenPoint)
        {
            var data = new PointerEventData(EventSystem.current) { position = screenPoint };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count > 0 ? results[0].gameObject : null;
        }

        private bool IsOverlay(GameObject hit) => hit && hit.transform.IsChildOf(_guide.Spotlight.Root);

        /// <summary>셸의 입력 표면(탭 씬으로 누르기를 넘기는 곳)이 받는지.</summary>
        private bool IsMirror(GameObject hit) => hit && hit.GetComponentInParent<MirrorInput>() == _host.input;

        /// <summary>EventSystem처럼 그 화면 픽셀의 맨 위 물체에 누르기를 보낸다.</summary>
        private static IEnumerator Tap(Vector2 screenPoint)
        {
            GameObject hit = TopHit(screenPoint);
            Assert.That(hit, Is.Not.Null, "누를 것이 있어야 한다");
            var data = new PointerEventData(EventSystem.current)
            {
                pointerId = -1, button = PointerEventData.InputButton.Left, position = screenPoint
            };
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        /// <summary>셸의 입력 변환(MirrorInput)을 거쳐 그 화면 픽셀을 누른다. 탭 씬의 버튼은 이렇게 눌린다.</summary>
        private IEnumerator Press(Vector2 screenPoint)
        {
            var data = new PointerEventData(EventSystem.current)
            {
                pointerId = -1, button = PointerEventData.InputButton.Left, position = screenPoint
            };
            _host.input.OnPointerDown(data);
            yield return null;
            _host.input.OnPointerUp(data);
            yield return null;
        }

        /// <summary>셸의 입력 변환(MirrorInput)을 거쳐 그 화면 픽셀을 누르면 탭 씬에서 닿는 것.</summary>
        private GameObject MirroredHit(Vector2 screenPoint) =>
            _host.input.Raycast(_host.input.MapPosition(screenPoint, null)).gameObject;

        /// <summary>
        /// 탭 씬에서 막 켜진 그 대상을 셸의 입력 변환을 거쳐 누른다. 새로 켠 UI는 캔버스가 한 번 그린 뒤부터 누르기를 받으므로
        /// (그리기 전에는 깊이가 -1이라 uGUI가 판정에서 뺀다) 그 자리의 누르기가 대상에 닿을 때까지 기다린 뒤 누른다.
        /// 기다리지 않으면 켜진 그 프레임에 누른 것이 그 아래의 다른 것으로 간다.
        /// 셸이 탭을 바꾸는 중에는 셸이 누르기를 버리므로 그동안도 기다린다. 버튼이 눌릴 수 있는지(interactable)는 보지 않는다.
        /// </summary>
        private IEnumerator PressWhenReachable(Component target, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (true)
            {
                Rect? rect = TutorialTarget.ScreenRectOf((RectTransform)target.transform);
                // 탭을 다시 읽는 동안에는 셸이 입력의 대상 씬을 떼어 두므로(TabHost.Restart) 판정하지 않는다.
                GameObject hit = rect.HasValue && !_host.IsBusy ? MirroredHit(rect.Value.center) : null;
                if (hit && hit.transform.IsChildOf(target.transform)) break;
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail("시간 안에 " + what + "에 누르기가 닿지 않았습니다. 그 자리에서 닿은 것: "
                                + (rect.HasValue ? (hit ? hit.name : "없음") : "화면 자리를 잴 수 없음")
                                + (_host.IsBusy ? " (셸이 탭을 바꾸는 중)" : ""));
                yield return null;
            }
            yield return Press(CenterOf(target));
        }

        private static Vector2 CenterOf(Component target)
        {
            Rect? rect = TutorialTarget.ScreenRectOf((RectTransform)target.transform);
            Assert.That(rect.HasValue, Is.True, target.name + "의 화면 자리를 잴 수 있어야 한다");
            return rect.Value.center;
        }

        private static Vector2 ScreenCenter => new Vector2(Screen.width / 2f, Screen.height / 2f);

        // ---------- 테스트 ----------

        /// <summary>
        /// 빈 새 계정으로 들어오면 홈 등장 연출 뒤에 구멍 없는 첫 인사가 뜨고, 화면 어디를 눌러도 다음 말풍선으로 넘어가며,
        /// 그다음 상자 아이콘을 동그라미로 가리키는지 확인한다. 구멍 안을 누르면 셸의 미러 화면에 닿고, 구멍 밖은 막는다.
        /// </summary>
        [UnityTest]
        public IEnumerator EmptyAccountIsGreetedThenLedToTheGachaIcon()
        {
            yield return LoadShell();
            yield return WaitFor(() => _guide.Step == TutorialStep.Greeting && _guide.Spotlight != null && _guide.Spotlight.IsShowing,
                "첫 인사");
            Assert.That(_guide.Shown.Focus, Is.EqualTo(TutorialFocus.Greeting));
            Assert.That(_guide.Spotlight.Hole, Is.Null, "첫 인사는 구멍이 없다");
            string[] bubbles = TutorialText.Greeting.Split(TutorialSpotlight.BubbleBreak);
            Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(bubbles[0]), "첫 말풍선부터 띄운다");
            Assert.That(_guide.Record.Has(TutorialMilestone.Began), Is.True, "빈 계정은 튜토리얼을 시작한다");
            // 오버레이 캔버스는 처음 띄운 다음 프레임에 자리가 잡혀 그때부터 누르기를 받는다(처음 도는 테스트에서 드러난다).
            yield return WaitFor(() => IsOverlay(TopHit(ScreenCenter)), "말하는 동안은 화면 전체를 오버레이가 받는다");

            for (int i = 1; i < bubbles.Length; i++)
            {
                yield return Tap(ScreenCenter);
                Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(bubbles[i]), "누를 때마다 다음 말풍선으로 넘어간다");
                Assert.That(_guide.Shown.Focus, Is.EqualTo(TutorialFocus.Greeting));
                Assert.That(_guide.Record.Has(TutorialMilestone.GreetingSeen), Is.False, "마지막 말풍선 전에는 인사를 마치지 않는다");
                Assert.That(IsOverlay(TopHit(ScreenCenter)), Is.True, "말풍선 사이에도 화면을 막는다");
            }
            yield return Tap(ScreenCenter);
            Assert.That(_guide.Record.Has(TutorialMilestone.GreetingSeen), Is.True, "마지막 말풍선에서 누르면 첫 인사를 본 것으로 남긴다");

            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon && _guide.Spotlight.Hole.HasValue,
                "상자 아이콘 강조");
            Assert.That(_guide.Step, Is.EqualTo(TutorialStep.OpenBox));
            Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(TutorialText.OpenBox));

            Vector2 icon = CenterOf(_housing.Gacha.View.IconButton);
            yield return WaitFor(() => !IsOverlay(TopHit(icon)), "구멍 자리가 잡힘");
            GameObject inside = TopHit(icon);
            Assert.That(IsOverlay(inside), Is.False, "구멍 안은 오버레이가 막지 않는다");
            Assert.That(IsMirror(inside), Is.True, "구멍 안을 누르면 셸의 입력 표면(탭 씬으로 넘기는 곳)에 닿는다");
            Assert.That(IsOverlay(TopHit(ScreenCenter)), Is.True, "구멍 밖은 오버레이가 막는다");
        }

        /// <summary>
        /// 상자 아이콘을 눌러 무료 상자를 열면 연출 동안 오버레이를 걷고, 결과가 뜨면 「유물 정화하러 가기」를 가리키며,
        /// 그것을 누르면 작업대 상세의 [유물 정화하기]를 (0/3)과 함께 가리키는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator OpeningTheFirstBoxLeadsToThePurifyButton()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon, "상자 아이콘 강조");

            GachaView view = _housing.Gacha.View;
            yield return Press(CenterOf(view.IconButton));
            yield return WaitFor(() => _housing.Gacha.IsOpen, "상자 열기");
            yield return WaitFor(() => !_guide.Spotlight.IsShowing, "상자 연출 중에는 오버레이를 걷는다");

            GachaReveal reveal = view.Reveal;
            yield return WaitFor(() => reveal.Visible, "연출");
            yield return PressWhenReachable(reveal.TapButton, "연출");
            yield return WaitFor(() => !SharedRecords.Current.Boxes.Opening && reveal.Current != GachaReveal.Stage.Waiting, "열림");
            yield return Press(CenterOf(reveal.TapButton));
            yield return WaitFor(() => _guide.Step == TutorialStep.Purify, "첫 유물을 얻으면 정화 단계");
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaPurify && _guide.Spotlight.Hole.HasValue,
                "정화하러 가기 강조");

            Vector2 purify = CenterOf(reveal.PurifyButton);
            Assert.That(IsMirror(TopHit(purify)), Is.True, "구멍 안의 버튼은 셸을 거쳐 눌린다");
            yield return PressWhenReachable(reveal.PurifyButton, "유물 정화하러 가기");

            int workbench = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            yield return WaitFor(() => _host.ActiveIndex == workbench && !_host.IsBusy, "작업대 탭으로 전환");
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.PurifyButton && _guide.Spotlight.Hole.HasValue,
                "유물 정화하기 강조");
            Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(TutorialText.Purify(0)));
            var controller = _host.ActiveRoot.GetComponent<WorkbenchScreenController>();
            Assert.That(controller.CurrentPage, Is.EqualTo(WorkbenchScreenController.Page.RelicDetail));
            Assert.That(controller.Detail.Buttons.TryGetValue("Purify", out Button button), Is.True);
            Assert.That(IsMirror(TopHit(CenterOf(button))), Is.True, "정화 버튼도 구멍 안에서 눌린다");
        }

        /// <summary>
        /// 홈을 촬영 모드로 바꾸면 나가기 X·셔터를 막지 않게 안내를 걷고, 촬영 모드를 나오면 다시 띄우는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ScreenshotModeHidesTheGuidance()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon && _guide.Spotlight.IsShowing, "상자 아이콘 강조");

            _housing.Screenshot.Enter();
            Assert.That(_housing.Screenshot.IsActive, Is.True, "촬영 모드가 켜져야 한다");
            yield return null;
            Assert.That(_guide.Spotlight.IsShowing, Is.False, "촬영 모드 동안은 안내를 걷는다");
            Assert.That(IsOverlay(TopHit(ScreenCenter)), Is.False, "오버레이가 화면을 막지 않는다");

            _housing.Screenshot.Exit();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon && _guide.Spotlight.IsShowing,
                "촬영 모드를 나오면 다시 강조");
        }

        /// <summary>
        /// 상자를 연 뒤 작업대 다시 묻기가 실패하면 예전 수(빈 작업대)로 상자 아이콘을 계속 가리키지 않고 단계를 모르는 채로
        /// 안내를 걷었다가, 잠시 뒤 다시 물어 정화 단계로 넘어가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FailedRefreshDropsTheOldStepAndAsksAgain()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon, "상자 아이콘 강조");

            // 튜토리얼이 묻는 작업대 조회만 실패하게 바꾼다. 상자 창구는 원래 백엔드로 그대로 연다.
            SharedRecords records = SharedRecords.Current;
            PropertyInfo property = typeof(SharedRecords).GetProperty(nameof(SharedRecords.Workbench));
            Assert.That(property, Is.Not.Null);
            var failing = new SwitchableWorkbench(records.Workbench) { Fail = true };
            property.SetValue(records, failing);

            BoxDesk desk = records.Boxes;
            Assert.That(desk.Open(BoxSource.Free), Is.True, "빈 계정의 무료 상자");
            yield return WaitFor(() => !desk.Opening && failing.Failures > 0, "상자를 연 뒤 실패한 다시 묻기");
            yield return null;
            Assert.That(_guide.Step, Is.EqualTo(TutorialStep.Done), "실패하면 예전 수를 버리고 단계를 모르는 채로 둔다");
            Assert.That(_guide.Record.Has(TutorialMilestone.Finished), Is.False, "모르는 것을 끝낸 것으로 남기지 않는다");
            Assert.That(_guide.Spotlight.IsShowing, Is.False, "모르는 동안은 안내하지 않는다");

            failing.Fail = false;
            yield return WaitFor(() => _guide.Step == TutorialStep.Purify, "잠시 뒤 다시 물어 정화 단계");
        }

        /// <summary>
        /// 서버는 상자를 열었지만 응답을 받지 못해 열기가 실패로 끝나도(결과 모름), 작업대를 다시 물어 유물을 얻은 것을 알고
        /// 상자 아이콘에 머물지 않고 정화 단계로 넘어가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator LostBoxResponseStillMovesOnToPurify()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon, "상자 아이콘 강조");

            // 열기 응답만 잃어버리는 창구로 바꾼다. 튜토리얼은 셸의 창구가 바뀌면 새 창구를 듣는다.
            SharedRecords records = SharedRecords.Current;
            var lossy = new SwitchableWorkbench(records.Boxes.Backend) { LoseOpenResponse = true };
            var desk = new BoxDesk(lossy, routine => records.StartCoroutine(routine));
            PropertyInfo boxes = typeof(SharedRecords).GetProperty(nameof(SharedRecords.Boxes));
            Assert.That(boxes, Is.Not.Null);
            boxes.SetValue(records, desk);
            yield return null;

            string failure = null;
            desk.Failed += error => failure = error;
            Assert.That(desk.Open(BoxSource.Free), Is.True, "빈 계정의 무료 상자");
            yield return WaitFor(() => failure != null, "응답을 받지 못한 열기");
            Assert.That(lossy.OpenedOnServer, Is.True, "모의 서버는 상자를 열었다");
            yield return WaitFor(() => _guide.Step == TutorialStep.Purify, "작업대를 다시 물어 정화 단계");
        }

        /// <summary>
        /// 필수 안내 중에 친구 탭을 처음 열면 친구 탭 팁을 구멍 없이 먼저 말하고, 누르면 본 것으로 남긴 뒤
        /// 필수 안내(홈 탭으로 돌아가기)를 이어 가는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator FirstFriendsTabSaysItsTipBeforeTheFlowContinues()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.GachaIcon, "상자 아이콘 강조");

            int friends = _host.IndexOf(TutorialTabs.FriendsTabId);
            _host.SelectTab(friends);
            yield return WaitFor(() => _host.ActiveIndex == friends && !_host.IsBusy, "친구 탭으로 전환");
            yield return WaitFor(() => _guide.ShownTip == TutorialTip.FriendsList && _guide.Spotlight.IsShowing, "친구 탭 팁");
            Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(TutorialText.FriendsList));
            Assert.That(_guide.Spotlight.Hole, Is.Null, "가리킬 곳 없이 말한다");
            yield return WaitFor(() => IsOverlay(TopHit(ScreenCenter)), "말하는 동안은 화면 전체를 오버레이가 받는다");

            yield return Tap(ScreenCenter);
            Assert.That(record.Has(TutorialTip.FriendsList), Is.True, "누르면 본 것으로 남긴다");
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.HomeTab && _guide.Spotlight.Hole.HasValue,
                "필수 안내가 이어져 홈 탭을 가리킴");
            Assert.That(_guide.ShownTip, Is.Null);
        }

        /// <summary>
        /// 필수 안내를 마친 계정은 홈에서 프로필 바의 연속 성공 일수를 동그라미로 보이며 한 번 설명하는지 확인한다.
        /// 동그라미 안도 막아 설명만 하고, 누르면 본 것으로 남기고 걷는다.
        /// </summary>
        [UnityTest]
        public IEnumerator FinishedAccountHearsAboutTheStreakOnce()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.Finished);
            yield return LoadShell();
            yield return WaitFor(() => _guide.ShownTip == TutorialTip.SuccessStreak && _guide.Spotlight.IsShowing, "연속 성공 팁");
            Assert.That(_guide.Spotlight.Message.text, Is.EqualTo(TutorialText.SuccessStreak));
            Assert.That(_guide.Spotlight.Hole.HasValue, Is.True, "연속 일수를 동그라미로 보인다");
            var bar = _host.profileBar.GetComponent<ProfileBar>();
            yield return WaitFor(() => IsOverlay(TopHit(CenterOf(bar.streak))), "동그라미 안도 막아 설명만 한다");

            yield return Tap(ScreenCenter);
            Assert.That(record.Has(TutorialTip.SuccessStreak), Is.True);
            yield return null;
            Assert.That(_guide.Spotlight.IsShowing, Is.False, "필수 안내를 마친 계정이라 더 띄울 것이 없다");
            Assert.That(_guide.Step, Is.EqualTo(TutorialStep.Done));
        }

        /// <summary>
        /// 작업대 홈에서 정화할 유물 칸을 가리키다가, 목록 시트를 펼쳐 패널이 칸을 덮으면 안내를 걷어 시트를 접을 수 있게 하고,
        /// 접으면 다시 칸을 가리키는지 확인한다.
        /// </summary>
        [UnityTest]
        public IEnumerator ExpandedWorkbenchSheetHidesTheSlotGuidance()
        {
            var record = new TutorialRecord(_store, TutorialAccount.MockOwner);
            record.Mark(TutorialMilestone.Began);
            record.Mark(TutorialMilestone.GreetingSeen);
            yield return LoadShell();
            BoxDesk desk = SharedRecords.Current.Boxes;
            Assert.That(desk.Open(BoxSource.Free), Is.True, "빈 계정의 무료 상자");
            yield return WaitFor(() => !desk.Opening && _guide.Step == TutorialStep.Purify, "첫 유물을 얻어 정화 단계");
            desk.TakeUnseen();

            int index = _host.IndexOf(ShellNavigator.WorkbenchTabId);
            _host.SelectTab(index);
            yield return WaitFor(() => _host.ActiveIndex == index && !_host.IsBusy, "작업대 탭으로 전환");
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.WorkbenchSlot && _guide.Spotlight.Hole.HasValue,
                "정화할 유물 칸 강조");

            var workbench = _host.ActiveRoot.GetComponent<WorkbenchScreenController>();
            workbench.Home.Sheet.SetExpanded(true, true);
            yield return null;
            Assert.That(_guide.Spotlight.IsShowing, Is.False, "펼친 시트가 칸을 덮으면 안내를 걷는다");

            workbench.Home.Sheet.SetExpanded(false, true);
            yield return WaitFor(() => _guide.Shown.Focus == TutorialFocus.WorkbenchSlot && _guide.Spotlight.IsShowing,
                "접으면 다시 칸을 가리킴");
        }

        /// <summary>이미 끝낸 계정이면 안내를 띄우지 않는다.</summary>
        [UnityTest]
        public IEnumerator FinishedAccountIsNotGuided()
        {
            new TutorialRecord(_store, TutorialAccount.MockOwner).Mark(TutorialMilestone.Finished);
            yield return LoadShell();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(_guide.Step, Is.EqualTo(TutorialStep.Done));
            Assert.That(_guide.Spotlight == null || !_guide.Spotlight.IsShowing, Is.True);
        }

        /// <summary>작업대 조회(<see cref="IWorkbenchBackend.GetWorkbench"/>)만 켜고 끌 수 있게 실패시키고, 나머지는 원래 백엔드에 맡긴다.</summary>
        private sealed class SwitchableWorkbench : IWorkbenchBackend
        {
            private readonly IWorkbenchBackend _inner;

            public SwitchableWorkbench(IWorkbenchBackend inner) => _inner = inner;

            /// <summary>true면 작업대 조회가 실패한다.</summary>
            public bool Fail { get; set; }

            /// <summary>실패로 돌려준 작업대 조회 수.</summary>
            public int Failures { get; private set; }

            /// <summary>true면 상자는 원래 백엔드로 열되, 응답을 잃어버린 것처럼 실패로 돌려준다.</summary>
            public bool LoseOpenResponse { get; set; }

            /// <summary>응답을 잃어버린 열기에서 원래 백엔드가 실제로 열었는지.</summary>
            public bool OpenedOnServer { get; private set; }

            public IEnumerator GetWorkbench(Action<WorkbenchSnapshot> completed, Action<string> failed)
            {
                if (!Fail) return _inner.GetWorkbench(completed, failed);
                return FailOnce(failed);
            }

            private IEnumerator FailOnce(Action<string> failed)
            {
                yield return null;
                Failures++;
                failed("모의 조회 실패");
            }

            public IEnumerator GetRelicDetail(int relicId, Action<RelicDetail> completed, Action<string> failed) =>
                _inner.GetRelicDetail(relicId, completed, failed);
            public IEnumerator GetBoxStatus(Action<BoxStatus> completed, Action<string> failed) =>
                _inner.GetBoxStatus(completed, failed);
            public IEnumerator OpenBox(BoxSource source, string requestId, Action<BoxOpenOutcome> completed, Action<string> failed) =>
                LoseOpenResponse ? OpenAndLose(source, requestId, failed) : _inner.OpenBox(source, requestId, completed, failed);

            private IEnumerator OpenAndLose(BoxSource source, string requestId, Action<string> failed)
            {
                string error = null;
                yield return _inner.OpenBox(source, requestId, outcome => OpenedOnServer = outcome != null, e => error = e);
                failed(error ?? "응답을 받지 못했어요");
            }
            public IEnumerator StartPurification(int relicId, MinigameDifficulty? difficulty,
                Action<PurificationSession> completed, Action<string> failed) =>
                _inner.StartPurification(relicId, difficulty, completed, failed);
            public IEnumerator ReportPurification(string sessionToken, PlayReport report, Action<SettlementResult> completed,
                Action<string> failed) => _inner.ReportPurification(sessionToken, report, completed, failed);
            public IEnumerator RenameSpirit(int relicId, string name, Action<string> completed, Action<string> failed) =>
                _inner.RenameSpirit(relicId, name, completed, failed);
            public IEnumerator GetBuilding(int buildingId, Action<BuildingLevelInfo> completed, Action<string> failed) =>
                _inner.GetBuilding(buildingId, completed, failed);
            public IEnumerator LevelUpBuilding(int buildingId, int targetLevel, Action<BuildingLevelUpResult> completed,
                Action<string> failed) => _inner.LevelUpBuilding(buildingId, targetLevel, completed, failed);
        }
    }
}
