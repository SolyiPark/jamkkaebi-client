using System.Collections.Generic;
using System.IO;
using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 소리 폴더와 사운드 라이브러리 에셋(<see cref="SoundLibrary"/>)을 만들고 이름마다 줄을 맞추는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>라이선스가 있는 소리 파일은 비공개 저장소를 submodule로 붙인 <see cref="LicensedMusicFolder"/>·<see cref="LicensedEffectsFolder"/>에 넣는다.
/// 직접 만든(공개해도 되는) 소리는 <see cref="MusicFolder"/>·<see cref="EffectsFolder"/>에 넣는다.
/// 어느 쪽이든 넣을 때 가져오기 설정이 저절로 맞춰진다(<see cref="SoundImportRules"/>).</item>
/// <item>submodule을 받지 않은 클론(<see cref="LicensedRoot"/>가 비어 있음)에서는 그 아래 폴더를 만들지 않는다. 빈 폴더에 .meta를 만들면
/// 비공개 저장소의 파일이 공개 저장소 쪽에 생기기 때문이다.</item>
/// <item>여러 번 실행해도 넣어 둔 소리 파일은 그대로다. 코드에 이름을 덧붙인 뒤 다시 실행하면 줄만 늘어난다.</item>
/// </list>
/// </remarks>
public static class SoundLibrarySetup
{
    public const string AudioFolder = "Assets/Jamkkaebi/Audio";
    public const string MusicFolder = AudioFolder + "/Music";
    public const string EffectsFolder = AudioFolder + "/Effects";
    public const string AssetPath = AudioFolder + "/Resources/" + SoundLibrary.ResourcePath + ".asset";

    /// <summary>라이선스 자산 비공개 저장소를 붙이는 submodule 자리.</summary>
    public const string LicensedRoot = "Assets/_Licensed";
    public const string LicensedAudioFolder = LicensedRoot + "/Audio";
    public const string LicensedMusicFolder = LicensedAudioFolder + "/Music";
    public const string LicensedEffectsFolder = LicensedAudioFolder + "/Effects";

    /// <summary>배경음 가져오기 설정을 맞추는 폴더(아래 폴더 포함).</summary>
    public static readonly IReadOnlyList<string> MusicFolders = new[] { MusicFolder, LicensedMusicFolder };

    /// <summary>효과음 가져오기 설정을 맞추는 폴더(아래 폴더 포함).</summary>
    public static readonly IReadOnlyList<string> EffectsFolders = new[] { EffectsFolder, LicensedEffectsFolder };

    /// <summary>
    /// 비공개 저장소를 submodule로 받아 둔 클론인지. 받았으면 <see cref="LicensedRoot"/>에 git이 만든 .git 파일이 있다.
    /// </summary>
    public static bool HasLicensedAssets => File.Exists(LicensedRoot + "/.git") || Directory.Exists(LicensedRoot + "/.git");

    [MenuItem("Jamkkaebi/Audio/Setup Sound Library")]
    public static void SetupMenu()
    {
        SoundLibrary library = Setup();
        Selection.activeObject = library;
        EditorGUIUtility.PingObject(library);
        string licensed = HasLicensedAssets
            ? $"라이선스 소리는 {LicensedMusicFolder}, {LicensedEffectsFolder}에"
            : $"{LicensedRoot} submodule을 받지 않아 라이선스 소리 폴더는 만들지 않았습니다. 라이선스 소리는 submodule을 받은 뒤 그 아래에";
        Debug.Log($"[SoundLibrarySetup] {AssetPath}를 맞췄습니다. {licensed} 넣고 라이브러리의 이름 칸에 끌어다 놓으세요. " +
                  $"직접 만든 소리는 {MusicFolder}, {EffectsFolder}에 넣습니다.");
    }

    /// <summary>폴더와 라이브러리를 만들거나 찾아 이름마다 줄을 맞추고 저장한다. 배치 모드에서도 부른다.</summary>
    public static SoundLibrary Setup()
    {
        EnsureFolder(AudioFolder);
        EnsureFolder(MusicFolder);
        EnsureFolder(EffectsFolder);
        EnsureFolder(AudioFolder + "/Resources");
        if (HasLicensedAssets)
        {
            EnsureFolder(LicensedAudioFolder);
            EnsureFolder(LicensedMusicFolder);
            EnsureFolder(LicensedEffectsFolder);
        }

        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetPath);
        if (!library)
        {
            library = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(library, AssetPath);
        }
        if (library.EnsureEntries()) EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        return library;
    }

    /// <summary>에셋 경로가 폴더들 중 하나의 아래에 있는지.</summary>
    public static bool IsUnder(string assetPath, IReadOnlyList<string> folders)
    {
        foreach (string folder in folders)
            if (assetPath.StartsWith(folder + "/")) return true;
        return false;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
