// The soft dark line under a window (WindowShadow): darkest along its middle, gone before the quad's edges, and thinner toward its ends.
Shader "CardboardXR/WindowShadow"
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
            Name "WindowShadow"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define DARKEST 0.6

            float _Alpha;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.at = 2.0 * input.uv - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // An ellipse much longer than it's high, but nearly as dark most of the way along.
                float along = input.at.x * input.at.x;
                float off = saturate(along * along * along + abs(input.at.y));
                float shade = (1.0 - off) * (1.0 - off) * (1.0 + 2.0 * off);
                return half4(0.0, 0.0, 0.0, shade * DARKEST * _Alpha);
            }
            ENDHLSL
        }
    }
}
