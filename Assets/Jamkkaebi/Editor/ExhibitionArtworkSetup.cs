using Jamkkaebi.Scripts.UI.Exhibition;
using UnityEditor;
using UnityEngine;

/// <summary>홈과 방문 스테이지에서 공유하는 배경 레이어의 정렬·합성 설정입니다.</summary>
public static class ExhibitionArtworkSetup
{
    private static readonly float[] Parallax = { .015f, .055f, .025f, .11f, .18f, .27f, .32f, .36f, .01f, 0 };
    private static readonly int[] Orders = { 0, 10, 20, 30, 100, 2000, 2010, 2020, 2100, 2110 };

    /// <summary>홈 배경의 흰 바탕(HomeBG.psd의 "레이어 0"). 1~10번 아래에 깔고 화면을 늘 덮는다.</summary>
    public const int BaseNumber = 0;
    /// <summary>하늘(1번). 원경 산이 옅게 그려져 있다.</summary>
    public const int SkyNumber = 1;
    /// <summary>흰 달(3번).</summary>
    public const int MoonNumber = 3;
    /// <summary>홈의 흰 바탕 정렬 순서. 하늘(0)보다 아래다.</summary>
    public const int BaseOrder = -10;
    /// <summary>홈의 달 정렬 순서. 하늘(0)과 뒷산(10) 사이다. 원본에서 달은 뒷산과 겹치지 않으므로 제자리에서는 그림이 같다.</summary>
    public const int HomeMoonOrder = 5;

    /// <summary>1~10번 배경의 원본 Sprite와 홈 기준 정렬·불투명도·크기 정책을 연결합니다. 친구 방문 스테이지가 씁니다.</summary>
    public static void Configure(GameObject layer, int number, Material material)
    {
        var renderer = layer.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite(number);
        renderer.sharedMaterial = material;
        renderer.sortingOrder = Orders[number - 1];
        layer.GetComponent<ExhibitionLayer>().Configure(Parallax[number - 1], (number - 1) * .09f,
            Opacity(number), number == 1,
            number == 2 || number == 4 || number == 6 || number == 7 || number == 8);
    }

    /// <summary>
    /// 홈 배경 0~10번을 원본(Design/Jamkkaebi/UI/Home/HomeBG.psd)과 같은 합성으로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>0번(흰 바탕)만 화면을 덮도록 늘어나고, 1~10번은 모두 같은 배율(원본 크기)이라 서로의 자리가 원본과 같습니다.
    /// 홈 카메라가 그림으로 화면을 덮게 맞추므로(<see cref="ExhibitionCameraController.CoverArtwork"/>) 늘이지 않아도 빈 곳이 없습니다.</item>
    /// <item>달(3번)은 하늘(1번)과 한 몸으로 움직입니다. 시차·등장 연출이 하늘과 같고, 뒷산(2번)보다 뒤에 그립니다.</item>
    /// <item>하늘과 달은 전처럼 처음부터 보이고, 나머지의 시차·등장 지연·불투명도는 방문 스테이지와 같습니다.</item>
    /// </list>
    /// </remarks>
    public static void ConfigureHome(GameObject layer, int number, Material material)
    {
        var renderer = layer.GetComponent<SpriteRenderer>();
        renderer.sprite = LoadSprite(number);
        renderer.sharedMaterial = material;
        var exhibitionLayer = layer.GetComponent<ExhibitionLayer>();
        if (number == BaseNumber)
        {
            renderer.sortingOrder = BaseOrder;
            exhibitionLayer.Configure(0, 0, 1, true);
            return;
        }
        renderer.sortingOrder = number == MoonNumber ? HomeMoonOrder : Orders[number - 1];
        // 달은 하늘의 움직임을 그대로 쓴다.
        int motion = number == MoonNumber ? SkyNumber : number;
        exhibitionLayer.Configure(Parallax[motion - 1], (motion - 1) * .09f, Opacity(number), false, false,
            motion == SkyNumber);
    }

    private static float Opacity(int number) => number == 10 ? .075f : number == 9 ? .22f : 1;

    private static Sprite LoadSprite(int number)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Jamkkaebi/Art/Exhibition/Artwork{number:00}.png");
        if (!sprite) throw new System.InvalidOperationException($"배경 {number:00}의 Sprite가 없습니다.");
        return sprite;
    }
}
