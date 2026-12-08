using UnityEditor;
using UnityEngine;

/// <summary>
/// 셸(상단 바·하단 탭), 작업대 화면, 홈 화면 아이콘, 공용 팝업, 도감 카드 그림을 UI 스프라이트로 가져온다.
/// PSD에서 1080×2400 기준 크기 그대로 내보낸 그림이라 줄이지 않고, 밉맵 없이 가장자리를 늘이지 않는다(크게 줄여 그리는 몇 그림만 밉맵을 쓴다).
/// </summary>
/// <remarks>
/// 이 설정을 한 번 적용한 그림은 userData에 표시를 남긴다. 표시가 있으면 다시 덮어쓰지 않아 인스펙터에서 바꾼 값을 지킨다.
/// 이 스크립트가 컴파일되기 전에 먼저 가져온 그림은 표시가 없으므로, 다음에 다시 가져올 때(<see cref="Apply"/>) 적용된다.
/// </remarks>
public sealed class UiArtTextureImporter : AssetPostprocessor
{
    public const string Marker = "jamkkaebi-ui-art-v1";
    private static readonly string[] Folders =
    {
        "Assets/Jamkkaebi/Art/Shell/", "Assets/Jamkkaebi/Art/Workbench/", "Assets/Jamkkaebi/Art/Home/",
        "Assets/Jamkkaebi/Art/Common/Popup/", "Assets/Jamkkaebi/Art/Collection/"
    };

    // 9-slice로 늘이는 그림의 테두리(왼쪽, 아래, 오른쪽, 위). 모서리 장식이 150px 안팎이라 여유를 둔다.
    private const string PanelPath = "Assets/Jamkkaebi/Art/Workbench/WorkbenchPanel.png";
    private static readonly Vector4 PanelBorder = new Vector4(160, 10, 160, 160);
    // 작업대 도깨비 상세의 정보 패널(909×642, 위아래 가운데가 볼록). 상세 화면은 원래 크기 그대로(Simple) 그리고,
    // 설정창은 볼록한 곳과 둥근 모서리(위아래 110)를 지키며 세로로 늘인다. 좌우는 늘이지 않지만 모서리를 지키도록 60을 둔다.
    private const string DetailPanelPath = "Assets/Jamkkaebi/Art/Workbench/WorkbenchDetailPanel.png";
    private static readonly Vector4 DetailPanelBorder = new Vector4(60, 110, 60, 110);
    // 친밀도 게이지 채움(493×39, 양 끝이 반원). 친밀도만큼 가로로 늘이고 줄여도 양 끝의 반원(반지름 약 19.5)을 지킨다.
    private const string IntimacyFillPath = "Assets/Jamkkaebi/Art/Workbench/WorkbenchIntimacyFill.png";
    private static readonly Vector4 IntimacyFillBorder = new Vector4(20, 0, 20, 0);
    // 공용 팝업 틀(220×220)과 그 위쪽 어두운 제목 띠(220×150). 둥근 모서리와 겹 테두리(72)를 지키며 팝업 크기로 늘인다.
    // 제목 띠는 아래가 곧게 잘려 있어 아래 테두리가 없다.
    private const string PopupFramePath = "Assets/Jamkkaebi/Art/Common/Popup/PopupFrame.png";
    private static readonly Vector4 PopupFrameBorder = new Vector4(72, 72, 72, 72);
    private const string PopupHeaderPath = "Assets/Jamkkaebi/Art/Common/Popup/PopupHeader.png";
    private static readonly Vector4 PopupHeaderBorder = new Vector4(72, 0, 72, 72);

    // 프로필 바의 정성 알약(185×73). 왼쪽 끝 반원과 하트(x 16~76)를 왼쪽 테두리에, 오른쪽 끝 반원(반지름 약 36)을 오른쪽 테두리에 두고
    // 가운데의 평평한 반투명 띠만 가로로 늘인다. 네 자리 숫자가 들어가게 넓혀 그린다.
    private const string JeongseongPillPath = "Assets/Jamkkaebi/Art/Shell/ShellJeongseongPill.png";
    private static readonly Vector4 JeongseongPillBorder = new Vector4(80, 0, 37, 0);

    // 흰 알약 버튼(미니게임 결과 팝업의 ResultButton, 325×114, 양 끝 반원). 친구 탭은 이 그림을 줄 너비·버튼 너비로 늘이고,
    // 경계를 높이의 절반(57)으로 두어 Image.pixelsPerUnitMultiplier로 반원 크기를 맞춘다. 원래 크기로 그리는 곳(Simple)은 그대로다.
    private const string ResultButtonPath = "Assets/Jamkkaebi/Art/Common/ResultPanel/ResultButton.png";
    private static readonly Vector4 ResultButtonBorder = new Vector4(57, 57, 57, 57);

