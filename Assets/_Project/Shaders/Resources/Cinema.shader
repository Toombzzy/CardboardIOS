// The cinema around a video's window (Cinema.cs), as YouTube's in Demos/YouTube/eyes.txt: dim house lights, lamps along the walls, and light from the screen. What the
// video shows can't be read, as it's protected, so the screen gives a steady light. Kinds, in the first texture coordinate: 0 cloth, 1 the side walls, 2 what glows by
// itself, 3 the projector, 5 the ceiling, 6 carpet.
Shader "CardboardXR/Cinema"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Screen;     // half its width and height, how far it is, and how high its middle is
                float4 _Light;      // what it gives, and in w how steep the floor is
                float4 _Eye;
            CBUFFER_END

            struct Attributes { float3 at : POSITION; float3 normal : NORMAL; float3 tint : COLOR; float2 kind : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float3 at : TEXCOORD0; float3 normal : TEXCOORD1; float3 tint : TEXCOORD2; nointerpolation float kind : TEXCOORD3; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.position = TransformObjectToHClip(i.at);
                o.at = i.at;
                o.normal = i.normal;
                o.tint = i.tint;
                o.kind = i.kind.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 light = _Light.rgb, tint = i.tint, n = normalize(i.normal), glow = 0;
                int k = int(i.kind + 0.5);
                if (k == 2)
                    return half4(tint, 1);
                if (k == 3)
                    return half4(float3(0.12, 0.14, 0.18) + light * 1.5, 1);
                float3 at = i.at;
                if (k == 1)
                {
                    // Cloth panels with a dark line between, and lamps that wash up and down them.
                    float panel = abs(frac(at.z / 1.6 + 0.5) - 0.5) * 1.6;
                    tint *= lerp(0.25, 1, smoothstep(0.015, 0.04, panel)) * (0.92 + 0.08 * sin(at.z * 90));
                    float2 d = float2((frac((at.z + 0.8) / 3.2) - 0.5) * 3.2, at.y - (1.35 - _Light.w * at.z));
                    float wide = 0.10 + 0.32 * abs(d.y);
                    glow = float3(0.10, 0.26, 0.85) * 0.20 * exp(-d.x * d.x / (wide * wide)) * exp(-1.5 * abs(d.y)) * smoothstep(0, 0.12, abs(d.y));
                }
                if (k == 5)
                {
                    float d = length((frac(at.xz / 2.6) - 0.5) * 2.6), soft = fwidth(d);
                    glow = float3(0.75, 0.8, 1) * 0.16 * smoothstep(0.05 + soft, 0.05 - soft, d) + float3(0.02, 0.035, 0.09) * 0.10 * exp(-d * 3);
                }
                if (k == 6)
                    tint *= 0.75 + 0.25 * step(0.5, frac(at.x * 1.6 + 0.5 * floor(at.z * 1.6)));
                // Light from the middle of each half of the picture, softened by the picture's size.
                float3 sum = 0;
                float area = 4 * _Screen.x * _Screen.y;
                for (int side = -1; side <= 1; side += 2)
                {
                    float3 to = float3(_Screen.x * 0.5 * side, _Screen.w, _Screen.z) - at;
                    float r2 = dot(to, to);
                    float3 way = to / sqrt(r2);
                    // A little reaches round a thing's edges, as off the walls beside it.
                    sum += light * 0.5 * max(0, 0.85 * dot(n, way) + 0.15) * max(0, way.z) * area * 0.5 / (r2 * 3.14 + area);
                }
                float3 toEye = normalize(_Eye.xyz - at);
                float edge = 1 - abs(dot(n, toEye));
                float sheen = k == 0 ? edge * edge * edge : 0;
                // The house lights, from above, and what the lamps give back.
                float3 house = float3(0.55, 0.75, 1.35) * 0.10 * (0.62 + 0.38 * n.y);
                float3 lit = tint * (sum * 2.2 + light * 0.02 + house) + sheen * (sum * 0.05 + float3(0.0007, 0.001, 0.0022)) + glow * (tint * 6 + 0.02);
                // A grain finer than the eye sees, or the dark would show in steps.
                float grain = frac(52.9829189 * frac(dot(i.position.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                float3 shown = max(0, sqrt(lit) + grain / 255);
                return half4(shown * shown, 1);
            }
            ENDHLSL
        }
    }
}
