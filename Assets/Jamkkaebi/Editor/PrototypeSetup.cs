using System;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEditor;
using UnityEngine;

public static class PrototypeSetup
{
    public const string Shell = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";

    /// <summary>빌드의 첫 씬. 로딩 화면을 보인 뒤 셸을 읽는다. 씬은 LoadingSetup.Apply가 만든다.</summary>
    public const string Loading = "Assets/Jamkkaebi/Scenes/Loading.unity";

    /// <summary>로그인 씬. 로딩 씬이 서버 주소는 있는데 토큰이 없을 때 읽는다. 씬은 LoadingSetup.ApplyLogin이 만든다.</summary>
    public const string Login = "Assets/Jamkkaebi/Scenes/Login.unity";
    public const string CatalogPath = "Assets/Jamkkaebi/Configuration/MainTabs.asset";

    [MenuItem("Prototype/Sync Build Scenes From Catalog")]
    public static void SyncBuildScenes()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TabCatalog>(CatalogPath);
        if (!catalog) throw new InvalidOperationException("MainTabs catalog is missing.");
        var existingStates = EditorBuildSettings.scenes
            .GroupBy(scene => scene.path)
            .ToDictionary(group => group.Key, group => group.First().enabled);
        // 로딩 씬이 있으면 맨 앞에 둔다. 빌드는 목록의 첫 씬에서 시작한다. 아직 만들지 않은 체크아웃에서는 셸이 첫 씬이다.
        var first = new[] { Loading, Login }.Where(File.Exists).Concat(new[] { Shell });
        var paths = first.Concat(catalog.tabs.Select(t => t.scenePath))
            .Concat(new[] { "Assets/Jamkkaebi/Scenes/Minigame.unity" })
            .Concat(EditorBuildSettings.scenes.Where(s => File.Exists(s.path)).Select(s => s.path))
            .Distinct().ToArray();
        foreach (string path in paths)
            if (!File.Exists(path)) throw new InvalidOperationException("Missing build scene: " + path);
        EditorBuildSettings.scenes = paths.Select(path => new EditorBuildSettingsScene(path,
            !existingStates.TryGetValue(path, out bool enabled) || enabled)).ToArray();
    }
}
