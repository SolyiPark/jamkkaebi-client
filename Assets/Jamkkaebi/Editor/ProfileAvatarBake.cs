using System.IO;
using Jamkkaebi.Scripts.Gameplay.Minigame.Presentation;
using Jamkkaebi.Scripts.UI.Shell;
using Jamkkaebi.Scripts.UI.Workbench;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 계정 창과 프로필 바에 쓸 동그란 프로필 그림을 미리 구워 설정창 그림 묶음(<see cref="SettingsPanelArt"/>)에 채우는 에디터 도구.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>실행 중에 원 모양 마스크로 자르면 마스크가 스텐실이라 가장자리에 계단 현상이 생긴다. 그래서 가장자리를 부드럽게(반투명하게) 자른 그림을 미리 만든다.</item>
/// <item>도깨비 그림은 계정 창(<see cref="AccountPanel"/>)과 같은 규칙으로 놓는다. 봉인 매개체의 깨어난 배경을 칸에 꽉 채워 깔고,
/// 도깨비 portrait를 발 너비가 지름의 <see cref="AccountPanel.PortraitFeetWidth"/>, 발 바닥이 지름의 <see cref="AccountPanel.PortraitFeetY"/> 높이가 되게 놓는다.</item>
/// <item>기본 그림은 기본 도깨비 실루엣을 회색으로 칠해 팝업 바탕색 위 가운데에 둔다.</item>
/// <item>새 그림을 그리지 않는다. 이미 있는 도깨비 그림·매개체 배경·실루엣을 합쳐 자르기만 한다.</item>
/// <item>합치기는 프로젝트 색 공간(Linear)에 맞춰 선형 값으로 한다. 실행 중 UI가 겹쳐 그리는 결과와 가깝게 하려는 것이다.</item>
/// <item>여러 번 실행해도 결과가 같다. 그림 파일과 .meta는 덮어쓰지만 GUID는 그대로 남는다.</item>
/// </list>
/// </remarks>
public static class ProfileAvatarBake
{
    public const string Folder = "Assets/Jamkkaebi/Art/Profile";
    public const string DefaultPath = Folder + "/ProfileAvatar_Default.png";
    /// <summary>구운 그림의 한 변(px). 계정 창의 큰 칸(240)을 해상도가 높은 폰에서 그려도 흐리지 않을 만큼 잡는다.</summary>
    public const int Size = 512;
    private const string MediumsPath = "Assets/Jamkkaebi/ScriptableObjects/SealMediums/SealMediumCatalog.asset";
    // 한 픽셀을 가로세로 이만큼 나눠 원본을 읽고 평균 낸다. 그림을 줄이거나 늘일 때 가장자리가 거칠지 않게 한다.
    private const int Supersample = 4;
    // 원의 반지름을 그림 끝보다 이만큼(px) 안쪽에 둔다. 반투명 가장자리가 그림 끝에서 잘리지 않게 한다.
    private const float EdgeMargin = 1;

    public static string SpiritPath(int relicId) => $"{Folder}/ProfileAvatar_{relicId:D2}.png";

