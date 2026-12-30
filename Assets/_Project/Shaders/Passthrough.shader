// The passthrough screen: the camera image on a grid in front of the AR camera, placed here from the
// image's frustum and spread outward toward its edges (PassthroughController.Spread). It's the background,
// so it draws first, ignores depth and writes none, and everything virtual draws over it wherever
// it is. The render state is fixed here rather than in material properties, which URP resets from
// the surface type. It has only a forward pass: a depth-only pass would put the quad in URP's depth
// prepass and cut through virtual things behind it.
// It's flat, _FlatDistance away. With _RealDepth on (PassthroughController.ShowDepth) each point is pushed out along
// its line of sight to the depth measured there, with near things kept whole (DepthAt). That's for what's within reach or stands well in front of the room. Everything
// else goes to a smooth depth of the whole room instead (RoomDepth): the sensor is off at every fold and edge there, and straight
// lines, such as a curtain's, bent wherever it was, while the eyes are too near the camera to miss the real steps. Near parts then have to hide far ones, so it does test
// and write depth, but squeezed into a sliver at the far end, behind everything virtual.
//   The grid would stretch the image across every step from near to far. It's cut there instead (Frag), and a second copy
// of it, with _IsFill on, shows the room behind through the cut: at the depth of what's around the near thing (PassthroughFill),
// what the camera saw there before (RoomMemory), unless that was the near thing itself. It's drawn after the first and behind all of it, so only where that's cut.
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
        [HideInInspector] _RoomMap ("Room", 2D) = "black" {}
        [HideInInspector] _IsFill ("Is Fill", Float) = 0
        [HideInInspector] _Memory ("Memory", 2D) = "black" {}
        [HideInInspector] _MemoryNear ("Memory Nearness", 2D) = "black" {}
        [HideInInspector] _Small ("Small", 2D) = "black" {}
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
            // One over the smooth depth of the room (RoomDepth), or 0 without it.
            TEXTURE2D(_RoomMap);
            // What the camera has seen in each direction (RoomMemory).
            TEXTURE2D(_Memory);
            SAMPLER(sampler_Memory);
            // How near each of those was, over the 1 that stands for in RoomMemoryPaint.
            TEXTURE2D(_MemoryNear);
            #define NEAREST 3.4
            // In alpha, one over the depth of what's there now (PassthroughFill).
            TEXTURE2D(_Small);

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
            // Things nearer than the first of these, in one over the depth, keep their own depth, and beyond the second they're part of the
            // room: 0.77 and 1.1 m. The same as in PassthroughFill.
            #define WITHIN_REACH 1.3
            #define OUT_OF_REACH 0.9
            // A thing this much nearer than the smooth room, in one over the depth, stands in front of it, and keeps its own depth too: at the first a
            // little, at the second in full. More than the sensor is off by at a fold, and less than what's within reach is in front of any wall. With only
            // the reach to go by, whatever reached from within it to beyond, such as a drawer, was torn in two.
            #define IN_FRONT 0.1
            #define WELL_IN_FRONT 0.25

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

            // One over the depth of what's behind near things at a place in the image: the room, or something else within reach, such as a desk.
            float BehindNearness(float2 imageUv)
            {
                float behind = max(SAMPLE_TEXTURE2D_LOD(_FillMap, sampler_LinearClamp, imageUv, 0).a, 0.1);
                float room = SAMPLE_TEXTURE2D_LOD(_RoomMap, sampler_LinearClamp, imageUv, 0).r;
                return room > 0.0 ? lerp(room, behind, smoothstep(OUT_OF_REACH, WITHIN_REACH, behind)) : behind;
            }

            // With near things at their own depth and the rest in the smooth room.
            float ShownDepth(float2 imageUv)
            {
                float room = SAMPLE_TEXTURE2D_LOD(_RoomMap, sampler_LinearClamp, imageUv, 0).r;
                float own = 1.0 / DepthAt(imageUv);
                float isNear = max(smoothstep(OUT_OF_REACH, WITHIN_REACH, own), smoothstep(IN_FRONT, WELL_IN_FRONT, own - room));
                return 1.0 / (room > 0.0 ? lerp(room, own, isNear) : own);
            }

            // How much of what's remembered here is the room behind, not the near thing in front of it, which would then show twice. near: one over how
            // deep the memory was. It may be nearer than what's behind on the whole is, as a desk is under a hand, but not half as near as the thing itself, nor
            // by more than a hand stands out.
            float IsBehind(float2 imageUv, float near)
            {
                float behind = BehindNearness(imageUv);
                float own = SAMPLE_TEXTURE2D_LOD(_Small, sampler_LinearClamp, imageUv, 0).a;
                float most = behind + clamp(0.5 * (own - behind), 0.1, 0.4);
                return 1.0 - smoothstep(most, most + 0.1, near);
            }

            // What hangs over the room (FloorShadow): its middle and its right along the floor, then half its width, half its thickness, how
            // high its lower edge is, and how much it shows.
            #define SHADOWS 8
            float4 _ShadowPlaces[SHADOWS];
            float4 _ShadowShapes[SHADOWS];
            float _ShadowCount;

            // From none to all of a shadow across its blurred edge, with no line to be seen where that begins or ends.
            float2 Soft(float blur, float2 inside)
            {
                float2 t = saturate(0.5 + 0.5 * inside / blur);
                return t * t * t * (t * (6.0 * t - 15.0) + 10.0);
            }

            // One over the depth measured at a place, averaged with what's beside it on the same surface, in pairs across, which leaves a slanted one where
            // it is. By a single reading the shadow's edge was frayed.
            float SurfaceNearness(float2 imageUv)
            {
                float2 uv = mul(float4(imageUv, 1.0, 0.0), _DepthTransform).xy;
                float here = Nearness(uv), sum = here, count = 1.0;
                UNITY_UNROLL
                for (int i = 0; i < 4; i++)
                {
                    float2 way;
                    sincos(i * 0.785398, way.y, way.x);
                    way *= _DepthMap_TexelSize.xy * 3.0;
                    float a = Nearness(uv + way), b = Nearness(uv - way);
                    if (max(abs(a - here), abs(b - here)) > 0.06 * here)
                        continue;
                    sum += a + b;
                    count += 2.0;
                }
                return sum / count;
            }

            // How much light is left at a place in the room, straight under those. The same as in FloorShadow.cs.
            float LightAt(float3 at)
            {
                float light = 1.0;
                for (int i = 0; i < SHADOWS; i++)
                {
                    if (i >= _ShadowCount)
                        break;
                    float4 place = _ShadowPlaces[i], shape = _ShadowShapes[i];
                    float2 from = at.xz - place.xy;
                    float2 aside = abs(float2(dot(from, place.zw), dot(from, float2(-place.w, place.z))));
                    float below = max(shape.z - at.y, 0.0);
                    float blur = 0.07 + 0.1 * below;
                    float2 shade = Soft(blur, shape.xy - aside);
                    light *= 1.0 - shade.x * shade.y * smoothstep(0.02, 0.1, below) * 0.5 / (1.0 + 0.35 * below) * shape.w;
                }
                return light;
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
                float light : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 fromMiddle = 2.0 * input.uv - 1.0;
                float2 squared = fromMiddle * fromMiddle;
                float2 ray = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw * (1.0 + _Spread * length(squared));
                float depth = _RealDepth < 0.5 ? _FlatDistance
                    : _IsFill > 0.5 ? 1.0 / BehindNearness(input.uv) : ShownDepth(input.uv);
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
                output.light = 1.0;
                if (_RealDepth > 0.5 && _IsFill < 0.5 && _ShadowCount > 0.5)
                {
                    // Where this really is, not where it's drawn.
                    float measured = SurfaceNearness(input.uv);
                    float2 seen = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw;
                    if (measured > 0.0)
                        output.light = LightAt(TransformObjectToWorld(float3(seen, 1.0) / measured));
                }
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
                    float2 near = SAMPLE_TEXTURE2D_LOD(_MemoryNear, sampler_Memory, there, 0).ra;
                    seen *= IsBehind(input.uv, near.x / max(near.y, 1e-3) * NEAREST * length(ray));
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
                return half4(image * input.light, alpha);
            }
            ENDHLSL
        }
    }
}
