// A building too far away for the scene's fog and lights: it brings its own. Vertex colour is the stone,
// vertex alpha is how much a face glows from inside. Keep this file in Assets/Resources.
Shader "Lamplit/Landmark"
{
    Properties
    {
        _Haze ("Haze at the foot", Color) = (0.5,0.4,0.3,1)
        _Stone ("Tint", Color) = (1,1,1,1)
        _Sun ("Sunlight", Color) = (1,0.7,0.4,1)
        _Sky ("Skylight", Color) = (0.3,0.35,0.4,1)
        _Glow ("Windows", Color) = (1,0.6,0.25,1)
        _SunWay ("Towards the sun", Vector) = (-0.5,0.4,-0.6,0)
        _Fade ("Foot, clear height, least haze", Vector) = (0,260,0.25,0)
        _Cut ("Height, which side is kept (1 above, -1 below, 0 all)", Vector) = (0,0,0,0)
        _Burn ("Light on the cut", Color) = (1,0.7,0.35,1)
        _Heights ("Heights of the building, metres", 2D) = "black" {}
        _Ground ("Heights: left, front, 1 / size, on", Vector) = (0,0,0,0)
        _Foot ("Where it stands", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+400" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "LampStone.hlsl"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            float4 _Haze, _Stone, _Sun, _Sky, _Glow, _SunWay, _Fade, _Cut, _Burn, _Ground, _Foot;
            sampler2D _Heights;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }

            // How far above the building's own roofs a point is.
            float clearance(float3 at)
            {
                float2 uv = (at.xz - _Ground.xy) * _Ground.z;
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                return at.y - tex2Dlod(_Heights, float4(uv, 0.0, 0.0)).r * inside;
            }

            float shadow(float3 at, float3 way)
            {
                float lit = 1.0;
                float t = 3.0;
                for (int k = 0; k < 26; k++)
                {
                    lit = min(lit, 0.5 + clearance(at + way * t) * 9.0 / t);
                    t *= 1.17;
                }

                return smoothstep(0.0, 1.0, saturate(lit));
            }

            float hollow(float3 at, float3 n)
            {
                float open = 0.0;
                for (int k = 0; k < 10; k++)
                {
                    float a = k * 2.39996;
                    float r = 2.5 + 2.6 * k;
                    float3 to = at + n * 1.5 + float3(cos(a), 0.0, sin(a)) * r;
                    open += saturate(0.55 + clearance(to + float3(0.0, r * 0.55, 0.0)) / (r * 1.5));
                }

                return open * 0.1;
            }

            float4 frag(v2f i) : SV_Target
            {
                // One palace is eaten from below by the light, and the other stands where the light has been.
                float ragged = 5.0 * sin(i.world.x * 0.11 + _Time.y * 1.3) + 3.0 * sin(i.world.x * 0.37 - i.world.z * 0.21 - _Time.y * 2.1);
                float edge = (i.world.y + ragged - _Cut.x) * _Cut.y;
                clip(edge);

                float3 n = normalize(i.normal + float3(0.0, 0.0001, 0.0));
                float3 at = i.world - _Foot.xyz;
                float fine = saturate(1.6 - length(fwidth(i.world)) * 1.1);
                float3 blocks = stoneBlocks(at, n, fine);
                float3 raw = n;
                n = stoneNormal(i.world, n, blocks.x + 0.9 * stoneFbm(at * 0.13));
                float3 way = normalize(_SunWay.xyz);
                float open = 1.0;
                float clear = 1.0;
                if (_Ground.w > 0.5)
                {
                    open = hollow(at, raw);
                    clear = shadow(at + raw * 1.2, way);
                }

                float3 light = _Sun.rgb * saturate(dot(n, way)) * clear + _Sky.rgb * (0.62 + 0.38 * n.y) * (0.22 + 0.78 * open * open);
                float3 color = stoneColor(at, raw, i.color.rgb * _Stone.rgb, blocks, fine) * light * (1.0 - 0.45 * blocks.y);
                float up = saturate((i.world.y - _Fade.x) / _Fade.y);
                float bank = stoneFbm(float3(i.world.x * 0.006 + _Time.y * 0.010, i.world.y * 0.022, i.world.z * 0.006));   // Mist lies in banks.
                float haze = saturate(lerp(0.70, _Fade.z, up * up * (3.0 - 2.0 * up)) + (bank - 0.5) * 0.75 * (1.0 - up));
                float away = distance(i.world, _WorldSpaceCameraPos);
                haze *= lerp(0.06, 1.0, smoothstep(20.0, 420.0, away));   // Standing on it, he sees the stone itself.
                color = lerp(color, _Haze.rgb, haze);
                float spill = i.color.a < 0.4 ? 0.55 + 0.9 * stoneNoise(at * 0.5) : 0.72 + 0.56 * stoneNoise(at * 0.35 + 5.0);   // No two lights the same.
                color += _Glow.rgb * i.color.a * spill * (1.0 - 0.5 * blocks.y) * (1.0 - 0.8 * haze);
                color += _Burn.rgb * exp(-edge * 0.11) * abs(_Cut.y) * 2.5;
                return float4(color, 1.0);
            }
            ENDCG
        }
    }
}
