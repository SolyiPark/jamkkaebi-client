using System;
using System.IO;
using UnityEngine;

namespace Jamkkaebi.Scripts.Gameplay.Npc.Dialogue
{
    /// <summary>기기 안의 대사 모델을 쓸지에 대한 판정.</summary>
    public enum NpcDeviceSlmVerdict
    {
        /// <summary>쓴다. 모델을 올린다.</summary>
        Ready = 0,

        /// <summary>끄는 스위치가 꺼져 있다. 기본값이다.</summary>
        SwitchedOff = 1,

        /// <summary>이 빌드에 LLMUnity 연결부가 없다(패키지가 없거나 버전이 맞지 않는다).</summary>
        NoRuntime = 2,

        /// <summary>기기 안의 모델을 쓰는 플랫폼이 아니다. Android 기기에서만 쓴다.</summary>
        UnsupportedPlatform = 3,

        /// <summary>기기의 메모리가 기준에 못 미친다.</summary>
        LowMemory = 4,

        /// <summary>모델 파일이 기기에 없거나 크기가 다르다(받다 만 파일, 다른 파일).</summary>
        ModelMissing = 5
    }

    /// <summary>판정에 쓰는 기기 상태. 테스트가 값을 정해 넣을 수 있게 판정과 읽기를 나눴다.</summary>
    public sealed class NpcDeviceSlmState
    {
        /// <summary>끄는 스위치. false면 다른 값과 상관없이 쓰지 않는다.</summary>
        public bool Enabled { get; set; }

        /// <summary>LLMUnity 연결부를 쓸 수 있는 빌드인지.</summary>
        public bool RuntimeAvailable { get; set; }

        /// <summary>Android 기기에서 돌고 있는지.</summary>
        public bool OnDevice { get; set; }

        /// <summary>기기의 메모리(MB). SystemInfo.systemMemorySize의 값이다.</summary>
        public int MemoryMb { get; set; }

        /// <summary>기기에 있는 모델 파일의 크기(바이트). 파일이 없으면 null.</summary>
        public long? ModelFileBytes { get; set; }
    }

    /// <summary>
    /// 기기 안에서 돌리는 대사 모델(SLM)의 설정과, 이 기기에서 쓸지의 판정.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>기본은 꺼짐이다. 셸의 스위치를 켠 빌드에서만 판정이 나머지 조건을 본다.</item>
    /// <item>
    /// <b>모델 파일이 기기에 이미 있을 때만 올린다.</b> 모델은 1.5GB이고 LLMUnity는 파일이 없으면 묻지 않고 내려받는다.
    /// 그 내려받기는 동의를 받는 화면(뒤의 변경)을 거쳐야 하므로, 여기서는 파일이 없으면 모델 쪽 코드에 아예 닿지 않는다.
    /// </item>
    /// <item>여유 저장 공간은 보지 않는다. 내려받을 때의 조건이라 내려받기를 만드는 변경에서 본다.</item>
    /// </list>
    /// </remarks>
    public static class NpcDeviceSlm
    {
        /// <summary>모델 파일 이름. LLMUnity의 모델 목록에 이 이름으로 등록하고, 기기에는 이 이름으로 놓인다.</summary>
        public const string ModelFileName = "kanana-1.5-2.1b-instruct-2505-q4_k_m.gguf";

        /// <summary>
        /// 모델을 받는 주소. 팀의 Hugging Face 저장소이고 커밋에 고정했다. 저장소에 파일을 다시 올려도 이미 나간 빌드가 받는 파일은 바뀌지 않는다.
        /// 이 변경에서는 빌드의 모델 목록에 적어 두기만 하고 받지는 않는다.
        /// </summary>
        public const string ModelUrl =
            "https://huggingface.co/jamkkaebi-team/kanana-1.5-2.1b-instruct-2505-Q4_K_M-GGUF/resolve/" +
            "20374e37dbee95b78d2015bc84f2f9a7b702f7ee/" + ModelFileName;

        /// <summary>모델 파일의 크기(바이트). 기기의 파일이 이 크기일 때만 다 받은 파일로 본다.</summary>
        public const long ModelSizeBytes = 1522796736L;

        /// <summary>
        /// 모델이 받는 최대 컨텍스트 길이(토큰). 모델 파일(GGUF)의 context_length 값이고, LLMUnity가 파일에서 읽어 모델 목록에 적는 값과 같다.
        /// LLMUnity는 모델을 올릴 때 컨텍스트 크기를 이 값 아래로 맞춘다. 0 이하로 적으면 컨텍스트 크기가 그 값이 되어 모델이 올라오지 않는다.
        /// 모델 파일 없이 등록하므로 여기에 적어 둔다. 모델을 바꾸면 함께 바꾼다.
        /// </summary>
        public const int ModelContextLength = 32768;

