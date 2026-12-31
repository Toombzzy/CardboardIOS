// The soft dark patch right under a thing that stands or hovers over a real surface (ContactShadow.cs). It darkens the camera's picture, and what's real in
// front of it covers it.
Shader "CardboardXR/ContactShadow"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            // With the shadows on surfaces, and before every window.
            "Queue" = "Transparent-1"
        }

        Pass
        {
            Name "ContactShadow"
            Tags { "LightMode" = "UniversalForward" }

            Blend DstColor Zero, Zero One
            Cull Off
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../RealThings.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 at : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.at = 2.0 * uv - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half inside = saturate(1.0 - dot(input.at, input.at));
                half shade = _Strength * inside * inside;
                clip(shade - 0.004);
                return half4((1.0 - shade * RealCover(input.positionWS)).xxx, 1.0);
            }
            ENDHLSL
        }
    }
}
