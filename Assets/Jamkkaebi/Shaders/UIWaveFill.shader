// 공용 로딩 화면의 도깨비 실루엣을 그리는 UI 셰이더. 스프라이트의 알파로 모양을 잡고, 물결 아래는 _FillColor, 위는 _EmptyColor로 칠한다.
// 물높이(_Progress)와 물결 위치(_Phase)는 스크립트(LoadingOverlay)가 매 프레임 넣는다.
// UI/Default와 같은 스텐실·RectMask2D 자르기·알파 자르기를 지원한다.
Shader "Jamkkaebi/UI/WaveFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // 물결 위(아직 차지 않은 곳)의 색.
        _EmptyColor ("Empty Color", Color) = (0,0,0,1)
        // 물결 아래(차오른 곳)의 색.
        _FillColor ("Fill Color", Color) = (1,1,1,1)
        // 0이면 비어 있고 1이면 가득 찬다. 물결 마루·골이 남지 않게 진폭만큼 아래·위로 더 움직인다.
        _Progress ("Progress", Range(0, 1)) = 0.5
        // 차오른 색이 보이는 정도. 반복할 때 흰색을 검정으로 되돌리는 데 쓴다.
        _FillVisibility ("Fill Visibility", Range(0, 1)) = 1
        // 물결 높이. 그림 높이 대비 비율(시안은 약 0.075).
        _Amplitude ("Wave Amplitude", Range(0, 0.3)) = 0.075
        // 그림 너비 안에 들어가는 물결 수(시안은 1).
        _Waves ("Waves Across", Range(0.25, 4)) = 1
        // 물결의 가로 위치(0~1이 한 파장). 늘면 오른쪽으로 흐른다.
        _Phase ("Wave Phase", Float) = 0
        // 스프라이트가 텍스처에서 차지하는 UV 영역(xMin, yMin, xMax, yMax). 아틀라스에 묶여도 물높이가 그림 기준이 되게 스크립트가 넣는다.
        _UVRect ("Sprite UV Rect", Vector) = (0,0,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
            // 물결 경계를 화면 픽셀 너비로 부드럽게 하려고 fwidth를 쓴다
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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
            fixed4 _Color;
            fixed4 _EmptyColor;
            fixed4 _FillColor;
            float _Progress;
            half _FillVisibility;
            float _Amplitude;
            float _Waves;
            float _Phase;
            float4 _UVRect;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // 그림 안에서의 위치(왼쪽 아래 0, 오른쪽 위 1)
                float2 local = (IN.texcoord - _UVRect.xy) / max(_UVRect.zw - _UVRect.xy, 1e-5);

                // 물결의 가운데 높이. 0일 때는 마루도 그림 아래에, 1일 때는 골도 그림 위에 있게 진폭만큼 넓혀 움직인다.
                float level = lerp(-_Amplitude, 1.0 + _Amplitude, _Progress);
                // _Phase가 늘면 물결이 오른쪽으로 흐른다. 0이면 시안처럼 왼쪽이 마루, 오른쪽이 골이다.
                float surface = level + _Amplitude * sin(6.28318530718 * (_Waves * local.x - _Phase));

                // 수면보다 아래면 1. 경계는 화면 픽셀 한 칸 너비로 부드럽게 바꿔 계단이 보이지 않게 한다.
                float depth = surface - local.y;
                float edge = max(fwidth(depth), 1e-5);
                half filled = saturate(depth / edge + 0.5) * _FillVisibility;

                half4 shape = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                half4 color = lerp(_EmptyColor, _FillColor, filled);
                color.a *= shape.a;
                color *= IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                color.rgb *= color.a;
                return color;
            }
        ENDCG
        }
    }
}