        /// <summary>
        /// 쓸 기기의 메모리 기준(MB). 기획의 기준은 "RAM 8GB 이상"인데, 기기가 알려 주는 값은 공시 용량보다 작다
        /// (8GB 기기가 7.2~7.7GB쯤으로 알린다). 8GB 기기를 받아들이도록 7000으로 둔다. 6GB 기기(5.5GB쯤)는 걸러진다.
        /// </summary>
        public const int MinMemoryMb = 7000;

        /// <summary>
        /// 모델의 답을 기다리는 한도. 미리 만든 대사가 있으면 바로 뜨고, 없으면 이만큼 기다린 뒤 기본 대사로 답한다.
        /// 기기에서 그 자리 생성은 10초쯤 걸리므로, 플레이어가 보는 모델 대사는 거의 미리 만든 것이다.
        /// </summary>
        public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

        /// <summary>미리 만든 대사와 최근 띄운 대사를 남기는 파일 이름. Application.persistentDataPath 아래에 둔다.</summary>
        public const string LinesFileName = "npc_lines.txt";

        /// <summary>정령 하나의 상황마다 미리 만들어 둘 대사 수. 쓴 만큼은 요청 관리자가 뒤에서 다시 만든다.</summary>
        public const int PrefetchPerSituation = 1;

        /// <summary>이 기기에서 기기 안의 모델을 쓸지 정한다. 위에서부터 처음 걸리는 이유를 돌려준다.</summary>
        /// <exception cref="ArgumentNullException">state가 null인 경우.</exception>
        public static NpcDeviceSlmVerdict Decide(NpcDeviceSlmState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (!state.Enabled) return NpcDeviceSlmVerdict.SwitchedOff;
            if (!state.RuntimeAvailable) return NpcDeviceSlmVerdict.NoRuntime;
            if (!state.OnDevice) return NpcDeviceSlmVerdict.UnsupportedPlatform;
            if (state.MemoryMb < MinMemoryMb) return NpcDeviceSlmVerdict.LowMemory;
            if (state.ModelFileBytes != ModelSizeBytes) return NpcDeviceSlmVerdict.ModelMissing;
            return NpcDeviceSlmVerdict.Ready;
        }

        /// <summary>지금 기기의 상태를 읽는다. Unity 메인 스레드에서 부른다.</summary>
        /// <param name="enabled">끄는 스위치의 값.</param>
        public static NpcDeviceSlmState Read(bool enabled)
        {
            var state = new NpcDeviceSlmState
            {
                Enabled = enabled,
                RuntimeAvailable = NpcDialogueModel.LlmUnityAvailable,
                OnDevice = Application.platform == RuntimePlatform.Android,
                MemoryMb = SystemInfo.systemMemorySize
            };
            // 꺼져 있으면 파일을 찾아보지도 않는다.
            if (enabled && state.OnDevice) state.ModelFileBytes = FileBytes(ModelFilePath());
            return state;
        }

        /// <summary>기기에서 모델 파일이 놓이는 자리. LLMUnity가 Android에서 모델을 찾는 자리와 같다.</summary>
        public static string ModelFilePath() => Path.Combine(Application.persistentDataPath, ModelFileName);

        /// <summary>
        /// 빌드의 LLMUnity 모델 목록에 넣을 항목(JSON). 모델 파일 없이도 등록할 수 있게 글로 만든다
        /// (LLMUnity의 등록 함수는 PC에 있는 모델 파일을 읽어야 한다).
        /// </summary>
        public static string ModelEntryJson() =>
            "{\"label\":\"" + ModelFileName + "\",\"filename\":\"" + ModelFileName + "\",\"path\":\"" + ModelFileName + "\"," +
            "\"lora\":false,\"url\":\"" + ModelUrl + "\",\"embeddingOnly\":false,\"embeddingLength\":0," +
            "\"includeInBuild\":true,\"contextLength\":" + ModelContextLength + "}";

        private static long? FileBytes(string path)
        {
            try
            {
                var file = new FileInfo(path);
                return file.Exists ? file.Length : (long?)null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>셸이 대사 서비스에 넘기는 기기 안의 모델 설정.</summary>
    public sealed class NpcDeviceSetup
    {
        /// <summary>LLMUnity의 모델 오브젝트를 붙일 GameObject. 셸처럼 앱이 켜져 있는 동안 남는 것이어야 한다.</summary>
        public GameObject Host { get; }

        /// <summary>끄는 스위치.</summary>
        public bool Enabled { get; }

        /// <summary>미리 만든 대사 파일의 경로. null이면 남기지 않는다.</summary>
        public string LinesFilePath { get; }

        /// <exception cref="ArgumentNullException">host가 null인 경우.</exception>
        public NpcDeviceSetup(GameObject host, bool enabled, string linesFilePath)
        {
            Host = host ? host : throw new ArgumentNullException(nameof(host));
            Enabled = enabled;
            LinesFilePath = linesFilePath;
        }
    }
}
