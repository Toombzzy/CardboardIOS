// What the camera saw earlier in each direction, all around the eyes, behind the live passthrough
// image (see RoomMemory). It draws before that image and, like it, ignores depth and writes none.
Shader "CardboardXR/RoomMemory"
{
    Properties
    {
        [MainTexture] _BaseMap ("Directions Seen", 2D) = "black" {}
        // Shown where the camera hasn't looked yet.
        _Unseen ("Unseen", Color) = (0.04, 0.04, 0.05, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Background-1"
        }

        Pass
        {
            Name "RoomMemory"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Unseen;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }

            float2 DirectionToUv(float3 direction)
            {
                return float2(atan2(direction.x, direction.z) / (2.0 * PI) + 0.5,
                              asin(clamp(direction.y, -1.0, 1.0)) / PI + 0.5);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = DirectionToUv(normalize(input.direction));
                half4 seen = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0);
                return half4(seen.rgb + _Unseen.rgb * (1.0 - seen.a), 1.0);
            }
            ENDHLSL
        }
    }
}
