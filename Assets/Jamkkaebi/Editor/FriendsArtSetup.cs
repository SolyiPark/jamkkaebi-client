using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 친구 탭의 그림 묶음(<see cref="FriendsArt"/>)을 만들어 채우고, 친구 씬의 <see cref="FriendsPresenter"/>에 잇는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>새 그림은 없다. 공용 팝업(Configuration/CommonPopupArt), 셸, 뽑기 창, 작업대, 로딩 화면의 그림을 가리킨다.</item>
/// <item>방문 화면 관리 패널의 매듭 틀·닫기는 작업대 그림 묶음(WorkbenchHomeArt)의 것을 그대로 쓴다.</item>
/// <item>흰 알약(ResultButton)의 9칸 경계를 먼저 맞춘다(<see cref="UiArtTextureImporter"/>).</item>
/// <item>친구 씬이 열려 있으면 고치고 저장하지 않은 채 둔다. 닫혀 있으면 열어 고친 뒤 저장한다. 여러 번 실행해도 결과가 같다.</item>
/// <item>일회성 이관(<c>FriendsSetup.Apply</c>)과 달리 씬의 다른 것은 건드리지 않는다.</item>
/// <item>셸 탭 설정(Configuration/MainTabs)의 친구 탭을 바 아래까지 그리게(overlayBars) 하고, 하단 탭 뒤 흐림(toolbarBlur)을 켠다.
/// 흐림 재질(Art/Shell/ShellToolbarBlur.mat)은 없으면 만든다. 다른 탭 설정은 바꾸지 않는다.</item>
/// </list>
/// </remarks>
public static class FriendsArtSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/FriendsArt.asset";
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/Friends.unity";
    private const string PillPath = "Assets/Jamkkaebi/Art/Common/ResultPanel/ResultButton.png";
    private const string RingPath = "Assets/Jamkkaebi/Art/Shell/ShellAvatarRing.png";
    private const string FlamePath = "Assets/Jamkkaebi/Art/Shell/ShellStreakFlame.png";
    private const string JeongseongPath = "Assets/Jamkkaebi/Art/Shell/ShellJeongseongPill.png";
    private const string GiftPath = "Assets/Jamkkaebi/Art/Home/Gacha/GachaPopupGift.png";
    private const string HeartPath = "Assets/Jamkkaebi/Art/Home/Gacha/GachaPopupHeart.png";
    private const string BackPath = "Assets/Jamkkaebi/Art/Home/Placement/PlacementBack.png";
    private static readonly Color TitleOutlineColor = new Color32(48, 48, 48, 255); // #303030
    private const string PortraitsPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string TabsPath = "Assets/Jamkkaebi/Configuration/MainTabs.asset";
    private const string BlurMaterialPath = "Assets/Jamkkaebi/Art/Shell/ShellToolbarBlur.mat";
    private const string BlurShader = "Jamkkaebi/UI/ToolbarBlur";
    private const string GradientPath = "Assets/Jamkkaebi/Art/Shell/ShellTabGradient.png";
    private const string FriendsTabId = "Friends";

    [MenuItem("Jamkkaebi/Friends/Setup Friends Art")]
    public static void SetupMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Friends Art", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        bool needsSave = Setup();
        Debug.Log(needsSave
            ? "[FriendsArtSetup] 친구 탭 그림을 채우고 친구 씬에 이었습니다. 열려 있는 친구 씬을 저장해주세요."
            : "[FriendsArtSetup] 친구 탭 그림을 채우고 친구 씬에 이은 뒤 저장했습니다.");
    }

    /// <summary>그림 묶음을 채우고 친구 씬에 잇는다. 배치 모드에서도 부른다.</summary>
    /// <returns>열려 있던 친구 씬을 고쳐 사용자가 저장해야 하면 true.</returns>
    public static bool Setup()
    {
        FriendsArt art = BuildArt();
        ConfigureShellTab();
        return EditorSceneAccess.Edit(ScenePath, scene => Connect(scene, art));
    }

    /// <summary>친구 탭 그림 묶음을 만들거나 찾아 채우고 저장한다.</summary>
    public static FriendsArt BuildArt()
    {
        UiArtTextureImporter.Apply();   // 흰 알약의 9칸 경계
        var popup = AssetDatabase.LoadAssetAtPath<CommonPopupArt>(CommonPopupArtSetup.AssetPath);
        if (!popup) popup = CommonPopupArtSetup.Build();

        var art = AssetDatabase.LoadAssetAtPath<FriendsArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<FriendsArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Setup Friends Art");
        var portraits = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(PortraitsPath);
        if (!portraits) Debug.LogWarning($"[FriendsArtSetup] 도깨비 그림 묶음을 찾지 못했습니다: {PortraitsPath}");
        art.Configure(popup, Sprite(PillPath), Sprite(RingPath), Sprite(FlamePath), Sprite(JeongseongPath), Sprite(GiftPath),
            Sprite(HeartPath), Sprite(LoadingOverlaySetup.SpritePath), portraits, Sprite(BackPath),
            // 방문 화면 제목: 셸 닉네임·배치 모드와 같은 세종학당체 검은 외곽선을 같이 쓴다.
            TmpOutlineMaterials.GetOrCreate(popup ? popup.NameFont : null, "Outline Ink", TitleOutlineColor));
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        return art;
    }

    /// <summary>
    /// 친구 탭을 셸 바 아래까지 그리게 하고 하단 탭 뒤 흐림을 켠다. 팝업의 어두운 막이 탭 줄 뒤까지 덮고,
    /// 목록이 탭 줄 뒤로 흐리게 비친다. 어두운 그라데이션(toolbarGradient)은 끈다(흐림 재질이 밝은 그라데이션을 함께 그린다).
    /// </summary>
    public static void ConfigureShellTab()
    {
        var tabs = AssetDatabase.LoadAssetAtPath<TabCatalog>(TabsPath);
        if (!tabs)
        {
            Debug.LogError($"[FriendsArtSetup] 탭 설정을 찾지 못했습니다: {TabsPath}");
            return;
        }
        TabDefinition friends = tabs.tabs.Find(tab => tab.id == FriendsTabId);
        if (friends == null)
        {
            Debug.LogError($"[FriendsArtSetup] {TabsPath}에 친구 탭({FriendsTabId})이 없습니다.");
            return;
        }
        Material blur = BuildBlurMaterial();
        Undo.RecordObject(tabs, "Setup Friends Toolbar Blur");
        tabs.toolbarBlur = blur;
        friends.overlayBars = true;
        friends.toolbarGradient = false;
        friends.toolbarBlur = true;
        EditorUtility.SetDirty(tabs);
        AssetDatabase.SaveAssetIfDirty(tabs);
    }

    /// <summary>흐림 재질을 만들거나 찾아 그라데이션 모양(ShellTabGradient)과 밝은 회색(#ebeaea)을 넣는다.</summary>
    private static Material BuildBlurMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(BlurMaterialPath);
        Shader shader = Shader.Find(BlurShader);
        if (!shader)
        {
            Debug.LogError($"[FriendsArtSetup] 셰이더를 찾지 못했습니다: {BlurShader}");
            return material;
        }
        if (!material)
        {
            material = new Material(shader) { name = "ShellToolbarBlur" };
            AssetDatabase.CreateAsset(material, BlurMaterialPath);
        }
        material.shader = shader;
        material.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(GradientPath));
        material.SetColor("_Tint", FriendsListView.Background);
        material.SetFloat("_Radius", 16);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    private static Sprite Sprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) Debug.LogWarning($"[FriendsArtSetup] 그림을 찾지 못했습니다: {path}");
        return sprite;
    }

    private static bool Connect(Scene scene, FriendsArt art)
    {
        FriendsPresenter presenter = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            presenter = root.GetComponentInChildren<FriendsPresenter>(true);
            if (presenter) break;
        }
        if (!presenter)
        {
            Debug.LogError($"[FriendsArtSetup] {ScenePath}에서 FriendsPresenter를 찾지 못했습니다.");
            return false;
        }
        var so = new SerializedObject(presenter);
        so.FindProperty("_art").objectReferenceValue = art;
        so.ApplyModifiedProperties();
        return true;
    }
}
