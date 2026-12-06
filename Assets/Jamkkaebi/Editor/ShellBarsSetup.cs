using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 셸 씬(UIPrototype)의 상단 프로필 바와 하단 탭 줄을 시안(Design/Jamkkaebi/UI/Workbench/Workbench.psd)대로 다시 짓는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>좌표는 1080×2400 시안 기준이고 왼쪽 위가 원점이다. 셸 캔버스는 너비를 1080에 맞추므로 시안의 px이 캔버스 단위와 같다.</item>
/// <item>두 바의 자식은 지우고 새로 만든다. ProfileBar의 source와 TabHost의 다른 연결은 그대로 둔다. 탭 버튼은 실행할 때 TabHost가 짓는다.</item>
/// <item>공유 기록(SharedRecords)에 봉인 매개체 목록이 비어 있으면 잇는다. 프로필 그림 뒤에 고른 도깨비의 매개체 타일을 깔 때 쓴다.</item>
/// <item>탭 설정(MainTabs)에 탭 아이콘을 넣는다. 바 겹침·그라데이션은 아직 아무 탭에도 켜지 않았을 때만 작업대에 켠다.
/// 그 뒤에 MainTabs에서 바꾼 값은 다시 실행해도 덮어쓰지 않는다.</item>
/// <item>셸 씬이 열려 있으면 고치고 저장하지 않은 채 둔다(실행 뒤 저장한다). 열려 있지 않으면 잠깐 열어 고치고 저장한다.</item>
/// </list>
/// </remarks>
public static class ShellBarsSetup
{
    private const string ScenePath = "Assets/Jamkkaebi/Scenes/UIPrototype.unity";
    private const string CatalogPath = "Assets/Jamkkaebi/Configuration/MainTabs.asset";
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Shell";
    private const string FontFolder = "Assets/Jamkkaebi/Fonts/TMP";
    private const string TitleFontPath = FontFolder + "/KingSejongInstitute-Bold SDF.asset";
    private const string BodyFontPath = FontFolder + "/Pretendard-Medium SDF.asset";
    private const string SealMediumCatalogPath = "Assets/Jamkkaebi/ScriptableObjects/SealMediums/SealMediumCatalog.asset";

    public const float HeaderHeight = 250;
    public const float ToolbarHeight = 264;
    public const float IconScale = 0.85f;
    private const float DesignWidth = 1080;

    // 정성 알약. 숫자 칸은 하트(x 76까지) 오른쪽 86부터 오른쪽 여백 18 앞까지다.
    // 넓이 225 = 86 + 네 자리 숫자 "9,999"(Pretendard SemiBold 42에서 약 118) + 여유 3 + 18.
    private const float JeongseongPillWidth = 225;
    private const float JeongseongPillLeft = 919 - JeongseongPillWidth;   // 오른쪽 끝(919)은 시안 그대로
    private const float JeongseongTextLeft = 86;
    private const float JeongseongRightPadding = 18;
    private const float IdentityGap = 16;                                // 닉네임 줄과 정성 알약 사이

    private static readonly Color Ink = new Color32(48, 48, 48, 255);         // #303030
    private static readonly Color StreakInk = new Color32(0, 60, 95, 255);    // #003c5f

    // 탭 ID별 아이콘 그림. 그림에 탭 이름이 함께 그려져 있다.
    private static readonly (string id, string sprite)[] TabIcons =
    {
        ("Home", "ShellTabExhibition"), ("Workbench", "ShellTabWorkbench"),
        ("Collection", "ShellTabCollection"), ("Friends", "ShellTabFriends")
    };
    // 처음 한 번 바 겹침·그라데이션을 켤 탭.
    private const string DefaultOverlayTab = "Workbench";

