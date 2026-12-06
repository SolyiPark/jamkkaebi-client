using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 소리 폴더와 사운드 라이브러리 에셋(<see cref="SoundLibrary"/>)을 만들고 이름마다 줄을 맞추는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>소리 파일은 <see cref="MusicFolder"/>·<see cref="EffectsFolder"/>에 넣는다. 넣을 때 가져오기 설정이 저절로 맞춰진다(<see cref="SoundImportRules"/>).</item>
/// <item>여러 번 실행해도 넣어 둔 소리 파일은 그대로다. 코드에 이름을 덧붙인 뒤 다시 실행하면 줄만 늘어난다.</item>
/// </list>
/// </remarks>
public static class SoundLibrarySetup
{
    public const string AudioFolder = "Assets/Jamkkaebi/Audio";
    public const string MusicFolder = AudioFolder + "/Music";
    public const string EffectsFolder = AudioFolder + "/Effects";
    public const string AssetPath = AudioFolder + "/Resources/" + SoundLibrary.ResourcePath + ".asset";

    [MenuItem("Jamkkaebi/Audio/Setup Sound Library")]
    public static void SetupMenu()
    {
        SoundLibrary library = Setup();
        Selection.activeObject = library;
        EditorGUIUtility.PingObject(library);
        Debug.Log($"[SoundLibrarySetup] {AssetPath}를 맞췄습니다. 소리 파일은 {MusicFolder}, {EffectsFolder}에 넣고 라이브러리의 이름 칸에 끌어다 놓으세요.");
    }

    /// <summary>폴더와 라이브러리를 만들거나 찾아 이름마다 줄을 맞추고 저장한다. 배치 모드에서도 부른다.</summary>
    public static SoundLibrary Setup()
    {
        EnsureFolder(AudioFolder);
        EnsureFolder(MusicFolder);
        EnsureFolder(EffectsFolder);
        EnsureFolder(AudioFolder + "/Resources");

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

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
