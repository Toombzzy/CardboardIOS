// The passthrough screen: the camera image on a grid in front of the AR camera, placed here from the
// image's frustum and spread outward toward its edges (PassthroughController.Spread). It's the background,
// so it draws first, ignores depth and writes none, and everything virtual draws over it wherever
// it is. The render state is fixed here rather than in material properties, which URP resets from
// the surface type. It has only a forward pass: a depth-only pass would put the quad in URP's depth
// prepass and cut through virtual things behind it.
// It's flat, _FlatDistance away. With _RealDepth on (PassthroughController.ShowDepth) each point is pushed out along
// its line of sight to the depth measured there, with near things kept whole (DepthAt). Near parts then have to hide far ones, so it does test
// and write depth, but squeezed into a sliver at the far end, behind everything virtual.
Shader "CardboardXR/Passthrough"
{
    Properties
    {
        [MainTexture] _BaseMap ("Camera Image", 2D) = "black" {}
        [HideInInspector] _DepthMap ("Depth", 2D) = "black" {}
        [HideInInspector] _DepthFrustum ("Frustum", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Spread ("Spread", Float) = 0
        [HideInInspector] _RealDepth ("Real Depth", Float) = 0
        [HideInInspector] _FlatDistance ("Flat Distance", Float) = 2
        [HideInInspector] _DepthWrite ("Depth Write", Float) = 0
        [HideInInspector] _DepthTest ("Depth Test", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Background"
        }

        Pass
        {
            Name "Passthrough"
            Tags { "LightMode" = "UniversalForward" }

            // The edges fade into the remembered room behind (RoomMemory).
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite [_DepthWrite]
            ZTest [_DepthTest]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4x4 _DepthTransform;
                float4 _DepthFrustum;
                float4 _DepthMap_TexelSize;
                float _Spread;
                float _RealDepth;
                float _FlatDistance;
                float _DepthWrite;
                float _DepthTest;
            CBUFFER_END

            // Phone GPUs can't filter a 32-bit depth map, so it's read by the pixel.
            TEXTURE2D_FLOAT(_DepthMap);

            // How far around a point to look for something nearer, in pixels of the depth map: over a cell of the
            // grid, which is two, and what the map is off by at an edge.
            #define EDGE_REACH 3.0

            // One over the depth at a place in the map, or 0 without any.
            float Nearness(float2 uv)
            {
                float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, uv, 0).r;
                return depth > 0.05 && depth < 100.0 ? 1.0 / clamp(depth, 0.2, 10.0) : 0.0;
            }

            // On a surface, the average with its neighbours, as nearness, which is what the eyes see the difference of.
            // Beside something nearer, that thing's own nearness. The grid stretches the image wherever near meets
            // far, and an average there put the stretch on the hand's own outline, which smeared it. This way all of a
            // hand moves as one, with a sliver of what's around it, and the stretch is in the room behind.
            float DepthAt(float2 imageUv)
            {
                float2 uv = mul(float4(imageUv, 1.0, 0.0), _DepthTransform).xy;
                float2 texel = _DepthMap_TexelSize.xy;
                float here = Nearness(uv);
                float sum = 2.0 * here, count = here > 0.0 ? 2.0 : 0.0, nearest = here;
                UNITY_UNROLL
                for (int i = 0; i < 8; i++)
                {
                    float2 way;
                    sincos(i * 0.785398, way.y, way.x);
                    float close = Nearness(uv + way * texel);
                    sum += close;
                    count += close > 0.0 ? 1.0 : 0.0;
                    nearest = max(nearest, max(close, Nearness(uv + way * texel * EDGE_REACH)));
                }
                float average = count > 0.0 ? sum / count : 1.0 / _FlatDistance;
                return 1.0 / lerp(average, max(nearest, average), smoothstep(0.15, 0.4, nearest - average));
            }

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 fromMiddle = 2.0 * input.uv - 1.0;
                float2 squared = fromMiddle * fromMiddle;
                float2 ray = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw * (1.0 + _Spread * length(squared));
                float3 position = float3(ray, 1.0) * (_RealDepth > 0.5 ? DepthAt(input.uv) : _FlatDistance);
                output.positionCS = TransformObjectToHClip(position);
                if (_RealDepth > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    output.positionCS.z *= 1e-4;
                    #else
                    output.positionCS.z = output.positionCS.w - (output.positionCS.w - output.positionCS.z) * 1e-4;
                    #endif
                }
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 inside = min(input.uv, 1.0 - input.uv);
                half alpha = smoothstep(0.0, 0.06, min(inside.x, inside.y));
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, alpha);
            }
            ENDHLSL
        }
    }
}
