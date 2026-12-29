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

            float4 _Haze, _Stone, _Sun, _Sky, _Glow, _SunWay, _Fade, _Cut, _Burn;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // One palace is eaten from below by the light, and the other stands where the light has been.
                float ragged = 5.0 * sin(i.world.x * 0.11 + _Time.y * 1.3) + 3.0 * sin(i.world.x * 0.37 - i.world.z * 0.21 - _Time.y * 2.1);
                float edge = (i.world.y + ragged - _Cut.x) * _Cut.y;
                clip(edge);

                float3 n = normalize(i.normal + float3(0.0, 0.0001, 0.0));
                float sun = saturate(dot(n, normalize(_SunWay.xyz)));
                float3 light = _Sun.rgb * sun + _Sky.rgb * (0.62 + 0.38 * n.y);
                float3 color = i.color.rgb * _Stone.rgb * light;
                float up = saturate((i.world.y - _Fade.x) / _Fade.y);
                float haze = lerp(0.74, _Fade.z, up * up * (3.0 - 2.0 * up));
                color = lerp(color, _Haze.rgb, haze);
                color += _Glow.rgb * i.color.a * (1.0 - 0.8 * haze);
                color += _Burn.rgb * exp(-edge * 0.11) * abs(_Cut.y) * 2.5;
                return float4(color, 1.0);
            }
            ENDCG
        }
    }
}