    // 정령 카드 바탕(274×274, 모서리 반지름 약 30). 세로로 긴 카드(278×370)로 늘여도 둥근 모서리를 지킨다.
    private const string CardBasePath = "Assets/Jamkkaebi/Art/Workbench/WorkbenchCardBase.png";
    private static readonly Vector4 CardBaseBorder = new Vector4(40, 40, 40, 40);

    // 전시관에 작게 놓는 유물·받침대 그림(긴 변 512). 화면에서 100px 안팎으로 줄여 그리므로 밉맵을 쓴다.
    private const string RelicFolder = "Assets/Jamkkaebi/Art/Home/Placement/Relics/";

    // 원본보다 훨씬 작게 그려 가는 선이 끊겨 보이는 그림. 밉맵을 켜고 밉맵 사이도 섞어(Trilinear) 줄였을 때 선을 이어 보이게 한다.
    // 完 도장은 512px 그림을 65 크기로, 연필 아이콘은 512px 그림을 36 크기로 그린다.
    private static readonly string[] MipmappedPaths =
    {
        "Assets/Jamkkaebi/Art/Workbench/WorkbenchStampDone.png",
        "Assets/Jamkkaebi/Art/Workbench/WorkbenchIconPencil.png"
    };

    private void OnPreprocessTexture()
    {
        if (!IsTarget(assetPath)) return;
        var importer = (TextureImporter)assetImporter;
        if (importer.userData == Marker) return;
        Configure(importer, assetPath);
    }

    /// <summary>대상 폴더의 그림 가운데 아직 설정하지 않은 것을 다시 가져온다. 화면을 짓는 메뉴가 먼저 부른다.</summary>
    public static void Apply()
    {
        ApplyMipmaps();
        ApplyBorders();
        foreach (string folder in Folders)
        {
            string trimmed = folder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(trimmed)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { trimmed }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.userData != Marker)
                {
                    Configure(importer, path);
                    importer.SaveAndReimport();
                }
            }
        }
    }

    /// <summary>
    /// 밉맵을 써야 하는 그림이 이미 밉맵 없이 가져와져 있으면(표시가 있어 위 설정이 다시 적용되지 않는 경우) 밉맵만 켜서 다시 가져온다.
    /// </summary>
    private static void ApplyMipmaps()
    {
        foreach (string path in MipmappedPaths)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            if (importer.mipmapEnabled && importer.filterMode == FilterMode.Trilinear) continue;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.SaveAndReimport();
        }
    }

    /// <summary>
    /// 9-slice 테두리가 있어야 하는 그림이 테두리 없이 가져와져 있으면(이 설정보다 먼저 가져와 표시가 남은 경우) 테두리만 맞춰 다시 가져온다.
    /// </summary>
    private static void ApplyBorders()
    {
        var paths = new System.Collections.Generic.List<string>
            {
                PanelPath, IntimacyFillPath, PopupFramePath, PopupHeaderPath, CardBasePath, JeongseongPillPath, DetailPanelPath,
                ResultButtonPath
            };
        foreach (string path in paths)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            Vector4 border = BorderOf(path);
            if (importer.spriteBorder == border) continue;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }
    }

    private static Vector4 BorderOf(string path) =>
        path == PanelPath ? PanelBorder
        : path == IntimacyFillPath ? IntimacyFillBorder
        : path == PopupFramePath ? PopupFrameBorder
        : path == PopupHeaderPath ? PopupHeaderBorder
        : path == CardBasePath ? CardBaseBorder
        : path == JeongseongPillPath ? JeongseongPillBorder
        : path == DetailPanelPath ? DetailPanelBorder
        : path == ResultButtonPath ? ResultButtonBorder
        : Vector4.zero;

    private static bool IsMipmapped(string path) =>
        System.Array.IndexOf(MipmappedPaths, path) >= 0 || path.StartsWith(RelicFolder);

    private static bool IsTarget(string path)
    {
        foreach (string folder in Folders)
            if (path.StartsWith(folder)) return true;
        return false;
    }

    private static void Configure(TextureImporter importer, string path)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100;
        bool mipmapped = IsMipmapped(path);
        importer.mipmapEnabled = mipmapped;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = mipmapped ? FilterMode.Trilinear : FilterMode.Bilinear;
        // 벽 그림은 세로 2400px이다. 기본 최대 크기(2048)면 줄어 흐려진다.
        importer.maxTextureSize = 4096;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings);
        importer.spriteBorder = BorderOf(path);
        importer.userData = Marker;
    }
}
