// Paints a camera image into RoomMemory's map of directions. Each of the map's pixels is a
// direction in AR session space; where the camera sees that direction, it takes the image's color,
// fading out toward the image's edges so repeated paintings leave no seams.
Shader "CardboardXR/RoomMemoryPaint"
{
    Properties
    {
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "RoomMemoryPaint"

            Cull Off
            ZWrite Off
            ZTest Always
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CameraImage);
            SAMPLER(sampler_CameraImage);
            float4x4 _SessionToCamera;
            // The image's frustum at unit distance: center x and y, then width and height.
            float4 _Frustum;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // One triangle that covers the whole map.
            Varyings Vert(uint id : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((id << 1) & 2, id & 2);
                output.uv = uv;
                float2 ndc = uv * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
                #endif
                output.positionCS = float4(ndc, 0.5, 1.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Must undo DirectionToUv in RoomMemory.shader.
                float yaw = (input.uv.x - 0.5) * 2.0 * PI;
                float pitch = (input.uv.y - 0.5) * PI;
                float across = cos(pitch);
                float3 direction = float3(sin(yaw) * across, sin(pitch), cos(yaw) * across);

                float3 seen = mul((float3x3)_SessionToCamera, direction);
                clip(seen.z - 0.05);
                float2 imageUv = (seen.xy / seen.z - _Frustum.xy) / _Frustum.zw + 0.5;
                float2 inside = min(imageUv, 1.0 - imageUv);
                float edge = min(inside.x, inside.y);
                clip(edge);
                half weight = smoothstep(0.0, 0.12, edge);
                half3 color = SAMPLE_TEXTURE2D_LOD(_CameraImage, sampler_CameraImage, imageUv, 0).rgb;
                return half4(color * weight, weight);
            }
            ENDHLSL
        }
    }
}
