// Copies a piece of the view for the recording (ViewRecorder), with blue and red the other way around, as videos want them.
Shader "CardboardXR/Recording"
{
    Properties
    {
        _MainTex ("View", 2D) = "black" {}
        // How large the piece is and where it starts, as shares of the view.
        _Piece ("Piece", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Recording"

            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Piece;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv * _Piece.xy + _Piece.zw;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, input.uv, 0).bgr, 1.0);
            }
            ENDHLSL
        }
    }
}
