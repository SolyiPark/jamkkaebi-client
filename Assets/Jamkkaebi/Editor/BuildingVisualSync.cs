using System;
using System.IO;
using System.Linq;
using Jamkkaebi.Scripts.Gameplay.Collection;
using Jamkkaebi.Scripts.UI.Exhibition;
using Jamkkaebi.Scripts.UI.Friends;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 건물 그림 세 장(Art/Buildings)을 게임에 연결합니다.
/// <list type="bullet">
/// <item>도감 카탈로그: 시대마다 건물 그림(<c>_buildingIllustration</c>)을 넣습니다. 도감·작업대 건물 카드·강화 팝업이 씁니다.</item>
/// <item>전시 표현 카탈로그: 건물마다 그림 한 장짜리 프리팹을 만들고, 그림의 바닥판(마름모)이 2×2 칸에 꼭 맞게 배율과 바닥 접점을 적습니다.
/// 홈과 친구 방문이 같은 카탈로그를 씁니다. 도깨비 항목은 그대로 둡니다.</item>
/// </list>
/// </summary>
/// <remarks>
/// 그림마다 바닥판 크기와 위치가 달라 그림을 직접 잽니다. 가장 왼쪽·오른쪽의 불투명한 열이 바닥판의 왼쪽·오른쪽 꼭짓점이고,
/// 그 열에서 가장 위의 불투명한 점이 바닥판 윗면의 꼭짓점 높이(마름모의 가로 가운데 줄)입니다. 두 꼭짓점의 가운데를 칸들의 한가운데에 맞춥니다.
/// 그림을 바꾸면 이 메뉴를 다시 실행합니다. 프리팹은 같은 경로에 덮어써 GUID가 유지됩니다.
/// </remarks>
public static class BuildingVisualSync
{
    private const string ArtFolder = "Assets/Jamkkaebi/Art/Buildings/";
    private const string PrefabFolder = "Assets/Jamkkaebi/Prefabs/Buildings/";
    private const string VisualCatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";
    private const string CollectionCatalogPath = "Assets/Jamkkaebi/Configuration/CollectionCatalog.asset";
    private const string GridPath = "Assets/Jamkkaebi/Configuration/ExhibitionGrid.asset";

    /// <summary>건물이 차지하는 칸 수(한 변). 서버 BUILDING(2, 2)와 같다.</summary>
    private const int Footprint = 2;

    /// <summary>바닥판으로 칠 불투명도. 가장자리의 반투명 테두리는 빼고 잰다.</summary>
    private const float SolidAlpha = .5f;

    /// <summary>buildingId 1~3 순서의 파일 이름(확장자 없음). 도감 카탈로그의 시대 순서(삼국·고려·조선)와 같다.</summary>
    private static readonly string[] Names =
        { "Building01_Seokguram", "Building02_GyeongcheonsaPagoda", "Building03_Gyeongbokgung" };

    [MenuItem("Jamkkaebi/Exhibition/Sync Building Visuals")]
    public static void Sync()
    {
        var visuals = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(VisualCatalogPath);
        if (!visuals) throw new InvalidOperationException($"전시 표현 카탈로그가 없습니다: {VisualCatalogPath}");
        var collection = AssetDatabase.LoadAssetAtPath<CollectionCatalog>(CollectionCatalogPath);
        if (!collection) throw new InvalidOperationException($"도감 카탈로그가 없습니다: {CollectionCatalogPath}");
        var grid = AssetDatabase.LoadAssetAtPath<ExhibitionGrid>(GridPath);
        if (!grid || !grid.IsValid) throw new InvalidOperationException($"전시 격자가 없거나 올바르지 않습니다: {GridPath}");

        // 2×2 칸 마름모의 가로 폭(플랫폼 로컬 단위). 왼쪽 꼭짓점(V 끝)에서 오른쪽 꼭짓점(U 끝)까지다.
        float footprintWidth = Footprint * (Mathf.Abs(grid.AxisU.x) + Mathf.Abs(grid.AxisV.x));
        EnsureFolder(PrefabFolder.TrimEnd('/'));

        var sprites = new Sprite[Names.Length];
        var buildings = new ExhibitionVisualDefinition[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            int buildingId = i + 1;
            string texturePath = ArtFolder + Names[i] + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
            if (!sprite) throw new InvalidOperationException($"건물 그림 스프라이트가 없습니다(Single 스프라이트로 가져왔는지 확인): {texturePath}");
            sprites[i] = sprite;

            Plate plate = Measure(texturePath);
            float pixelsPerUnit = sprite.pixelsPerUnit;
            float scale = footprintWidth / (plate.Width / pixelsPerUnit);
            // 스프라이트 원점(피벗)에서 바닥판 가운데까지(배율 1). 그만큼 반대로 옮겨 바닥판 가운데를 칸들의 한가운데에 둔다.
            Vector2 center = new Vector2((plate.CenterX - sprite.pivot.x) / pixelsPerUnit, (plate.CenterY - sprite.pivot.y) / pixelsPerUnit);
            Vector2 footOffset = -center * scale;
            // 터치 영역: 그림의 불투명한 범위 전체(원점 기준).
            var touch = Rect.MinMaxRect(
                (plate.MinX - sprite.pivot.x) / pixelsPerUnit * scale + footOffset.x,
                (plate.MinY - sprite.pivot.y) / pixelsPerUnit * scale + footOffset.y,
                (plate.MaxX - sprite.pivot.x) / pixelsPerUnit * scale + footOffset.x,
                (plate.MaxY - sprite.pivot.y) / pixelsPerUnit * scale + footOffset.y);

            var prefab = SavePrefab(Names[i], sprite);
            buildings[i] = new ExhibitionVisualDefinition(buildingId, prefab, Vector3.one * scale, footOffset, touch);
            Debug.Log($"BUILDING_VISUAL {Names[i]} buildingId={buildingId} plate=({plate.MinX}..{plate.MaxX}, y {plate.CenterY}) " +
                      $"scale={scale:0.######} foot=({footOffset.x:0.####}, {footOffset.y:0.####}) touch={touch}");
        }

        visuals.Configure(visuals.Relics.ToArray(), buildings);
        EditorUtility.SetDirty(visuals);
        SetCollectionIllustrations(collection, sprites);
        AssetDatabase.SaveAssets();
        Debug.Log("BUILDING_VISUAL_SYNCED 건물 3종의 그림을 도감 카탈로그와 전시 표현 카탈로그에 적었습니다.");
    }

