// Black over the whole view while the app starts, with a white winking face in the middle once that takes a while (StartCover). It's drawn
// in each eye's own picture, over everything, so the lens settings put it where that eye looks. Pixels of an OLED screen are off where it's black.
Shader "CardboardXR/StartCover"
{
    Properties
    {
        _Alpha ("Black", Range(0, 1)) = 1
        _Face ("Face", Range(0, 1)) = 0
        // How many times the face's radius the quad is from its middle to its edge.
        _Reach ("Reach", Float) = 60
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Overlay+110"
        }

        Pass
        {
            Name "StartCover"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Alpha;
                float _Face;
                float _Reach;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.at = (2.0 * uv - 1.0) * _Reach;
                return output;
            }

            float Segment(float2 p, float2 a, float2 b)
            {
                float2 q = p - a, d = b - a;
                return length(q - d * saturate(dot(q, d) / dot(d, d)));
            }

            // How far outside the drawing a point is: a round face of radius 1 with one eye open, one shut, and a smile.
            float Drawing(float2 p)
            {
                const float thick = 0.055;
                float ring = abs(length(p) - 0.93) - thick;
                float2 eye = (p - float2(-0.34, 0.27)) / float2(1.0, 1.35);
                float open = length(eye) - 0.115;
                float wink = min(Segment(p, float2(0.17, 0.23), float2(0.34, 0.33)), Segment(p, float2(0.34, 0.33), float2(0.51, 0.23))) - thick;
                // The lower part of a ring, with round ends.
                float2 m = p - float2(0.0, 0.02);
                float smile = m.y < -0.34 * abs(m.x) ? abs(length(m) - 0.52) : length(float2(abs(m.x), m.y) - 0.52 * float2(0.9468, -0.3219));
                return min(min(ring, open), min(wink, smile - thick));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float off = Drawing(input.at);
                float shown = _Face * saturate(0.5 - off / max(fwidth(input.at.x) + fwidth(input.at.y), 1e-5) * 1.4);
                return half4(shown.xxx, _Alpha);
            }
            ENDHLSL
        }
    }
}
