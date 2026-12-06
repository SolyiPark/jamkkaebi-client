using System.Collections.Generic;
using Jamkkaebi.Scripts.UI.Exhibition;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 홈(전시관) 화면을 시안(Design/Jamkkaebi/UI/Home/Home.psd·HomeBG.psd)에 맞추는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>홈 아이콘 그림 묶음(<see cref="HomeHudArt"/>)을 만들어 Art/Home의 아이콘(상자 아이콘 포함)과 남은 시간 글꼴·외곽선,
/// 공용 팝업 그림(<see cref="CommonPopupArtSetup"/>), 배치 모드 그림(<see cref="ArrangeModeArtSetup"/>)을 넣고 하우징에 잇는다.</item>
/// <item>배경에 흰 바탕(Artwork 00)이 없으면 만들고, 0~10번을 원본 합성대로 맞춘다(<see cref="ExhibitionArtworkSetup.ConfigureHome"/>).</item>
/// <item>홈 카메라가 배경 그림으로 화면을 덮게 한다(<see cref="ExhibitionCameraController.CoverArtwork"/>).</item>
/// <item>여러 번 실행해도 결과가 같다. 친구 방문 스테이지와 로딩 화면은 건드리지 않는다.</item>
/// <item>홈 씬이 열려 있으면 고치고 저장하지 않은 채 둔다(실행 뒤 저장한다). 열려 있지 않으면 잠깐 열어 고치고 저장한다.</item>
/// </list>
/// </remarks>
public static class HomeScreenSetup
{
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/Home.unity";
    private const string HudArtPath = "Assets/Jamkkaebi/Configuration/HomeHudArt.asset";
    private const string DokkaebiClarityShaderPath = "Assets/Jamkkaebi/Shaders/SpriteClarity.shader";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Home";
    private const string BasePath = "Assets/Jamkkaebi/Art/Exhibition/Artwork00.png";
    private const string MaterialPath = "Assets/Jamkkaebi/Materials/SpriteUnlit.mat";
    private const string TimerFontPath = "Assets/Jamkkaebi/Fonts/TMP/Pretendard-SemiBold SDF.asset";
    // 상자 아이콘 아래 남은 시간(시안 「24:00」): Pretendard SemiBold 33.9pt 흰 글자에 #182547 바깥 4px 획.
    // 아틀라스가 32pt·여백 4라 4px은 4 × 32 / 33.9 = 3.78텍셀, 두께와 키움은 각각 3.78 / 8 = 0.472다.
    private static readonly Color TimerOutlineColor = new Color32(24, 37, 71, 255);
    private const float TimerOutline = .472f;

    [MenuItem("Jamkkaebi/Home/Apply Home Design")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Home Design", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        UiArtTextureImporter.Apply();
        EnsureBaseSprite();
        HomeHudArt art = BuildHudArt();
        bool needsSave = EditorSceneAccess.Edit(ScenePath, scene => Apply(scene, art));
        Debug.Log(needsSave
            ? "[HomeScreenSetup] 홈 배경·아이콘을 시안에 맞췄습니다. 열려 있는 홈 씬을 저장해주세요."
            : "[HomeScreenSetup] 홈 배경·아이콘을 시안에 맞추고 홈 씬을 저장했습니다.");
    }

