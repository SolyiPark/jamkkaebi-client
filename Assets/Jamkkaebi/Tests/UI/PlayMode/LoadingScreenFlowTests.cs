using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Shell;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jamkkaebi.Tests.UI.PlayMode
{
    /// <summary>
    /// 로딩 씬을 실제로 띄워 셸로 넘어가는 흐름을 확인한다: 전시관 배경이 깔리는지, 가장 짧은 표시 시간을 지키는지,
    /// 넘어간 뒤 로딩 화면이 남지 않고 셸이 평소처럼 준비되는지.
    /// </summary>
    /// <remarks>
    /// 에디터에서 도는 테스트다. 기기의 실제 읽기 시간, 화면 비율, 첫 실행의 모습을 대신하지 않는다.
    /// 서버 주소가 없는 모의 모드에서만 돈다.
    /// </remarks>
    public sealed class LoadingScreenFlowTests
    {
        private const string LoadingScene = "Assets/Jamkkaebi/Scenes/Loading.unity";
        private const float Timeout = 30f;

        private string _memoryPath;
        private bool _resolutionChanged;
        private uint _previousWidth;
        private uint _previousHeight;

        private static IEnumerator WaitFor(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("시간 안에 일어나지 않았습니다: " + what);
                yield return null;
            }
        }

        /// <summary>지금 화면을 <c>Logs/Loading/shots/</c>에 그림으로 남긴다. 사람이 눈으로 볼 자료이며 통과 조건이 아니다.</summary>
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
#if UNITY_EDITOR
            // 배치 실행의 게임 화면은 가로로 넓다. 세로 화면으로 맞춰 실제 배치에 가깝게 본다. 끝나면 되돌린다.
            try
            {
                UnityEditor.PlayModeWindow.GetRenderingResolution(out _previousWidth, out _previousHeight);
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Loading portrait");
                _resolutionChanged = true;
            }
            catch (Exception error) { Debug.Log("세로 화면으로 바꾸지 못했습니다: " + error.Message); }
#endif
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
#if UNITY_EDITOR
            if (_resolutionChanged && _previousWidth > 0 && _previousHeight > 0)
            {
                try { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(_previousWidth, _previousHeight, "Loading previous"); }
                catch (Exception error) { Debug.Log("게임 화면 크기를 되돌리지 못했습니다: " + error.Message); }
            }
            _resolutionChanged = false;
#endif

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
        public IEnumerator LoadingScreenShowsTheExhibitionBackgroundThenHandsOverToTheShell()
        {
            float started = Time.realtimeSinceStartup;
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);

            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            Assert.That(screen, Is.Not.Null, "로딩 씬에 로딩 화면이 있어야 한다");
            Assert.That(screen.BackgroundLayerCount, Is.EqualTo(10), "전시관 배경 10장을 모두 깐다");
            Assert.That(screen.GetComponentInChildren<Canvas>(), Is.Not.Null);
            Text[] labels = screen.GetComponentsInChildren<Text>();
            Assert.That(Array.Exists(labels, label => label.text == "잠깨비"), Is.True, "제목이 보인다");
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null, "셸은 아직 켜지지 않았다");

            // 진행 막대는 넘어가기 전에는 다 차지 않는다.
            yield return null;
            Assert.That(screen.ShownProgress, Is.LessThan(1f));
            Image fill = Array.Find(screen.GetComponentsInChildren<Image>(), image => image.type == Image.Type.Filled);
            Assert.That(fill, Is.Not.Null);
            Assert.That(fill.sprite, Is.Not.Null, "그림이 없으면 채우기가 듣지 않아 막대가 처음부터 가득 차 보인다");
            Assert.That(fill.fillAmount, Is.EqualTo(screen.ShownProgress).Within(0.001f));
            // 가장 짧은 표시 시간의 가운데쯤에서 화면을 남긴다.
            yield return WaitFor(() => screen.ShownProgress >= 0.4f, "진행 막대가 차오름");
            yield return Shot("loading");

            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "셸로 넘어가기");
            float elapsed = Time.realtimeSinceStartup - started;

            Assert.That(elapsed, Is.GreaterThanOrEqualTo(LoadingScreen.MinimumSeconds - 0.05f),
                "셸을 빨리 읽어도 가장 짧은 표시 시간은 지킨다");
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(LoadingScreen.ShellScenePath));
            // 씬을 통째로 바꿔 읽었으므로 로딩 화면은 다음 프레임이면 사라져 있다.
            yield return null;
            Assert.That(Object.FindFirstObjectByType<LoadingScreen>(), Is.Null, "넘어간 뒤 로딩 화면이 남지 않는다");

            var host = Object.FindFirstObjectByType<TabHost>();
            yield return WaitFor(() => host.IsReady && !host.IsBusy, "셸 준비");
            Assert.That(SharedRecords.Current, Is.Not.Null, "셸이 평소처럼 공유 기록을 만든다");
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1),
                "로딩 씬의 AudioListener가 셸의 것과 겹쳐 남지 않는다");
            Assert.That(ModelDownloader.Current, Is.Null, "스위치가 꺼진 기본 상태에서는 아무것도 받지 않는다");
        }

        // ---------- 대사 모델을 받을지 묻기 ----------

        private ModelDownloadChoice _savedChoice;
        private string _modelFolder;

        /// <summary>조건을 채운 기기인 것처럼 꾸민다. 선택은 기기 대신 테스트가 들고, 받는 길은 네트워크 없이 파일만 쓴다.</summary>
        private FileTransport OfferOnEligibleDevice(ModelDownloadChoice choice, bool mobileData = false)
        {
            _savedChoice = choice;
            ModelDownloadOffer.ChoiceReader = () => _savedChoice;
            ModelDownloadOffer.ChoiceWriter = value => _savedChoice = value;
            LoadingScreen.SituationOverride = () => new ModelDownloadSituation
            {
                Verdict = Jamkkaebi.Scripts.Gameplay.Npc.Dialogue.NpcDeviceSlmVerdict.ModelMissing,
                Choice = _savedChoice,
                FreeBytes = null,
                Online = true,
                MobileData = mobileData
            };
            _modelFolder = Path.Combine(Application.temporaryCachePath, "model-test-" + Guid.NewGuid().ToString("N"));
            LoadingScreen.ModelPathOverride = Path.Combine(_modelFolder, "model.gguf");
            // 실제 모델(1.5GB)을 쓰지 않도록 기대 크기도 대역이 쓰는 크기로 맞춘다.
            LoadingScreen.ModelSizeOverride = FileTransport.Bytes;
            var transport = new FileTransport();
            LoadingScreen.TransportOverride = transport;
            return transport;
        }

        [UnityTest]
        public IEnumerator EligibleDeviceIsAskedAndLaterEntersTheGameWithoutDownloading()
        {
            FileTransport transport = OfferOnEligibleDevice(ModelDownloadChoice.Undecided, mobileData: true);
            yield return SceneManager.LoadSceneAsync(LoadingScene, LoadSceneMode.Single);
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            yield return null;

            Assert.That(screen.ModelStep, Is.EqualTo(ModelDownloadStep.Ask));
            Assert.That(screen.Asking, Is.True, "받을지 묻는 창이 뜬다");
            Text[] labels = screen.GetComponentsInChildren<Text>();
            Assert.That(Array.Exists(labels, label => label.text.Contains("1.5GB") && label.text.Contains("모바일 데이터")), Is.True,
                "용량과 모바일 데이터 사용을 알린다");
            Assert.That(screen.GetComponentsInChildren<Button>().Length, Is.EqualTo(3), "받기, 나중에, 다시 묻지 않기");
            Assert.That(Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(), Is.Not.Null, "물을 때는 입력을 받는다");
            yield return Shot("loading-ask");

            // 답하기 전에는 가장 짧은 표시 시간이 지나도 넘어가지 않는다.
            float until = Time.realtimeSinceStartup + LoadingScreen.MinimumSeconds + 0.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Object.FindFirstObjectByType<TabHost>(), Is.Null, "물음에 답하기 전에는 셸로 넘어가지 않는다");

            screen.PostponeDownload();

            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "셸로 넘어가기");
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
            Assume.That(screen.Asking, Is.True);

            screen.AcceptDownload();

            Assert.That(_savedChoice, Is.EqualTo(ModelDownloadChoice.Accepted), "받기로 한 것을 남겨, 끊겨도 다음에 묻지 않고 이어 받는다");
            Assert.That(screen.Asking, Is.False);
            Assert.That(ModelDownloader.Current, Is.Not.Null);
            yield return WaitFor(() => transport.Calls == 1, "받기 시작");

            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "셸로 넘어가기");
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
            yield return WaitFor(() => Object.FindFirstObjectByType<TabHost>() != null, "셸로 넘어가기");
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
