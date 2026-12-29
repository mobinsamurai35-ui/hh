// Draws one forged piece of the interface. All of the drawing is in LampForge.hlsl. Keep both in Assets/Resources.
Shader "Lamplit/UIForge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _Shape ("Shape: 0 vitals, 1 boss, 2 window", Float) = 0
        _Box ("Drawn area in pixels", Vector) = (-190,-165,560,195)
        _Size ("Size of a boss bar or window", Vector) = (0,0,0,0)
        _Fill ("Energy, health, stamina, hit", Vector) = (1,1,1,0)
        _Trail ("The same, falling late", Vector) = (1,1,1,0)
        _Being ("From, to, change, power", Vector) = (8,8,1,1)
        _Clock ("Seconds", Float) = 0
        _DeepA ("Deep, before", Color) = (0,0,0,1)
        _BrightA ("Bright, before", Color) = (1,1,1,1)
        _AccentA ("Accent, before", Color) = (1,1,1,1)
        _DeepB ("Deep", Color) = (0,0,0,1)
        _BrightB ("Bright", Color) = (1,1,1,1)
        _AccentB ("Accent", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        // Premultiplied: metal and ice cover what is behind them, light only adds to it. Both in one pass.
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UIForge"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _ClipRect, _Box, _Size, _Fill, _Trail, _Being;
            float _Shape, _Clock;
            float4 _DeepA, _BrightA, _AccentA, _DeepB, _BrightB, _AccentB;

            #include "LampForge.hlsl"

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = lerp(_Box.xy, _Box.zw, i.uv);
                float4 color = forge(p, _Shape, _Size.xy, _Fill, _Trail.xyz, _Being.x, _Being.y, _Being.z, _Clock,
                    _DeepA.rgb, _BrightA.rgb, _AccentA.rgb, _DeepB.rgb, _BrightB.rgb, _AccentB.rgb, _Being.w);
                #ifdef UNITY_COLORSPACE_GAMMA
                color.rgb = LinearToGammaSpace(max(color.rgb, 0.0));
                #endif
                color *= i.color.a;   // Canvas groups fade the whole piece.
                #ifdef UNITY_UI_CLIP_RECT
                color *= UnityGet2DClipping(i.local.xy, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