    /// <summary>흰 바탕 그림이 단일 Sprite로 들어와 있게 한다. 전시관 그림 가져오기 규칙(1000 PPU, 사각 메시)을 따른다.</summary>
    private static void EnsureBaseSprite()
    {
        if (AssetDatabase.LoadAssetAtPath<Sprite>(BasePath)) return;
        if (!(AssetImporter.GetAtPath(BasePath) is TextureImporter importer))
            throw new System.InvalidOperationException("흰 바탕 그림이 없습니다: " + BasePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 1000;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static HomeHudArt BuildHudArt()
    {
        var art = AssetDatabase.LoadAssetAtPath<HomeHudArt>(HudArtPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<HomeHudArt>();
            AssetDatabase.CreateAsset(art, HudArtPath);
        }
        Undo.RecordObject(art, "Apply Home Design");
        art.Configure(LoadIcon("HomeIconDokkaebi"), LoadIcon("HomeIconPlacement"), LoadIcon("HomeIconScreenshot"));
        var timerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TimerFontPath);
        if (!timerFont) Debug.LogWarning($"[HomeScreenSetup] 남은 시간 글꼴을 찾지 못했습니다: {TimerFontPath}");
        art.ConfigureGacha(LoadIcon("HomeIconGacha"), timerFont,
            TmpOutlineMaterials.GetOrCreateFullPadding(timerFont, "Outline Timer", TimerOutlineColor, TimerOutline));
        art.ConfigurePopup(CommonPopupArtSetup.Build());
        art.ConfigureReveal(GachaRevealArtSetup.Build());
        art.ConfigureArrange(ArrangeModeArtSetup.Build());
        var clarity = AssetDatabase.LoadAssetAtPath<Shader>(DokkaebiClarityShaderPath);
        if (!clarity) Debug.LogWarning($"[HomeScreenSetup] 도깨비 선명도 셰이더를 찾지 못했습니다: {DokkaebiClarityShaderPath}");
        art.ConfigureDokkaebiClarity(clarity);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        return art;
    }

    private static Sprite LoadIcon(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");
        if (!sprite) Debug.LogWarning($"[HomeScreenSetup] 아이콘 그림을 찾지 못했습니다: {name}");
        return sprite;
    }

    private static bool Apply(Scene scene, HomeHudArt art)
    {
        ExhibitionHousing housing = Find<ExhibitionHousing>(scene);
        ExhibitionCameraController cameraController = Find<ExhibitionCameraController>(scene);
        if (!housing || !cameraController)
        {
            EditorUtility.DisplayDialog("Home Design", "홈 씬에서 ExhibitionHousing과 ExhibitionCameraController를 찾지 못했습니다.", "확인");
            return false;
        }

        var housingSo = new SerializedObject(housing);
        housingSo.FindProperty("_hudArt").objectReferenceValue = art;
        housingSo.ApplyModifiedProperties();

        var cameraSo = new SerializedObject(cameraController);
        cameraSo.FindProperty("_coverArtwork").boolValue = true;
        cameraSo.ApplyModifiedProperties();

        Dictionary<int, ExhibitionLayer> layers = FindLayers(scene);
        if (!layers.TryGetValue(ExhibitionArtworkSetup.SkyNumber, out ExhibitionLayer sky))
        {
            EditorUtility.DisplayDialog("Home Design", "홈 씬에서 배경 Artwork 01을 찾지 못했습니다.", "확인");
            return false;
        }
        for (int number = 1; number <= 10; number++)
            if (!layers.ContainsKey(number))
            {
                EditorUtility.DisplayDialog("Home Design", $"홈 씬에서 배경 Artwork {number:00}을 찾지 못했습니다.", "확인");
                return false;
            }
        if (!layers.ContainsKey(ExhibitionArtworkSetup.BaseNumber))
            layers[ExhibitionArtworkSetup.BaseNumber] = CreateBaseLayer(sky);

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        foreach (KeyValuePair<int, ExhibitionLayer> pair in layers)
        {
            GameObject layer = pair.Value.gameObject;
            Undo.RecordObject(layer.GetComponent<SpriteRenderer>(), "Apply Home Design");
            Undo.RecordObject(pair.Value, "Apply Home Design");
            ExhibitionArtworkSetup.ConfigureHome(layer, pair.Key, material);
            EditorUtility.SetDirty(pair.Value);
            EditorUtility.SetDirty(layer.GetComponent<SpriteRenderer>());
        }
        return true;
    }

    /// <summary>하늘(1번)과 같은 부모·레이어에 흰 바탕을 만들어 맨 앞 형제로 둔다.</summary>
    /// <remarks>
    /// new GameObject는 활성 씬(보통 UIPrototype)에 먼저 생겨 그 씬을 수정된 것으로 만든다.
    /// 그래서 처음부터 홈 씬에 만든다.
    /// </remarks>
    private static ExhibitionLayer CreateBaseLayer(ExhibitionLayer sky)
    {
        GameObject go = ObjectFactory.CreateGameObject(sky.gameObject.scene, HideFlags.None, "Artwork 00",
            typeof(SpriteRenderer), typeof(ExhibitionLayer));
        go.layer = sky.gameObject.layer;
        go.transform.SetParent(sky.transform.parent, false);
        go.transform.SetSiblingIndex(0);
        return go.GetComponent<ExhibitionLayer>();
    }

    /// <summary>"Artwork NN" 이름의 배경 레이어를 번호로 찾는다.</summary>
    private static Dictionary<int, ExhibitionLayer> FindLayers(Scene scene)
    {
        var layers = new Dictionary<int, ExhibitionLayer>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ExhibitionLayer layer in root.GetComponentsInChildren<ExhibitionLayer>(true))
            {
                string name = layer.gameObject.name;
                if (name.StartsWith("Artwork ") && int.TryParse(name.Substring("Artwork ".Length), out int number)
                    && number >= 0 && number <= 10)
                    layers[number] = layer;
            }
        return layers;
    }

    private static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>(true);
            if (found) return found;
        }
        return null;
    }
}
