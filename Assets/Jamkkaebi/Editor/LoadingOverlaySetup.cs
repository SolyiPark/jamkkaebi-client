using Jamkkaebi.Scripts.UI.Common;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 공용 로딩 화면 프리팹(<c>Prefabs/UI/Resources/LoadingOverlay</c>)을 시안(Design/Jamkkaebi/UI/Common/Loading.psd)대로 만드는 에디터 도구입니다.
/// </summary>
/// <remarks>
/// 좌표는 1080×2400 기준이고, 도깨비와 문구는 화면 오른쪽 아래 모서리를 기준으로 놓습니다.
/// 도깨비 머티리얼은 없을 때만 만듭니다. 다시 만들어도 인스펙터에서 바꾼 물결 높이·개수·색은 그대로 남습니다.
/// </remarks>
public static class LoadingOverlaySetup
{
    // Assets/Jamkkaebi/Resources는 빌드 때 서버 주소를 잠깐 두는 곳(ServerAddressBuildStep, git 제외)이라 쓰지 않는다
    public const string PrefabPath = "Assets/Jamkkaebi/Prefabs/UI/Resources/" + LoadingOverlay.ResourcePath + ".prefab";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Common/Loading";
    public const string SpritePath = ArtFolder + "/LoadingDokkaebi.png";
    public const string MaterialPath = ArtFolder + "/LoadingDokkaebiWave.mat";
    public const string ShaderName = "Jamkkaebi/UI/WaveFill";
    public const string FontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Bold SDF.asset";
    private const int UiLayer = 5;

    /// <summary>캔버스 정렬 순서. 셸(0)과 미니게임(100)보다 위에 그린다.</summary>
    public const int SortingOrder = 1000;

