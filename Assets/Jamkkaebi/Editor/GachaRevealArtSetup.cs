using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 상자 팝업의 선택지 그림과 상자를 여는 연출·「도깨비 발견!」 화면의 그림 묶음(<see cref="GachaRevealArt"/>)을 만들어 채우고
/// 홈 아이콘 그림 묶음에 잇는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>상자·조각·실루엣·정성 칩·N 딱지는 시안 HomeGacha.psd에서, 팝업의 GachaPopup* 그림은 HomeGachaPopup_integrated.psd에서
/// 시안 크기 그대로 내보낸 Art/Home/Gacha의 그림이다.</item>
/// <item>도깨비 초상·시대 칩·닫기 버튼·정화 버튼은 작업대 그림 묶음(WorkbenchHomeArt)을 가리켜 함께 쓴다.</item>
/// <item>이름 글자는 세종학당체 Bold에 #2b2b2b 바깥 외곽선이다(시안 62.5pt에 5px).</item>
/// <item>홈 아이콘 그림 묶음(HomeHudArt)이 있으면 이 자산을 가리키게 한다. 씬은 바꾸지 않는다. 여러 번 실행해도 결과가 같다.</item>
/// </list>
/// </remarks>
public static class GachaRevealArtSetup
{
    public const string AssetPath = "Assets/Jamkkaebi/Configuration/GachaRevealArt.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Home/Gacha";
    private const string WorkbenchArtPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string HomeArtPath = "Assets/Jamkkaebi/Configuration/HomeHudArt.asset";
    private const string NameFontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Bold SDF.asset";
    private static readonly Color NameOutlineColor = new Color32(43, 43, 43, 255);   // #2b2b2b
    // 시안 62.5pt에 5px. 글자 크기와 함께 줄고 느는 TMP 외곽선 두께로 옮긴 값이다.
    private const float NameOutline = .32f;

    [MenuItem("Jamkkaebi/Home/Build Gacha Reveal Art")]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Gacha Reveal Art", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        GachaRevealArt art = Build();
        var home = AssetDatabase.LoadAssetAtPath<HomeHudArt>(HomeArtPath);
        if (home && home.Reveal != art)
        {
            Undo.RecordObject(home, "Build Gacha Reveal Art");
            home.ConfigureReveal(art);
            EditorUtility.SetDirty(home);
            AssetDatabase.SaveAssetIfDirty(home);
        }
        Debug.Log($"[GachaRevealArtSetup] {AssetPath}을 채우고 홈 아이콘 그림 묶음에 연결했습니다.");
    }

    /// <summary>상자 연출 그림 묶음을 만들거나 찾아 채우고 저장한다.</summary>
    public static GachaRevealArt Build()
    {
        UiArtTextureImporter.Apply();   // Art/Home 아래 그림을 UI 스프라이트로

        var art = AssetDatabase.LoadAssetAtPath<GachaRevealArt>(AssetPath);
        if (!art)
        {
            art = ScriptableObject.CreateInstance<GachaRevealArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        Undo.RecordObject(art, "Build Gacha Reveal Art");
        art.ConfigureCrystal(Load("GachaCrystal"), Load("GachaCrystalTop"), Load("GachaCrystalBottom"), Load("GachaSilhouette"));
        art.ConfigurePopup(Load("GachaPopupGift"), Load("GachaPopupCart"), Load("GachaPopupGiftLabel"), Load("GachaPopupBuyLabel"),
            Load("GachaPopupGiftSmall"), Load("GachaPopupHeart"));

        var nameFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NameFontPath);
        if (!nameFont) Debug.LogWarning($"[GachaRevealArtSetup] 이름 글꼴을 찾지 못했습니다: {NameFontPath}");
        var workbench = AssetDatabase.LoadAssetAtPath<WorkbenchHomeArt>(WorkbenchArtPath);
        if (!workbench) Debug.LogWarning($"[GachaRevealArtSetup] 작업대 그림 묶음을 찾지 못했습니다: {WorkbenchArtPath}");
        art.ConfigureResult(Load("GachaJeongseongChip"), Load("GachaNewBadge"),
            TmpOutlineMaterials.GetOrCreateFullPadding(nameFont, "Outline Name", NameOutlineColor, NameOutline), workbench);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        return art;
    }

    private static Sprite Load(string name)
    {
        string path = $"{ArtFolder}/{name}.png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) Debug.LogWarning($"[GachaRevealArtSetup] 상자 그림을 찾지 못했습니다: {path}");
        return sprite;
    }
}
