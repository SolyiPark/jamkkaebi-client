using Jamkkaebi.Scripts.UI.Common.Audio;
using UnityEditor;

/// <summary>사운드 라이브러리를 열 때 코드의 이름마다 줄이 있게 맞추고, 쓰는 법을 위에 보인다.</summary>
[CustomEditor(typeof(SoundLibrary))]
public sealed class SoundLibraryEditor : Editor
{
    private void OnEnable()
    {
        var library = (SoundLibrary)target;
        if (library && library.EnsureEntries()) EditorUtility.SetDirty(library);
    }

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "이름마다 소리 파일을 끌어다 놓으면 그 이름을 부르는 곳에서 소리가 납니다. 비워 둔 이름은 소리가 나지 않습니다.\n" +
            "새 이름은 코드의 SoundEffect·MusicTrack에 덧붙이면 여기에 저절로 생깁니다. 자세한 것은 Docs/sound-system.md.",
            MessageType.Info);
        DrawDefaultInspector();
    }
}