    private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 2400f);
    // 시안 레이어 29는 검정, 불투명도 80%다. Photoshop은 감마 공간에서 섞어서 꽤 어둡다.
    // 이 프로젝트는 선형 색 공간이라 같은 80%가 훨씬 옅게 보이므로, 시안 화면과 비교해 같은 어둡기가 되는 값을 쓴다.
    private const float DesignDimAlpha = 0.8f;
    private const float LinearDimAlpha = 0.965f;
    // 시안 레이어 43은 174×186이고 화면 오른쪽에서 66, 아래에서 168 떨어져 있다.
    // 스프라이트는 사방에 투명 여백이 1px(시안 배율) 있어 176×188로 놓고, 가운데를 오른쪽 아래 모서리에서 (-153, 261)에 둔다.
    private static readonly Vector2 DokkaebiSize = new Vector2(176f, 188f);
    private static readonly Vector2 DokkaebiCenter = new Vector2(-153f, 261f);
    // 문구: 왕세종체 Bold(KingSejongInstitute-Bold) 62.5px, 흰색.
    // Photoshop 자간 -20은 1/1000em 단위라 1/100em 단위인 TMP에서는 -2다. 글자 모양의 가운데가 오른쪽 아래 모서리에서 (-183, 97.5)
    private const float MessageSize = 62.5f;
    private const float MessageSpacing = -2f;
    private static readonly Vector2 MessageCenter = new Vector2(-183f, 97.5f);
    private static readonly Vector2 MessageBox = new Vector2(420f, 100f);

    [MenuItem("Jamkkaebi/Loading/Build Loading Overlay")]
    public static void BuildMenu()
    {
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        if (exists && !EditorUtility.DisplayDialog("Loading Overlay",
                "로딩 화면 프리팹이 이미 있습니다. 시안대로 다시 만들까요?\n프리팹에서 직접 고친 내용은 사라집니다(도깨비 머티리얼은 그대로 둡니다).",
                "다시 만들기", "취소"))
            return;

        LoadingOverlay overlay = Build();
        if (overlay != null)
        {
            Selection.activeObject = overlay.gameObject;
            Debug.Log($"[LoadingOverlaySetup] 로딩 화면 프리팹을 만들었습니다: {PrefabPath}");
        }
    }

    /// <summary>스프라이트 설정과 머티리얼을 준비하고 프리팹을 만들어 저장한다(같은 경로면 GUID를 지키며 덮어쓴다).</summary>
    public static LoadingOverlay Build()
    {
        Sprite sprite = PrepareSprite();
        Material material = GetOrCreateMaterial();
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (sprite == null || material == null) return null;
        if (font == null) Debug.LogWarning($"[LoadingOverlaySetup] 글꼴을 찾지 못해 TMP 기본 글꼴로 만듭니다: {FontPath}");

        var root = new GameObject(LoadingOverlay.ResourcePath, typeof(RectTransform)) { layer = UiLayer };
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0f;   // 미니게임처럼 화면 너비에 맞춘다
        root.AddComponent<GraphicRaycaster>();
        var group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        var overlay = root.AddComponent<LoadingOverlay>();

        // 넘어가기 전 화면을 어둡게 덮고, 로딩 중에는 아래 화면의 UI가 눌리지 않게 한다
        Image dim = CreateImage("Dim", root.transform);
        Stretch(dim.rectTransform);
        float dimAlpha = PlayerSettings.colorSpace == ColorSpace.Linear ? LinearDimAlpha : DesignDimAlpha;
        dim.color = new Color(0f, 0f, 0f, dimAlpha);
        dim.raycastTarget = true;

        Image dokkaebi = CreateImage("Dokkaebi", root.transform);
        dokkaebi.sprite = sprite;
        dokkaebi.material = material;
        PlaceFromCorner(dokkaebi.rectTransform, DokkaebiCenter, DokkaebiSize);

        var message = CreateRect("Message", root.transform).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) message.font = font;
        message.fontSize = MessageSize;
        message.characterSpacing = MessageSpacing;
        message.color = Color.white;
        // 글자 모양의 위아래 가운데를 맞춘다. 시안의 위치를 글자 픽셀 범위로 쟀기 때문이다
        message.alignment = TextAlignmentOptions.Midline;
        message.textWrappingMode = TextWrappingModes.NoWrap;
        message.raycastTarget = false;
        message.text = LoadingOverlay.DefaultMessage;
        PlaceFromCorner(message.rectTransform, MessageCenter, MessageBox);

        var so = new SerializedObject(overlay);
        so.FindProperty("_canvas").objectReferenceValue = canvas;
        so.FindProperty("_group").objectReferenceValue = group;
        so.FindProperty("_dokkaebi").objectReferenceValue = dokkaebi;
        so.FindProperty("_message").objectReferenceValue = message;
        so.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(System.IO.Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved != null ? saved.GetComponent<LoadingOverlay>() : null;
    }

    /// <summary>
    /// 도깨비 실루엣을 UI 스프라이트로 가져온다. 셰이더가 그림 안의 위치로 물높이를 재므로 사각형 메시(Full Rect)로 두고, 크게 줄여 그리지 않으므로 밉맵은 끈다.
    /// </summary>
    private static Sprite PrepareSprite()
    {
        if (!(AssetImporter.GetAtPath(SpritePath) is TextureImporter importer))
        {
            Debug.LogError($"[LoadingOverlaySetup] 도깨비 실루엣 그림이 없습니다: {SpritePath}");
            return null;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }

    /// <summary>물결 셰이더 머티리얼을 돌려준다. 없으면 셰이더 기본값(시안의 물결 높이·개수)으로 만든다.</summary>
    private static Material GetOrCreateMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (existing != null) return existing;

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[LoadingOverlaySetup] 셰이더를 찾지 못했습니다: {ShaderName}");
            return null;
        }
        var material = new Material(shader);
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image CreateImage(string name, Transform parent)
    {
        var image = CreateRect(name, parent).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>화면 오른쪽 아래 모서리에서 center만큼 떨어진 곳에 가운데를 맞춰 놓는다.</summary>
    private static void PlaceFromCorner(RectTransform rect, Vector2 center, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = center;
        rect.sizeDelta = size;
    }
}
