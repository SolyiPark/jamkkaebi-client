using System.Collections.Generic;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Common.Audio;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 탭 씬과 미니게임 씬의 뿌리에 그 화면의 배경음(<see cref="SceneMusic"/>)을 붙인다. 여러 번 실행해도 결과가 같다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>탭 씬은 탭 뿌리(<see cref="MirrorSceneRoot"/>)에 붙인다. 셸이 그 탭을 보일 때 튼다(TabHost.Show).</item>
/// <item>미니게임 씬은 어댑터가 있는 뿌리에 붙인다. 셸의 탭 밖이라 씬이 켜질 때 튼다. 판이 끝나면 MinigameLauncher가 작업대 곡으로 되돌린다.</item>
/// <item>모두 Stop On Disable을 끈다. 다음 화면이 곡을 바꾸고, 홈·친구처럼 같은 대표곡이면 끊지 않고 잇는다.</item>
/// <item>타이틀(Loading·Login)은 코드(LoadingScreen·LoginScreen)에서 대표곡을 부르므로 여기서 붙이지 않는다.</item>
/// </list>
/// </remarks>
public static class SceneMusicSetup
{
    /// <summary>씬마다 흐를 배경음. 홈·친구는 따로 곡이 없어 대표곡이 이어진다.</summary>
    public static readonly IReadOnlyList<(string Path, MusicTrack Track)> Scenes = new[]
    {
        ("Assets/Jamkkaebi/Scenes/Home.unity", MusicTrack.MainTheme),
        ("Assets/Jamkkaebi/Scenes/Workbench.unity", MusicTrack.Workbench),
        ("Assets/Jamkkaebi/Scenes/Collection.unity", MusicTrack.Collection),
        ("Assets/Jamkkaebi/Scenes/Friends.unity", MusicTrack.MainTheme),
        ("Assets/Jamkkaebi/Scenes/Minigame.unity", MusicTrack.Minigame)
    };

    [MenuItem("Jamkkaebi/Audio/Setup Scene Music")]
    public static void SetupMenu()
    {
        bool openScenesChanged = Setup();
        Debug.Log(openScenesChanged
            ? "[SceneMusicSetup] 씬마다 배경음을 붙였습니다. 열려 있던 씬은 고친 채로 두었으니 저장해주세요."
            : "[SceneMusicSetup] 씬마다 배경음을 붙였습니다.");
    }

    /// <summary>씬마다 배경음을 붙이거나 맞춘다. 배치 모드에서도 부른다.</summary>
    /// <returns>열려 있던 씬을 고쳐 사용자가 저장해야 하면 true.</returns>
    public static bool Setup()
    {
        bool openScenesChanged = false;
        foreach ((string path, MusicTrack track) in Scenes)
            openScenesChanged |= EditorSceneAccess.Edit(path, scene => Attach(scene, track));
        return openScenesChanged;
    }

    // 바꾼 것이 있으면 true. 이미 맞으면 씬을 다시 저장하지 않는다.
    private static bool Attach(Scene scene, MusicTrack track)
    {
        GameObject root = FindRoot(scene);
        if (!root)
        {
            Debug.LogError($"[SceneMusicSetup] {scene.path}에서 배경음을 붙일 뿌리(MirrorSceneRoot 또는 MinigameSessionAdapter)를 찾지 못했습니다.");
            return false;
        }

        bool added = false;
        var music = root.GetComponent<SceneMusic>();
        if (!music)
        {
            music = root.AddComponent<SceneMusic>();
            added = true;
        }

        var so = new SerializedObject(music);
        SerializedProperty trackProperty = so.FindProperty("_track");
        SerializedProperty stopProperty = so.FindProperty("_stopOnDisable");
        bool changed = added || trackProperty.intValue != (int)track || stopProperty.boolValue;
        trackProperty.intValue = (int)track;
        stopProperty.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    private static GameObject FindRoot(Scene scene)
    {
        foreach (GameObject top in scene.GetRootGameObjects())
        {
            var tab = top.GetComponentInChildren<MirrorSceneRoot>(true);
            if (tab) return tab.gameObject;
        }
        foreach (GameObject top in scene.GetRootGameObjects())
        {
            var adapter = top.GetComponentInChildren<MinigameSessionAdapter>(true);
            if (adapter) return adapter.transform.root.gameObject;
        }
        return null;
    }
}
