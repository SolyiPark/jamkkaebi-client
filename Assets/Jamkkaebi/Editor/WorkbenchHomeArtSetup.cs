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
/// <item>유물 상세(시안 WorkbenchDetail_intergrated.psd)의 그림과 글자 외곽선 재질(단계 이름 흰색, 정화 버튼 녹색)도 채운다.</item>
/// <item>정령 상세(시안 WorkbenchRelicDetail_integrated.psd)의 이름 띠·연필·친밀도 게이지·난이도 버튼 그림과
/// 난이도 글자(색별·회색)·남은 시간 글자의 외곽선 재질도 채운다.</item>
/// <item>도깨비 그림마다 틈을 메운 검은 실루엣(Art/Workbench/PortraitSilhouette)과 그 뒤에 깔 흰 빛 그림(Art/Workbench/PortraitGlow)을 만든다. 원본이 바뀌면 다시 실행한다.</item>
/// <item>흐려짐·재봉인 카드 가장자리의 비네트(Art/Workbench/WorkbenchCardVignette.png)를 만든다.</item>
/// <item>작업대 씬이 열려 있으면 고치고 저장하지 않은 채 둔다. 열려 있지 않으면 잠깐 열어 고치고 저장한다.</item>
/// </list>
/// </remarks>
public static class WorkbenchHomeArtSetup
{
    private const string AssetPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Workbench";
    private const string CommonButtonPath = "Assets/Jamkkaebi/Art/Common/ResultPanel/ResultButton.png";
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
    private const string BoldFontPath = FontFolder + "/Pretendard-Bold SDF.asset";
    private const string SuccessTitleFontPath = FontFolder + "/MuseumCulturalFoundationClassic-Bold SDF.asset";
    private const string GlowFolder = ArtFolder + "/PortraitGlow";
    private const string SilhouetteFolder = ArtFolder + "/PortraitSilhouette";
    private const string VignettePath = ArtFolder + "/WorkbenchCardVignette.png";
    // 카드는 278×370이지만 비네트는 부드러운 그림이라 256으로 늘려도 티가 나지 않는다.
    private const int VignetteSize = 256;

    // 상세 화면 글자 외곽선. TMP 외곽선은 글자 크기에 비례하고, 세종학당체 아틀라스(32pt, 여백 4)에서는 글자 밖으로 4텍셀까지만 그린다.
    // 굵기 표(_WeightBold)를 0으로 두면 바깥 거리 = (두께 + 키움) × 4텍셀이고, 두께 = 키움이면 글자 면은 원래 크기를 지킨다.
    //   단계 이름 흰색 4px: 33.3pt는 3.84텍셀 → 0.48씩. 25pt는 5.1텍셀이 필요해 한도(4텍셀 ≈ 3.1px)까지만 된다. 둘을 0.49로 맞춘다.
    //   정화 버튼 녹색 7px: 62.5pt에서 3.58텍셀 → 0.448씩.
    private const float StepOutline = 0.49f;
    private const float PurifyOutline = 0.448f;
    private static readonly Color PurifyOutlineColor = new Color32(61, 115, 108, 255); // #3d736c

    // 정령 상세의 바깥 3px 외곽선(33.3pt). 세종학당체·Pretendard Bold 아틀라스 모두 32pt, 여백 4라 2.88텍셀 → 0.36씩.
    private const float ThinOutline = 0.36f;
    // 난이도 글자: 버튼 테두리 색. 쉬움·보통·어려움 순서.
    private static readonly (string suffix, Color color)[] DifficultyOutlines =
    {
        ("Outline Easy", new Color32(67, 85, 51, 255)),    // #435533
        ("Outline Normal", new Color32(42, 70, 93, 255)),  // #2a465d
        ("Outline Hard", new Color32(93, 43, 44, 255))     // #5d2b2c
    };
    // 고를 수 없는 난이도 글자: 회색 버튼(흑백 재질)의 테두리와 비슷한 회색.
    private static readonly Color DisabledOutlineColor = new Color32(84, 84, 84, 255);
    // 남은 시간·경과일 글자 외곽선 #160e0e.
    private static readonly Color NoticeOutlineColor = new Color32(22, 14, 14, 255);
    private static readonly Color NicknameOutlineColor = new Color32(48, 48, 48, 255); // #303030, ShellBarsSetup.Ink

    // 정령 이름 외곽선: 시대 띠보다 어두운 색. 삼국·고려·조선 순서(조선은 시안에서 뽑은 값).
    private static readonly (string suffix, Color color)[] NameOutlines =
    {
        ("Outline Samguk", new Color32(79, 61, 18, 255)),
        ("Outline Goryeo", new Color32(34, 73, 75, 255)),
        ("Outline Joseon", new Color32(38, 52, 84, 255))   // #263454
    };

