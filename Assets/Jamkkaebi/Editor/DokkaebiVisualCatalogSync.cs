using System;
using System.Linq;
using Jamkkaebi.Scripts.UI.Friends;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 전시 표현 카탈로그의 도깨비 9종에 리깅 앞·뒤 프리팹과 몸통 너비 기준 배율을 다시 적습니다.
/// 홈과 친구 방문이 같은 카탈로그를 쓰므로 둘 다 바뀝니다. 건물 항목은 그대로 둡니다.
/// </summary>
public static class DokkaebiVisualCatalogSync
{
    private const string CatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";
    private const string PrefabFolder = "Assets/Jamkkaebi/Prefabs/Characters/";

    /// <summary>몸통 스프라이트의 오브젝트 이름. 대문자 Body는 본이다.</summary>
    private const string BodyName = "body";

    /// <summary>
    /// 칸 위에서 몸통이 차지할 너비(플랫폼 로컬 단위). 날개·꼬리가 있는 도깨비는 전체가 이보다 넓다.
    /// 날개 없는 C2가 이전 카탈로그(전체 폭 0.3 맞춤)와 같은 크기가 되는 값이다.
    /// </summary>
    internal const float BodyWidth = .27f;

    /// <summary>터치 영역 너비를 몸통 너비의 몇 배로 할지.</summary>
    private const float TouchWidthRatio = 1.2f;

    /// <summary>앞·뒤 몸통의 너비·중심이 이보다 많이 다르면 경고한다(몸통 너비 대비 비율).</summary>
    private const float BackMismatchTolerance = .02f;

    /// <summary>relicId 1~9 순서의 코드. 서버 ContentSeedData의 순서(행 A·B·C × 열 1·2·3)와 같다.</summary>
    private static readonly string[] Codes = { "A1", "A2", "A3", "B1", "B2", "B3", "C1", "C2", "C3" };

    [MenuItem("Jamkkaebi/Exhibition/Sync Dokkaebi Visuals")]
    public static void Sync()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
        if (!catalog) throw new InvalidOperationException($"전시 표현 카탈로그가 없습니다: {CatalogPath}");

        var relics = new ExhibitionVisualDefinition[Codes.Length];
        for (int i = 0; i < Codes.Length; i++)
        {
            int relicId = i + 1;
            var front = LoadPrefab("Dokkaebi_" + Codes[i]);
            var back = LoadPrefab("Dokkaebi_" + Codes[i] + "_Back");
            var frontSize = Measure(front);
            var backSize = Measure(back);
            WarnIfBodyDiffers(Codes[i], frontSize, backSize);

            // 앞·뒤가 같은 배율과 바닥 접점을 써야 돌아설 때 크기와 발 위치가 튀지 않는다. 앞모습을 기준으로 잡는다.
            float scale = BodyWidth / frontSize.BodyWidth;
            var footOffset = new Vector2(-frontSize.BodyCenterX * scale, -frontSize.MinY * scale);
            float touchWidth = BodyWidth * TouchWidthRatio;
            var touchRect = new Rect(-touchWidth / 2, 0, touchWidth, (frontSize.MaxY - frontSize.MinY) * scale);
            relics[i] = new ExhibitionVisualDefinition(relicId, front, Vector3.one * scale, footOffset, touchRect, back);
            Debug.Log($"DOKKAEBI_VISUAL {Codes[i]} relicId={relicId} scale={scale:0.######} " +
                      $"foot=({footOffset.x:0.####}, {footOffset.y:0.####}) touch={touchRect} " +
                      $"bodyWidth={frontSize.BodyWidth:0.###} totalWidth={(frontSize.MaxX - frontSize.MinX) * scale:0.###}");
        }

        catalog.Configure(relics, catalog.Buildings.ToArray());
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log("DOKKAEBI_VISUAL_SYNCED 도깨비 9종의 앞·뒤 프리팹과 배율을 카탈로그에 적었습니다.");
    }

    private static GameObject LoadPrefab(string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + name + ".prefab");
        if (!prefab) throw new InvalidOperationException($"도깨비 프리팹 {name}이 없습니다.");
        return prefab;
    }

    /// <summary>프리팹을 원점·배율 1로 잠시 만들어 몸통 너비·중심과 전체 렌더러 범위를 잽니다.</summary>
    private static Extent Measure(GameObject prefab)
    {
        var instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            var renderers = instance.GetComponentsInChildren<SpriteRenderer>(true);
            var bodies = renderers.Where(r => string.Equals(r.gameObject.name, BodyName, StringComparison.Ordinal)).ToArray();
            if (bodies.Length != 1)
                throw new InvalidOperationException($"{prefab.name}에서 몸통 렌더러 '{BodyName}'을 하나만 찾아야 하는데 {bodies.Length}개입니다.");
            var body = bodies[0].bounds;
            if (body.size.x <= 0) throw new InvalidOperationException($"{prefab.name}의 몸통 너비가 0입니다.");

            var all = body;
            foreach (var renderer in renderers)
                if (renderer.sprite) all.Encapsulate(renderer.bounds);
            return new Extent(body.size.x, body.center.x, all.min.x, all.max.x, all.min.y, all.max.y);
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

    private static void WarnIfBodyDiffers(string code, Extent front, Extent back)
    {
        float tolerance = front.BodyWidth * BackMismatchTolerance;
        if (Mathf.Abs(front.BodyWidth - back.BodyWidth) > tolerance || Mathf.Abs(front.BodyCenterX - back.BodyCenterX) > tolerance)
            Debug.LogWarning($"DOKKAEBI_VISUAL {code}: 뒷모습 몸통이 앞모습과 다릅니다. " +
                             $"너비 {front.BodyWidth:0.###}/{back.BodyWidth:0.###}, 중심 {front.BodyCenterX:0.###}/{back.BodyCenterX:0.###}. 앞모습 배율을 그대로 씁니다.");
    }

    /// <summary>배율 1에서 잰 몸통과 전체 렌더러의 범위.</summary>
    private readonly struct Extent
    {
        public readonly float BodyWidth, BodyCenterX, MinX, MaxX, MinY, MaxY;

        public Extent(float bodyWidth, float bodyCenterX, float minX, float maxX, float minY, float maxY)
        { BodyWidth = bodyWidth; BodyCenterX = bodyCenterX; MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; }
    }
}
