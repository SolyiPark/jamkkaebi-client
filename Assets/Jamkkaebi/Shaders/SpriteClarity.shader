// 홈에서 돌아다니는 도깨비를 선명도에 따라 흐리게(흐려짐) 또는 흐린 흑백(재봉인)으로 그리는 스프라이트 셰이더.
// 도깨비는 여러 파츠 그림이 겹쳐 있어, 파츠마다 반투명하게 그리면 겹친 곳이 진해지고 뒤 파츠가 비쳐 보인다.
// 그래서 한 덩어리 그림처럼 보이게 스텐실로 한 픽셀에 한 파츠만 그린다:
// 도깨비 하나의 파츠들은 앞 파츠부터 그려지고(DokkaebiClarityLook이 정렬 순서를 뒤집는다), 먼저 그린 픽셀에 도깨비마다 다른 값을 남긴다.
// 같은 값이 남은 픽셀에는 뒤 파츠가 그리지 않는다. 스텐실의 위 4비트만 써서 아래 비트(Sprite Mask 등)와 섞이지 않는다.
Shader "Jamkkaebi/Sprite/Clarity"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // 0이면 흑백, 1이면 원래 색.
        _Saturation ("Saturation", Range(0, 1)) = 1
        // 도깨비 전체의 불투명도.
        _Alpha ("Alpha", Range(0, 1)) = 1
        // 이보다 옅은 가장자리 픽셀은 그리지 않는다(뒤 파츠가 그 자리를 채운다).
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        // 도깨비마다 다른 값(16의 배수, 16~240).
        _StencilRef ("Stencil Ref", Float) = 16

        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_StencilRef]
            ReadMask 240
            WriteMask 240
            Comp NotEqual
            Pass Replace
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
        CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            half _Saturation;
            half _Alpha;
            half _Cutoff;

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 color = SampleSpriteTexture(IN.texcoord) * IN.color;
                clip(color.a - _Cutoff);
                // 밝기만 남긴다(BT.601 가중치). 작업대 흑백 셰이더(Jamkkaebi/UI/Grayscale)와 같다.
                half gray = dot(color.rgb, half3(0.299, 0.587, 0.114));
                color.rgb = lerp(half3(gray, gray, gray), color.rgb, _Saturation);
                color.a *= _Alpha;
                color.rgb *= color.a;
                return color;
            }
        ENDCG
        }
    }
}
