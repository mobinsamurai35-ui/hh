// Air with something in it: low uneven mist, a halo around every flame, and shafts where the sun or moon gets past a roof.
// Drawn small, then laid over the picture along the edges of things. Keep this file in Assets/Resources.
Shader "Hidden/Lamplit/Mist"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    #define FLAMES 24
    float4 _MistFlame[FLAMES];        // Place, and how far it reaches.
    float4 _MistColor[FLAMES];
    int _MistCount;
    float4 _MistAir;                  // Thickness, height it thins out over, floor, how much the wind moves it.
    float4 _MistTint;                 // Colour of the mist itself, already lit by the sky.
    float4 _MistSize;                 // One over the size of the small picture.

    float Hash(float3 p)
    {
        p = frac(p * 0.3183099 + 0.1);
        p *= 17.0;
        return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
    }

    float Noise(float3 p)
    {
        float3 i = floor(p), f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
    }

    float Speck(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

    float Thick(float3 at)
    {
        float3 drift = float3(_Time.y * 0.21, _Time.y * 0.03, _Time.y * 0.09) * _MistAir.w;
        float banks = Noise(at * 0.055 + drift * 0.35) * 0.62 + Noise(at * 0.19 + drift) * 0.38;
        float high = max(at.y - _MistAir.z, 0.0);
        return _MistAir.x * exp(-high / _MistAir.y) * (0.25 + 1.5 * banks * banks * 1.6);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "Mist"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float raw = SampleSceneDepth(uv);
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 eye = GetCameraPositionWS();
                float3 way = world - eye;
                float whole = length(way);
                way /= max(whole, 1e-4);
                float far = min(whole, 190.0);

                // The mist and the shafts are walked through; steps grow with distance.
                const int steps = 14;
                float jitter = Speck(input.positionCS.xy + frac(_Time.y * 7.13) * 61.0);
                float clear = 1.0;
                float3 sum = 0.0;
                float before = 0.0;
                float side = saturate(dot(way, _MainLightPosition.xyz));
                float phase = 0.10 + 0.9 * pow(side, 6.0);
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + jitter) / steps;
                    float z = far * t * t;
                    float dz = z - before;
                    before = z;
                    float3 at = eye + way * z;
                    float thick = Thick(at) * smoothstep(1.5, 9.0, z);
                    float sun = 1.0;
                    #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    sun = MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
                    #endif
                    float3 light = _MistTint.rgb + _MainLightColor.rgb * (sun * phase * 0.55);
                    sum += clear * light * (thick * dz);
                    clear *= exp(-thick * dz);
                }

                // Flames need no steps: light from a point, gathered along a line, has an exact answer.
                for (int k = 0; k < _MistCount; k++)
                {
                    float3 to = _MistFlame[k].xyz - eye;
                    float along = dot(to, way);
                    float3 off = to - way * along;
                    float gap = sqrt(dot(off, off) + 0.05);
                    float reach = _MistFlame[k].w;
                    if (gap > reach) continue;
                    float seen = atan((whole - along) / gap) + atan(along / gap);
                    float edge = 1.0 - gap / reach;
                    float near = saturate(1.0 - (length(to) - 60.0) / 70.0);
                    float3 middle = eye + way * clamp(along, 0.0, whole);
                    float dusty = 0.55 + 0.9 * Noise(middle * 0.8 + float3(0.0, -_Time.y * 0.25, _Time.y * 0.1));
                    sum += _MistColor[k].rgb * (max(seen, 0.0) / gap * edge * edge * near * dusty);
                }

                return float4(sum, clear);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay Over"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                // Four neighbours of the small picture, each counted by how close its depth is to this pixel's.
                float2 uv = input.texcoord;
                float here = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float4 sum = 0.0;
                float weight = 0.0;
                for (int x = -1; x <= 1; x++)
                {
                    for (int y = -1; y <= 1; y++)
                    {
                        float2 at = uv + float2(x, y) * _MistSize.xy;
                        float there = LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams);
                        float w = (x == 0 && y == 0 ? 1.0 : 0.55) * exp(-abs(there - here) / (0.06 * here + 0.1)) + 1e-4;
                        sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, at) * w;
                        weight += w;
                    }
                }

                return sum / weight;
            }
            ENDHLSL
        }
    }
}
