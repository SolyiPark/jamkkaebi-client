using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Jamkkaebi.Scripts.UI.Shell
{
    /// <summary>파일 하나를 받아 오는 일의 결과.</summary>
    public sealed class ModelTransferResult
    {
        public bool Success { get; }

        /// <summary>실패한 이유. 콘솔에 남길 글이며 플레이어에게 보이지 않는다.</summary>
        public string Error { get; }

        /// <summary>받던 파일을 더 쓸 수 없는지. true면 지우고 다음에 처음부터 받는다.</summary>
        public bool PartUnusable { get; }

        private ModelTransferResult(bool success, string error, bool partUnusable)
        {
            Success = success;
            Error = error;
            PartUnusable = partUnusable;
        }

        public static ModelTransferResult Done() => new ModelTransferResult(true, null, false);

        public static ModelTransferResult Failed(string error, bool partUnusable = false) =>
            new ModelTransferResult(false, error, partUnusable);
    }

    /// <summary>주소의 파일을 기기의 파일로 받아 오는 길. 테스트는 네트워크 없이 대역을 넣는다.</summary>
    public interface IModelDownloadTransport
    {
        /// <summary>주소의 내용을 partPath에 쓴다.</summary>
        /// <param name="resumeFrom">이미 받은 바이트 수. 0보다 크면 그 뒤부터 청해 partPath의 끝에 이어 쓴다.</param>
        /// <param name="received">지금까지 받은 전체 바이트 수(앞서 받은 것 포함)를 받는다.</param>
        /// <param name="done">끝나면 한 번 불린다.</param>
        IEnumerator Download(string url, string partPath, long resumeFrom, Action<long> received, Action<ModelTransferResult> done);
    }

    /// <summary>
    /// 대사 모델 파일 하나를 받아 제자리에 놓는 일. 받는 동안에는 옆의 ".part" 파일에 쓰고, 크기가 맞으면 제 이름으로 옮긴다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>끊기면 받던 파일을 남겨 두고, 다음에 그 뒤부터 이어 받는다.</item>
    /// <item>다 받은 파일의 크기가 기대와 다르면 지우고 실패로 끝낸다. 크기만 보고 내용(해시)은 보지 않는다.</item>
    /// <item>받던 파일은 모델과 같은 폴더에 둔다. 같은 저장소라 옮길 때 공간이 두 배로 들지 않고, 시스템이 비우는 임시 폴더가 아니다.</item>
    /// </list>
    /// </remarks>
    public sealed class ModelDownloadJob
    {
        /// <summary>받는 동안 쓰는 파일의 꼬리표.</summary>
        public const string PartSuffix = ".part";

        private readonly string _url;
        private readonly string _targetPath;
        private readonly long _expectedBytes;
        private readonly IModelDownloadTransport _transport;

        /// <summary>받은 정도(0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>끝났는지(성공이든 실패든).</summary>
        public bool Finished { get; private set; }

        /// <summary>모델 파일이 제자리에 놓였는지.</summary>
        public bool Succeeded { get; private set; }

        /// <summary>실패한 이유. 성공했거나 아직 안 끝났으면 null.</summary>
        public string Failure { get; private set; }

        /// <exception cref="ArgumentException">url이나 targetPath가 비었거나 expectedBytes가 0 이하인 경우.</exception>
        /// <exception cref="ArgumentNullException">transport가 null인 경우.</exception>
        public ModelDownloadJob(string url, string targetPath, long expectedBytes, IModelDownloadTransport transport)
        {
            if (string.IsNullOrEmpty(url)) throw new ArgumentException("주소가 비어 있습니다.", nameof(url));
            if (string.IsNullOrEmpty(targetPath)) throw new ArgumentException("놓을 자리가 비어 있습니다.", nameof(targetPath));
            if (expectedBytes <= 0) throw new ArgumentException("기대 크기는 0보다 커야 합니다.", nameof(expectedBytes));
            _url = url;
            _targetPath = targetPath;
            _expectedBytes = expectedBytes;
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        /// <summary>받던 파일의 경로.</summary>
        public static string PartPathOf(string targetPath) => targetPath + PartSuffix;

        /// <summary>받던 파일의 크기(바이트). 없거나 읽지 못하면 0.</summary>
        public static long PartBytesOf(string targetPath) => SizeOf(PartPathOf(targetPath));

        /// <summary>받아서 제자리에 놓는다. 끝나면 <see cref="Finished"/>가 true다. 예외를 던지지 않는다.</summary>
        public IEnumerator Run()
        {
            string partPath = PartPathOf(_targetPath);
            long already;
            try
            {
                string folder = Path.GetDirectoryName(_targetPath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                already = SizeOf(partPath);
                // 기대보다 큰 파일은 이어 받을 수 없다. 처음부터 다시 받는다.
                if (already > _expectedBytes)
                {
                    File.Delete(partPath);
                    already = 0;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Fail("받을 자리를 준비하지 못했습니다. " + error.Message);
                yield break;
            }

            ModelTransferResult result = null;
            if (already < _expectedBytes)
            {
                Report(already);
                yield return _transport.Download(_url, partPath, already, Report, value => result = value);
                if (result == null) result = ModelTransferResult.Failed("받는 일이 결과 없이 끝났습니다.");
                if (!result.Success)
                {
                    if (result.PartUnusable) TryDelete(partPath);
                    Fail(result.Error ?? "받지 못했습니다.");
                    yield break;
                }
            }

            try
            {
                long size = SizeOf(partPath);
                if (size != _expectedBytes)
                {
                    // 다 받았다는데 크기가 다르다. 이어 받아도 고칠 수 없으므로 지운다.
                    File.Delete(partPath);
                    Fail($"받은 파일의 크기가 다릅니다. 기대 {_expectedBytes}바이트, 받은 것 {size}바이트.");
                    yield break;
                }
                if (File.Exists(_targetPath)) File.Delete(_targetPath);
                File.Move(partPath, _targetPath);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Fail("받은 파일을 제자리에 놓지 못했습니다. " + error.Message);
                yield break;
            }

            Progress = 1f;
            Succeeded = true;
            Finished = true;
        }

        private void Report(long receivedBytes) =>
            Progress = Mathf.Clamp01((float)((double)receivedBytes / _expectedBytes));

        private void Fail(string reason)
        {
            Failure = reason;
            Succeeded = false;
            Finished = true;
        }

        private static long SizeOf(string path)
        {
            try
            {
                var file = new FileInfo(path);
                return file.Exists ? file.Length : 0;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                return 0;
            }
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
        }
    }

    /// <summary>UnityWebRequest로 받는 실제 길. 받은 내용을 메모리에 쌓지 않고 파일에 바로 쓴다.</summary>
    public sealed class UnityWebRequestModelTransport : IModelDownloadTransport
    {
        /// <summary>이만큼(초) 한 바이트도 더 오지 않으면 끊긴 것으로 보고 그만둔다. 받던 파일은 남아 다음에 이어 받는다.</summary>
        public const float StallSeconds = 30f;

        /// <summary>
        /// 받는 동안 매 프레임 묻는 그만둘 이유. null이 아니면 그 이유로 그만두고 받던 파일은 남겨 다음에 이어 받는다.
        /// 없으면 묻지 않는다.
        /// </summary>
        public Func<string> StopReason { get; set; }

        /// <summary>
        /// 설정을 지키는 전송. 받는 동안 AI 대화를 끄거나, Wi-Fi에서만 받기인데 모바일 데이터로 닿아 있으면 받던 것을 멈춘다.
        /// </summary>
        public static UnityWebRequestModelTransport FollowingSettings() => new UnityWebRequestModelTransport
        {
            StopReason = () =>
            {
                var settings = Jamkkaebi.Scripts.UI.Common.GameSettings.Current;
                return ModelDownloadOffer.SettingsStop(settings.AiDialogue, settings.ModelWifiOnly, Application.internetReachability);
            }
        };

        public IEnumerator Download(string url, string partPath, long resumeFrom, Action<long> received,
            Action<ModelTransferResult> done)
        {
            bool resume = resumeFrom > 0;
            ModelTransferResult result;
            // 응답이 모델의 내용이 아니면(오류 본문 등) 요청을 닫은 뒤 받던 파일을 요청 전의 길이로 되돌린다.
            bool restorePart = false;
            using (var request = UnityWebRequest.Get(url))
            {
                // 끊겨도 받던 파일을 지우지 않는다. 다음에 이어 받는다.
                request.downloadHandler = new DownloadHandlerFile(partPath, resume) { removeFileOnAbort = false };
                if (resume) request.SetRequestHeader("Range", "bytes=" + resumeFrom + "-");
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();

                ulong lastBytes = 0;
                float lastProgressAt = Time.realtimeSinceStartup;
                float lastLoopAt = lastProgressAt;
                string stalled = null;
                ModelResponseKind kind = ModelResponseKind.Unknown;
                while (!operation.isDone)
                {
                    // 상태 줄이 오면 바로 가린다. 모델의 내용이 아닌 응답은 더 받지 않는다.
                    // 파일에 쓰는 처리기는 오류 응답의 본문도 그대로 파일에 쓰기 때문이다.
                    kind = Classify(resume, request.responseCode);
                    if (kind != ModelResponseKind.Unknown && kind != ModelResponseKind.Content)
                    {
                        request.Abort();
                        break;
                    }
                    // 설정이나 연결이 바뀌어 더 받으면 안 되면(Wi-Fi에서만 받기인데 모바일 데이터) 멈춘다. 받던 파일은 남는다.
                    string stop = StopReason?.Invoke();
                    if (stop != null)
                    {
                        stalled = stop;
                        request.Abort();
                        break;
                    }
                    // 앱이 뒤로 내려가 있던 시간은 "받은 것이 없는 시간"으로 세지 않는다.
                    float clock = Time.realtimeSinceStartup;
                    lastProgressAt = AfterPause(lastProgressAt, lastLoopAt, clock);
                    lastLoopAt = clock;
                    ulong now = request.downloadedBytes;
                    if (now != lastBytes)
                    {
                        lastBytes = now;
                        lastProgressAt = clock;
                        // 상태 줄을 아직 모르는 동안에는 알리지 않는다. 오류 본문의 크기가 진행률로 보이지 않게 한다.
                        if (kind == ModelResponseKind.Content) received?.Invoke(resumeFrom + (long)now);
                    }
                    else if (clock - lastProgressAt > StallSeconds)
                    {
                        stalled = $"{StallSeconds:0}초 동안 받은 것이 없어 그만두었습니다.";
                        request.Abort();
                        break;
                    }
                    yield return null;
                }
                // 짧은 응답은 위의 반복을 한 번도 돌지 않고 끝난다. 끝난 뒤의 상태로 다시 가린다.
                if (kind == ModelResponseKind.Unknown) kind = Classify(resume, request.responseCode);

                switch (kind)
                {
                    case ModelResponseKind.Content:
                        if (stalled != null) result = ModelTransferResult.Failed(stalled);
                        else if (request.result != UnityWebRequest.Result.Success)
                            result = ModelTransferResult.Failed($"HTTP {request.responseCode} {request.error}");
                        else
                        {
                            received?.Invoke(resumeFrom + (long)request.downloadedBytes);
                            result = ModelTransferResult.Done();
                        }
                        break;
                    case ModelResponseKind.AlreadyComplete:
                        // 받던 파일이 이미 끝까지 차 있다. 크기 검사는 부른 쪽이 한다. 이 응답의 본문은 파일에서 걷어 낸다.
                        restorePart = true;
                        result = ModelTransferResult.Done();
                        break;
                    case ModelResponseKind.WholeInsteadOfRange:
                        // 받던 파일 뒤에 전체가 덧붙으면 파일이 깨진다. 지우고 다음에 처음부터 받는다.
                        result = ModelTransferResult.Failed("서버가 이어 받기를 받아 주지 않았습니다.", true);
                        break;
                    case ModelResponseKind.Error:
                        restorePart = true;
                        result = ModelTransferResult.Failed($"HTTP {request.responseCode} {request.error}");
                        break;
                    default:
                        // 상태 줄도 받지 못했다(연결 실패, 멈춤). 파일에 쓴 것이 없으므로 받던 것은 그대로다.
                        result = ModelTransferResult.Failed(stalled ?? $"연결하지 못했습니다. {request.error}");
                        break;
                }
            }

            // 요청을 닫아 파일을 놓은 뒤에 되돌린다.
            if (restorePart && !RestorePart(partPath, resumeFrom) && !result.Success)
                result = ModelTransferResult.Failed(result.Error, true);
            done(result);
        }

        /// <summary>
        /// 앱이 멈춰 있던 동안을 끊김으로 세지 않도록, 마지막으로 받은 시각을 고쳐 준다. 이 반복은 화면이 도는 동안에만 돈다.
        /// 앞 반복과 이번 반복 사이가 <see cref="PauseGapSeconds"/>보다 길면 앱이 뒤로 내려가 있었던 것으로 보고, 돌아온 지금부터 다시 센다.
        /// 그 사이 연결이 실제로 끊겼으면 요청이 오류로 끝나거나, 돌아온 뒤 30초를 더 기다려 끊김으로 본다.
        /// </summary>
        public static float AfterPause(float lastProgressAt, float lastLoopAt, float now) =>
            now - lastLoopAt > PauseGapSeconds ? now : lastProgressAt;

        /// <summary>반복 사이가 이보다 길면 앱이 멈춰 있었던 것으로 본다(초).</summary>
        public const float PauseGapSeconds = 5f;

        /// <summary>응답의 상태 줄로, 지금 오는 본문이 모델의 내용인지 가린다.</summary>
        /// <param name="resume">이어 받기를 청했는지.</param>
        /// <param name="responseCode">HTTP 상태. 아직 받지 못했으면 0.</param>
        public static ModelResponseKind Classify(bool resume, long responseCode)
        {
            if (responseCode <= 0) return ModelResponseKind.Unknown;
            if (resume)
            {
                if (responseCode == 206) return ModelResponseKind.Content;
                if (responseCode == 200) return ModelResponseKind.WholeInsteadOfRange;
                if (responseCode == 416) return ModelResponseKind.AlreadyComplete;
                return ModelResponseKind.Error;
            }
            return responseCode == 200 ? ModelResponseKind.Content : ModelResponseKind.Error;
        }

        /// <summary>
        /// 받던 파일을 요청 전의 길이로 되돌린다. 오류 응답의 본문이 파일 끝에 붙은 채로 남으면, 다음에 그 길이부터 이어 받아
        /// 크기는 맞지만 내용이 깨진 모델이 놓인다.
        /// </summary>
        /// <returns>되돌렸으면 true. 되돌리지 못했으면 false이고, 부른 쪽은 그 파일을 쓰지 못하는 것으로 다룬다.</returns>
        public static bool RestorePart(string partPath, long lengthBefore)
        {
            try
            {
                if (lengthBefore <= 0)
                {
                    File.Delete(partPath);
                    return true;
                }
                using (var stream = new FileStream(partPath, FileMode.Open, FileAccess.Write))
                {
                    if (stream.Length < lengthBefore) return false;
                    stream.SetLength(lengthBefore);
                }
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    /// <summary>모델을 청한 요청에 온 응답의 갈래.</summary>
    public enum ModelResponseKind
    {
        /// <summary>상태 줄을 아직 받지 못했다.</summary>
        Unknown = 0,

        /// <summary>모델의 내용이 온다(처음부터 받을 때 200, 이어 받을 때 206).</summary>
        Content = 1,

        /// <summary>이어 받기를 청했는데 전체가 온다(200). 받던 파일은 쓸 수 없다.</summary>
        WholeInsteadOfRange = 2,

        /// <summary>이어 받을 것이 없다(416). 받던 파일이 이미 끝까지 차 있다.</summary>
        AlreadyComplete = 3,

        /// <summary>오류 응답이다. 본문은 모델의 내용이 아니다.</summary>
        Error = 4
    }

    /// <summary>
    /// 대사 모델을 뒤에서 받는 오브젝트. 로딩 화면이 만들고, 셸로 넘어간 뒤에도 남아 끝까지 받는다.
    /// 받은 모델은 다음에 앱을 켤 때부터 쓴다.
    /// </summary>
    public sealed class ModelDownloader : MonoBehaviour
    {
        /// <summary>지금 받고 있거나 이번 실행에서 받기를 마친 것. 없으면 null.</summary>
        public static ModelDownloader Current { get; private set; }

        /// <summary>받는 일. 진행률과 결과를 여기서 본다.</summary>
        public ModelDownloadJob Job { get; private set; }

        /// <summary>받기를 시작한다. 이미 받고 있으면 그것을 돌려준다. 앞서 끝난 것(실패했거나, 받은 뒤 설정창에서 지운 것)이 남아 있으면 치우고 새로 받는다.</summary>
        /// <exception cref="ArgumentNullException">인자가 null인 경우.</exception>
        public static ModelDownloader Begin(ModelDownloadJob job)
        {
            if (job == null) throw new ArgumentNullException(nameof(job));
            if (Current && !Current.Job.Finished) return Current;
            if (Current)
            {
                // 설정창에서 다시 받을 때다. 끝난 것은 성공 여부와 상관없이 지금 치운다(파괴는 프레임 끝이라 Current를 먼저 비운다).
                ModelDownloader finished = Current;
                Current = null;
                Destroy(finished.gameObject);
            }
            var holder = new GameObject("Model Downloader");
            DontDestroyOnLoad(holder);
            var downloader = holder.AddComponent<ModelDownloader>();
            downloader.Job = job;
            Current = downloader;
            downloader.StartCoroutine(downloader.Run());
            return downloader;
        }

        private IEnumerator Run()
        {
            yield return Job.Run();
            if (Job.Succeeded) Debug.Log("NPC 대사 모델을 받았습니다. 다음에 앱을 켤 때부터 씁니다.");
            // 주소나 경로는 비밀이 아니다. 이유만 남긴다.
            else Debug.LogWarning("NPC 대사 모델을 받지 못했습니다. 다음에 앱을 켤 때 이어 받습니다. " + Job.Failure);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
