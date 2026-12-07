using System;
using System.IO;
using System.Text.RegularExpressions;
using Jamkkaebi.Scripts.UI.Common;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 타이틀 씬(<c>Loading.unity</c>)과 로그인 씬(<c>Login.unity</c>)을 만든다. 씬 전체를 새로 만들어 덮어쓰므로 여러 번 돌려도 된다.
/// 씬에 손으로 넣은 것이 있으면 사라진다. 화면의 내용은 <see cref="LoadingScreen"/>과 <see cref="LoginScreen"/>이 실행 중에 만든다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>타이틀 그림(<c>Art/Title</c>)은 시안 Title.psd에서 내보낸 것이다. 만들 때 Sprite로 가져오게 설정을 맞춘다.</item>
/// <item>
/// 타이틀 씬의 Inspector 값 가운데 서버 기본 주소와 대사 모델 묻기 스위치는 셸 씬과 맞춰 둔 값이라, 다시 만들어도
/// 앞 씬 파일에 있던 값을 그대로 옮긴다.
/// </item>
/// </list>
/// </remarks>
public static class LoadingSetup
{
    private const string MessageFontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Regular SDF.asset";
    private const string LoginMessageFontPath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Bold SDF.asset";
    private const string LoginMessageOutlinePath = "Assets/Jamkkaebi/Fonts/TMP/KingSejongInstitute-Bold SDF Outline Ink.mat";
    private const string PopupArtPath = "Assets/Jamkkaebi/Configuration/CommonPopupArt.asset";
    private const string GaugeArtPath = "Assets/Jamkkaebi/Configuration/WorkbenchHomeArt.asset";
    private const string TitleArtFolder = "Assets/Jamkkaebi/Art/Title";
    private const string CoverPath = TitleArtFolder + "/TitleCover.png";
    private const string LogoPath = TitleArtFolder + "/TitleLogo.png";
    private const string LoginArtFolder = "Assets/Jamkkaebi/Art/Login";
    // 구글 공식 로그인 버튼 자료(signin-assets)에서 G 로고 부분만 잘라 낸 그림. 색과 모양을 바꾸지 않는다.
    private const string GoogleLogoPath = LoginArtFolder + "/GoogleLogo.png";
    // 카카오 공식 표준 로그인 버튼(Kakao Login 리소스의 kakao_login_kr_large @4x)을 고치지 않고 그대로 둔 그림.
    private const string KakaoButtonPath = LoginArtFolder + "/KakaoLoginButton.png";
    private const string ButtonFontPath = "Assets/Jamkkaebi/Fonts/TMP/Pretendard-Medium SDF.asset";

    /// <summary>홈의 그림 번호: 0 흰 바탕부터 10까지.</summary>
    private const int LastArtwork = 10;

    /// <summary>홈 등장 연출이 처음부터 보이는 그림(흰 바탕, 하늘, 달). 타이틀이 셸이 뜨기 전에 깐다.</summary>
    private static readonly int[] TitleBaseArtworks = { 0, 1, 3 };

    /// <summary>타이틀 씬을 만들어 저장하고 빌드 씬 목록의 맨 앞에 둔다. 배치 모드에서도 돈다.</summary>
    [MenuItem("Jamkkaebi/Loading/Build Scene")]
    public static void Apply()
    {
        // 앞 씬의 값을 읽기 전에 저장부터 묻는다. 저장 창에서 저장한 값(서버 주소·다운로드 스위치)을 옮겨야 한다.
        if (!ConfirmReplace("타이틀 씬")) return;
        ConfigureTitleArt();
        string scene = File.Exists(PrototypeSetup.Loading) ? File.ReadAllText(PrototypeSetup.Loading) : "";
        string address = Regex.Match(scene, @"^\s*_serverBaseUrl:[ \t]*(.*)$", RegexOptions.Multiline).Groups[1].Value.Trim();
        bool offer = Regex.Match(scene, @"^\s*_offerModelDownload:\s*1\s*$", RegexOptions.Multiline).Success;
        // 자산은 새 씬을 만든 뒤에 읽는다. 새 씬을 만들 때 아무도 쓰지 않는 자산이 내려가, 먼저 읽어 둔 참조는 빈 값이 된다.
        BuildScene<LoadingScreen>(PrototypeSetup.Loading, "Loading Camera", "Loading Screen", "타이틀 씬", serialized =>
        {
            var gaugeArt = Load<WorkbenchHomeArt>(GaugeArtPath);
            var messageFont = Load<TMP_FontAsset>(MessageFontPath);
            SetSprites(serialized.FindProperty("_backgroundLayers"), Array.ConvertAll(TitleBaseArtworks, Artwork));
            serialized.FindProperty("_cover").objectReferenceValue = Load<Sprite>(CoverPath);
            serialized.FindProperty("_logo").objectReferenceValue = Load<Sprite>(LogoPath);
            serialized.FindProperty("_gaugeArt").objectReferenceValue = gaugeArt;
            serialized.FindProperty("_messageFont").objectReferenceValue = messageFont;
            serialized.FindProperty("_popupArt").objectReferenceValue = Load<CommonPopupArt>(PopupArtPath);
            serialized.FindProperty("_serverBaseUrl").stringValue = address.Trim('"', '\'');
            serialized.FindProperty("_offerModelDownload").boolValue = offer;
        });
    }

