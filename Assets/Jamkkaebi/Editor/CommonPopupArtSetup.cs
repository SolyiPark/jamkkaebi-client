using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 공용 팝업 그림 묶음(<see cref="CommonPopupArt"/>)을 만들어 채우고, 그것을 쓰는 화면의 그림 묶음에 잇는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>틀·제목 띠·X는 Art/Common/Popup, 공용 버튼은 미니게임 결과 팝업의 Art/Common/ResultPanel/ResultButton을 쓴다.</item>
/// <item>제목 띠 글자는 국립박물관문화재단클래식 Bold에 상단 바 닉네임과 같은 #303030 외곽선이다(작업대의 「정화 성공」과 같은 재질).</item>
/// <item>작업대 그림 묶음(WorkbenchHomeArt)과 홈 아이콘 그림 묶음(HomeHudArt)이 있으면 둘 다 이 자산을 가리키게 한다. 씬은 바꾸지 않는다.</item>
/// <item>여러 번 실행해도 결과가 같다. 작업대·홈 그림 메뉴도 이 도구를 부른다.</item>
/// </list>
/// </remarks>
public static class CommonPopupArtSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/CommonPopupArt.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Common/Popup";
    private const string ButtonPath = "Assets/Jamkkaebi/Art/Common/ResultPanel/ResultButton.png";
    private const string JeongseongIconPath = "Assets/Jamkkaebi/Art/Home/Gacha/GachaPopupHeart.png";
    private const string WorkbenchArtPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string HomeArtPath = "Assets/Jamkkaebi/Configuration/HomeHudArt.asset";
    private const string FontFolder = "Assets/Jamkkaebi/Fonts/TMP";
    private const string TitleFontPath = FontFolder + "/MuseumCulturalFoundationClassic-Bold SDF.asset";
    private const string NameFontPath = FontFolder + "/KingSejongInstitute-Bold SDF.asset";
    private const string BodyFontPath = FontFolder + "/Pretendard-Medium SDF.asset";
    private static readonly Color TitleOutlineColor = new Color32(48, 48, 48, 255); // #303030, ShellBarsSetup.Ink

    [MenuItem("Jamkkaebi/UI/Build Common Popup Art")]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Common Popup Art", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        CommonPopupArt art = Build();

        var workbench = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(WorkbenchArtPath);
        if (workbench && workbench.popup != art)
        {
            Undo.RecordObject(workbench, "Build Common Popup Art");
            workbench.popup = art;
            EditorUtility.SetDirty(workbench);
            AssetDatabase.SaveAssetIfDirty(workbench);
        }
        var home = AssetDatabase.LoadAssetAtPath<HomeHudArt>(HomeArtPath);
        if (home && home.Popup != art)
        {
            Undo.RecordObject(home, "Build Common Popup Art");
            home.ConfigurePopup(art);
            EditorUtility.SetDirty(home);
            AssetDatabase.SaveAssetIfDirty(home);
        }
        Debug.Log($"[CommonPopupArtSetup] {AssetPath}을 채우고 작업대·홈 그림 묶음에 연결했습니다.");
    }

    /// <summary>공용 팝업 그림 묶음을 만들거나 찾아 채우고 저장한다.</summary>
    public static CommonPopupArt Build()
    {
        UiArtTextureImporter.Apply();   // 틀·제목 띠의 9-slice 테두리

        var art = AssetDatabase.LoadAssetAtPath<CommonPopupArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<CommonPopupArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Build Common Popup Art");
        art.ConfigureSprites(Load($"{ArtFolder}/PopupFrame.png"), Load($"{ArtFolder}/PopupHeader.png"),
            Load($"{ArtFolder}/PopupClose.png"), Load(ButtonPath));
        art.ConfigureIcons(Load(JeongseongIconPath));

        TMP_FontAsset titleFont = LoadFont(TitleFontPath);
        TMP_FontAsset nameFont = LoadFont(NameFontPath);
        Material titleOutline = TmpOutlineMaterials.GetOrCreate(titleFont ? titleFont : nameFont, "Outline Ink", TitleOutlineColor);
        art.ConfigureFonts(titleFont, titleOutline, nameFont, LoadFont(BodyFontPath));
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        return art;
    }

    private static Sprite Load(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) Debug.LogWarning($"[CommonPopupArtSetup] 팝업 그림을 찾지 못했습니다: {path}");
        return sprite;
    }

    private static TMP_FontAsset LoadFont(string path)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (!font) Debug.LogWarning($"[CommonPopupArtSetup] 글꼴을 찾지 못했습니다: {path}");
        return font;
    }
}