    [MenuItem("Jamkkaebi/Shell/Build Top Bar And Tabs")]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Shell Bars", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        UiArtTextureImporter.Apply();
        FontWeightSetup.Setup();   // 정성·연속 일수 숫자의 SemiBold·Bold 굵기가 대표 에셋(Medium)에 연결되어 있어야 한다
        bool needsSave = EditorSceneAccess.Edit(ScenePath, Build);
        Debug.Log(needsSave
            ? "[ShellBarsSetup] 상단 바와 하단 탭을 다시 지었습니다. 열려 있는 셸 씬을 저장해주세요."
            : "[ShellBarsSetup] 상단 바와 하단 탭을 다시 짓고 셸 씬을 저장했습니다.");
    }

    private static bool Build(Scene scene)
    {
        TabHost host = Find<TabHost>(scene);
        if (host == null || host.profileBar == null || host.toolbar == null || host.toolbar.parent == null || host.viewport == null)
        {
            EditorUtility.DisplayDialog("Shell Bars", "셸 씬에서 TabHost와 프로필 바·하단 탭·뷰포트 연결을 찾지 못했습니다.", "확인");
            return false;
        }

        TabCatalog catalog = host.catalog ? host.catalog : AssetDatabase.LoadAssetAtPath<TabCatalog>(CatalogPath);

        BuildProfileBar(host, catalog ? catalog.font : null);
        Image shade = BuildToolbar(host);

        var hostSo = new SerializedObject(host);
        hostSo.FindProperty("headerHeight").floatValue = HeaderHeight;
        hostSo.FindProperty("toolbarHeight").floatValue = ToolbarHeight;
        hostSo.FindProperty("iconScale").floatValue = IconScale;
        hostSo.FindProperty("toolbarShade").objectReferenceValue = shade;
        hostSo.ApplyModifiedProperties();

        // 뷰포트는 화면 전체다. 실행 중에도 TabHost가 맞추지만 편집 화면도 같게 둔다.
        Undo.RecordObject(host.viewport, "Build Shell Bars");
        host.viewport.offsetMin = Vector2.zero;
        host.viewport.offsetMax = Vector2.zero;

        if (catalog) ConfigureCatalog(catalog);
        ConnectSealMediums(scene);
        return true;
    }

    /// <summary>프로필 그림 바탕(봉인 매개체 타일)을 찾을 목록을 공유 기록에 잇는다. 이미 이어져 있으면 그대로 둔다.</summary>
    private static void ConnectSealMediums(Scene scene)
    {
        SharedRecords records = Find<SharedRecords>(scene);
        if (records == null) return;
        var so = new SerializedObject(records);
        SerializedProperty property = so.FindProperty("_sealMediums");
        if (property == null || property.objectReferenceValue) return;
        var mediums = AssetDatabase.LoadAssetAtPath<Jamkkaebi.Scripts.Gameplay.Minigame.Presentation.SealMediumCatalog>(SealMediumCatalogPath);
        if (!mediums)
        {
            Debug.LogWarning($"[ShellBarsSetup] 봉인 매개체 목록을 찾지 못했습니다: {SealMediumCatalogPath}");
            return;
        }
        property.objectReferenceValue = mediums;
        so.ApplyModifiedProperties();
    }

    // ---------- 상단 프로필 바 ----------

    /// <summary>프로필 그림·닉네임·연속 일수·정성·설정 버튼을 짓고 ProfileBar에 연결한다.</summary>
    private static void BuildProfileBar(TabHost host, Font panelFont)
    {
        GameObject bar = host.profileBar;
        var rect = (RectTransform)bar.transform;
        Undo.RecordObject(rect, "Build Top Bar");
        rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 1);
        rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0, HeaderHeight);

        // 바탕은 보이지 않지만 누르기를 받아 바 아래 탭 화면으로 입력이 가지 않게 한다.
        Image background = bar.GetComponent<Image>();
        if (!background) background = Undo.AddComponent<Image>(bar);
        Undo.RecordObject(background, "Build Top Bar");
        background.sprite = null; background.color = Color.clear; background.raycastTarget = true;
        ClearChildren(bar.transform);

        ProfileBar profile = bar.GetComponent<ProfileBar>();
        if (!profile) profile = Undo.AddComponent<ProfileBar>(bar);

        var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
        var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath);

        // 프로필 그림: 물결무늬 원판(디자인 UI/Common/Tab/profile.png, 196×196) 위에 작은 원을 두고,
        // 그 원 모양으로 잘라 매개체 타일 바탕과 도깨비 그림을 올린다. 두 원은 시안의 같은 중심(131.5, 126.5)을 쓴다.
        // 안쪽 원은 시안의 타원(52, 47, 159×159)이고, 원판의 회색 선(반지름 약 91) 안쪽에 무늬 띠가 남는다.
        Image ring = NewImage("Avatar Ring", bar.transform, LoadSprite("ShellAvatarRing"));
        PlaceLeft(ring.rectTransform, 33.5f, 28.5f, 196, 196);
        Image frame = NewImage("Avatar Frame", bar.transform, LoadSprite("ShellAvatarMask"));
        PlaceLeft(frame.rectTransform, 52, 47, 159, 159);
        Undo.AddComponent<Mask>(frame.gameObject).showMaskGraphic = false;
        // 바탕: 고른 도깨비의 봉인 매개체 타일. 계정이 없으면 시안의 안개 타일을 그대로 둔다.
        Image backdrop = NewImage("Avatar Backdrop", frame.transform, LoadSprite("ShellAvatarInner"));
        PlaceLeft(backdrop.rectTransform, -7, -3, 172, 172);
        Image avatar = NewImage("Avatar", frame.transform, null);
        PlaceLeft(avatar.rectTransform, -9, 9, 177, 163);
        avatar.preserveAspect = true;

        // 닉네임·불꽃·연속 일수를 한 줄로 잇는다. 닉네임이 길면 줄여서 말줄임표로 자른다.
        RectTransform row = NewRect("Identity", bar.transform);
        // 오른쪽 끝은 정성 알약의 왼쪽 끝에서 간격만큼 띄운다. 알약이 넓어지면 닉네임 줄이 그만큼 짧아진다.
        PlaceLeft(row, 238, 98, JeongseongPillLeft - IdentityGap - 238, 64);
        var layout = Undo.AddComponent<HorizontalLayoutGroup>(row.gameObject);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.spacing = 6;
        layout.childControlWidth = true; layout.childControlHeight = false;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;

        TextMeshProUGUI nickname = NewText("Nickname", row, titleFont, 42, Color.white, TextAlignmentOptions.MidlineLeft);
        nickname.rectTransform.sizeDelta = new Vector2(120, 64);
        nickname.fontSharedMaterial = TmpOutlineMaterials.GetOrCreate(titleFont, "Outline Ink", Ink) ?? nickname.fontSharedMaterial;
        nickname.text = "닉네임";

        Image flame = NewImage("Streak Flame", row, LoadSprite("ShellStreakFlame"));
        flame.rectTransform.sizeDelta = new Vector2(41, 58);
        flame.preserveAspect = true;
        Fixed(flame.gameObject, 41);

        TextMeshProUGUI streak = NewText("Streak", row, bodyFont, 43, StreakInk, TextAlignmentOptions.MidlineLeft);
        streak.rectTransform.sizeDelta = new Vector2(90, 64);
        streak.fontWeight = FontWeight.Bold;
        // 흰 테두리 바깥선은 기본값(0.4+0.45/2)과 같게 두고, 외곽선을 얇게·글자를 키워 남색 획을 굵게 보이게 한다.
        streak.fontSharedMaterial = TmpOutlineMaterials.GetOrCreate(bodyFont, "Outline White", Color.white, width: 0.3f, dilate: 0.475f) ?? streak.fontSharedMaterial;
        streak.text = "12";
        // 연속 일수가 닉네임 때문에 줄어들지 않게 최소 너비를 둔다(네 자리까지).
        Undo.AddComponent<LayoutElement>(streak.gameObject).minWidth = 100;

        // 정성: 반투명 알약 안의 하트 오른쪽에 숫자를 쓴다. 알약은 9-slice로 네 자리 숫자("9,999")가 들어가게 넓힌다.
        // 숫자는 오른쪽 정렬이라 자릿수가 늘면 왼쪽으로만 자란다. 알약도 오른쪽 끝이 고정(pivot 오른쪽)이다.
        Image pill = NewImage("Jeongseong", bar.transform, LoadSprite("ShellJeongseongPill"));
        pill.type = Image.Type.Sliced;
        PlaceRight(pill.rectTransform, JeongseongPillLeft, 94, JeongseongPillWidth, 73);
        TextMeshProUGUI jeongseong = NewText("Amount", pill.rectTransform, bodyFont, 42, Ink, TextAlignmentOptions.MidlineRight);
        RectTransform amount = jeongseong.rectTransform;
        amount.anchorMin = amount.anchorMax = Vector2.one;
        amount.pivot = Vector2.one;
        amount.anchoredPosition = new Vector2(-JeongseongRightPadding, 0);
        amount.sizeDelta = new Vector2(JeongseongPillWidth - JeongseongRightPadding - JeongseongTextLeft, 73);
        jeongseong.fontWeight = FontWeight.SemiBold;
        jeongseong.text = "50";

        // 설정: 설정 창이 생기기 전까지 계정 창을 연다.
        Image gear = NewImage("Settings", bar.transform, LoadSprite("ShellSettings"));
        PlaceRight(gear.rectTransform, 942, 84, 93, 93);
        gear.raycastTarget = true;
        var settings = Undo.AddComponent<Button>(gear.gameObject);
        settings.targetGraphic = gear;
        settings.navigation = new Navigation { mode = Navigation.Mode.None };

        var so = new SerializedObject(profile);
        so.FindProperty("nickname").objectReferenceValue = nickname;
        so.FindProperty("streak").objectReferenceValue = streak;
        so.FindProperty("jeongseong").objectReferenceValue = jeongseong;
        so.FindProperty("avatar").objectReferenceValue = avatar;
        so.FindProperty("avatarBackdrop").objectReferenceValue = backdrop;
        so.FindProperty("settings").objectReferenceValue = settings;
        so.FindProperty("panelFont").objectReferenceValue = panelFont;
        so.ApplyModifiedProperties();
    }

    // ---------- 하단 탭 줄 ----------

    /// <summary>하단 바의 크기를 맞추고 그라데이션을 깐다. 탭 버튼이 들어갈 Tabs만 남기고 나머지 자식은 지운다.</summary>
    /// <returns>그라데이션 이미지.</returns>
    private static Image BuildToolbar(TabHost host)
    {
        var barRect = (RectTransform)host.toolbar.parent;
        Undo.RecordObject(barRect, "Build Tab Bar");
        barRect.anchorMin = Vector2.zero; barRect.anchorMax = new Vector2(1, 0); barRect.pivot = new Vector2(0.5f, 0);
        barRect.anchoredPosition = Vector2.zero; barRect.sizeDelta = new Vector2(0, ToolbarHeight);

        Image background = barRect.GetComponent<Image>();
        if (!background) background = Undo.AddComponent<Image>(barRect.gameObject);
        Undo.RecordObject(background, "Build Tab Bar");
        background.sprite = null; background.color = Color.clear; background.raycastTarget = true;

        for (int i = barRect.childCount - 1; i >= 0; i--)
        {
            Transform child = barRect.GetChild(i);
            if (child != host.toolbar) Undo.DestroyObjectImmediate(child.gameObject);
        }
        ClearChildren(host.toolbar);
        Undo.RecordObject(host.toolbar, "Build Tab Bar");
        host.toolbar.anchorMin = Vector2.zero; host.toolbar.anchorMax = Vector2.one;
        host.toolbar.offsetMin = Vector2.zero; host.toolbar.offsetMax = Vector2.zero;

        Image shade = NewImage("Gradient", barRect, LoadSprite("ShellTabGradient"));
        shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(1, 0);
        shade.rectTransform.pivot = new Vector2(0.5f, 0);
        shade.rectTransform.anchoredPosition = Vector2.zero;
        shade.rectTransform.sizeDelta = new Vector2(0, ToolbarHeight);
        shade.transform.SetAsFirstSibling();
        return shade;
    }

    /// <summary>탭 아이콘을 넣고, 아직 아무 탭에도 겹침·그라데이션을 켜지 않았으면 작업대에 켠다.</summary>
    private static void ConfigureCatalog(TabCatalog catalog)
    {
        Undo.RecordObject(catalog, "Configure Tab Icons");
        bool untouched = true;
        foreach (TabDefinition tab in catalog.tabs)
            if (tab.overlayBars || tab.toolbarGradient) untouched = false;
        foreach (TabDefinition tab in catalog.tabs)
        {
            foreach ((string id, string sprite) in TabIcons)
                if (tab.id == id)
                {
                    Sprite icon = LoadSprite(sprite);
                    if (icon) tab.icon = icon;
                }
            if (!untouched) continue;
            tab.overlayBars = tab.id == DefaultOverlayTab;
            tab.toolbarGradient = tab.id == DefaultOverlayTab;
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
    }

    // ---------- 도우미 ----------

    private static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var found = root.GetComponentInChildren<T>(true);
            if (found) return found;
        }
        return null;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(parent.GetChild(i).gameObject);
    }

    private static Sprite LoadSprite(string name)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtFolder}/{name}.png");
        if (!sprite) Debug.LogWarning($"[ShellBarsSetup] 스프라이트를 찾지 못했습니다: {name}");
        return sprite;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        Undo.RegisterCreatedObjectUndo(go, "Build Shell Bars");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color,
        TextAlignmentOptions alignment)
    {
        var text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    /// <summary>레이아웃 줄 안에서 너비를 고정한다.</summary>
    private static void Fixed(GameObject target, float width)
    {
        var element = Undo.AddComponent<LayoutElement>(target);
        element.minWidth = width; element.preferredWidth = width;
    }

    /// <summary>시안의 왼쪽 위 기준 사각형(x, y, 너비, 높이)을 부모의 왼쪽 위에 맞춰 놓는다.</summary>
    private static void PlaceLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    /// <summary>시안의 사각형을 부모의 오른쪽 위에 맞춰 놓는다. 화면 너비가 1080이 아니어도 오른쪽 끝과의 거리를 지킨다.</summary>
    private static void PlaceRight(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(x + width - DesignWidth, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
