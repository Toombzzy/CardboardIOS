// What 3Dpencil draws (PaintDemo): solid lines that take light, from a lamp over the user's left shoulder and softly from all around, so they look like things in the room.
// _Look: 0 pencil, a dry line with a grain, 1 ink, 2 wet paint with a shine, 3 metal, 4 light, which is added to what's behind.
Shader "CardboardXR/Stroke"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Look ("Look", Float) = 1
        [HideInInspector] _From ("From", Float) = 1
        [HideInInspector] _To ("To", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Blend [_From] [_To]
            ZWrite [_ZWrite]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Look;
                float _From;
                float _To;
                float _ZWrite;
            CBUFFER_END

            struct Attributes { float3 at : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float3 own : TEXCOORD2; float2 uv : TEXCOORD3; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.at);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.own = i.at;
                o.uv = i.uv;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // A room to be reflected: light from above, a long soft lamp to the left and a small one to the right, and a dim floor.
            half3 Around(float3 way)
            {
                half3 sky = lerp(half3(0.10, 0.09, 0.085), half3(0.42, 0.45, 0.5), smoothstep(-0.25, 0.75, way.y));
                float left = smoothstep(0.62, 0.9, dot(way, normalize(float3(-0.75, 0.55, -0.35))));
                float right = smoothstep(0.9, 0.97, dot(way, normalize(float3(0.8, 0.35, 0.2))));
                float line_ = smoothstep(0.10, 0.02, abs(way.y - 0.05));
                return sky + left * 1.7 + right * 1.1 - line_ * 0.1;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 look = normalize(i.world - _WorldSpaceCameraPos), n = normalize(i.normal);
                if (dot(n, look) > 0)
                    n = -n;
                float facing = saturate(dot(n, -look));
                const float3 lamp = normalize(float3(-0.5, 0.75, -0.45));
                half3 base = _BaseColor.rgb;
                int kind = int(_Look + 0.5);
                if (kind == 4)
                {
                    // White hot in the middle, its color around that, and nothing at the edge.
                    half body = facing * facing;
                    return half4(base * (body * 0.75 + 0.1) + pow(facing, 22) * 0.45, 1);
                }
                // How large the grain is on the screen: finer than a pixel it would only shimmer.
                float size = max(length(ddx(i.own)), length(ddy(i.own)));
                half3 rounded = 0.34 + 0.16 * n.y + 0.62 * saturate(dot(n, lamp) * 0.8 + 0.2);
                if (kind == 0)
                {
                    float fine = saturate(1.6 - size * 1400), coarse = saturate(1.6 - size * 500);
                    float grain = (Noise(i.own * 2100) - 0.5) * fine + (Noise(i.own * 760) - 0.5) * 0.8 * coarse;
                    // Its teeth catch the light, and it's paler where the lead skipped.
                    half3 lead = base * (0.80 + 0.55 * grain) + 0.05 * saturate(grain * 2);
                    half sheen = pow(1 - facing, 3) * 0.10;
                    return half4(lead * rounded + sheen, 1);
                }
                if (kind == 1)
                {
                    // Flat and even, a little darker along its sides, where ink gathers.
                    half side = abs(i.uv.y * 2 - 1);
                    return half4(base * (0.82 + 0.18 * rounded) * (1 - 0.22 * smoothstep(0.6, 1, side)), 1);
                }
                float3 back = reflect(look, n);
                float glint = pow(saturate(dot(back, lamp)), kind == 2 ? 90 : 34);
                float rim = pow(1 - facing, 5);
                if (kind == 2)
                    return half4(base * rounded + Around(back) * (0.045 + 0.65 * rim) + glint * 0.85, 1);
                half3 metal = lerp(base, 1, rim * 0.8) * 0.92 + 0.04;
                return half4(metal * Around(back) * 1.05 + metal * glint * 1.3, 1);
            }
            ENDHLSL
        }
    }
}
