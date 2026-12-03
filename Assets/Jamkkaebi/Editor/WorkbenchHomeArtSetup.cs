using System.IO;
using System.Text.RegularExpressions;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 작업대 홈 화면의 그림 묶음(<see cref="WorkbenchHomeArt"/>)을 만들어 채우고 작업대 씬의 WorkbenchPresenter에 연결하는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>그림은 Art/Workbench(시안 Workbench.psd에서 내보낸 것), 도깨비 그림은 Art/Characters/Portraits(DokkaebiNN_ 이름의 NN이 유물 번호)에서 찾는다.</item>
/// <item>도깨비 그림마다 원본 PNG에서 발 자리와 발 너비를 잰다. 화면이 이것으로 몸통 크기·자리를 맞춘다. 그림이 Git LFS 포인터라 못 읽으면 경고하고 비워 둔다.</item>
/// <item>카드 바탕의 선명도별 밝기는 미니게임의 페이즈 카탈로그(ScriptableObjects/Phases)를 그대로 쓴다.</item>
/// <item>정령 이름 외곽선 재질(시대별)과 흑백 UI 재질이 없으면 만든다. 이미 있으면 색·두께는 그대로 둔다.</item>
/// <item>작업대 씬이 열려 있으면 고치고 저장하지 않은 채 둔다. 열려 있지 않으면 잠깐 열어 고치고 저장한다.</item>
/// </list>
/// </remarks>
public static class WorkbenchHomeArtSetup
{
    private const string AssetPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Workbench";
    private const string PortraitFolder = "Assets/Jamkkaebi/Art/Characters/Portraits";
    private const string SealMediumCatalogPath = "Assets/Jamkkaebi/ScriptableObjects/SealMediums/SealMediumCatalog.asset";
    private const string PhaseCatalogPath = "Assets/Jamkkaebi/ScriptableObjects/Phases/PhaseCatalog.asset";
    private const string GrayscaleShader = "Jamkkaebi/UI/Grayscale";
    private const string GrayscalePath = ArtFolder + "/WorkbenchGrayscale.mat";
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/Workbench.unity";
    private const string FontFolder = "Assets/Jamkkaebi/Fonts/TMP";
    private const string TitleFontPath = FontFolder + "/KingSejongInstitute-Bold SDF.asset";
    private const string BubbleFontPath = FontFolder + "/KingSejongInstitute-Regular SDF.asset";
    private const string BodyFontPath = FontFolder + "/Pretendard-Medium SDF.asset";

    // 정령 이름 외곽선: 시대 띠보다 어두운 색. 삼국·고려·조선 순서(조선은 시안에서 뽑은 값).
    private static readonly (string suffix, Color color)[] NameOutlines =
    {
        ("Outline Samguk", new Color32(79, 61, 18, 255)),
        ("Outline Goryeo", new Color32(34, 73, 75, 255)),
        ("Outline Joseon", new Color32(38, 52, 84, 255))   // #263454
    };

    private static readonly Regex PortraitName = new Regex(@"^Dokkaebi(\d+)_");

    [MenuItem("Jamkkaebi/Workbench/Build Home Art")]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Workbench Home Art", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }

        UiArtTextureImporter.Apply();
        FontWeightSetup.Setup();   // 유물 이름(Bold)·선명도 칩(SemiBold)이 대표 에셋(Medium)의 굵기 표를 쓴다

