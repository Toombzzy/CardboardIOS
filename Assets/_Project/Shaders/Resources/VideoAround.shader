// A video all around the user (VideoSphere). _Near is how large everything in it looks: under 1 more of it is seen at once, as the picture is drawn toward the
// middle of each eye's view, whichever way that looks.
Shader "CardboardXR/VideoAround"
{
    Properties
    {
        [MainTexture] _BaseMap ("Video", 2D) = "black" {}
        _Near ("Near", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "VideoAround"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Near;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                float3 seen = TransformWorldToView(TransformObjectToWorld(positionOS));
                seen.xy *= _Near;
                output.positionCS = TransformWViewToHClip(seen);
                output.uv = TRANSFORM_TEX(uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
