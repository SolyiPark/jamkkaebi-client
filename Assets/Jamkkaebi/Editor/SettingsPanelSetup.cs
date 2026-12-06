using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 설정창의 그림 묶음(<see cref="SettingsPanelArt"/>)을 만들어 채우고, 셸 씬의 <see cref="TabHost"/>에 잇는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>판은 작업대 도깨비 상세의 정보 패널(Art/Workbench/WorkbenchDetailPanel)이다. 세로로 늘일 수 있게 9-slice 테두리를 먼저 맞춘다(<see cref="UiArtTextureImporter"/>).</item>
/// <item>버튼·닫기·글꼴은 공용 팝업 그림 묶음(Configuration/CommonPopupArt)을 그대로 가리킨다. 없으면 그 메뉴로 만든다.</item>
/// <item>계정 창의 프로필 그림 재료로 작업대 그림 묶음(도깨비 portrait)과 로딩 화면의 기본 도깨비 실루엣을 함께 가리킨다.</item>
/// <item>크레딧 글이 비어 있을 때만 임시 글(<see cref="SettingsPanel.PlaceholderCredits"/>)을 넣는다. 인스펙터에서 고친 글은 지킨다.</item>
/// <item>셸 씬이 열려 있으면 고치고 저장하지 않은 채 둔다. 닫혀 있으면 열어 고친 뒤 저장한다. 여러 번 실행해도 결과가 같다.</item>
/// </list>
/// </remarks>
public static class SettingsPanelSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/SettingsPanelArt.asset";
    private const string PanelPath = "Assets/Jamkkaebi/Art/Workbench/WorkbenchDetailPanel.png";
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
    private const string PortraitsPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";

    [MenuItem("Jamkkaebi/UI/Setup Settings Panel")]
    public static void SetupMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Settings Panel", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        bool needsSave = Setup();
        Debug.Log(needsSave
            ? "[SettingsPanelSetup] 설정창 그림을 채우고 셸에 이었습니다. 열려 있는 셸 씬을 저장해주세요."
            : "[SettingsPanelSetup] 설정창 그림을 채우고 셸에 이은 뒤 셸 씬을 저장했습니다.");
    }

    /// <summary>그림 묶음을 채우고 셸 씬에 잇는다. 배치 모드에서도 부른다.</summary>
    /// <returns>열려 있던 셸 씬을 고쳐 사용자가 저장해야 하면 true.</returns>
    public static bool Setup()
    {
        SettingsPanelArt art = BuildArt();
        return EditorSceneAccess.Edit(ScenePath, scene => Connect(scene, art));
    }

    /// <summary>설정창 그림 묶음을 만들거나 찾아 채우고 저장한다.</summary>
    public static SettingsPanelArt BuildArt()
    {
        UiArtTextureImporter.Apply();   // 정보 패널의 9-slice 테두리
        var popup = AssetDatabase.LoadAssetAtPath<CommonPopupArt>(CommonPopupArtSetup.AssetPath);
        if (!popup) popup = CommonPopupArtSetup.Build();

        var art = AssetDatabase.LoadAssetAtPath<SettingsPanelArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<SettingsPanelArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Setup Settings Panel");
        var panel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath);
        if (!panel) Debug.LogWarning($"[SettingsPanelSetup] 판 그림을 찾지 못했습니다: {PanelPath}");
        art.Configure(popup, panel);
        if (string.IsNullOrWhiteSpace(art.Credits)) art.ConfigureCredits(SettingsPanel.PlaceholderCredits);
        var portraits = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(PortraitsPath);
        if (!portraits) Debug.LogWarning($"[SettingsPanelSetup] 도깨비 그림 묶음을 찾지 못했습니다: {PortraitsPath}");
        var silhouette = AssetDatabase.LoadAssetAtPath<Sprite>(LoadingOverlaySetup.SpritePath);
        if (!silhouette) Debug.LogWarning($"[SettingsPanelSetup] 기본 도깨비 실루엣을 찾지 못했습니다: {LoadingOverlaySetup.SpritePath}");
        art.ConfigureAvatars(portraits, silhouette);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        return art;
    }

    private static bool Connect(Scene scene, SettingsPanelArt art)
    {
        TabHost host = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            host = root.GetComponentInChildren<TabHost>(true);
            if (host) break;
        }
        if (!host)
        {
            Debug.LogError($"[SettingsPanelSetup] {ScenePath}에서 TabHost를 찾지 못했습니다.");
            return false;
        }
        var so = new SerializedObject(host);
        so.FindProperty(nameof(TabHost.settingsArt)).objectReferenceValue = art;
        so.ApplyModifiedProperties();
        return true;
    }
}
