// Paints a camera image into RoomMemory's map of directions. Each of the map's pixels is a
// direction in AR session space; where the camera sees that direction, it takes the image's color,
// fading out toward the image's edges so repeated paintings leave no seams.
//   With the image's depth (_HandStep over 0), a hand is left out: whatever is within reach and well in front of what's around
// it. What was seen behind it before stays. With _Around on, only such places are painted, in the colors around them, for the
// ones nothing has been seen behind.
//   A second map takes how near each place was, by which the passthrough screen tells a near thing remembered from the room behind it.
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
            // From PassthroughFill, over the image: in alpha, one over the depth, of what's there and of the room behind it.
            TEXTURE2D(_Small);
            TEXTURE2D(_Behind);
            // How much nearer than the room behind a hand is, in one over the depth; 0 without depth.
            float _HandStep;
            float _Around;
            // As near as a hand can be to the camera, about 0.9 m, in one over the depth.
            #define REACH 1.1
            // What the second map's 1 stands for, in one over the distance: nearer than anything is measured. The same as in Passthrough.
            #define NEAREST 3.4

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

            struct Painted
            {
                half4 color : SV_Target0;
                // One over the distance along the line of sight, which stays the same as the camera turns; 0 where it isn't known.
                half4 nearness : SV_Target1;
            };

            Painted Frag(Varyings input)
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
                float near = 0.0;
                if (_HandStep > 0.0)
                {
                    float4 behind = SAMPLE_TEXTURE2D_LOD(_Behind, sampler_LinearClamp, imageUv, 0);
                    float nearness = SAMPLE_TEXTURE2D_LOD(_Small, sampler_PointClamp, imageUv, 0).a;
                    bool isHand = nearness > REACH && nearness - behind.a > _HandStep;
                    clip(isHand == (_Around > 0.5) ? 1.0 : -1.0);
                    near = _Around > 0.5 ? behind.a : nearness;
                    if (_Around > 0.5)
                        color = behind.rgb;
                }
                Painted painted;
                painted.color = half4(color * weight, weight);
                painted.nearness = half4(saturate(near * seen.z / NEAREST) * weight, 0.0, 0.0, weight);
                return painted;
            }
            ENDHLSL
        }
    }
}