    /// <summary>로그인 씬을 만들어 저장하고 빌드 씬 목록에서 타이틀 씬 다음에 둔다. 배치 모드에서도 돈다.</summary>
    [MenuItem("Jamkkaebi/Loading/Build Login Scene")]
    public static void ApplyLogin()
    {
        if (!ConfirmReplace("로그인 씬")) return;
        ConfigureTitleArt();
        BuildScene<LoginScreen>(PrototypeSetup.Login, "Login Camera", "Login Screen", "로그인 씬", serialized =>
        {
            var artworks = new Sprite[LastArtwork + 1];
            for (int i = 0; i <= LastArtwork; i++) artworks[i] = Artwork(i);
            SetSprites(serialized.FindProperty("_backgroundLayers"), artworks);
            serialized.FindProperty("_logo").objectReferenceValue = Load<Sprite>(LogoPath);
            // 안내 글은 셸 프로필 바의 닉네임과 같은 양식(세종학당체 Bold, 'Outline Ink' 재질)을 쓴다.
            serialized.FindProperty("_messageFont").objectReferenceValue = Load<TMP_FontAsset>(LoginMessageFontPath);
            serialized.FindProperty("_messageOutline").objectReferenceValue = Load<Material>(LoginMessageOutlinePath);
            serialized.FindProperty("_buttonFont").objectReferenceValue = Load<TMP_FontAsset>(ButtonFontPath);
            serialized.FindProperty("_googleLogo").objectReferenceValue = Load<Sprite>(GoogleLogoPath);
            serialized.FindProperty("_kakaoButton").objectReferenceValue = Load<Sprite>(KakaoButtonPath);
            serialized.FindProperty("_popupArt").objectReferenceValue = Load<CommonPopupArt>(PopupArtPath);
        });
    }

    /// <summary>타이틀·로그인 그림을 UI Sprite로 가져오게 한다. 덮개는 시안 크기(1080×2400) 그대로 쓰므로 최대 크기를 넉넉히 둔다.</summary>
    private static void ConfigureTitleArt()
    {
        foreach (string path in new[] { CoverPath, LogoPath, GoogleLogoPath, KakaoButtonPath })
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new InvalidOperationException("타이틀 그림이 없습니다: " + path);
            bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || importer.mipmapEnabled || importer.maxTextureSize < 4096 || !importer.alphaIsTransparency;
            if (!changed) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
    }

    private static Sprite Artwork(int number) =>
        // 홈의 배경과 같은 자산이다(ExhibitionArtworkSetup).
        Load<Sprite>($"Assets/Jamkkaebi/Art/Exhibition/Artwork{number:00}.png");

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new InvalidOperationException($"{typeof(T).Name} 자산이 없습니다: " + path);
        return asset;
    }

    private static void SetSprites(SerializedProperty array, Sprite[] sprites)
    {
        array.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    /// <summary>
    /// 새 씬을 만들면 열려 있던 씬이 닫힌다. 메뉴로 돌렸을 때 저장하지 않은 작업이 말없이 사라지지 않게 먼저 묻는다.
    /// 취소하면 false다. 배치 모드에는 물을 사람이 없고 열어 둔 작업도 없다.
    /// </summary>
    private static bool ConfirmReplace(string label)
    {
        if (Application.isBatchMode || EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return true;
        Debug.Log($"[LoadingSetup] 열려 있는 씬의 저장을 취소해 {label}을 만들지 않았습니다.");
        return false;
    }

    private static void BuildScene<T>(string scenePath, string cameraName, string screenName, string label,
        Action<SerializedObject> configure) where T : MonoBehaviour
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 오버레이 캔버스만으로는 화면을 지우지 않는다. 배경 그림이 덮지 못한 곳이 생겨도 깨진 그림이 남지 않게 카메라를 둔다.
        // 타이틀 씬의 카메라는 셸을 켜기 직전에 꺼진다(LoadingScreen). 셸의 AudioListener와 겹치지 않는다.
        var cameraObject = new GameObject(cameraName, typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
        camera.orthographic = true;
        camera.cullingMask = 0;

        var screen = new GameObject(screenName).AddComponent<T>();
        var serialized = new SerializedObject(screen);
        configure(serialized);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (!EditorSceneManager.SaveScene(scene, scenePath))
            throw new InvalidOperationException($"{label}을 저장하지 못했습니다: " + scenePath);
        PrototypeSetup.SyncBuildScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"[LoadingSetup] {label}을 만들고 빌드 씬 목록을 맞췄습니다.");
    }
}
