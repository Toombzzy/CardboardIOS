// What makes a menu look like a window floating in the room (M3Window): a soft shadow a little below and behind it, a
// darker edge just behind, which shows as thickness from the side, and a thin light line around it, brightest at the
// top. The three are layers of one mesh, each a ring around the window's edge, so its middle, with the text on it, isn't
// touched or drawn over. Rounded by the same radius as the window's surface.
Shader "CardboardXR/Window"
{
    Properties
    {
        [HideInInspector] _Half ("Half Size", Vector) = (100, 100, 0, 0)
        [HideInInspector] _Radius ("Radius", Float) = 32
        [HideInInspector] _Alpha ("Alpha", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "Window"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Half;
                float _Radius;
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                // The layer: 0 the shadow, 1 the thickness, 2 the line.
                float layer : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 at : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.at = float3(input.positionOS.xy, input.layer);
                return output;
            }

            // How far outside the rounded rectangle, in dp; negative inside.
            float Outside(float2 p, float radius)
            {
                float2 q = abs(p) - _Half.xy + radius;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.at.xy;
                float away = Outside(p, _Radius);
                float soft = max(fwidth(away), 1e-3);
                if (input.at.z < 0.5)
                {
                    float d = Outside(p + float2(0.0, 14.0), _Radius + 8.0);
                    float shade = 1.0 - smoothstep(-20.0, 44.0, d);
                    return half4(0.0, 0.0, 0.0, 0.5 * shade * shade * smoothstep(-26.0, -6.0, away) * _Alpha);
                }
                if (input.at.z < 1.5)
                {
                    float edge = saturate(0.5 - away / soft) * smoothstep(-8.0, -4.0, away);
                    return half4(0.035, 0.03, 0.045, 0.9 * edge * _Alpha);
                }
                // Finer around an app's window (M3Window.k_Slim).
                float wide = _Radius < 16.0 ? 0.6 : 1.5;
                float ring = saturate(0.5 + away / soft) * saturate(0.5 - (away - wide) / soft);
                float up = saturate(0.5 + 0.5 * p.y / max(_Half.y, 1.0));
                return half4(1.0, 0.98, 1.0, ring * lerp(0.1, 0.42, up * up) * _Alpha);
            }
            ENDHLSL
        }
    }
}
