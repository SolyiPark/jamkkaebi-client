using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Tests.UI.Support;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 타이틀 씬을 실제로 띄워 셸 위에서 도는 흐름을 확인한다: 홈의 첫 바탕과 덮개·로고·게이지가 깔리는지, 셸을 더해 읽고 덮는 동안
    /// 바를 숨기는지, 다 걷은 뒤 타이틀 씬이 내려가고 셸이 평소처럼 남는지, 물음에 답하기 전에는 걷지 않는지.
    /// </summary>
    /// <remarks>
    /// 에디터에서 도는 테스트다. 기기의 실제 읽기 시간, 화면 비율, 첫 실행의 모습을 대신하지 않는다.
    /// 서버 주소가 없는 모의 모드에서만 돈다. 모의 모드의 홈에는 놓인 것이 없어 구멍으로 대상에게 다가가는 장면은 보지 않는다.
    /// </remarks>
    // 실행 전체의 게임 화면을 시안 크기(1080×2400 세로)로 맞추고, 끝나면 되돌리며 테스트가 더한 크기 항목을 지운다.
    [PrebuildSetup(typeof(TestScreenSize)), PostBuildCleanup(typeof(TestScreenSize))]
    public sealed class LoadingScreenFlowTests
    {
        private const string LoadingScene = "Assets/Jamkkaebi/Scenes/Loading.unity";
        private const float Timeout = 30f;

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

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        /// <summary>"터치하세요"가 뜨기를 기다렸다가, 입력을 막는 판을 누른 것처럼 클릭 이벤트를 보낸다.</summary>
        private static IEnumerator TapToStart(LoadingScreen screen)
        {
            yield return WaitFor(() => !screen || screen.Stage == TitleStage.WaitingForTouch, "터치하세요");
            if (!screen) yield break;
            Transform blocker = screen.View.Root.Find("Input Blocker");
            Assert.That(blocker, Is.Not.Null);
            var eventData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
            UnityEngine.EventSystems.ExecuteEvents.Execute(blocker.gameObject, eventData,
                UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            yield return null;
        }

        private static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            if (!picture) yield break;
            string folder = Path.Combine(Application.dataPath, "..", "Logs", "Loading", "shots");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAMKKAEBI_SERVER_URL")))
                Assert.Ignore("서버 주소가 설정돼 있습니다. 이 테스트는 모의 모드에서만 돕니다.");
            // 셸이 뜨면 대화 기억 파일을 연다. 개발자의 플레이 기록을 건드리지 않게 테스트용 파일로 돌린다.
            _memoryPath = Path.Combine(Application.temporaryCachePath, "npc-memory-test-" + Guid.NewGuid().ToString("N") + ".json");
            SharedRecords.DialogueMemoryPathOverride = _memoryPath;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SharedRecords.DialogueMemoryPathOverride = null;
            if (!string.IsNullOrEmpty(_memoryPath))
            {
                File.Delete(_memoryPath);
                File.Delete(_memoryPath + ".tmp");
            }
            _memoryPath = null;
            LoadingScreen.DialogueLoadingOverride = null;
            LoadingScreen.LinesSourceOverride = null;
            LoadingScreen.SpiritsExpectedOverride = null;
            LoadingScreen.SituationOverride = null;
            LoadingScreen.TransportOverride = null;
            LoadingScreen.ModelPathOverride = null;
            LoadingScreen.ModelSizeOverride = null;
            ModelDownloadOffer.ChoiceReader = null;
            ModelDownloadOffer.ChoiceWriter = null;
            // 받는 오브젝트는 씬이 바뀌어도 남는다. 다음 테스트에 넘어가지 않게 지운다.
            if (ModelDownloader.Current) Object.Destroy(ModelDownloader.Current.gameObject);
            if (!string.IsNullOrEmpty(_modelFolder) && Directory.Exists(_modelFolder)) Directory.Delete(_modelFolder, true);
            _modelFolder = null;

            // 셸과 탭 씬을 모두 내려 다음 테스트에 공유 기록이 남지 않게 한다.
            // 셸이 탭 씬보다 먼저 내려가면 카메라에 걸린 렌더 텍스처를 해제하며 오류를 남긴다. 먼저 떼어 둔다.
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

        [UnityTest]
        public IEnumerator TitleCoversTheShellWhileTheHomeAppearsThenStepsAside()
        {
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);

            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            Assert.That(screen, Is.Not.Null, "타이틀 씬에 타이틀 화면이 있어야 한다");
            Assert.That(screen.BackgroundLayerCount, Is.EqualTo(3), "홈 등장 연출의 첫 모습(흰 바탕·하늘·달)을 깐다");
            Assert.That(screen.View.Design.Find("Chrome/Logo").GetComponent<Image>().sprite, Is.Not.Null, "로고가 보인다");
            Assert.That(screen.View.Design.Find("Cover/Cover Art").GetComponent<Image>().sprite, Is.Not.Null, "구멍이 뚫린 덮개가 보인다");
            Assert.That(screen.View.Design.Find("Chrome/Progress/IntimacyFrame").GetComponent<Image>().sprite, Is.Not.Null,
                "진행 막대는 친밀도 게이지 그림이다");
            Assert.That(screen.Message, Is.EqualTo(LoadingScreen.LoadingMessage));
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null, "셸은 아직 켜지지 않았다");
            yield return Shot("title-start");

            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "셸을 더해 읽기");
            var host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(Object.FindFirstObjectByType<LoadingScreen>(), Is.Not.Null, "타이틀은 셸 위에 남는다");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(LoadingScreen.ShellScenePath), "셸이 활성 씬이다");
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1),
                "타이틀 씬의 AudioListener가 셸의 것과 겹치지 않는다");

            yield return WaitFor(() => host.IsReady && screen.Stage >= TitleStage.ShowingHome, "셸 준비");
            Assert.That(host.BarsHeld, Is.True, "덮는 동안 바를 숨긴다");
            Assert.That(host.profileBar.activeSelf, Is.False);
            Assert.That(host.toolbar.gameObject.activeSelf, Is.False);
            yield return WaitFor(() => !screen.View.BaseVisible, "바탕을 걷어 홈 등장 연출을 보이기");
            yield return Shot("title-home");

            var housing = Object.FindFirstObjectByType<ExhibitionHousing>();
            Assert.That(housing, Is.Not.Null);
            yield return WaitFor(() => screen.Stage >= TitleStage.Focusing, "홈 준비");
            var demo = housing.FindWanderer(ExhibitionHousing.DefaultDemoSpiritRelicId);
            Assert.That(demo, Is.Not.Null, "모의 모드의 홈에는 도깨비 하나가 서 있다");
            Assert.That(screen.FocusTarget, Is.EqualTo(demo.transform), "구멍은 돌아다니는 도깨비를 비춘다");
            yield return null;
            Assert.That(housing.Hud.View.Visible, Is.False, "덮는 동안 홈 아이콘을 숨긴다");
            Assert.That(housing.Gacha.View.IconVisible, Is.False, "덮는 동안 보물상자 아이콘을 숨긴다");
            Assert.That(screen.View.TouchPromptVisible, Is.False, "다가가는 동안은 아직 막대가 보인다");

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForTouch, "다가가기를 마치고 터치 기다리기");
            Assert.That(screen.ShownProgress, Is.EqualTo(1f), "막대가 다 찬 뒤에 터치를 기다린다");
            Assert.That(screen.View.BarVisible, Is.False, "진행 막대가 사라진다");
            Assert.That(screen.View.Message.gameObject.activeSelf, Is.False, "안내 글도 사라진다");
            Assert.That(screen.View.TouchPromptVisible, Is.True);
            Assert.That(screen.View.TouchPrompt.text, Is.EqualTo(TitleView.TouchPromptText));
            // 누르기 전에는 덮개를 걷지 않는다.
            float until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(screen.Stage, Is.EqualTo(TitleStage.WaitingForTouch), "누르기 전에는 저절로 걷지 않는다");
            Assert.That(host.BarsHeld, Is.True);
            yield return Shot("title-focus");

            yield return TapToStart(screen);
            Assert.That(screen.Stage, Is.GreaterThanOrEqualTo(TitleStage.Revealing), "누르면 걷기 시작한다");
            Assert.That(host.BarsHeld, Is.False, "걷기 시작하면 바를 되돌린다");

            yield return WaitFor(() => !screen, "타이틀 씬 내리기");
            Assert.That(SceneManager.GetSceneByPath(LoadingScene).isLoaded, Is.False, "타이틀 씬이 남지 않는다");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(LoadingScreen.ShellScenePath));
            Assert.That(host.profileBar.activeSelf, Is.True, "홈의 프로필 바가 보인다");
            Assert.That(host.toolbar.gameObject.activeSelf, Is.True, "하단 탭 줄이 보인다");
            yield return WaitFor(() => housing.Hud.View.Visible && housing.Gacha.View.IconVisible, "홈 아이콘이 돌아오기");
            Assert.That(SharedRecords.Current, Is.Not.Null, "셸이 평소처럼 공유 기록을 만든다");
            Assert.That(Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(ModelDownloader.Current, Is.Null, "스위치가 꺼진 기본 상태에서는 아무것도 받지 않는다");
            yield return Shot("title-done");
        }

        // ---------- 대사 모델이 올라오기를 기다리기 ----------

        /// <summary>
        /// 대사 모델을 올리는 중이면 홈이 준비돼도 터치를 받지 않고 안내 글을 띄운 채 머물다가, 다 올라오면 막대를 채우고 터치를 기다리는지 확인한다.
        /// 모델은 대역이다. 기기에서 실제로 걸리는 시간과 한도(60초)에 걸리는 경우는 여기서 돌리지 않는다(한도 판정은 EditMode 테스트가 본다).
        /// </summary>
        [UnityTest]
        public IEnumerator TitleWaitsForTheDialogueModelBeforeAskingForATouch()
        {
            bool loading = true;
            LoadingScreen.DialogueLoadingOverride = () => loading;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForDialogue, "대사 모델 기다리기");
            Assert.That(screen.Message, Is.EqualTo(LoadingScreen.DialogueMessage));
            Assert.That(screen.View.BarVisible, Is.True, "기다리는 동안 막대가 남아 있다");
            float until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(screen.Stage, Is.EqualTo(TitleStage.WaitingForDialogue), "모델이 올라오기 전에는 터치를 기다리지 않는다");
            Assert.That(screen.ShownProgress, Is.LessThan(1f), "막대도 다 차지 않는다");
            Assert.That(screen.View.TouchPromptVisible, Is.False);
            var host = Object.FindFirstObjectByType<TabHost>();
            Assert.That(host.BarsHeld, Is.True, "기다리는 동안에도 셸의 바를 숨긴다");

            loading = false;

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForTouch, "모델이 올라온 뒤 터치 기다리기");
            Assert.That(screen.ShownProgress, Is.EqualTo(1f));
            Assert.That(screen.View.TouchPromptVisible, Is.True);
            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
        }

        /// <summary>
        /// 도깨비를 다 알리기를 기다리는 사이 모델을 올리지 못하면(미리 만들 수 없게 되면) 한도까지 기다리지 않고 들여보낸다.
        /// </summary>
        [UnityTest]
        public IEnumerator TitleStopsWaitingForLinesWhenTheModelFailsBeforeSpiritsAreExpected()
        {
            var lines = new RecordingDialogueSource { MakesLinesAhead = true };
            LoadingScreen.LinesSourceOverride = () => lines;
            LoadingScreen.SpiritsExpectedOverride = () => false;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForDialogue, "미리 만든 대사 기다리기");
            float until = Time.realtimeSinceStartup + .5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(screen.Stage, Is.EqualTo(TitleStage.WaitingForDialogue), "도깨비를 다 알리기 전에는 머문다");

            lines.MakesLinesAhead = false;
            float failedAt = Time.realtimeSinceStartup;

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForTouch, "모델 실패 뒤 터치 기다리기");
            Assert.That(Time.realtimeSinceStartup - failedAt, Is.LessThan(5f), "한도(30초)까지 기다리지 않는다");
            Assert.That(lines.LineWaits, Is.Empty, "미리 만들 수 없으면 대사 쪽에 기다리기를 청하지 않는다");
            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
        }

        /// <summary>
        /// 대사를 미리 만드는 모델이면 상황마다 미리 만든 대사가 1개씩 찰 때까지(한도 30초) 머물고, 찬 비율만큼 막대가 움직인다.
        /// 대사 쪽은 대역이다. 한도에 걸리는 경우와 실제 모델로 차는 시간은 여기서 돌리지 않는다.
        /// </summary>
        [UnityTest]
        public IEnumerator TitleWaitsForLinesMadeAheadBeforeAskingForATouch()
        {
            var lines = new RecordingDialogueSource { MakesLinesAhead = true };
            LoadingScreen.LinesSourceOverride = () => lines;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForDialogue, "미리 만든 대사 기다리기");
            Assert.That(screen.Message, Is.EqualTo(LoadingScreen.DialogueMessage));
            yield return WaitFor(() => lines.LineWaits.Count == 1, "대사 쪽에 기다리기를 청함");
            Assert.That(lines.LineWaits[0].TotalSeconds, Is.InRange(LoadingScreen.LinesWaitTimeout - 5, LoadingScreen.LinesWaitTimeout),
                "남은 한도를 넘긴다");

            lines.LinesFraction = .5f;
            float until = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(screen.Stage, Is.EqualTo(TitleStage.WaitingForDialogue), "다 차기 전에는 터치를 기다리지 않는다");
            Assert.That(screen.ShownProgress, Is.EqualTo(LoadingScreen.LinesProgress(.5f)).Within(0.01f), "찬 만큼 막대가 움직인다");
            Assert.That(screen.View.TouchPromptVisible, Is.False);

            lines.LinesFraction = 1;

            yield return WaitFor(() => screen.Stage == TitleStage.WaitingForTouch, "다 찬 뒤 터치 기다리기");
            Assert.That(screen.ShownProgress, Is.EqualTo(1f));
            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
        }

        // ---------- 대사 모델을 받을지 묻기 ----------

        private ModelDownloadChoice _savedChoice;
        private string _modelFolder;
        private bool _mobileData;
        private bool _wifiOnly;

        /// <summary>조건을 채운 기기인 것처럼 꾸민다. 선택은 기기 대신 테스트가 들고, 받는 길은 네트워크 없이 파일만 쓴다.</summary>
        private FileTransport OfferOnEligibleDevice(ModelDownloadChoice choice, bool mobileData = false)
        {
            _savedChoice = choice;
            _mobileData = mobileData;
            _wifiOnly = false;
            ModelDownloadOffer.ChoiceReader = () => _savedChoice;
            ModelDownloadOffer.ChoiceWriter = value => _savedChoice = value;
            LoadingScreen.SituationOverride = () => new ModelDownloadSituation
            {
                Verdict = Jamkkaebi.Scripts.Gameplay.Npc.Dialogue.NpcDeviceSlmVerdict.ModelMissing,
                Choice = _savedChoice,
                FreeBytes = null,
                Online = true,
                MobileData = _mobileData,
                WifiOnly = _wifiOnly
            };
            _modelFolder = Path.Combine(Application.temporaryCachePath, "model-test-" + Guid.NewGuid().ToString("N"));
            LoadingScreen.ModelPathOverride = Path.Combine(_modelFolder, "model.gguf");
            // 실제 모델(1.5GB)을 쓰지 않도록 기대 크기도 대역이 쓰는 크기로 맞춘다.
            LoadingScreen.ModelSizeOverride = FileTransport.Bytes;
            var transport = new FileTransport();
            LoadingScreen.TransportOverride = transport;
            return transport;
        }

        /// <summary>
        /// 대상 기기면 공용 팝업으로 받을지 묻고, 답하기 전에는 홈이 준비돼도 타이틀이 터치를 기다리지 않으며,
        /// 「나중에」로 미루면 선택을 남기지 않고 한 바이트도 받지 않은 채 들어가는지 확인한다.
        /// 묻는 조건 자체는 ModelDownloadTests가 본다.
        /// </summary>
        [UnityTest]
        public IEnumerator EligibleDeviceIsAskedAndPostponingEntersWithoutDownloading()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Undecided, mobileData: true);
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            yield return null;

            Assert.That(screen.ModelStep, Is.EqualTo(ModelDownloadStep.Ask));
            Assert.That(screen.Asking, Is.True, "받을지 묻는 창이 뜬다");
            Transform popup = screen.View.Root.Find(LoadingScreen.AskPopupName);
            Assert.That(popup, Is.Not.Null, "공용 팝업으로 묻는다");
            foreach (string id in new[] { "Later", "Accept", "Never" })
                Assert.That(FindDeep(popup, id)?.GetComponent<Button>(), Is.Not.Null, id + " 버튼");

            // 셸은 뒤에서 읽고 홈도 준비되지만, 답하기 전에는 덮개를 걷지 않는다.
            yield return WaitFor(() => screen.ShownProgress >= 1f, "홈 준비");
            float until = Time.realtimeSinceStartup + .3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(screen.Stage, Is.LessThan(TitleStage.WaitingForTouch), "물음에 답하기 전에는 터치를 기다리지도 않는다");
            Assert.That(screen.Asking, Is.True);

            screen.PostponeDownload();

            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
            Assert.That(_savedChoice, Is.EqualTo(ModelDownloadChoice.Undecided), "나중에는 남기지 않는다. 다음에 다시 묻는다");
            Assert.That(transport.Calls, Is.EqualTo(0), "받겠다고 하기 전에는 한 바이트도 받지 않는다");
            Assert.That(ModelDownloader.Current, Is.Null);
        }

        [UnityTest]
        public IEnumerator AcceptingStartsTheDownloadWhichContinuesAfterEnteringTheGame()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Undecided);
            transport.Hold = true;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            yield return null;
            Assert.That(screen.Asking, Is.True, "받을지 묻는 창이 뜬다");

            screen.AcceptDownload();

            Assert.That(_savedChoice, Is.EqualTo(ModelDownloadChoice.Accepted), "받기로 한 것을 남겨, 끊겨도 다음에 묻지 않고 이어 받는다");
            Assert.That(screen.Asking, Is.False);
            Assert.That(ModelDownloader.Current, Is.Not.Null);
            Assert.That(screen.Message, Is.EqualTo(LoadingScreen.DownloadingMessage), "뒤에서 받고 다음 실행부터 쓴다고 알린다");
            yield return WaitFor(() => transport.Calls == 1, "받기 시작");

            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
            Assert.That(ModelDownloader.Current, Is.Not.Null, "셸로 넘어간 뒤에도 받는 일이 남아 있다");
            Assert.That(ModelDownloader.Current.Job.Finished, Is.False);

            transport.Hold = false;
            yield return WaitFor(() => ModelDownloader.Current.Job.Finished, "받기 끝");
            Assert.That(ModelDownloader.Current.Job.Succeeded, Is.True, ModelDownloader.Current.Job.Failure);
            Assert.That(new FileInfo(LoadingScreen.ModelPathOverride).Length, Is.EqualTo(FileTransport.Bytes),
                "다 받은 파일이 모델 자리에 놓인다");
        }

        [UnityTest]
        public IEnumerator PlayerWhoAcceptedBeforeIsNotAskedAgainAndNeverAskStaysQuiet()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Accepted);
            transport.Hold = true;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            yield return null;

            Assert.That(screen.ModelStep, Is.EqualTo(ModelDownloadStep.Resume));
            Assert.That(screen.Asking, Is.False, "받기로 한 플레이어에게는 다시 묻지 않는다");
            Assert.That(ModelDownloader.Current, Is.Not.Null, "묻지 않고 이어 받는다");
            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
        }

        [UnityTest]
        public IEnumerator AcceptingAfterSwitchingToMobileDataWaitsForWifi()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Undecided);
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            yield return null;
            Assert.That(screen.Asking, Is.True, "받을지 묻는 창이 뜬다");

            // 묻는 동안 Wi-Fi에서 모바일 데이터로 바뀌었고, Wi-Fi에서만 받기가 켜져 있다.
            _mobileData = true;
            _wifiOnly = true;
            screen.AcceptDownload();

            Assert.That(_savedChoice, Is.EqualTo(ModelDownloadChoice.Accepted), "받기로 한 선택은 남겨 Wi-Fi에서 이어 받는다");
            Assert.That(screen.ModelStep, Is.EqualTo(ModelDownloadStep.WaitForWifi));
            Assert.That(ModelDownloader.Current, Is.Null, "모바일 데이터로는 받기 시작하지 않는다");
            Assert.That(transport.Calls, Is.EqualTo(0));
            yield return TapToStart(screen);
            yield return WaitFor(() => !screen, "타이틀을 걷고 셸로 넘어가기");
        }

        [UnityTest]
        public IEnumerator FinishedDownloadIsReplacedWhenStartedAgain()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Accepted);
            string path = LoadingScreen.ModelPathOverride;
            ModelDownloader first = ModelDownloader.Begin(new ModelDownloadJob("http://test/model", path, FileTransport.Bytes, transport));
            yield return WaitFor(() => first.Job.Finished, "처음 받기 끝");
            Assume.That(first.Job.Succeeded, Is.True, first.Job.Failure);

            // 설정창에서 받은 파일을 지우고 다시 받는다.
            File.Delete(path);
            ModelDownloader second = ModelDownloader.Begin(new ModelDownloadJob("http://test/model", path, FileTransport.Bytes, transport));
            Assert.That(second, Is.Not.SameAs(first), "끝난 일을 돌려주지 않고 새로 받는다");
            yield return WaitFor(() => second.Job.Finished, "다시 받기 끝");
            Assert.That(transport.Calls, Is.EqualTo(2));
            Assert.That(File.Exists(path), Is.True);
        }

        /// <summary>네트워크 없이 파일에 조금 써 주는 대역. 붙잡아 두면 놓을 때까지 끝나지 않는다.</summary>
        private sealed class FileTransport : IModelDownloadTransport
        {
            /// <summary>이 대역이 쓰는 파일 크기. 테스트는 모델의 기대 크기를 이 값으로 바꿔 둔다.</summary>
            public const int Bytes = 16;

            public bool Hold;
            public int Calls;

            public IEnumerator Download(string url, string partPath, long resumeFrom, Action<long> received,
                Action<ModelTransferResult> done)
            {
                Calls++;
                while (Hold) yield return null;
                File.WriteAllBytes(partPath, new byte[Bytes]);
                received(Bytes);
                done(ModelTransferResult.Done());
            }
        }
    }
}
