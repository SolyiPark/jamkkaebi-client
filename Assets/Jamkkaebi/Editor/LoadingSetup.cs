using System;
using Jamkkaebi.Scripts.UI.Shell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 로딩 씬(<c>Loading.unity</c>)과 로그인 씬(<c>Login.unity</c>)을 만든다. 씬 전체를 새로 만들어 덮어쓰므로 여러 번 돌려도 된다.
/// 씬에 손으로 넣은 것이 있으면 사라진다. 화면의 내용은 <see cref="LoadingScreen"/>과 <see cref="LoginScreen"/>이 실행 중에 만든다.
/// 두 씬은 같은 코드로 짓고 같은 배경 그림과 글꼴을 받는다.
/// </summary>
public static class LoadingSetup
{
    private const string FontPath = "Assets/Jamkkaebi/Fonts/NotoSansCJKkr-Regular.otf";
    private const int BackgroundCount = 10;

    /// <summary>로딩 씬을 만들어 저장하고 빌드 씬 목록의 맨 앞에 둔다. 배치 모드에서도 돈다.</summary>
    [MenuItem("Jamkkaebi/Loading/Build Scene")]
    public static void Apply() => BuildScene<LoadingScreen>(PrototypeSetup.Loading, "Loading Camera", "Loading Screen", "로딩 씬");

    /// <summary>로그인 씬을 만들어 저장하고 빌드 씬 목록에서 로딩 씬 다음에 둔다. 배치 모드에서도 돈다.</summary>
    [MenuItem("Jamkkaebi/Loading/Build Login Scene")]
    public static void ApplyLogin() => BuildScene<LoginScreen>(PrototypeSetup.Login, "Login Camera", "Login Screen", "로그인 씬");

    private static void BuildScene<T>(string scenePath, string cameraName, string screenName, string label) where T : MonoBehaviour
    {
        var sprites = new Sprite[BackgroundCount];
        for (int i = 0; i < BackgroundCount; i++)
        {
            // 홈의 배경과 같은 자산이다(ExhibitionArtworkSetup).
            string path = $"Assets/Jamkkaebi/Art/Exhibition/Artwork{i + 1:00}.png";
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprites[i]) throw new InvalidOperationException("배경 그림이 없습니다: " + path);
        }
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (!font) throw new InvalidOperationException("글꼴이 없습니다: " + FontPath);

        // 새 씬을 만들면 열려 있던 씬이 닫힌다. 메뉴로 돌렸을 때 저장하지 않은 작업이 말없이 사라지지 않게 먼저 묻는다.
        // 취소하면 아무것도 하지 않는다. 배치 모드에는 물을 사람이 없고 열어 둔 작업도 없다.
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log($"[LoadingSetup] 열려 있는 씬의 저장을 취소해 {label}을 만들지 않았습니다.");
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 오버레이 캔버스만으로는 화면을 지우지 않는다. 배경 그림이 덮지 못한 곳이 생겨도 깨진 그림이 남지 않게 카메라를 둔다.
        var cameraObject = new GameObject(cameraName, typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
        camera.orthographic = true;
        camera.cullingMask = 0;

        var screen = new GameObject(screenName).AddComponent<T>();
        var serialized = new SerializedObject(screen);
        SerializedProperty layers = serialized.FindProperty("_backgroundLayers");
        layers.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) layers.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        serialized.FindProperty("_font").objectReferenceValue = font;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (!EditorSceneManager.SaveScene(scene, scenePath))
            throw new InvalidOperationException($"{label}을 저장하지 못했습니다: " + scenePath);
        PrototypeSetup.SyncBuildScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"[LoadingSetup] {label}을 만들고 빌드 씬 목록을 맞췄습니다.");
    }
}
