using System;
using System.Linq;
using Jamkkaebi.Scripts.UI.Friends;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 전시 표현 카탈로그의 도깨비 9종에 리깅 앞·뒤 프리팹과 배율을 다시 적습니다.
/// 홈과 친구 방문이 같은 카탈로그를 쓰므로 둘 다 바뀝니다. 건물 항목은 그대로 둡니다.
/// </summary>
/// <remarks>
/// 18개 psb는 같은 캔버스에 같은 픽셀 크기로 그렸고 다리(몸통 아래쪽)는 픽셀 하나까지 같다.
/// 그래서 9종 모두 <b>같은 배율과 같은 바닥 접점</b>을 쓴다. 날개·옷자락·꼬리가 있는 도깨비는 그만큼 전체가 크다.
/// 몸통 레이어 너비로 각각 맞추면 옷자락까지 몸통 레이어에 그린 도깨비(향산이 A2)만 작아지므로 쓰지 않는다.
/// 기준은 몸통 레이어가 표준 모양인 A1 앞모습이고, 다른 프리팹의 바닥(몸통 아래 끝)과 손 위치가 기준과 1픽셀 넘게 다르면 경고한다.
/// </remarks>
public static class DokkaebiVisualCatalogSync
{
    private const string CatalogPath = "Assets/Jamkkaebi/Configuration/ExhibitionVisualCatalog.asset";
    private const string PrefabFolder = "Assets/Jamkkaebi/Prefabs/Characters/";

    /// <summary>몸통 스프라이트의 오브젝트 이름. 대문자 Body는 본이다. 다리가 이 레이어 아래쪽에 있다.</summary>
    private const string BodyName = "body";

    /// <summary>캔버스 위치 확인에 쓰는 손 스프라이트. 모든 도깨비에서 같은 자리에 있다.</summary>
    private const string HandName = "hand_R";

    /// <summary>배율과 바닥 접점을 잴 기준 프리팹. 몸통 레이어가 다리와 몸통만 담은 표준 모양이다.</summary>
    private const string ReferenceCode = "A1";

    /// <summary>
    /// 칸 위에서 기준 도깨비의 몸통이 차지할 너비(플랫폼 로컬 단위). 모든 도깨비가 같은 배율이라 몸통 크기도 같다.
    /// 날개 없는 C2가 이전 카탈로그(전체 폭 0.3 맞춤)와 같은 크기가 되는 값이다.
    /// </summary>
    internal const float BodyWidth = .27f;

    /// <summary>터치 영역 너비를 몸통 너비의 몇 배로 할지.</summary>
    private const float TouchWidthRatio = 1.2f;

    /// <summary>바닥·손 위치가 기준과 이 픽셀 수보다 많이 다르면 경고한다.</summary>
    private const float MismatchPixels = 1.5f;

    /// <summary>relicId 1~9 순서의 코드. 서버 ContentSeedData의 순서(행 A·B·C × 열 1·2·3)와 같다.</summary>
    private static readonly string[] Codes = { "A1", "A2", "A3", "B1", "B2", "B3", "C1", "C2", "C3" };

    [MenuItem("Jamkkaebi/Exhibition/Sync Dokkaebi Visuals")]
    public static void Sync()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ExhibitionVisualCatalog>(CatalogPath);
        if (!catalog) throw new InvalidOperationException($"전시 표현 카탈로그가 없습니다: {CatalogPath}");

        // 모든 도깨비가 같은 캔버스·같은 픽셀 크기로 그려졌으므로 배율과 바닥 접점은 기준 하나로 정한다.
        var reference = Measure(LoadPrefab("Dokkaebi_" + ReferenceCode));
        float scale = BodyWidth / reference.BodyWidth;
        // 몸통 가로 중심을 원점에 두어 좌우로 뒤집어도 몸통이 칸 가운데에 남고, 다리 아래 끝을 바닥에 댄다.
        var footOffset = new Vector2(-reference.BodyCenterX * scale, -reference.BodyMinY * scale);
        float touchWidth = BodyWidth * TouchWidthRatio;

        var relics = new ExhibitionVisualDefinition[Codes.Length];
        for (int i = 0; i < Codes.Length; i++)
        {
            int relicId = i + 1;
            var front = LoadPrefab("Dokkaebi_" + Codes[i]);
            var back = LoadPrefab("Dokkaebi_" + Codes[i] + "_Back");
            var frontSize = Measure(front);
            WarnIfOffCanvas(front.name, reference, frontSize);
            WarnIfOffCanvas(back.name, reference, Measure(back));

            var touchRect = new Rect(-touchWidth / 2, 0, touchWidth, (frontSize.MaxY - reference.BodyMinY) * scale);
            relics[i] = new ExhibitionVisualDefinition(relicId, front, Vector3.one * scale, footOffset, touchRect, back);
            Debug.Log($"DOKKAEBI_VISUAL {Codes[i]} relicId={relicId} scale={scale:0.######} " +
                      $"foot=({footOffset.x:0.####}, {footOffset.y:0.####}) touch={touchRect} " +
                      $"totalWidth={(frontSize.MaxX - frontSize.MinX) * scale:0.###} totalHeight={(frontSize.MaxY - frontSize.MinY) * scale:0.###}");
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
            var hand = renderers.FirstOrDefault(r => string.Equals(r.gameObject.name, HandName, StringComparison.Ordinal));
            float pixel = 1f / bodies[0].sprite.pixelsPerUnit;
            return new Extent(body.size.x, body.center.x, body.min.y, hand ? (Vector2)hand.bounds.max : (Vector2?)null, pixel,
                all.min.x, all.max.x, all.min.y, all.max.y);
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
    }

    /// <summary>바닥(몸통 아래 끝)이나 손이 기준과 다른 자리에 있으면, 같은 배율·접점을 쓸 때 발이 뜨거나 묻히므로 경고한다.</summary>
    private static void WarnIfOffCanvas(string name, Extent reference, Extent measured)
    {
        float tolerance = reference.Pixel * MismatchPixels;
        if (Mathf.Abs(measured.BodyMinY - reference.BodyMinY) > tolerance)
            Debug.LogWarning($"DOKKAEBI_VISUAL {name}: 다리 아래 끝이 기준({ReferenceCode})과 " +
                             $"{(measured.BodyMinY - reference.BodyMinY) / reference.Pixel:0.#}픽셀 다릅니다. 같은 캔버스로 만들었는지 확인하세요.");
        if (reference.HandMax.HasValue && measured.HandMax.HasValue &&
            Vector2.Distance(reference.HandMax.Value, measured.HandMax.Value) > tolerance * 8)
            Debug.LogWarning($"DOKKAEBI_VISUAL {name}: 손 위치가 기준({ReferenceCode})과 다릅니다. 같은 캔버스로 만들었는지 확인하세요.");
    }

    /// <summary>배율 1에서 잰 몸통과 전체 렌더러의 범위.</summary>
    private readonly struct Extent
    {
        public readonly float BodyWidth, BodyCenterX, BodyMinY, Pixel, MinX, MaxX, MinY, MaxY;
        public readonly Vector2? HandMax;

        public Extent(float bodyWidth, float bodyCenterX, float bodyMinY, Vector2? handMax, float pixel,
            float minX, float maxX, float minY, float maxY)
        {
            BodyWidth = bodyWidth; BodyCenterX = bodyCenterX; BodyMinY = bodyMinY; HandMax = handMax; Pixel = pixel;
            MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY;
        }
    }
}
