// What the camera saw earlier in each direction, all around the eyes, behind the live passthrough
// image (see RoomMemory). Or, with _Live, that image's own edges, blurred and fading away from it, so there's nothing old in view. It draws before that image and, like it, ignores depth and writes none.
Shader "CardboardXR/RoomMemory"
{
    Properties
    {
        [MainTexture] _BaseMap ("Directions Seen", 2D) = "black" {}
        // Shown where the camera hasn't looked yet.
        _Unseen ("Unseen", Color) = (0.04, 0.04, 0.05, 1)
        [HideInInspector] _Live ("Live", Float) = 0
        [HideInInspector] _LiveImage ("Live Image", 2D) = "black" {}
        [HideInInspector] _LiveFrustum ("Live Frustum", Vector) = (0, 0, 1, 1)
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

            TEXTURE2D(_LiveImage);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Unseen;
                float _Live;
                float4 _LiveFrustum;
                float4x4 _SessionToCamera;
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

            // The image's nearest edge, more blurred and darker the farther out.
            half3 Around(float3 direction)
            {
                float3 seen = mul((float3x3)_SessionToCamera, direction);
                float2 at = (seen.xy / max(seen.z, 0.05) - _LiveFrustum.xy) / _LiveFrustum.zw + 0.5;
                float2 edge = clamp(at, 0.05, 0.95);
                float off = length((at - edge) * _LiveFrustum.zw);
                float spread = 0.02 + 0.22 * saturate(off);
                half3 sum = 0.0;
                for (int i = 0; i < 12; i++)
                {
                    float turn = 2.39996 * i;
                    float2 by = float2(cos(turn), sin(turn)) * sqrt((i + 0.5) / 12.0) * spread;
                    sum += SAMPLE_TEXTURE2D_LOD(_LiveImage, sampler_LinearClamp, clamp(edge + by, 0.01, 0.99), 0).rgb;
                }
                half shown = exp(-1.6 * off) * smoothstep(0.05, 0.3, seen.z);
                return lerp(_Unseen.rgb, sum / 12.0, shown);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_BRANCH
                if (_Live > 0.5)
                    return half4(Around(normalize(input.direction)), 1.0);
                float2 uv = DirectionToUv(normalize(input.direction));
                half4 seen = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0);
                return half4(seen.rgb + _Unseen.rgb * (1.0 - seen.a), 1.0);
            }
            ENDHLSL
        }
    }
}
