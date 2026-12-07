// 셸 하단 탭 줄 뒤에 까는 흐림+밝은 그라데이션 UI 셰이더(친구 탭).
// _MainTex는 탭 화면의 렌더 텍스처다(RawImage.texture). uvRect로 이 층이 덮는 아래쪽 조각만 받아, 그 조각을 흐리게 다시 그린다.
// 렌더 텍스처를 직접 읽으므로 화면 복사(GrabPass, URP에서 쓸 수 없음)가 필요 없다. 셸의 바는 렌더 텍스처에 없어 흐림에 섞이지 않는다.
// 흐림은 위쪽이 투명하고 아래로 갈수록 진해진다(시안: 0% 투명 → 35% 0.6 → 70% 불투명).
// 그 위에 _MaskTex(ShellTabGradient)의 투명도 모양으로 _Tint(#ebeaea)를 덮는다. 원래 그림은 어두운 색이라 색은 쓰지 않고 투명도만 쓴다.
// 정점 색(셸이 팝업 때 바를 어둡게 하는 색)은 _Tint에만 곱한다. 흐린 화면은 이미 탭 화면의 막으로 어두워져 있기 때문이다.
Shader "Jamkkaebi/UI/ToolbarBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Tab Texture", 2D) = "white" {}
        _MaskTex ("Gradient Mask", 2D) = "white" {}
        _Tint ("Gradient Color", Color) = (0.922, 0.918, 0.918, 1)
        // 흐림 반경(렌더 텍스처 px). 시안의 blur(16px)에 해당한다.
        _Radius ("Blur Radius", Float) = 16
        // 셸(TabHost)이 매 프레임 RawImage.uvRect를 넣는다. 프로퍼티로 선언해야 머티리얼 복사(마스크 등) 때도 값이 따라간다.
        [HideInInspector] _UVRect ("Tab UV Rect", Vector) = (0,0,1,1)
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _MaskTex;
            fixed4 _Tint;
            fixed4 _Color;
            float _Radius;
            float4 _ClipRect;
            // RawImage.uvRect(x, y, 너비, 높이). 층 안의 세로 위치(0 아래 ~ 1 위)를 구하는 데 쓴다. 셸이 매 프레임 넣는다.
            float4 _UVRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            // 5×5 칸을 반경 안에 고르게 놓고 가우스 가중치로 섞는다. 칸 사이가 넓어도 쌍선형 보간이 메운다.
            half3 Blur(float2 uv)
            {
                float2 step = _MainTex_TexelSize.xy * (_Radius / 2);
                half3 sum = 0;
                half total = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                {
                    [unroll] for (int x = -2; x <= 2; x++)
                    {
                        half weight = exp(-(x * x + y * y) / 4.5);
                        sum += tex2D(_MainTex, uv + float2(x, y) * step).rgb * weight;
                        total += weight;
                    }
                }
                return sum / total;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // 층 안의 세로 위치. 0이 아래 끝, 1이 위 끝이다.
                float local = saturate((IN.texcoord.y - _UVRect.y) / max(_UVRect.w, 1e-5));
                float down = 1 - local;
                // 흐림의 진하기: 위 끝 0, 35%에서 0.6, 70%부터 1.
                half blurAlpha = down < 0.35 ? down / 0.35 * 0.6 : saturate(0.6 + (down - 0.35) / 0.35 * 0.4);
                // 그라데이션 모양: 원래 그림의 투명도(가로 가운데 세로 줄).
                half gradient = tex2D(_MaskTex, float2(0.5, local)).a;

                half3 blurred = Blur(IN.texcoord);
                half3 tint = _Tint.rgb * IN.color.rgb;
                // 흐림 위에 그라데이션을 덮은 값(곱한 알파).
                half alpha = gradient + blurAlpha * (1 - gradient);
                half3 rgb = tint * gradient + blurred * blurAlpha * (1 - gradient);
                fixed4 color = fixed4(rgb, alpha) * IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                return color;
            }
        ENDCG
        }
    }
}
