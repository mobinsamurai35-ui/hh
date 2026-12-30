// The solid part of a power: crystal, horn, or a slab of the road pushed up from below. Black, lit by the scene, with the being's own
// light in its cracks and along its rim. It is eaten away at the end instead of fading. Keep it in Assets/Resources.
Shader "Lamplit/Spire"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.05, 0.02, 0.01, 1)
        _Bright ("Bright", Color) = (1, 0.5, 0.2, 1)
        _Accent ("Accent", Color) = (1, 0.9, 0.7, 1)
        _Kind ("Kind", Float) = 2
        _Life ("Age", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
        _Power ("Light", Float) = 2.4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "LampElement.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Deep, _Bright, _Accent;
            float _Kind, _Life, _Seed, _Power;
        CBUFFER_END

        struct Attributes { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 body : TEXCOORD2; float2 uv : TEXCOORD3; float fog : TEXCOORD4; };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.world = TransformObjectToWorld(input.position);
            output.position = TransformWorldToHClip(output.world);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.body = input.position * length(TransformObjectToWorldDir(float3(0, 1, 0), false));
            output.uv = input.uv;
            output.fog = ComputeFogFactor(output.position.z);
            return output;
        }

        /// How much of it is left here, and how close the edge of what is gone.
        float Left(Varyings input)
        {
            float n = Fbm(float2(input.uv.x * 5.0 + _Seed, input.body.y * 2.6)) * 0.75 + 0.25 * saturate(1.0 - input.uv.y);
            return n - lerp(-0.2, 1.05, smoothstep(0.62, 1.0, _Life));
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            float4 Frag(Varyings input) : SV_Target
            {
                float left = Left(input);
                clip(left);
                int kind = (int)round(_Kind);
                float3 n = normalize(input.normal), eye = normalize(_WorldSpaceCameraPos - input.world);
                n = dot(n, eye) < 0.0 ? -n : n;          // Thin and torn shapes show both sides.
                float2 q = float2(input.uv.x * 4.0, input.body.y * 1.7) + _Seed;
                float3 c = Cells(q * (kind == 5 ? 0.8 : 1.6));
                float rim = pow(1.0 - saturate(dot(n, eye)), 3.0), young = 1.0 - smoothstep(0.0, 0.7, _Life), foot = exp(-input.uv.y * 4.0);
                float crack = smoothstep(0.075, 0.0, c.x) * smoothstep(0.25, 0.7, c.y + 0.5 * foot);
                float heat = kind == 5 ? rim * 0.9 + smoothstep(0.03, 0.0, c.x) * 0.35 + foot * 0.25
                    : kind == 7 ? pow(1.0 - saturate(dot(n, eye)), 7.0) * 0.8
                    : kind == 2 ? crack * 0.65 + rim * 0.30 + smoothstep(0.80, 1.0, input.uv.y) * 0.55
                    : crack * (0.55 + 0.6 * foot) + rim * 0.12;
                heat = heat * (0.35 + 0.65 * young) + smoothstep(0.10, 0.0, left) * 1.1;
                float3 stone = kind == 7 ? float3(0.0035, 0.0035, 0.004) : kind == 5 ? lerp(_Deep.rgb, _Bright.rgb, 0.18) : kind == 0 || kind == 4 || kind == 6 ? float3(0.055, 0.053, 0.055) : _Deep.rgb * 0.45 + 0.012;
                stone *= 0.65 + 0.7 * Fbm(q * 2.3);
                Light sun = GetMainLight();
                float3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)), half_ = normalize(sun.direction + eye);
                float3 shine = sun.color * pow(saturate(dot(n, half_)), kind == 7 ? 160.0 : kind == 5 ? 90.0 : 24.0) * (kind == 7 ? 1.3 : kind == 5 ? 0.9 : 0.12);
                float3 color = stone * light + shine + Burn(_Deep.rgb, _Bright.rgb, _Accent.rgb, heat) * heat * _Power;
                return float4(MixFog(color, input.fog), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            float Depth(Varyings input) : SV_Target { clip(Left(input)); return input.position.z; }
            ENDHLSL
        }
    }
}
