using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Collection;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 새 도감 화면의 그림 묶음(<see cref="CollectionArt"/>)을 만들어 채우고, 도감 씬에 <see cref="CollectionCatalogView"/>를 잇는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>카드 틀·시대 칩·건물 카드·상세 앞뒷면·뒷면 막·출처 칩은 Figma 시안(도감 탭)의 레이어를 합쳐 내보낸 그림이다(Art/Collection).
/// 반투명 부분은 Linear 색 공간에서 시안과 같은 밝기가 나오게 보정했고, 건물 카드는 해금(바탕·건물·흰 덮개)과 잠금(바탕·검은 실루엣, 흰 덮개 없음) 두 장이다.</item>
/// <item>유물 그림은 전시관 배치용 그림(Art/Home/Placement/Relics)을 그대로 쓰고, 카드 안 자리는 시안 값을 넣는다.</item>
/// <item>글자 외곽선 재질은 글꼴 폴더에 'Outline Collection …'으로 만든다(작업대 시대 칩의 외곽선과 색이 달라 따로 둔다).</item>
/// <item>셸 탭 설정의 도감 탭을 친구 탭처럼 바 아래까지 그리게(overlayBars) 하고, 프로필 바를 숨기며 하단 탭 뒤 흐림을 켠다.</item>
/// <item>도감 씬이 열려 있으면 고치고 저장하지 않은 채 둔다. 닫혀 있으면 열어 고친 뒤 저장한다. 여러 번 실행해도 결과가 같다.</item>
/// </list>
/// </remarks>
public static class CollectionArtSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/CollectionArt.asset";
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/Collection.unity";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Collection/";
    private const string RelicFolder = "Assets/Jamkkaebi/Art/Home/Placement/Relics/";
    private const string BackPath = "Assets/Jamkkaebi/Art/Home/Placement/PlacementBack.png";
    private const string TabsPath = "Assets/Jamkkaebi/Configuration/MainTabs.asset";
    private const string CollectionTabId = "Collection";
    private static readonly Color PanelTitleInk = new Color32(48, 48, 48, 255); // #303030

    // 외곽선 두께 = 4 × 바깥 px ÷ 글자 크기(32pt·여백 4 아틀라스, TmpOutlineMaterials.GetOrCreateFullPadding).
    private const float ChipOutline = 4 * 3 / 50f;      // 시대 칩: 세종학당체 50, 3px
    private const float NameOutline = .225f;            // 유물 이름 35·2px(0.229), 건물 이름 55·3px(0.218)
    private const float PanelTitleOutline = 4 * 3 / 50f; // 설명 상자 제목: 세종학당체 50, 3px

    /// <summary>시대 ID, 파일·재질 이름, 외곽선 색, 상세 배경 색. 색은 시안의 칩 바깥 테·카드 색이다.</summary>
    private static readonly (string id, string name, Color stroke, Color tint)[] Eras =
    {
        ("samguk", "Samguk", new Color32(165, 131, 51, 255), new Color32(191, 162, 87, 255)), // #a58333, #bfa257
        ("goryeo", "Goryeo", new Color32(43, 128, 110, 255), new Color32(43, 128, 110, 255)), // #2b806e
        ("joseon", "Joseon", new Color32(72, 97, 154, 255), new Color32(72, 97, 154, 255))    // #48619a
    };

    /// <summary>
    /// 유물 ID, 그림 파일, 홈 카드(314.5×390) 안의 자리(시안), 상세 앞면을 합친 그림(없으면 null). 뒷면은 앞면 이름 + "Back"이다.
    /// </summary>
    private static readonly (string id, string file, Rect rect, string front)[] Relics =
    {
        ("samguk-turtle-water-dropper", "Relic01_TurtleWaterDropper", new Rect(45, 94, 223, 181), null),
        ("samguk-incense-burner", "Relic02_GiltBronzeIncenseBurner", new Rect(84, 33, 147, 323),
            "CollectionDetailIncenseBurner"),
        ("samguk-frog-figurine", "Relic03_FrogClayFigure", new Rect(24, 103, 266, 184), null),
        ("goryeo-pomegranate-water-dropper", "Relic04_CeladonPomegranateDropper", new Rect(59, 74, 195, 222), null),
        ("goryeo-celadon", "Relic05_InlaidCeladonMaebyeong", new Rect(68.5f, 46, 176, 301), null),
        ("goryeo-lacquerware", "Relic06_MotherOfPearlLacquer", new Rect(42, 117, 232, 160), null),
        ("joseon-phoenix-hairpin", "Relic07_PhoenixHairpin", new Rect(18, 93, 280, 197), null),
        ("joseon-horse-medallion", "Relic08_Mapae", new Rect(53.5f, 87, 205, 216), null),
        ("joseon-cat-sparrow-painting", "Relic09_CatAndSparrow", new Rect(78, 28, 157, 338), null)
    };

    [MenuItem("Jamkkaebi/Collection/Setup Collection Art")]
    public static void SetupMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Collection Art", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        bool needsSave = Setup();
        Debug.Log(needsSave
            ? "[CollectionArtSetup] 도감 그림을 채우고 도감 씬에 이었습니다. 열려 있는 도감 씬을 저장해주세요."
            : "[CollectionArtSetup] 도감 그림을 채우고 도감 씬에 이은 뒤 저장했습니다.");
    }

    /// <summary>그림 묶음을 채우고 탭 설정과 도감 씬에 잇는다. 배치 모드에서도 부른다.</summary>
    /// <returns>열려 있던 도감 씬을 고쳐 사용자가 저장해야 하면 true.</returns>
    public static bool Setup()
    {
        CollectionArt art = BuildArt();
        ConfigureShellTab();
        return EditorSceneAccess.Edit(ScenePath, scene => Connect(scene, art));
    }

    /// <summary>도감 그림 묶음을 만들거나 찾아 채우고 저장한다.</summary>
    public static CollectionArt BuildArt()
    {
        UiArtTextureImporter.Apply();
        var popup = AssetDatabase.LoadAssetAtPath<CommonPopupArt>(CommonPopupArtSetup.AssetPath);
        if (!popup) popup = CommonPopupArtSetup.Build();

        var art = AssetDatabase.LoadAssetAtPath<CollectionArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<CollectionArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Setup Collection Art");

        var eras = new List<CollectionArt.EraArt>();
        foreach (var era in Eras)
        {
            eras.Add(new CollectionArt.EraArt
            {
                eraId = era.id,
                chip = Sprite($"{ArtFolder}CollectionEraChip{era.name}.png"),
                relicCard = Sprite($"{ArtFolder}CollectionRelicCard{era.name}.png"),
                relicCardLarge = Sprite($"{ArtFolder}CollectionRelicCard{era.name}Large.png"),
                buildingCard = Sprite($"{ArtFolder}CollectionBuildingCard{era.name}.png"),
                buildingCardLocked = Sprite($"{ArtFolder}CollectionBuildingCard{era.name}Locked.png"),
                detailTint = era.tint,
                chipOutline = TmpOutlineMaterials.GetOrCreateFullPadding(popup ? popup.NameFont : null,
                    $"Outline Collection {era.name}", era.stroke, ChipOutline),
                nameOutline = TmpOutlineMaterials.GetOrCreateFullPadding(popup ? popup.TitleFont : null,
                    $"Outline Collection {era.name}", era.stroke, NameOutline)
            });
        }
        var relics = new List<CollectionArt.RelicArt>();
        foreach (var relic in Relics)
        {
            relics.Add(new CollectionArt.RelicArt
            {
                relicId = relic.id,
                image = Sprite($"{RelicFolder}{relic.file}.png"),
                cardRect = relic.rect,
                detailFront = relic.front != null ? Sprite($"{ArtFolder}{relic.front}.png") : null,
                detailBack = relic.front != null ? Sprite($"{ArtFolder}{relic.front}Back.png") : null
            });
        }
        art.Configure(popup, Sprite(BackPath), Sprite($"{ArtFolder}CollectionDetailBackOverlay.png"),
            Sprite($"{ArtFolder}CollectionSourceChip.png"),
            TmpOutlineMaterials.GetOrCreateFullPadding(popup ? popup.NameFont : null, "Outline Collection Ink",
                PanelTitleInk, PanelTitleOutline),
            eras, relics);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        return art;
    }

    /// <summary>
    /// 도감 탭을 친구 탭처럼 셸 바 아래까지 그리게 하고(시안의 '도감' 제목이 맨 위에 온다) 프로필 바를 숨기며,
    /// 하단 탭 뒤 흐림을 켜고 어두운 그라데이션을 끈다. 흐림 재질이 없으면 친구 설정 도구로 만든다. 다른 탭은 바꾸지 않는다.
    /// </summary>
    public static void ConfigureShellTab()
    {
        var tabs = AssetDatabase.LoadAssetAtPath<TabCatalog>(TabsPath);
        if (!tabs)
        {
            Debug.LogError($"[CollectionArtSetup] 탭 설정을 찾지 못했습니다: {TabsPath}");
            return;
        }
        if (!tabs.toolbarBlur) FriendsArtSetup.ConfigureShellTab();
        TabDefinition collection = tabs.tabs.Find(tab => tab.id == CollectionTabId);
        if (collection == null)
        {
            Debug.LogError($"[CollectionArtSetup] {TabsPath}에 도감 탭({CollectionTabId})이 없습니다.");
            return;
        }
        Undo.RecordObject(tabs, "Setup Collection Tab");
        collection.showProfile = false;
        collection.overlayBars = true;
        // 하단 바 아래는 작업대와 같은 어두운 그라데이션을 깐다(흐림·밝은 그라데이션은 쓰지 않는다).
        collection.toolbarGradient = true;
        collection.toolbarBlur = false;
        EditorUtility.SetDirty(tabs);
        AssetDatabase.SaveAssetIfDirty(tabs);
    }

    private static Sprite Sprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) Debug.LogWarning($"[CollectionArtSetup] 그림을 찾지 못했습니다: {path}");
        return sprite;
    }

    /// <summary>도감 루트에 새 화면을 붙이고(없으면) 그림 묶음을 넣은 뒤, Presenter가 그 화면을 쓰게 한다.</summary>
    private static bool Connect(Scene scene, CollectionArt art)
    {
        CollectionPresenter presenter = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            presenter = root.GetComponentInChildren<CollectionPresenter>(true);
            if (presenter) break;
        }
        if (!presenter)
        {
            Debug.LogError($"[CollectionArtSetup] {ScenePath}에서 CollectionPresenter를 찾지 못했습니다.");
            return false;
        }
        var view = presenter.GetComponent<CollectionCatalogView>();
        if (!view) view = Undo.AddComponent<CollectionCatalogView>(presenter.gameObject);
        var viewObject = new SerializedObject(view);
        viewObject.FindProperty("_art").objectReferenceValue = art;
        viewObject.ApplyModifiedProperties();
        var presenterObject = new SerializedObject(presenter);
        presenterObject.FindProperty("_view").objectReferenceValue = view;
        presenterObject.ApplyModifiedProperties();
        return true;
    }
}
