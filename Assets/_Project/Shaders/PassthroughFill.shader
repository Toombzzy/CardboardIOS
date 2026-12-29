// The room behind whatever is near in the camera's picture, for the passthrough screen to show where the eyes see past a
// near thing's edge and the camera didn't (PassthroughController.TakeDepth). It gives how far away that is, and a color for
// where the camera never saw what's there (RoomMemory has it otherwise): the colors around the thing, spread in behind it, soft,
// and never the thing's own. A hand is told from the room by it too (RoomMemoryPaint).
//   Shrink makes a small copy of the picture with, in alpha, one over the depth (0 without any). Spread then gives each
// place the average of those around it, by far the most of it from the farthest, in color and in depth.
Shader "CardboardXR/PassthroughFill"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #pragma target 3.5
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        // One triangle that covers the whole target.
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
        ENDHLSL

        Pass
        {
            Name "Shrink"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_CameraImage);
            TEXTURE2D_FLOAT(_DepthMap);
            float4x4 _DepthTransform;
            float4 _DepthMap_TexelSize;
            float4 _SmallSize;

            // The depth is soft over an edge, where the thing's own colors would pass for the room's: this far around it, in
            // pixels of the depth map, everything counts as the thing.
            #define EDGE 4.0

            float Nearness(float2 uv)
            {
                float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, uv, 0).r;
                return depth > 0.05 && depth < 100.0 ? 1.0 / clamp(depth, 0.3, 10.0) : 0.0;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 color = 0.0;
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                        color += SAMPLE_TEXTURE2D_LOD(_CameraImage, sampler_LinearClamp, input.uv + (float2(x, y) - 0.5) * 0.5 * _SmallSize.xy, 0).rgb;
                float2 uv = mul(float4(input.uv, 1.0, 0.0), _DepthTransform).xy;
                float nearest = Nearness(uv);
                for (int i = 0; i < 8; i++)
                {
                    float2 way;
                    sincos(i * 0.785398, way.y, way.x);
                    way *= _DepthMap_TexelSize.xy * EDGE;
                    nearest = max(nearest, max(Nearness(uv + way), Nearness(uv + way * 0.5)));
                }
                return float4(color / 4.0, nearest);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Spread"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_Small);
            float4 _SmallSize;
            float _Unknown;

            // How many places are looked at, and how far off the farthest is, as a share of the picture's width: more than
            // an eye sees past a hand held close.
            #define PLACES 64
            #define REACH 0.2
            // How much less a place counts for being nearer: by half for each 0.1 of one over its depth.
            #define NEARER 10.0

            float4 Frag(Varyings input) : SV_Target
            {
                float4 sum = 0.0;
                float count = 0.0;
                float2 across = float2(1.0, _SmallSize.y / _SmallSize.x);
                for (int i = 0; i < PLACES; i++)
                {
                    float share = (i + 0.5) / PLACES, r = REACH * share;
                    float2 way;
                    sincos(i * 2.399963, way.y, way.x);
                    float4 there = SAMPLE_TEXTURE2D_LOD(_Small, sampler_PointClamp, saturate(input.uv + way * r * across), 0);
                    there.a = there.a > 0.0 ? there.a : _Unknown;
                    // What's just beside the thing counts the most.
                    float weight = exp2(-NEARER * there.a) / (share * share);
                    sum += there * weight;
                    count += weight;
                }
                return sum / max(count, 1e-30);
            }
            ENDHLSL
        }
    }
}
