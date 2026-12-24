// Cuts the shape of the user's hand out of everything virtual behind it, so the real hand in the passthrough image
// shows in front (HandInFront). Like DepthMask, it writes depth and no color, before the scene's opaque objects.
// The image may be shown flat, farther away than the hand really is. So each point is moved along the camera's
// line of sight to where the image shows it, but keeps the depth it really has. _ImageDistance is 0 when the image is at
// its measured depth, and then nothing needs moving that way.
Shader "CardboardXR/HandMask"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry-10"
        }

        Pass
        {
            Name "HandMask"
            Tags { "LightMode" = "UniversalForward" }

            ColorMask 0
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToImage;
                float4x4 _ImageToWorld;
                float4 _ImageFrustum;
                float _ImageSpread;
                float _ImageDistance;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(positionOS.xyz);
                float4 actual = TransformWorldToHClip(world);
                float3 seen = mul(_WorldToImage, float4(world, 1.0)).xyz;
                if (seen.z < 0.05)
                    return actual;
                // As Passthrough.shader spreads the image toward its edges.
                float2 fromMiddle = (seen.xy / seen.z - _ImageFrustum.xy) / (0.5 * _ImageFrustum.zw);
                float2 ray = _ImageFrustum.xy + 0.5 * fromMiddle * _ImageFrustum.zw * (1.0 + _ImageSpread * length(fromMiddle * fromMiddle));
                float away = _ImageDistance > 0.0 ? _ImageDistance : seen.z;
                float4 shown = TransformWorldToHClip(mul(_ImageToWorld, float4(float3(ray, 1.0) * away, 1.0)).xyz);
                shown.z = actual.z / max(actual.w, 1e-4) * shown.w;
                return shown;
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