    /// <summary>도감 카탈로그의 시대마다 건물 그림을 넣는다. 다른 값(이름·잠금 그림 등)은 그대로 둔다.</summary>
    private static void SetCollectionIllustrations(CollectionCatalog catalog, Sprite[] sprites)
    {
        var serialized = new SerializedObject(catalog);
        var eras = serialized.FindProperty("_eras");
        if (eras == null || eras.arraySize < sprites.Length)
            throw new InvalidOperationException($"도감 카탈로그의 시대가 {sprites.Length}개보다 적습니다.");
        for (int i = 0; i < sprites.Length; i++)
            eras.GetArrayElementAtIndex(i).FindPropertyRelative("_buildingIllustration").objectReferenceValue = sprites[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }

    /// <summary>그림 한 장을 그리는 프리팹을 같은 경로에 만들거나 덮어쓴다(덮어써도 GUID가 유지된다).</summary>
    private static GameObject SavePrefab(string name, Sprite sprite)
    {
        var root = new GameObject("Building_" + name.Substring(name.IndexOf('_') + 1));
        try
        {
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + name + ".prefab");
            if (!saved) throw new InvalidOperationException($"건물 프리팹을 저장하지 못했습니다: {name}");
            return saved;
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    /// <summary>
    /// PNG 파일을 직접 읽어(가져오기 설정의 읽기 허용과 무관) 바닥판 꼭짓점과 불투명 범위를 잰다. 좌표는 왼쪽 아래가 원점인 픽셀이다.
    /// </summary>
    private static Plate Measure(string texturePath)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(Path.GetFullPath(texturePath))))
                throw new InvalidOperationException($"그림을 읽지 못했습니다: {texturePath}");
            int width = texture.width, height = texture.height;
            Color32[] pixels = texture.GetPixels32();
            byte solid = (byte)(SolidAlpha * 255);
            int minX = width, maxX = -1, minY = height, maxY = -1;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < solid) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (maxX < 0) throw new InvalidOperationException($"그림이 모두 투명합니다: {texturePath}");

            float leftY = TopSolid(pixels, width, height, minX, solid);
            float rightY = TopSolid(pixels, width, height, maxX, solid);
            return new Plate(minX, maxX + 1, minY, maxY + 1, (minX + maxX + 1) / 2f, (leftY + rightY) / 2f);
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
    }

    /// <summary>그 열에서 가장 위(y가 큰 쪽)의 불투명한 점. 바닥판 꼭짓점의 윗면 높이다.</summary>
    private static float TopSolid(Color32[] pixels, int width, int height, int column, byte solid)
    {
        for (int y = height - 1; y >= 0; y--)
            if (pixels[y * width + column].a >= solid) return y + .5f;
        throw new InvalidOperationException("바닥판 꼭짓점을 찾지 못했습니다.");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    /// <summary>바닥판 가운데와 그림의 불투명 범위(픽셀, 왼쪽 아래 원점).</summary>
    private readonly struct Plate
    {
        public readonly float MinX, MaxX, MinY, MaxY, CenterX, CenterY;
        public float Width => MaxX - MinX;

        public Plate(float minX, float maxX, float minY, float maxY, float centerX, float centerY)
        {
            MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; CenterX = centerX; CenterY = centerY;
        }
    }
}
