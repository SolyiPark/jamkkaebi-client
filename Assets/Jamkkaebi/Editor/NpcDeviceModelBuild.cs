using Jamkkaebi.Scripts.Gameplay.Npc.Dialogue;
using LLMUnity;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Android 빌드 직전에 기기 안의 대사 모델을 LLMUnity의 모델 목록에 등록한다.
/// 등록해 두어야 기기에서 LLMUnity가 그 이름의 모델 파일을 찾는다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>
/// LLMUnity의 모델 목록은 저장소의 자산이 아니라 에디터를 쓰는 PC의 설정(PlayerPrefs)에 있고, 빌드할 때만
/// <c>StreamingAssets/LLMManager.json</c>으로 쓰였다가 지워진다. 그래서 빌드하는 PC마다 손으로 등록하지 않아도 되게 여기서 맞춘다.
/// 이 PC의 LLMUnity 모델 목록에 항목 하나가 남는다.
/// </item>
/// <item>
/// 모델 파일(1.5GB)은 APK에 넣지 않는다. 주소만 적어 두고 "시작할 때 내려받기"를 켠다. LLMUnity는 이 설정이 꺼져 있으면
/// 주소가 있어도 모델 파일을 빌드에 복사해 넣으려 한다.
/// </item>
/// <item>
/// "시작할 때 내려받기"가 켜져 있어도 게임은 모델을 받지 않는다. 게임 코드는 모델 파일이 기기에 이미 있을 때만
/// LLMUnity의 모델 쪽에 닿는다(<see cref="NpcDeviceSlm.Decide"/>). 내려받기는 동의를 받는 화면을 만드는 변경에서 따로 부른다.
/// </item>
/// <item>모델 파일이 이 PC에 없어도 등록된다. LLMUnity의 등록 함수는 파일을 읽어야 해서, 항목을 글(JSON)에서 만든다.</item>
/// </list>
/// </remarks>
public sealed class NpcDeviceModelBuild : IPreprocessBuildWithReport
{
    // LLMUnity의 빌드 전처리(순서 0)가 모델 목록을 파일로 쓰기 전에 돌아야 한다.
    public int callbackOrder => -100;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;
        Register();
    }

    /// <summary>모델 목록에 기기 안의 대사 모델이 주소와 함께 들어 있게 한다. 이미 있으면 주소와 빌드 포함 여부만 맞춘다.</summary>
    [MenuItem("Jamkkaebi/NPC/Register Device Model")]
    public static void Register()
    {
        ModelEntry entry = LLMManager.Get(NpcDeviceSlm.ModelFileName);
        if (entry == null)
        {
            LLMManager.AddEntry(JsonUtility.FromJson<ModelEntry>(NpcDeviceSlm.ModelEntryJson()));
        }
        else
        {
            if (entry.url != NpcDeviceSlm.ModelUrl) LLMManager.SetURL(entry, NpcDeviceSlm.ModelUrl);
            if (!entry.includeInBuild) LLMManager.SetIncludeInBuild(entry, true);
        }
        entry = LLMManager.Get(NpcDeviceSlm.ModelFileName);
        if (entry == null) throw new BuildFailedException($"LLMUnity 모델 목록에 {NpcDeviceSlm.ModelFileName}을(를) 등록하지 못했습니다.");
        else if (entry.contextLength <= 0)
        {
            // 예전 판의 이 훅이 길이 없이 등록한 항목이다. 길이가 0 이하이면 기기에서 모델이 올라오지 않는다.
            entry.contextLength = NpcDeviceSlm.ModelContextLength;
            LLMManager.Save();
        }

        // 이 PC의 모델 목록에 다른 모델이 있으면 빌드에서 뺀다. "시작할 때 내려받기"는 목록 전체에 걸리는 설정이라,
        // 그대로 두면 기기에서 대사 모델을 올리는 순간 LLMUnity가 그 모델들도 묻지 않고 내려받는다.
        // 게임이 쓰는 모델은 이것 하나다. 목록에서 지우지는 않고 "빌드에 포함"만 끈다.
        foreach (ModelEntry other in LLMManager.modelEntries.ToArray())
        {
            if (other.filename == NpcDeviceSlm.ModelFileName || !other.includeInBuild) continue;
            LLMManager.SetIncludeInBuild(other, false);
            Debug.LogWarning($"[NpcDeviceModelBuild] LLMUnity 모델 목록의 {other.filename}을(를) 빌드에서 뺐습니다. 게임이 쓰지 않는 모델입니다.");
        }

        if (!LLMManager.downloadOnStart) LLMManager.SetDownloadOnStart(true);
        Debug.Log($"[NpcDeviceModelBuild] LLMUnity 모델 목록에 {NpcDeviceSlm.ModelFileName}을(를) 등록했습니다. 모델 파일은 빌드에 넣지 않습니다.");
    }
}
