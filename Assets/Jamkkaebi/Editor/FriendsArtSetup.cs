using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Friends;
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
