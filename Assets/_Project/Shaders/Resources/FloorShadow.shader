// The soft shadow a window casts on the floor or the furniture under it (FloorShadow): how far each place is from the middle of a
// rectangle, in meters, and its edges blurred by as much as that part of the surface is far below. Only darkens what's there.
Shader "CardboardXR/FloorShadow"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-1"
        }

        Pass
        {
            Name "FloorShadow"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Alpha;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 at : TEXCOORD0;
                // Half the rectangle's size, the blur, and how dark.
                float4 shape : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;
                nointerpolation float4 shape : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.at = input.at;
                output.shape = input.shape;
                return output;
            }

            // From none to all of a shadow across its blurred edge, with no line to be seen where that begins or ends.
            float2 Soft(float blur, float2 inside)
            {
                float2 t = saturate(0.5 + 0.5 * inside / blur);
                return t * t * t * (t * (6.0 * t - 15.0) + 10.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 shade = Soft(input.shape.z, input.shape.xy - abs(input.at));
                return half4(0.0, 0.0, 0.0, shade.x * shade.y * input.shape.w * _Alpha);
            }
            ENDHLSL
        }
    }
}
