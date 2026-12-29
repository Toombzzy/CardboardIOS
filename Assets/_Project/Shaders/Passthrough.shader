// The passthrough screen: the camera image on a grid in front of the AR camera, placed here from the
// image's frustum and spread outward toward its edges (PassthroughController.Spread). It's the background,
// so it draws first, ignores depth and writes none, and everything virtual draws over it wherever
// it is. The render state is fixed here rather than in material properties, which URP resets from
// the surface type. It has only a forward pass: a depth-only pass would put the quad in URP's depth
// prepass and cut through virtual things behind it.
// It's flat, _FlatDistance away. With _RealDepth on (PassthroughController.ShowDepth) each point is pushed out along
// its line of sight to the depth measured there, with near things kept whole (DepthAt). Near parts then have to hide far ones, so it does test
// and write depth, but squeezed into a sliver at the far end, behind everything virtual.
//   The grid would stretch the image across every step from near to far. It's cut there instead (Frag), and a second copy
// of it, with _IsFill on, shows the room behind through the cut: at the depth of what's around the near thing (PassthroughFill),
// what the camera saw there before (RoomMemory). It's drawn after the first and behind all of it, so only where that's cut.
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
        [HideInInspector] _FillMap ("Fill", 2D) = "black" {}
        [HideInInspector] _IsFill ("Is Fill", Float) = 0
        [HideInInspector] _Memory ("Memory", 2D) = "black" {}
        [HideInInspector] _HasMemory ("Has Memory", Float) = 0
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
                float _IsFill;
                float4x4 _CameraToSession;
                float _HasMemory;
            CBUFFER_END

            // The room behind: its color, and one over its depth (PassthroughFill).
            TEXTURE2D(_FillMap);
            // What the camera has seen in each direction (RoomMemory).
            TEXTURE2D(_Memory);
            SAMPLER(sampler_Memory);

            // Phone GPUs can't filter a 32-bit depth map, so it's read by the pixel.
            TEXTURE2D_FLOAT(_DepthMap);

            // How far around a point to look for something nearer, in pixels of the depth map: over a cell of the
            // grid, which is one, and what the map is off by at an edge.
            #define EDGE_REACH 2.0

            // The grid's cells (PassthroughController), and how much one over the depth may change over one of them. More
            // than a surface does even seen at a slant is a step from one thing to another behind it.
            #define CELLS float2(256.0, 192.0)
            #define STEP 0.07
            // The image is only cut where it's stretched to more than this many times its size.
            #define STRETCH 2.0

            // One over the depth at a place in the map, or 0 without any.
            float Nearness(float2 uv)
            {
                float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, uv, 0).r;
                return depth > 0.05 && depth < 100.0 ? 1.0 / clamp(depth, 0.3, 10.0) : 0.0;
            }

            // The nearest thing within EDGE_REACH. The grid stretches the image wherever near meets far, and an average there
            // put the stretch on the hand's own outline, which smeared it. This way all of a hand moves as one, out to the
            // step beside it, with a sliver of what's around it, and the cut is in the room behind.
            float DepthAt(float2 imageUv)
            {
                float2 uv = mul(float4(imageUv, 1.0, 0.0), _DepthTransform).xy;
                float2 texel = _DepthMap_TexelSize.xy;
                float nearest = Nearness(uv);
                UNITY_UNROLL
                for (int i = 0; i < 8; i++)
                {
                    float2 way;
                    sincos(i * 0.785398, way.y, way.x);
                    nearest = max(nearest, max(Nearness(uv + way * texel * EDGE_REACH), Nearness(uv + way * texel * EDGE_REACH * 0.5)));
                }
                return nearest > 0.0 ? 1.0 / nearest : _FlatDistance;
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
                float near : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 fromMiddle = 2.0 * input.uv - 1.0;
                float2 squared = fromMiddle * fromMiddle;
                float2 ray = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw * (1.0 + _Spread * length(squared));
                float depth = _RealDepth < 0.5 ? _FlatDistance
                    : _IsFill > 0.5 ? 1.0 / max(SAMPLE_TEXTURE2D_LOD(_FillMap, sampler_LinearClamp, input.uv, 0).a, 0.1) : DepthAt(input.uv);
                float3 position = float3(ray, 1.0) * depth;
                output.near = 1.0 / depth;
                output.positionCS = TransformObjectToHClip(position);
                if (_RealDepth > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    output.positionCS.z *= _IsFill > 0.5 ? 1e-6 : 1e-4;
                    #else
                    output.positionCS.z = output.positionCS.w - (output.positionCS.w - output.positionCS.z) * (_IsFill > 0.5 ? 1e-6 : 1e-4);
                    #endif
                }
                output.uv = input.uv;
                return output;
            }

            // The camera's image, averaged over what a pixel of the screen covers. It has about twice the screen's detail, and one
            // sample a pixel skipped half of it: fine detail shimmered as the head moved, and a dark room's grain showed in full.
            half3 CameraImage(float2 uv)
            {
                float2 x = ddx(uv), y = ddy(uv);
                half3 sum = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 0.125 * x + 0.375 * y, 0).rgb;
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 0.125 * x - 0.375 * y, 0).rgb;
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 0.375 * x - 0.125 * y, 0).rgb;
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 0.375 * x + 0.125 * y, 0).rgb;
                return sum * 0.25;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 inside = min(input.uv, 1.0 - input.uv);
                half alpha = smoothstep(0.0, 0.06, min(inside.x, inside.y));
                if (_IsFill > 0.5)
                {
                    half3 around = SAMPLE_TEXTURE2D_LOD(_FillMap, sampler_LinearClamp, input.uv, 0).rgb;
                    if (_HasMemory < 0.5)
                        return half4(around, alpha);
                    // The direction the camera sees this place in, by which it's remembered. As in RoomMemory.shader.
                    float3 ray = float3(_DepthFrustum.xy + (input.uv - 0.5) * _DepthFrustum.zw, 1.0);
                    float3 direction = normalize(mul((float3x3)_CameraToSession, ray));
                    float2 there = float2(atan2(direction.x, direction.z) / (2.0 * PI) + 0.5,
                                          asin(clamp(direction.y, -1.0, 1.0)) / PI + 0.5);
                    half4 seen = SAMPLE_TEXTURE2D_LOD(_Memory, sampler_Memory, there, 0);
                    return half4(seen.rgb + around * (1.0 - seen.a), alpha);
                }
                // Before anything is cut, as it goes by the pixels beside this one.
                half3 image = CameraImage(input.uv);
                if (_RealDepth > 0.5)
                {
                    // How it changes over the image, from how both do over the screen: it's the same all over a triangle.
                    float2 x = ddx(input.uv), y = ddy(input.uv), change = float2(ddx(input.near), ddy(input.near));
                    float area = x.x * y.y - x.y * y.x;
                    float2 slope = float2(change.x * y.y - change.y * x.y, change.y * x.x - change.x * y.x);
                    bool isStep = max(abs(slope.x) / CELLS.x, abs(slope.y) / CELLS.y) > STEP * abs(area);
                    // How much of the image a pixel shows, along the way it's stretched the most, and how much one should.
                    float2 size = _DepthFrustum.zw;
                    float shown = abs(area) * size.x * size.y / max(length(float4(x * size, y * size)), 1e-9);
                    float whole = 2.0 / (abs(UNITY_MATRIX_P._m00) * _ScreenParams.x);
                    if (isStep && shown * STRETCH < whole)
                        discard;
                }
                return half4(image, alpha);
            }
            ENDHLSL
        }
    }
}
