using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 글자에 외곽선을 두르는 TMP 머티리얼을 글꼴 폴더에 만든다. 화면을 짓는 에디터 메뉴들이 함께 쓴다.
/// </summary>
/// <remarks>
/// TMP의 외곽선은 머티리얼 값이다. 글꼴 기본 머티리얼을 고치면 그 글꼴을 쓰는 모든 글자에 외곽선이 생기므로,
/// 복사본(머티리얼 프리셋)을 따로 만들어 필요한 글자에만 쓴다. 이미 있으면 두께·색은 그대로 두고 아틀라스 값만 맞춘다.
/// 두께는 만든 머티리얼의 Outline Thickness·Face Dilate로 조절한다.
/// </remarks>
public static class TmpOutlineMaterials
{
    private const string FontFolder = "Assets/Jamkkaebi/Fonts/TMP";

    /// <param name="font">외곽선을 두를 글꼴.</param>
    /// <param name="suffix">파일 이름 끝에 붙일 말. 같은 글꼴에 색이 다른 외곽선을 여러 개 만들 때 구분한다.</param>
    /// <param name="outline">외곽선 색.</param>
    /// <param name="width">처음 만들 때의 외곽선 두께(0~1).</param>
    /// <param name="dilate">처음 만들 때 글자를 키우는 정도. 외곽선이 글자 안쪽을 덜 먹게 한다.</param>
    /// <returns>머티리얼. 글꼴이 없으면 null.</returns>
    public static Material GetOrCreate(TMP_FontAsset font, string suffix, Color outline, float width = 0.45f, float dilate = 0.4f)
    {
        if (font == null) return null;
        string path = $"{FontFolder}/{font.name} {suffix}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            // 폰트를 다시 구우면 아틀라스가 바뀌므로 아틀라스 관련 값만 폰트에 맞춘다
            existing.SetTexture(ShaderUtilities.ID_MainTex, font.material.GetTexture(ShaderUtilities.ID_MainTex));
            existing.SetFloat(ShaderUtilities.ID_GradientScale, font.material.GetFloat(ShaderUtilities.ID_GradientScale));
            existing.SetFloat(ShaderUtilities.ID_TextureWidth, font.material.GetFloat(ShaderUtilities.ID_TextureWidth));
            existing.SetFloat(ShaderUtilities.ID_TextureHeight, font.material.GetFloat(ShaderUtilities.ID_TextureHeight));
            EditorUtility.SetDirty(existing);
            return existing;
        }

        var material = new Material(font.material);
        material.EnableKeyword(ShaderUtilities.Keyword_Outline);
        material.SetColor(ShaderUtilities.ID_OutlineColor, outline);
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
        material.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
