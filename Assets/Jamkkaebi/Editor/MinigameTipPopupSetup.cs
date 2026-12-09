using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Minigame;
using Jamkkaebi.Scripts.UI.Tutorial;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 미니게임 튜토리얼 팁 창(<see cref="MinigameTipPopup"/>) 프리팹을 만들고, 씬의 PopupRoot(UILoader)에 등록하는 에디터 도구입니다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>모습은 셸의 튜토리얼 말풍선과 같습니다. 어두운 막 위에 흰 둥근 네모(세종학당체 Regular, 가운데 정렬)와 그 아래 "화면을 터치하세요"(Pretendard, 흰색).</item>
/// <item>둥근 네모 그림은 작업대가 실행 중에 만드는 그림이라 프리팹에는 비워 두고, 창이 처음 깨어날 때 채웁니다.</item>
/// <item>메뉴는 지금 연 미니게임 씬에 적용합니다. 배치 모드에서는 <see cref="SetupMinigameScene"/>이 씬을 열어 적용하고 저장합니다.</item>
/// </list>
/// </remarks>
public static class MinigameTipPopupSetup
{
    public const string PrefabPath = "Assets/Jamkkaebi/Prefabs/UI/MinigameTipPopup.prefab";
    private const string MessageFontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Regular SDF.asset";
    private const string HintFontPath = "Assets/Jamkkaebi/Fonts/TMP/Pretendard-Medium SDF.asset";
    // 말풍선 가운데를 화면 가운데보다 이만큼 위에 둔다(시안 px). 아래의 안내까지 묶음이 화면 가운데쯤 오게 한다.
    private const float BubbleCenterY = 60f;
    private const float HintHeight = 50f;

    [MenuItem("Jamkkaebi/Minigame/Setup Tip Popup")]
    public static void SetupMenu()
    {
        var presenter = Object.FindFirstObjectByType<MinigameHudPresenter>();
        Canvas canvas = presenter != null ? presenter.GetComponentInParent<Canvas>() : null;
        if (presenter == null || canvas == null)
        {
            EditorUtility.DisplayDialog("Tip Popup", "씬에서 MinigameHudPresenter와 Canvas를 찾지 못했습니다.", "확인");
            return;
        }
        Setup(presenter, canvas);
        EditorSceneManager.MarkSceneDirty(presenter.gameObject.scene);
        Debug.Log($"[MinigameTipPopupSetup] 팁 창을 등록했습니다. 프리팹: {PrefabPath}. 씬을 저장해주세요.");
    }

    /// <summary>배치 모드용. 미니게임 씬을 열어 팁 창을 등록하고 씬과 에셋을 저장한다.</summary>
    public static void SetupMinigameScene()
    {
        var scene = EditorSceneManager.OpenScene(MinigameLauncher.ScenePath, OpenSceneMode.Single);
        MinigameHudPresenter presenter = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            presenter = root.GetComponentInChildren<MinigameHudPresenter>(true);
            if (presenter != null) break;
        }
        Canvas canvas = presenter != null ? presenter.GetComponentInParent<Canvas>(true) : null;
        if (presenter == null || canvas == null)
            throw new System.InvalidOperationException("미니게임 씬에서 MinigameHudPresenter와 Canvas를 찾지 못했습니다.");
        Setup(presenter, canvas);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[MinigameTipPopupSetup] {MinigameLauncher.ScenePath}에 팁 창을 등록하고 저장했습니다.");
    }

    /// <summary>프리팹을 (다시) 만들고 캔버스의 PopupRoot에 등록한다.</summary>
    public static void Setup(MinigameHudPresenter presenter, Canvas canvas)
    {
        MinigameTipPopup prefab = CreatePrefab(canvas.gameObject.layer);
        ResultPopupSetup.RegisterPopup(presenter, canvas, prefab);
    }

    private static MinigameTipPopup CreatePrefab(int layer)
    {
        var messageFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MessageFontPath);
        var hintFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HintFontPath);
        if (messageFont == null) Debug.LogWarning($"[MinigameTipPopupSetup] 글꼴을 찾지 못했습니다: {MessageFontPath}");
        if (hintFont == null) Debug.LogWarning($"[MinigameTipPopupSetup] 글꼴을 찾지 못했습니다: {HintFontPath}");

        RectTransform popupRect = CreateRect("MinigameTipPopup", null, layer);
        Stretch(popupRect);
        var popup = popupRect.gameObject.AddComponent<MinigameTipPopup>();

        // 화면 전체를 덮어 뒤의 HUD와 보드를 가린다. 어디를 눌러도 닫히도록 막 자체가 버튼이다.
        var dim = CreateRect("Dim", popupRect, layer).gameObject.AddComponent<Image>();
        Stretch(dim.rectTransform);
        dim.color = new Color(0f, 0f, 0f, TutorialSpotlight.DimOpacity);
        dim.raycastTarget = true;
        var close = dim.gameObject.AddComponent<Button>();
        close.targetGraphic = dim;
        close.transition = Selectable.Transition.None;

        // 열기 연출(팝)로 커졌다 돌아오는 묶음. 어두운 막은 빼고 말풍선과 안내만 담는다.
        RectTransform content = CreateRect("Content", popupRect, layer);
        Stretch(content);

        var bubble = CreateRect("Bubble", content, layer).gameObject.AddComponent<Image>();
        bubble.color = Color.white;
        bubble.raycastTarget = false;
        RectTransform bubbleRect = bubble.rectTransform;
        bubbleRect.anchorMin = bubbleRect.anchorMax = bubbleRect.pivot = new Vector2(.5f, .5f);
        bubbleRect.anchoredPosition = new Vector2(0f, BubbleCenterY);
        bubbleRect.sizeDelta = new Vector2(TutorialSpotlight.BubbleWidth, TutorialSpotlight.BubblePadding * 3);

        TMP_Text message = CreateText("Message", bubbleRect, messageFont, TutorialSpotlight.MessageSize, CommonPopup.TextInk, layer);
        Stretch(message.rectTransform);
        float padding = TutorialSpotlight.BubblePadding;
        message.rectTransform.offsetMin = new Vector2(padding, padding);
        message.rectTransform.offsetMax = new Vector2(-padding, -padding);
        message.textWrappingMode = TextWrappingModes.Normal;

        TMP_Text hint = CreateText("Hint", content, hintFont, TutorialSpotlight.HintSize, Color.white, layer);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(.5f, .5f);
        hintRect.sizeDelta = new Vector2(TutorialSpotlight.BubbleWidth, HintHeight);
        hintRect.anchoredPosition = new Vector2(0f, BubbleCenterY - TutorialSpotlight.BubblePadding * 1.5f
                                                    - TutorialSpotlight.HintGap - HintHeight / 2);
        hint.text = TutorialSpotlight.ContinueHint;

        var so = new SerializedObject(popup);
        so.FindProperty("_popTarget").objectReferenceValue = content;
        so.FindProperty("_bubble").objectReferenceValue = bubble;
        so.FindProperty("_message").objectReferenceValue = message;
        so.FindProperty("_hint").objectReferenceValue = hint;
        so.FindProperty("_closeButton").objectReferenceValue = close;
        so.ApplyModifiedPropertiesWithoutUndo();

        return ResultPopupSetup.SavePrefab<MinigameTipPopup>(popupRect.gameObject, PrefabPath);
    }

    private static RectTransform CreateRect(string name, Transform parent, int layer)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = layer };
        var rect = (RectTransform)go.transform;
        if (parent != null) rect.SetParent(parent, false);
        return rect;
    }

    private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, float size, Color color, int layer)
    {
        var text = CreateRect(name, parent, layer).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