    // 정령 이름 외곽선 두께와 글자 키움(시안 값). 이미 있는 재질에도 매번 이 값을 넣는다.
    private const float NameOutlineThickness = 0.6f;
    private const float NameOutlineDilate = 0.5f;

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
        art.buildingBackdrop = Load("WorkbenchBuildingCardBackdrop");
        art.buildingBanners = new[]
        {
            Load("WorkbenchBuildingBannerSamguk"), Load("WorkbenchBuildingBannerGoryeo"), Load("WorkbenchBuildingBannerJoseon")
        };
        // 건물 카드의 그림 자리. 그림이 다르면(높이·빈 곳) 다시 맞춘다.
        // 경복궁은 시안 그대로 병풍 끝을 자르고, 높은 석탑은 꼭대기가, 석굴암은 불상 머리가 카드 안에 들어오게 줄여서 내린다.
        art.buildingFramings = new System.Collections.Generic.List<WorkbenchHomeArt.BuildingFraming>
        {
            new WorkbenchHomeArt.BuildingFraming { buildingId = 1, scale = .44f, centerY = 218.6f },  // 석굴암 1659×948
            new WorkbenchHomeArt.BuildingFraming { buildingId = 2, scale = .36f, centerY = 214f },    // 경천사지 십층석탑 1302×1208
            new WorkbenchHomeArt.BuildingFraming { buildingId = 3, scale = .503f, centerY = 171.5f }  // 경복궁 근정전 1939×1108
        };

        art.detailWindow = Load("WorkbenchDetailWindow");
        art.detailDesk = Load("WorkbenchDetailDesk");
        art.detailPanel = Load("WorkbenchDetailPanel");
        art.titleBar = Load("WorkbenchDetailTitleBar");
        art.eraChips = new[] { Load("WorkbenchEraChipSamguk"), Load("WorkbenchEraChipGoryeo"), Load("WorkbenchEraChipJoseon") };
        // Clarity 순서(선명·흐려짐·재봉인).
        art.clarityChips = new[] { Load("WorkbenchClarityChipClear"), Load("WorkbenchClarityChipFaded"), Load("WorkbenchClarityChipResealed") };
        art.stepDone = Load("WorkbenchDetailStepDone");
        art.stepCurrent = Load("WorkbenchDetailStepCurrent");
        art.stepLocked = Load("WorkbenchDetailStepLocked");
        art.stepStamp = Load("WorkbenchStampDone");
        art.purifyButton = Load("WorkbenchDetailPurify");
        art.closeButton = Load("WorkbenchDetailClose");

