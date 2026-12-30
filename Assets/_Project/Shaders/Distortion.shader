// Draws a Cardboard distortion mesh: vertices are already normalized device coordinates for the
// whole screen, and UVs index the eye texture. Used by StereoRig's compositor camera.
Shader "CardboardXR/Distortion"
{
    Properties
    {
        _MainTex ("Eye Texture", 2D) = "black" {}
        // The user's picture settings: brightness, contrast, color and warmth (-1 to 1).
        _Grade ("Grade", Vector) = (1, 1, 1, 0)
        _EdgeFade ("Edge Fade", Range(0, 1)) = 0
        _Crisp ("Crispness", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Overlay"
        }

        Pass
        {
            Name "Distortion"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Grade;
                half _EdgeFade;
                half _Crisp;
            CBUFFER_END

            // Middle gray, which contrast turns about, in the linear colors this is given.
            static const half k_MiddleGray = 0.214;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 ndc = input.positionOS.xy;
                // URP renders some cameras into textures stored upside down; follow its projection.
                ndc.y *= _ProjectionParams.x;
                output.positionCS = float4(ndc, UNITY_NEAR_CLIP_VALUE, 1.0);
                output.uv = input.uv;
                return output;
            }

            // Sharpened by how much a pixel of the screen differs from the four around it, and less where the contrast is high already, which so
            // gets no bright or dark lines along its edges. As AMD's contrast adaptive sharpening does.
            half3 Crisp(half3 middle, float2 uv)
            {
                float2 x = ddx(uv), y = ddy(uv);
                half3 a = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv - x, 0).rgb, b = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + x, 0).rgb;
                half3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv - y, 0).rgb, d = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv + y, 0).rgb;
                half3 least = min(middle, min(min(a, b), min(c, d))), most = max(middle, max(max(a, b), max(c, d)));
                half3 weight = -0.2 * _Crisp * sqrt(saturate(min(least, 1.0 - most) / max(most, 1e-3)));
                return saturate((middle + weight * (a + b + c + d)) / (1.0 + 4.0 * weight));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                UNITY_BRANCH
                if (_Crisp > 0.0)
                    color.rgb = Crisp(color.rgb, input.uv);
                half3 rgb = color.rgb * _Grade.x;
                rgb *= half3(1.0 + 0.25 * _Grade.w, 1.0, 1.0 - 0.25 * _Grade.w);
                rgb = (rgb - k_MiddleGray) * _Grade.y + k_MiddleGray;
                rgb = max(0.0, lerp(dot(rgb, half3(0.2126, 0.7152, 0.0722)).xxx, rgb, _Grade.z));
                // At its most, the fade reaches 35% of the way in from each edge.
                float2 inside = min(input.uv, 1.0 - input.uv);
                float reach = max(0.35 * _EdgeFade, 1e-5);
                float2 shown = _EdgeFade > 0.0 ? smoothstep(0.0, reach, inside) : 1.0;
                return half4(rgb * shown.x * shown.y, color.a);
            }
            ENDHLSL
        }
    }
}
