using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 홈 배치 모드의 그림 묶음(<see cref="ArrangeModeArt"/>)을 만들어 Art/Home/Placement의 그림으로 채우는 에디터 도구.
/// 홈 시안 적용 메뉴(<see cref="HomeScreenSetup"/>)가 부른다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>서랍 판·손잡이·탭·카드 바탕·이름표 띠·건물 카드는 작업대 그림 묶음(WorkbenchHomeArt)의 것을 그대로 쓴다.</item>
/// <item>동그란 메뉴의 고리·버튼·아이콘은 작업대에 같은 그림이 없어 시안 HomeArrange.psd의 벡터 도형을 같은 크기로 다시 그린 그림이다.</item>
/// <item>뒤로 가기 화살표(PlacementBack)는 사용자가 준 블록 화살표 모양으로 그린 그림이다(흰 면, #303030 외곽선).</item>
/// <item>유물 그림은 받은 원본을 투명 여백을 잘라 긴 변 512로 줄인 것이다. 파일 이름의 번호가 relicId(서버 시드 순서)다.</item>
/// <item>친구 방문 화면도 받침대를 같은 그림으로 그리도록 전시 표현 카탈로그(ExhibitionVisualCatalog)에 이 묶음을 넣는다.</item>
/// <item>여러 번 실행해도 결과가 같다.</item>
/// </list>
/// </remarks>
public static class ArrangeModeArtSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/ArrangeModeArt.asset";
    private const string VisualCatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Home/Placement";
    private const string RelicFolder = ArtFolder + "/Relics";
    // 시안의 글자(제목·탭·이름)는 모두 세종학당체 Bold다.
    // 카드 이름표의 시대별 띠·외곽선은 작업대 정령 카드의 것을 그대로 쓴다.
    private const string WorkbenchArtPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string FontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Bold SDF.asset";
    private static readonly Color TitleOutlineColor = new Color32(48, 48, 48, 255); // #303030, 공용 팝업 제목과 같은 먹색
    // 탭 글자 외곽선: 작업대 목록 탭 글자 그림(WorkbenchListLabel*)의 외곽선 색. 고른 탭·고르지 않은 탭 테두리 색과 같다.
    private static readonly Color TabOnOutlineColor = new Color32(64, 58, 56, 255);   // #403A38
    private static readonly Color TabOffOutlineColor = new Color32(108, 98, 94, 255); // #6C625E

    // relicId 순서(1~9). 작업대 유물 목록(WorkbenchRelicSeed)과 같다.
    private static readonly string[] RelicFiles =
    {
        "Relic01_TurtleWaterDropper", "Relic02_GiltBronzeIncenseBurner", "Relic03_FrogClayFigure",
        "Relic04_CeladonPomegranateDropper", "Relic05_InlaidCeladonMaebyeong", "Relic06_MotherOfPearlLacquer",
        "Relic07_PhoenixHairpin", "Relic08_Mapae", "Relic09_CatAndSparrow"
    };

    // 받침대 위 유물 그림 크기 배율(relicId 순서, 기본 상자는 칸 너비의 0.6×0.66).
    // 2026-12-06 사용자가 준 배치 화면 시안 일곱 장에서 유물 높이를 칸 너비에 대한 비로 재어 맞췄다:
    // 거북이 연적 0.30, 개구리 토우 0.28, 석류 연적 0.45, 나전칠기 0.32, 봉 뒤꽂이 0.37, 마패 0.52, 묘작도 0.74.
    // 금동대향로(2)·매병(5)은 시안에 없어 1(매병은 HomeArrange.psd의 기준 유물)로 둔다.
    private static readonly float[] RelicScales = { .65f, 1, .7f, .7f, 1, .8f, .85f, .8f, 1.15f };

    /// <summary>배치 모드 그림 묶음을 만들거나 찾아 채우고 저장한다. 그림은 미리 UI 스프라이트로 가져와 있어야 한다.</summary>
    public static ArrangeModeArt Build()
    {
        var art = AssetDatabase.LoadAssetAtPath<ArrangeModeArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<ArrangeModeArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Build Arrange Mode Art");
        var relics = new Sprite[RelicFiles.Length];
        for (int i = 0; i < relics.Length; i++) relics[i] = Load(RelicFolder, RelicFiles[i]);
        art.ConfigureRelics(Load(RelicFolder, "RelicPedestal"), relics, RelicScales);
        art.ConfigureMenu(Load(ArtFolder, "PlacementRing"), Load(ArtFolder, "PlacementButton"), Load(ArtFolder, "PlacementIconConfirm"),
            Load(ArtFolder, "PlacementIconCancel"), Load(ArtFolder, "PlacementIconRotate"), Load(ArtFolder, "PlacementIconRecall"));
        art.ConfigureBack(Load(ArtFolder, "PlacementBack"));
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (!font) Debug.LogWarning($"[ArrangeModeArtSetup] 글꼴을 찾지 못했습니다: {FontPath}");
        art.ConfigureFonts(font, TmpOutlineMaterials.GetOrCreate(font, "Outline Ink", TitleOutlineColor),
            TmpOutlineMaterials.GetOrCreate(font, "Outline TabOn", TabOnOutlineColor),
            TmpOutlineMaterials.GetOrCreate(font, "Outline TabOff", TabOffOutlineColor));
        var workbench = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(WorkbenchArtPath);
        if (!workbench) Debug.LogWarning($"[ArrangeModeArtSetup] 작업대 그림 묶음을 찾지 못했습니다: {WorkbenchArtPath}");
        art.ConfigureWorkbench(workbench);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        LinkVisitCatalog(art);
        return art;
    }

    /// <summary>친구 방문 화면이 받침대를 그릴 수 있게 전시 표현 카탈로그에 그림 묶음을 넣는다. 이미 같으면 저장하지 않는다.</summary>
    private static void LinkVisitCatalog(ArrangeModeArt art)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(VisualCatalogPath);
        if (!catalog)
        {
            Debug.LogWarning($"[ArrangeModeArtSetup] 전시 표현 카탈로그를 찾지 못했습니다: {VisualCatalogPath}");
            return;
        }
        if (catalog.PedestalArt == art) return;
        Undo.RecordObject(catalog, "Link Pedestal Art");
        catalog.SetPedestalArt(art);
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
    }

    private static Sprite Load(string folder, string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{name}.png");
        if (!sprite) Debug.LogWarning($"[ArrangeModeArtSetup] 그림을 찾지 못했습니다: {folder}/{name}.png");
        return sprite;
    }
}