        art.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        art.bubbleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BubbleFontPath);
        art.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);
        art.nameOutlines = new Material[NameOutlines.Length];
        for (int i = 0; i < NameOutlines.Length; i++)
        {
            Material outline = TmpOutlineMaterials.GetOrCreate(art.titleFont, NameOutlines[i].suffix,
                NameOutlines[i].color, NameOutlineThickness, NameOutlineDilate);
            if (outline)
            {
                outline.SetFloat(ShaderUtilities.ID_OutlineWidth, NameOutlineThickness);
                outline.SetFloat(ShaderUtilities.ID_FaceDilate, NameOutlineDilate);
                ShaderUtilities.UpdateShaderRatios(outline);
                EditorUtility.SetDirty(outline);
            }
            art.nameOutlines[i] = outline;
        }
        art.stepOutline = FullPaddingOutline(art.titleFont, "Outline Step", Color.white, StepOutline);
        art.purifyOutline = FullPaddingOutline(art.titleFont, "Outline Purify", PurifyOutlineColor, PurifyOutline);

        art.spiritNameBar = Load("WorkbenchSpiritNameBar");
        art.pencilIcon = Load("WorkbenchIconPencil");
        art.intimacyFrame = Load("WorkbenchIntimacyFrame");
        art.intimacyFill = Load("WorkbenchIntimacyFill");
        art.difficultyButtons = new[] { Load("WorkbenchDifficultyEasy"), Load("WorkbenchDifficultyNormal"), Load("WorkbenchDifficultyHard") };
        art.difficultyOutlines = new Material[DifficultyOutlines.Length];
        for (int i = 0; i < DifficultyOutlines.Length; i++)
            art.difficultyOutlines[i] = FullPaddingOutline(art.titleFont, DifficultyOutlines[i].suffix,
                DifficultyOutlines[i].color, ThinOutline);
        art.difficultyDisabledOutline = FullPaddingOutline(art.titleFont, "Outline Disabled", DisabledOutlineColor, ThinOutline);
        art.boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
        art.noticeOutline = FullPaddingOutline(art.boldFont, "Outline Notice", NoticeOutlineColor, ThinOutline);
        // 「정화 성공」은 박물관체에 상단 바 닉네임(ShellBarsSetup)과 같은 색·두께의 외곽선을 두른다.
        art.successTitleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SuccessTitleFontPath);
        if (!art.successTitleFont) Debug.LogWarning($"[WorkbenchHomeArtSetup] 성공 제목 글꼴을 찾지 못했습니다: {SuccessTitleFontPath}");
        art.successTitleOutline = TmpOutlineMaterials.GetOrCreate(art.successTitleFont ? art.successTitleFont : art.titleFont,
            "Outline Ink", NicknameOutlineColor);

        art.levelUpStarLarge = Load("WorkbenchLevelUpStarLarge");
        art.levelUpStar = Load("WorkbenchLevelUpStar");
        art.levelUpRow = Load("WorkbenchLevelUpRow");
        art.levelUpCostPill = Load("WorkbenchLevelUpCostPill");
        art.levelUpButtonCost = Load("WorkbenchLevelUpButtonCost");
        art.levelUpLock = Load("WorkbenchLevelUpLock");

        art.popupFrame = Load("WorkbenchPopupFrame");
        art.popupHeader = Load("WorkbenchPopupHeader");
        art.popupClose = Load("WorkbenchPopupClose");
        art.difficultyCards = new[]
        {
            Load("WorkbenchDifficultyCardEasy"), Load("WorkbenchDifficultyCardNormal"), Load("WorkbenchDifficultyCardHard")
        };
        // 공용 버튼은 미니게임 결과 팝업(ResultPopupSetup)이 쓰는 그림을 그대로 쓴다.
        art.commonButton = AssetDatabase.LoadAssetAtPath<Sprite>(CommonButtonPath);
        if (!art.commonButton) Debug.LogWarning($"[WorkbenchHomeArtSetup] 공용 버튼 그림을 찾지 못했습니다: {CommonButtonPath}");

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
            BuildSilhouetteAndGlow(path, ref portrait);
            art.portraits.Add(portrait);
        }
        art.portraits.Sort((a, b) => a.relicId.CompareTo(b.relicId));
        art.cardVignette = BuildVignette();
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

    /// <summary>
    /// 원본 PNG에서 구멍을 메운 검은 실루엣과 그 뒤에 깔 흰 빛 그림을 만들어 PortraitSilhouette·PortraitGlow 폴더에 저장하고 스프라이트로 가져온다.
    /// 빛은 실루엣에서 번지게 해 이음매 자리에 빛이 새지 않게 한다.
    /// </summary>
    /// <returns>원본을 읽지 못하면(LFS 포인터 등) 경고하고 false. 그때 두 그림은 비워 둔다.</returns>
    private static bool BuildSilhouetteAndGlow(string path, ref WorkbenchHomeArt.Portrait portrait)
    {
        portrait.silhouette = null;
        portrait.glow = null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Color32[] silhouette = texture.LoadImage(File.ReadAllBytes(path))
                ? WorkbenchHomeArt.BuildSilhouette(texture.GetPixels32(), texture.width, texture.height)
                : null;
            if (silhouette == null)
            {
                Debug.LogWarning($"[WorkbenchHomeArtSetup] 실루엣과 빛을 만들지 못했습니다: {path}");
                return false;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            portrait.silhouette = SavePng(SilhouetteFolder, $"{name}_Silhouette.png", texture.width, texture.height, silhouette);
            Color32[] glow = WorkbenchHomeArt.BuildGlow(silhouette, texture.width, texture.height, out int width, out int height);
            portrait.glow = SavePng(GlowFolder, $"{name}_Glow.png", width, height, glow);
            return true;
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    /// <summary>픽셀을 PNG로 저장하고(같은 경로면 덮어써 GUID를 지킨다) 스프라이트로 가져온다. 폴더가 없으면 만든다.</summary>
    private static Sprite SavePng(string folder, string fileName, int width, int height, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels);
            texture.Apply();
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(ArtFolder, Path.GetFileName(folder));
            string path = $"{folder}/{fileName}";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    /// <summary>
    /// 흐려짐·재봉인 카드에 얹는 비네트 PNG를 만들어(이미 있으면 같은 경로에 덮어써 GUID를 지킨다) 스프라이트로 가져온다.
    /// </summary>
    private static Sprite BuildVignette()
    {
        Color32[] pixels = WorkbenchHomeArt.BuildVignette(VignetteSize, WorkbenchHomeArt.VignetteInner,
            WorkbenchHomeArt.VignetteOuter);
        var texture = new Texture2D(VignetteSize, VignetteSize, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(VignettePath, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(VignettePath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    /// <summary>
    /// 아틀라스 여백을 다 쓰는 외곽선 재질. 굵기 표 값을 0으로 두어 두께와 키움을 여백 끝(4텍셀)까지 쓸 수 있게 한다.
    /// 이미 있으면 두께는 그대로 두고 굵기 표 값만 맞춘다.
    /// </summary>
    private static Material FullPaddingOutline(TMP_FontAsset font, string suffix, Color color, float thickness)
    {
        Material material = TmpOutlineMaterials.GetOrCreate(font, suffix, color, thickness, thickness);
        if (!material) return null;
        material.SetFloat(ShaderUtilities.ID_WeightNormal, 0);
        material.SetFloat(ShaderUtilities.ID_WeightBold, 0);
        ShaderUtilities.UpdateShaderRatios(material);
        EditorUtility.SetDirty(material);
        return material;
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
