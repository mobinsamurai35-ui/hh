// Everything the beings throw, draw and leave behind. The dark is laid over the picture and the light is added to it in one go, so soot is
// really black and the one light in it really shines. The drawing itself is in LampElement.hlsl. Keep both in Assets/Resources.
Shader "Lamplit/Element"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.05, 0.02, 0.01, 1)
        _Bright ("Bright", Color) = (1, 0.5, 0.2, 1)
        _Accent ("Accent", Color) = (1, 0.9, 0.7, 1)
        _Kind ("Kind", Float) = 0
        _Shape ("Shape: 0 flies, 1 line, 2 ground, 3 shell, 4 lens, 5 stands, 6 bursts", Float) = 0
        _Life ("Age", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0
        _Power ("Light", Float) = 2.6
        _Stretch ("Length", Float) = 1
        [NoScaleOffset] _Sheet ("Simulated fire", 2D) = "black" {}
        [NoScaleOffset] _Under ("Fire behind the iron", 2D) = "black" {}
        _Sheeted ("0 drawn, 1 fire, 2 iron over fire, 3 a fire that never ends", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "LampElement.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Bright, _Accent;
                float _Kind, _Shape, _Life, _Seed, _Power, _Stretch, _Sheeted;
            CBUFFER_END
            TEXTURE2D(_Sheet); TEXTURE2D(_Under); SAMPLER(sampler_Sheet);

            /// One frame of a sheet of 64, between two of them. Red how hot, green how much it covers, blue the light on the soot.
            float3 Still(TEXTURE2D(sheet), float2 uv, float number, float2 dx, float2 dy)
            {
                number = floor(number);
                float2 cell = float2(fmod(number, 8.0), floor(number / 8.0));
                uv = clamp(uv, 0.006, 0.994);
                return SAMPLE_TEXTURE2D_GRAD(sheet, sampler_Sheet, float2(cell.x + uv.x, 8.0 - cell.y - 1.0 + uv.y) / 8.0, dx, dy).rgb;
            }
            float3 Film(TEXTURE2D(sheet), float2 uv, float number, bool forEver)
            {
                float2 dx = ddx(uv) / 8.0, dy = ddy(uv) / 8.0;
                float next = forEver ? fmod(number + 1.0, 64.0) : min(number + 1.0, 63.0);
                return lerp(Still(sheet, uv, number, dx, dy), Still(sheet, uv, next, dx, dy), frac(number));
            }

            struct Attributes { float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float4 color : COLOR; float fog : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world;
                if (_Shape > 4.5 && _Shape < 5.5)
                {
                    // It stands on its spot and turns to the eye about its own height, leaning a little in the wind.
                    float3 foot = TransformObjectToWorld(float3(0, 0, 0)), eye = _WorldSpaceCameraPos - foot;
                    float size = length(TransformObjectToWorld(float3(1, 0, 0)) - foot);
                    float3 side = normalize(cross(float3(0, 1, 0), float3(eye.x, 0.0001, eye.z)));
                    float lean = sin(_Time.y * 1.7 + _Seed) * 0.10 * input.uv.y * input.uv.y * step(_Kind, 7.5);
                    world = foot - side * ((input.uv.x * 2.0 - 1.0 + lean) * size) + float3(0, input.uv.y * size * _Stretch, 0);
                }
                else if (_Shape > 5.5)
                {
                    float3 middle = TransformObjectToWorld(float3(0, 0, 0)), eye = normalize(_WorldSpaceCameraPos - middle), side = normalize(cross(float3(0, 1, 0), eye)), up = cross(eye, side);
                    float size = length(TransformObjectToWorld(float3(1, 0, 0)) - middle), turn = _Seed * 1.7;
                    float2 q = Spin(input.uv * 2.0 - 1.0, turn);
                    world = middle + (side * q.x + up * q.y) * size + eye * size * 0.35;
                }
                else if (_Shape < 0.5 || _Shape > 3.5)
                {
                    // It lies along its own path and always shows its broad side.
                    float3 middle = TransformObjectToWorld(float3(0, 0, 0)), ahead = TransformObjectToWorldDir(float3(0, 0, 1)), eye = normalize(_WorldSpaceCameraPos - middle);
                    float size = length(TransformObjectToWorld(float3(1, 0, 0)) - middle);
                    float3 side = cross(ahead, eye);
                    float broad = length(side);
                    side = broad > 0.05 ? side / broad : normalize(cross(float3(0, 1, 0), eye));
                    float3 up = _Shape > 3.5 ? normalize(cross(eye, side)) : normalize(lerp(cross(eye, side), ahead, saturate(broad * 1.6)));
                    float2 q = input.uv * 2.0 - 1.0;
                    world = middle + side * (q.x * size) + up * (q.y * size * (_Shape > 3.5 ? 1.0 : lerp(1.0, _Stretch, broad)));
                }
                else world = TransformObjectToWorld(input.position);
                output.world = world;
                output.position = TransformWorldToHClip(world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.color = input.color;
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            float4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                int kind = (int)round(_Kind);
                float2 p = input.uv * 2.0 - 1.0, screen = GetNormalizedScreenSpaceUV(input.position);
                float t = _Time.y, soft = 1.0;
                float behind = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams), here = LinearEyeDepth(input.world, UNITY_MATRIX_V);
                float3 what;
                float glow = 0.0;         // Firelight on black smoke.
                if (_Sheeted > 0.5)
                {
                    float own = _Seed;
                    if (_Sheeted > 2.5) { float3 spot = TransformObjectToWorld(float3(0, 0, 0)); own = frac(dot(spot, float3(0.371, 0.113, 0.733))) * 40.0; }     // One paint for all bowls, each with a fire of its own.
                    float flip = frac(own * 3.17) > 0.5 ? 1.0 : -1.0;
                    float3 f;
                    if (_Shape < 0.5)
                    {
                        // The flame hangs back from what flies: its foot is the front.
                        float2 q = float2(p.x * 0.5 * flip + 0.5, 1.0 - (p.y * 0.5 + 0.5) * 1.04);
                        q.x += (Fbm(float2(p.x * 1.4 + _Seed, p.y * 1.3 + t * 3.0)) - 0.47) * 0.16 * q.y;
                        f = Film(_Sheet, q, fmod(t * 52.0 + _Seed * 11.0, 64.0), true);
                        float ball = exp(-dot(p - float2(0.0, 0.72), (p - float2(0.0, 0.72)) * float2(1.0, 2.4)) * 16.0);
                        f = max(f, float3(ball * 1.2, ball, 0.0));
                        soft = saturate((behind - here) * 3.0);
                    }
                    else if (_Shape > 5.5)
                    {
                        f = Film(_Sheet, p * float2(flip, 1.0) * 0.5 + 0.5, _Life * 62.9, false);
                        soft = saturate((behind - here) * 1.2) * saturate((here - 1.0) * 0.6);
                    }
                    else
                    {
                        float up = 1.0 - pow(1.0 - saturate(_Life * 8.0), 3.0), y = input.uv.y / max(up, 0.03);
                        float2 q = float2(p.x * 0.5 * flip + 0.5, y);
                        q.x += (Fbm(float2(p.x * 1.1 + _Seed, input.uv.y * 2.0 - t * 1.4)) - 0.47) * 0.10 * input.uv.y;
                        float number = _Life * (_Sheeted > 1.5 ? 62.9 : 47.0);          // The fire has burnt out by then.
                        if (_Sheeted > 2.5)
                        {
                            q.y = input.uv.y;
                            up = 1.0;
                            y = input.uv.y;
                            f = Film(_Sheet, q, fmod(t * 30.0 + own * 9.0, 64.0), true) * smoothstep(1.0, 0.72, input.uv.y) * smoothstep(1.0, 0.8, abs(p.x));
                        }
                        else if (_Sheeted > 1.5)
                        {
                            float3 iron = Film(_Sheet, float2(p.x * 0.5 * flip + 0.5, input.uv.y), number, false), fire = Film(_Under, q, number * 0.75, false);
                            f = float3(saturate(iron.r + fire.r * 0.42 * (1.0 - iron.r)), max(iron.g, fire.g * 0.85), max(iron.b, fire.b));
                        }
                        else f = Film(_Sheet, q, number, false);
                        f *= step(y, 1.0);
                        // The foot is round and ragged: a fire has no straight edge where it leaves the ground.
                        float foot = input.uv.y * max(_Stretch, 1.0) - 0.05 - p.x * p.x * 0.10 - 0.09 * Fbm(float2(p.x * 5.0 + _Seed, t * 2.6 + _Seed));
                        soft = saturate((behind - here) * 1.3) * saturate((here - 1.3) * 0.45) * smoothstep(0.0, 0.16, foot + 0.06);
                    }
                    // The finest threads are smaller than the sheet can hold.
                    float fine = Fbm(float2(p.x * 7.0 + _Seed, input.uv.y * 9.0 * max(_Stretch, 1.0) * 0.5 - t * 6.0));
                    what = float3(saturate(f.g * 1.15), saturate(f.r * (0.72 + 0.62 * fine)), 0.0);
                    glow = f.b * f.g * (1.0 - f.r);
                }
                else if (_Shape < 0.5) { what = Flying(kind, p, t, _Seed); soft = saturate((behind - here) * 4.0); }
                else if (_Shape < 1.5) { what = Drawn(kind, float2(p.x, input.uv.y), t, _Seed, _Life) * input.color.a; soft = saturate((behind - here) * 5.0); }
                else if (_Shape < 2.5) { what = Marked(kind, p, _Seed, _Life, max(_Stretch, 1.0)); }
                else if (_Shape < 3.5)
                {
                    // A shell: seen at its rim, and where whatever it is made of drifts across it.
                    float3 eye = normalize(_WorldSpaceCameraPos - input.world), n = normalize(input.normal);
                    float rim = pow(1.0 - abs(dot(eye, n)), 3.0);
                    float2 q = float2(atan2(n.z, n.x) * 2.5, n.y * 3.0);
                    float3 skin = kind == 5 || kind == 2 || kind == 4 ? float3(0.3, smoothstep(0.07, 0.0, Cells(q * 1.6 + _Seed).x), 0) : float3(0.4, smoothstep(0.10, 0.0, abs(Fbm(q + float2(t * 0.5, -t * 0.3) + _Seed) - 0.48)), 0);
                    float touch = exp(-abs(behind - here) * 2.2) * step(0.02, behind);
                    float life = smoothstep(0.0, 0.12, _Life) * smoothstep(1.0, 0.85, _Life);
                    what = float3(rim * 0.45 + skin.y * 0.25 * (0.3 + rim), rim * 0.32 + skin.y * (0.10 + 0.5 * rim) + touch * 0.55, 0) * life * (front ? 1.0 : 0.55);
                }
                else if (_Shape > 4.5)
                {
                    what = Risen(kind, float2(p.x, input.uv.y), t, _Seed, _Life, max(_Stretch, 1.0));
                    soft = saturate((behind - here) * 1.6) * saturate((here - 1.3) * 0.45);       // Never a wall in front of the eye.
                }
                else
                {
                    // Air bent out of the way.
                    float r = length(p), wave = kind == 6 ? -smoothstep(1.0, 0.25, r) * 0.9 : sin(saturate(1.0 - abs(r - _Life * 0.9) * 5.0) * 3.14159) * (1.0 - _Life);
                    float2 pull = p / max(r, 0.05) * wave * 0.013 * smoothstep(1.0, 0.75, r) / max(here * 0.12, 0.5);
                    pull.x *= -1.0;
                    float seen = step(here, LinearEyeDepth(SampleSceneDepth(screen + pull), _ZBufferParams));
                    float cover = smoothstep(1.0, 0.8, r) * saturate(abs(wave) * 4.0) * seen;
                    return float4(SampleSceneColor(screen + pull) * cover, cover);
                }

                float cover = saturate(what.x * (1.0 - what.z * 0.6)) * soft, heat = what.y * soft;
                float3 dark = _Deep.rgb * 0.16 * cover, light = Burn(_Deep.rgb, _Bright.rgb, _Accent.rgb, what.y) * heat * _Power + lerp(_Deep.rgb, _Bright.rgb, 0.22) * glow * soft * 0.55;
                float fog = saturate(ComputeFogIntensity(input.fog));
                return float4((dark + light) * fog, cover * fog);
            }
            ENDHLSL
        }
    }
}
