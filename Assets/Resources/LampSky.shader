// The sky over the whole land: one shader for every hour and every weather, with clouds that move. No pictures.
Shader "Skybox/LampSky"
{
    Properties
    {
        _High ("High", Color) = (0.1, 0.2, 0.4, 1)
        _Low ("Low", Color) = (0.5, 0.5, 0.5, 1)
        _SunWay ("Way to the sun", Vector) = (0, 1, 0, 0)
        _SunColor ("Sun", Color) = (1, 0.8, 0.6, 1)
        _MoonWay ("Way to the moon", Vector) = (0, 1, 0, 0)
        _Night ("Night", Range(0, 1)) = 0
        _Cover ("Cloud cover", Range(0, 1)) = 0.4
        _Exposure ("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _High, _Low, _SunWay, _SunColor, _MoonWay;
            float _Night, _Cover, _Exposure;

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(vertex);
                o.way = vertex.xyz;
                return o;
            }

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                float sum = 0.0, part = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += noise(p) * part;
                    p = p * 2.03 + 11.7;
                    part *= 0.5;
                }

                return sum;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.way);
                float up = saturate(d.y);
                float3 sun = normalize(_SunWay.xyz), moon = normalize(_MoonWay.xyz);
                float toSun = max(dot(d, sun), 0.0), toMoon = max(dot(d, moon), 0.0);
                float day = 1.0 - _Night;

                float3 color = lerp(_Low.rgb, _High.rgb, pow(up, 0.55));
                float low = pow(1.0 - up, 6.0);
                color += _SunColor.rgb * (pow(toSun, 6.0) * 0.10 + pow(toSun, 60.0) * 0.45 + low * pow(toSun, 2.0) * 0.22) * _SunWay.w;

                // Clouds on a flat sheet far above. The light eats into their edges on the side of the sun.
                float2 sheet = d.xz / (up + 0.14);
                float3 at = float3(sheet * 0.95 + _Time.y * float2(0.0035, 0.0011), 3.0 + _Time.y * 0.0022);
                float warp = fbm(at * 0.75 + 4.0);
                float body = fbm(at + warp * 1.5);
                float torn = fbm(float3(sheet * 3.7, 9.0) + body * 2.0);
                float mass = body * 0.78 + torn * 0.24;
                float edge = lerp(0.66, 0.36, _Cover);
                float cloud = smoothstep(edge, edge + 0.20, mass) * smoothstep(-0.01, 0.10, d.y);
                float toward = fbm(at + warp * 1.5 + float3(sun.xz * 0.10, 0.0));
                float lit = saturate(0.55 + (body - toward) * 3.2);
                float thick = smoothstep(edge + 0.02, edge + 0.42, mass);
                float3 shade = lerp(_Low.rgb * 0.95 + _High.rgb * 0.35, _Low.rgb * 0.34 + _High.rgb * 0.16, thick);
                float3 bright = _SunColor.rgb * _SunWay.w * (0.42 * lit * (1.0 - thick * 0.75) + pow(toSun, 8.0) * (1.1 - thick) * 0.8);
                float3 silver = float3(0.10, 0.14, 0.24) * _Night * (pow(toMoon, 10.0) * (1.1 - thick) * 2.2 + 0.10);

                // Stars and the moon stand behind the clouds.
                float3 cell = d * 190.0;
                float star = step(0.9965, hash(floor(cell))) * smoothstep(0.5, 0.1, length(frac(cell) - 0.5)) * _Night * smoothstep(0.02, 0.3, d.y);
                color += star * (0.35 + 0.65 * hash(floor(cell) + 3.0)) * float3(0.75, 0.85, 1.0);
                float disc = smoothstep(0.99972, 0.99980, toMoon);
                color += (disc * (0.55 + 0.45 * noise(d * 90.0)) * float3(0.95, 0.95, 0.86) + pow(toMoon, 220.0) * float3(0.10, 0.13, 0.20)) * _Night;
                color += smoothstep(0.99975, 0.99990, toSun) * _SunColor.rgb * 9.0 * _SunWay.w * day;

                color = lerp(color, shade + bright + silver, cloud * 0.94);
                color = lerp(color, _Low.rgb, smoothstep(0.02, -0.06, d.y));       // Below the horizon there is only haze.
                return float4(max(color, 0.0) * _Exposure, 1.0);
            }
            ENDCG
        }
    }
}