        WorkbenchHomeArt art = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<WorkbenchHomeArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Fill(art);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);

        bool needsSave = EditorSceneAccess.Edit(ScenePath, scene => Assign(scene, art));
        Debug.Log(needsSave
            ? $"[WorkbenchHomeArtSetup] {AssetPath}을 채우고 연결했습니다. 열려 있는 작업대 씬을 저장해주세요."
            : $"[WorkbenchHomeArtSetup] {AssetPath}을 채우고 작업대 씬에 연결해 저장했습니다.");
    }

    private static void Fill(WorkbenchHomeArt art)
    {
        Undo.RecordObject(art, "Build Workbench Home Art");
        art.wall = Load("WorkbenchWall");
        art.window = Load("WorkbenchWindow");
        art.desk = Load("WorkbenchDesk");
        art.shade = Load("WorkbenchShade");
        art.slotEmpty = Load("WorkbenchSlotEmpty");
        art.bubble = Load("WorkbenchBubble");
        art.pipDone = Load("WorkbenchPipDone");
        art.pipCurrent = Load("WorkbenchPipCurrent");
        art.pipLocked = Load("WorkbenchPipLocked");
        art.panel = Load("WorkbenchPanel");
        art.chevron = Load("WorkbenchChevron");
        art.listTabOn = Load("WorkbenchListTabOn");
        art.listTabOff = Load("WorkbenchListTabOff");
        art.labelSpirits = Load("WorkbenchListLabelSpirits");
        art.labelBuildings = Load("WorkbenchListLabelBuildings");
        art.cardBase = Load("WorkbenchCardBase");
        art.bannerSamguk = Load("WorkbenchBannerSamguk");
        art.bannerGoryeo = Load("WorkbenchBannerGoryeo");
        art.bannerJoseon = Load("WorkbenchBannerJoseon");

        art.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        art.bubbleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BubbleFontPath);
        art.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        art.nameOutlines = new Material[NameOutlines.Length];
        for (int i = 0; i < NameOutlines.Length; i++)
            art.nameOutlines[i] = TmpOutlineMaterials.GetOrCreate(art.titleFont, NameOutlines[i].suffix,
                NameOutlines[i].color, 0.5f, 0.35f);

        art.sealMediums = AssetDatabase.LoadAssetAtPath<SealMediumCatalog>(SealMediumCatalogPath);
        if (!art.sealMediums) Debug.LogWarning($"[WorkbenchHomeArtSetup] 봉인 매개체 카탈로그를 찾지 못했습니다: {SealMediumCatalogPath}");
        art.portraits.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { PortraitFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Match match = PortraitName.Match(Path.GetFileName(path));
            if (!match.Success) continue;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite) continue;
            var portrait = new WorkbenchHomeArt.Portrait { relicId = int.Parse(match.Groups[1].Value), sprite = sprite };
            if (!MeasureFeet(path, ref portrait))
                Debug.LogWarning($"[WorkbenchHomeArtSetup] 도깨비 그림의 발 자리를 재지 못했습니다. 그림 크기대로 놓습니다: {path}");
            art.portraits.Add(portrait);
        }
        art.portraits.Sort((a, b) => a.relicId.CompareTo(b.relicId));
        art.grayscale = GetOrCreateGrayscale();

        art.phases = AssetDatabase.LoadAssetAtPath<PhaseCatalog>(PhaseCatalogPath);
        if (!art.phases) Debug.LogWarning($"[WorkbenchHomeArtSetup] 페이즈 카탈로그를 찾지 못했습니다. 카드 바탕은 기본 밝기를 씁니다: {PhaseCatalogPath}");
    }

    /// <summary>
    /// 원본 PNG를 읽어 발 자리를 잰다. 가져온 텍스처는 읽기 설정이 꺼져 있을 수 있어 파일을 직접 읽는다.
    /// </summary>
    /// <returns>읽지 못했거나(LFS 포인터 등) 불투명한 픽셀이 없으면 false.</returns>
    private static bool MeasureFeet(string path, ref WorkbenchHomeArt.Portrait portrait)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(path))) return false;
            if (!WorkbenchHomeArt.TryMeasureFeet(texture.GetPixels32(), texture.width, texture.height,
                    out Vector2 feet, out float feetWidth)) return false;
            portrait.feet = feet;
            portrait.feetWidth = feetWidth;
            return true;
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    private static bool Assign(Scene scene, WorkbenchHomeArt art)
    {
        WorkbenchPresenter presenter = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            presenter = root.GetComponentInChildren<WorkbenchPresenter>(true);
            if (presenter) break;
        }
        if (!presenter)
        {
            EditorUtility.DisplayDialog("Workbench Home Art", "작업대 씬에서 WorkbenchPresenter를 찾지 못했습니다.", "확인");
            return false;
        }
        var so = new SerializedObject(presenter);
        so.FindProperty("_homeArt").objectReferenceValue = art;
        so.ApplyModifiedProperties();
        return true;
    }

    private static Material GetOrCreateGrayscale()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(GrayscalePath);
        if (existing) return existing;
        Shader shader = Shader.Find(GrayscaleShader);
        if (!shader)
        {
            Debug.LogWarning($"[WorkbenchHomeArtSetup] 셰이더 {GrayscaleShader}를 찾지 못했습니다. 셰이더를 가져온 뒤 다시 실행하세요.");
            return null;
        }
        var material = new Material(shader) { name = "WorkbenchGrayscale" };
        AssetDatabase.CreateAsset(material, GrayscalePath);
        return material;
    }

    private static Sprite Load(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");
        if (!sprite) Debug.LogWarning($"[WorkbenchHomeArtSetup] 스프라이트를 찾지 못했습니다: {name}");
        return sprite;
    }
}