    [MenuItem("Jamkkaebi/UI/Bake Profile Avatars")]
    public static void BakeMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Profile Avatars", "Play를 끝낸 뒤 실행하세요.", "확인");
            return;
        }
        Bake();
    }

    /// <summary>프로필 그림을 굽고 설정창 그림 묶음에 채운다. 배치 모드에서도 부른다(-executeMethod ProfileAvatarBake.Bake).</summary>
    public static void Bake()
    {
        var art = AssetDatabase.LoadAssetAtPath<SettingsPanelArt>(SettingsPanelSetup.AssetPath);
        if (!art)
        {
            Debug.LogError($"[ProfileAvatarBake] 설정창 그림 묶음이 없습니다. 먼저 Jamkkaebi/UI/Setup Settings Panel을 실행하세요: {SettingsPanelSetup.AssetPath}");
            return;
        }
        var mediums = AssetDatabase.LoadAssetAtPath<SealMediumCatalog>(MediumsPath);
        if (!mediums) Debug.LogWarning($"[ProfileAvatarBake] 봉인 매개체 목록을 찾지 못해 바탕을 단색으로 굽습니다: {MediumsPath}");
        Directory.CreateDirectory(Folder);

        WorkbenchRelicSeed relics = WorkbenchRelicSeed.Instance;
        var written = new bool[relics.Count];
        for (int id = 1; id <= relics.Count; id++)
        {
            AvatarLook look = AccountProfile.FindLook(id, art.Portraits, relics, mediums);
            if (!look.HasPortrait)
            {
                Debug.LogWarning($"[ProfileAvatarBake] {id}번 도깨비 그림이 없어 건너뜁니다. 계정 창은 그 도깨비를 마스크로 잘라 그립니다.");
                continue;
            }
            WritePng(SpiritPath(id), Spirit(look));
            written[id - 1] = true;
        }
        bool defaultWritten = art.DefaultAvatar;
        if (defaultWritten) WritePng(DefaultPath, Fallback(art.DefaultAvatar));
        else Debug.LogWarning("[ProfileAvatarBake] 기본 도깨비 실루엣이 없어 기본 그림을 굽지 않습니다.");

        AssetDatabase.Refresh();
        var spirits = new Sprite[relics.Count];
        for (int i = 0; i < spirits.Length; i++)
            if (written[i]) spirits[i] = ImportSprite(SpiritPath(i + 1));
        Sprite fallback = defaultWritten ? ImportSprite(DefaultPath) : null;

        Undo.RecordObject(art, "Bake Profile Avatars");
        art.ConfigureAvatarCircles(spirits, fallback);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssetIfDirty(art);
        Debug.Log($"[ProfileAvatarBake] 프로필 그림을 {Folder}에 굽고 설정창 그림 묶음에 채웠습니다.");
    }

    // ---------- 그리기 ----------

    /// <summary>도깨비 한 마리: 매개체 배경(없으면 단색)을 깔고 portrait를 계정 창과 같은 자리에 겹친다.</summary>
    private static Color[] Spirit(AvatarLook look)
    {
        var canvas = new Color[Size * Size];
        if (look.Backdrop)
        {
            Source backdrop = Source.Load(look.Backdrop);
            Draw(canvas, backdrop, new Rect(0, 0, Size, Size), Color.white);
        }
        else Fill(canvas, AccountPanel.AvatarBack.linear);

        Rect at = WorkbenchHomeView.PortraitRect(look.Portrait, Size / 2f, Size * AccountPanel.PortraitFeetY,
            Size * AccountPanel.PortraitFeetWidth);
        Draw(canvas, Source.Load(look.Portrait.sprite), at, Color.white);
        return Cut(canvas);
    }

    /// <summary>기본 그림: 팝업 바탕색 위에 기본 도깨비 실루엣을 회색으로 칠해 비율을 지키며 가운데에 넣는다.</summary>
    private static Color[] Fallback(Sprite silhouette)
    {
        var canvas = new Color[Size * Size];
        Fill(canvas, AccountPanel.PopupBack.linear);
        float box = Size * (1 - AccountPanel.FitPadding * 2);
        Vector2 sprite = silhouette.rect.size;
        float scale = box / Mathf.Max(sprite.x, sprite.y);
        Vector2 drawn = sprite * scale;
        var at = new Rect((Size - drawn.x) / 2, (Size - drawn.y) / 2, drawn.x, drawn.y);
        Draw(canvas, Source.Load(silhouette), at, AccountPanel.SilhouetteInk.linear);
        return Cut(canvas);
    }

    private static void Fill(Color[] canvas, Color color)
    {
        for (int i = 0; i < canvas.Length; i++) canvas[i] = color;
    }

    /// <summary>
    /// 그림 하나를 캔버스의 <paramref name="at"/> 자리에 늘여 겹친다(알파 합성). <paramref name="at"/>은 위에서 잰 좌표(UI 디자인 좌표와 같다)다.
    /// 캔버스 픽셀을 <see cref="Supersample"/>²개로 나눠 원본을 양선형으로 읽고 평균 낸다.
    /// </summary>
    private static void Draw(Color[] canvas, Source source, Rect at, Color tint)
    {
        int left = Mathf.Max(0, Mathf.FloorToInt(at.xMin));
        int right = Mathf.Min(Size, Mathf.CeilToInt(at.xMax));
        int top = Mathf.Max(0, Mathf.FloorToInt(at.yMin));
        int bottom = Mathf.Min(Size, Mathf.CeilToInt(at.yMax));
        float step = 1f / Supersample;
        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++)
            {
                // 선형 값에 알파를 곱해(미리 곱한 알파) 더한다. 투명한 곳의 색이 반투명 가장자리로 번지지 않는다.
                Color sum = Color.clear;
                for (int sy = 0; sy < Supersample; sy++)
                {
                    float v = (y + (sy + .5f) * step - at.y) / at.height;
                    for (int sx = 0; sx < Supersample; sx++)
                    {
                        float u = (x + (sx + .5f) * step - at.x) / at.width;
                        if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                        Color c = source.Sample(u, v) * tint;
                        sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    }
                }
                sum /= Supersample * Supersample;
                if (sum.a <= 0) continue;
                int index = (Size - 1 - y) * Size + x;
                Color under = canvas[index];
                // 바탕은 불투명하다. 위 그림(미리 곱한 알파)을 덮는다.
                canvas[index] = new Color(sum.r + under.r * (1 - sum.a), sum.g + under.g * (1 - sum.a),
                    sum.b + under.b * (1 - sum.a), 1);
            }
        }
    }

    /// <summary>
    /// 가운데 원 밖을 투명하게 하고, 원 둘레는 픽셀이 원에 걸친 만큼 반투명하게 한다(계단 없는 가장자리).
    /// 원 밖의 색은 그대로 두어, 화면에서 그림을 늘이거나 밉맵으로 줄일 때 가장자리로 다른 색이 번지지 않게 한다.
    /// </summary>
    private static Color[] Cut(Color[] canvas)
    {
        float center = Size / 2f;
        float radius = center - EdgeMargin;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float dx = x + .5f - center;
                float dy = y + .5f - center;
                float coverage = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                int index = y * Size + x;
                Color c = canvas[index].gamma;
                c.a = coverage;
                canvas[index] = c;
            }
        }
        return canvas;
    }

    // ---------- 파일 ----------

    private static void WritePng(string path, Color[] pixels)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
        try
        {
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    /// <summary>
    /// 구운 그림을 UI 스프라이트로 가져온다. 계정 창의 작은 칸(112)과 프로필 바처럼 크게 줄여 그리는 곳이 있어 밉맵을 켜고 밉맵 사이도 섞는다(Trilinear).
    /// 부드러운 가장자리가 압축으로 뭉개지지 않게 고품질 압축을 쓴다.
    /// </summary>
    private static Sprite ImportSprite(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = Size;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>
    /// 스프라이트의 원본 픽셀. 가져오기 설정(읽기 허용·크기 제한)에 상관없이 그림 파일을 직접 읽고, 스프라이트 자리만 쓴다.
    /// 값은 선형으로 바꿔 둔다.
    /// </summary>
    private sealed class Source
    {
        private Color[] _pixels;
        private int _width;
        private RectInt _rect;

        public static Source Load(Sprite sprite)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            var file = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (!file.LoadImage(File.ReadAllBytes(path)))
                    throw new IOException($"그림을 읽지 못했습니다(Git LFS 포인터인지 확인하세요): {path}");
                // 가져온 텍스처가 크기 제한으로 줄었으면 스프라이트 자리를 원본 파일 크기에 맞춰 늘인다.
                float scale = file.width / (float)sprite.texture.width;
                Rect rect = sprite.rect;
                var source = new Source
                {
                    _width = file.width,
                    _rect = new RectInt(Mathf.RoundToInt(rect.x * scale), Mathf.RoundToInt(rect.y * scale),
                        Mathf.RoundToInt(rect.width * scale), Mathf.RoundToInt(rect.height * scale)),
                    _pixels = file.GetPixels()
                };
                for (int i = 0; i < source._pixels.Length; i++)
                {
                    Color c = source._pixels[i];
                    Color linear = c.linear;
                    linear.a = c.a;
                    source._pixels[i] = linear;
                }
                return source;
            }
            finally
            {
                Object.DestroyImmediate(file);
            }
        }

        /// <summary>스프라이트 자리 안의 한 점을 양선형으로 읽는다. u는 왼쪽에서, v는 위에서 잰 0~1 비율이다.</summary>
        public Color Sample(float u, float v)
        {
            float x = _rect.x + u * _rect.width - .5f;
            float y = _rect.y + (1 - v) * _rect.height - .5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), _rect.xMin, _rect.xMax - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(y), _rect.yMin, _rect.yMax - 1);
            int x1 = Mathf.Min(x0 + 1, _rect.xMax - 1);
            int y1 = Mathf.Min(y0 + 1, _rect.yMax - 1);
            float fx = Mathf.Clamp01(x - x0);
            float fy = Mathf.Clamp01(y - y0);
            // 미리 곱한 알파로 섞어 투명한 이웃 픽셀의 색이 번지지 않게 한다.
            Color a = Premultiply(_pixels[y0 * _width + x0]);
            Color b = Premultiply(_pixels[y0 * _width + x1]);
            Color c = Premultiply(_pixels[y1 * _width + x0]);
            Color d = Premultiply(_pixels[y1 * _width + x1]);
            Color mixed = Color.Lerp(Color.Lerp(a, b, fx), Color.Lerp(c, d, fx), fy);
            return mixed.a > 0
                ? new Color(mixed.r / mixed.a, mixed.g / mixed.a, mixed.b / mixed.a, mixed.a)
                : Color.clear;
        }

        private static Color Premultiply(Color c) => new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
    }
}
