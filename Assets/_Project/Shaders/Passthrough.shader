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
//   The grid would stretch the image across every step from near to far. So it's drawn in three layers (PictureLayers), each over the last: what the
// camera doesn't see behind near things, from what it saw there before (RoomMemory), unless that was the near thing itself; then, only around
// steps, what's on their farther side; then everything, with the nearer side reaching out over the step. Which side each pixel is on comes from the picture
// itself (PassthroughFill's Outline), so an outline is as fine and smooth as that, however coarse the depth is. It was once cut along the grid, in teeth.
Shader "CardboardXR/Passthrough"
{
    Properties
    {
        [MainTexture] _BaseMap ("Camera Image", 2D) = "black" {}
        [HideInInspector] _DepthFrustum ("Frustum", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Spread ("Spread", Float) = 0
        [HideInInspector] _RealDepth ("Real Depth", Float) = 0
        [HideInInspector] _FlatDistance ("Flat Distance", Float) = 2
        [HideInInspector] _DepthWrite ("Depth Write", Float) = 0
        [HideInInspector] _DepthTest ("Depth Test", Float) = 8
        [HideInInspector] _FillMap ("Fill", 2D) = "black" {}
        [HideInInspector] _RoomMap ("Room", 2D) = "black" {}
        [HideInInspector] _Layer ("Layer", Float) = 0
        [HideInInspector] _Reach ("Reach", 2D) = "black" {}
        [HideInInspector] _Outline ("Outline", 2D) = "black" {}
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

            // How much to sharpen the camera's image, from 0 to 1, for all of them (StereoRig).
            half _CameraCrisp;
            // How the image is read, by the Camera quality setting (CameraQuality): -2 once, -1 once and sharpened, 0 four times, 1 by the finer filter.
            half _CameraFilter;
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _DepthFrustum;
                float _Spread;
                float _RealDepth;
                float _FlatDistance;
                float _DepthWrite;
                float _DepthTest;
                float _Layer;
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
            // The two sides of every step, for the grid and for each pixel (PassthroughFill).
            TEXTURE2D(_Reach);
            TEXTURE2D(_Outline);
            #define PICTURE_STEPS_ONLY
            #include "PictureSteps.hlsl"
            // The layers.
            #define ALL 0
            #define FARTHER 1
            #define BEHIND 2

            // Things nearer than the first of these, in one over the depth, keep their own depth, and beyond the second they're part of the
            // room: 0.77 and 1.1 m. The same as in PassthroughFill.
            #define WITHIN_REACH 1.3
            #define OUT_OF_REACH 0.9
            // A thing this much nearer than the smooth room, in one over the depth, stands in front of it, and keeps its own depth too: at the first a
            // little, at the second in full. More than the sensor is off by at a fold, and less than what's within reach is in front of any wall. With only
            // the reach to go by, whatever reached from within it to beyond, such as a drawer, was torn in two.
            #define IN_FRONT 0.1
            #define WELL_IN_FRONT 0.25

            // One over the depth of what's behind near things at a place in the image: the room, or something else within reach, such as a desk.
            float BehindNearness(float2 imageUv)
            {
                float behind = max(SAMPLE_TEXTURE2D_LOD(_FillMap, sampler_LinearClamp, imageUv, 0).a, 0.1);
                float room = SAMPLE_TEXTURE2D_LOD(_RoomMap, sampler_LinearClamp, imageUv, 0).r;
                return room > 0.0 ? lerp(room, behind, smoothstep(OUT_OF_REACH, WITHIN_REACH, behind)) : behind;
            }

            // With near things at their own depth and the rest in the smooth room. own: one over the measured depth.
            float ShownNearness(float2 imageUv, float own)
            {
                float room = SAMPLE_TEXTURE2D_LOD(_RoomMap, sampler_LinearClamp, imageUv, 0).r;
                float isNear = max(smoothstep(OUT_OF_REACH, WITHIN_REACH, own), smoothstep(IN_FRONT, WELL_IN_FRONT, own - room));
                // The smooth room is between the two sides of a step, which pulled what's behind a near thing forward, through the thing's own edge.
                return room > 0.0 ? clamp(lerp(room, own, isNear), own - IN_FRONT, own + IN_FRONT) : own;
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

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                // One over the measured depth the grid is at.
                float own : TEXCOORD1;
                float shown : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 fromMiddle = 2.0 * input.uv - 1.0;
                float2 squared = fromMiddle * fromMiddle;
                float2 ray = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw * (1.0 + _Spread * length(squared));
                float nearness = 1.0 / _FlatDistance;
                bool isShown = true;
                output.own = 0.0;
                if (_RealDepth > 0.5 && _Layer < BEHIND - 0.5)
                {
                    float4 sides = SAMPLE_TEXTURE2D_LOD(_Reach, sampler_LinearClamp, input.uv, 0);
                    output.own = _Layer > 0.5 ? sides.g : sides.r;
                    nearness = ShownNearness(input.uv, output.own);
                    isShown = _Layer < 0.5 || sides.b > 0.0;
                }
                else if (_RealDepth > 0.5)
                {
                    nearness = BehindNearness(input.uv);
                    // Only under what's nearer: the camera sees the rest.
                    isShown = SAMPLE_TEXTURE2D_LOD(_Small, sampler_LinearClamp, input.uv, 0).a > nearness + 0.03;
                }
                output.positionCS = TransformObjectToHClip(float3(ray, 1.0) / nearness);
                if (_RealDepth > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    output.positionCS.z *= 1e-4;
                    #else
                    output.positionCS.z = output.positionCS.w - (output.positionCS.w - output.positionCS.z) * 1e-4;
                    #endif
                }
                // Nowhere, with every triangle it's a corner of.
                if (!isShown)
                    output.positionCS = asfloat(0x7fc00000);
                output.uv = input.uv;
                output.shown = isShown ? 1.0 : 0.0;
                return output;
            }

            // The image between its own pixels by a cubic curve (Catmull-Rom) rather than straight lines, which soften it. In five looks: the corners hardly count.
            half3 Finest(float2 uv)
            {
                float2 size = _BaseMap_TexelSize.zw, at = uv * size, middle = floor(at - 0.5) + 0.5, f = at - middle;
                float2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (1.5 * f - 2.5);
                float2 w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (0.5 * f - 0.5);
                float2 inner = w1 + w2, before = (middle - 1.0) / size, after = (middle + 2.0) / size, between = (middle + w2 / inner) / size;
                float3 sum = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, between, 0).rgb * (inner.x * inner.y);
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(between.x, before.y), 0).rgb * (inner.x * w0.y);
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(between.x, after.y), 0).rgb * (inner.x * w3.y);
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(before.x, between.y), 0).rgb * (w0.x * inner.y);
                sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(after.x, between.y), 0).rgb * (w3.x * inner.y);
                return max(0.0, sum / (inner.x * inner.y + inner.x * (w0.y + w3.y) + inner.y * (w0.x + w3.x)));
            }

            // The camera's image, averaged over what a pixel of the screen covers. It has about twice the screen's detail, and one
            // sample a pixel skipped half of it: fine detail shimmered as the head moved, and a dark room's grain showed in full.
            half3 CameraImage(float2 uv)
            {
                float2 x = ddx(uv), y = ddy(uv);
                half3 image;
                // How many of the image's pixels one of the screen's covers: the finer filter only sees the nearest few.
                bool isFine = _CameraFilter > 0.5 && max(length(x * _BaseMap_TexelSize.zw), length(y * _BaseMap_TexelSize.zw)) < 1.6;
                UNITY_BRANCH
                if (_CameraFilter < -0.5)
                {
                    image = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0).rgb;
                }
                else if (isFine)
                {
                    image = Finest(uv);
                }
                else
                {
                    half3 sum = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 0.125 * x + 0.375 * y, 0).rgb;
                    sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 0.125 * x - 0.375 * y, 0).rgb;
                    sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 0.375 * x - 0.125 * y, 0).rgb;
                    sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 0.375 * x + 0.125 * y, 0).rgb;
                    image = sum * 0.25;
                }
                UNITY_BRANCH
                if (_CameraCrisp <= 0.0 || _CameraFilter < -1.5)
                    return image;
                // What stands out from a little way around it is made to stand out more. Not the least of it, which is the sensor's grain, and
                // not by more than a little, which would draw lines along edges.
                half3 around = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 1.4 * x, 0).rgb;
                around += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 1.4 * x, 0).rgb;
                around += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv + 1.4 * y, 0).rgb;
                around += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv - 1.4 * y, 0).rgb;
                half light = dot(image, half3(0.2126, 0.7152, 0.0722));
                half more = light - dot(around, half3(0.2126, 0.7152, 0.0722)) * 0.25;
                more *= smoothstep(0.02, 0.09, abs(more) / max(light, 0.02));
                more = clamp(1.6 * _CameraCrisp * more, -0.3 * light, 0.3 * light);
                // The same share of each color, so none of them changes.
                return image * (1.0 + more / max(light, 1e-3));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.shown - 0.999);
                float2 inside = min(input.uv, 1.0 - input.uv);
                half alpha = smoothstep(0.0, 0.06, min(inside.x, inside.y));
                if (_Layer > BEHIND - 0.5)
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
                half3 image = CameraImage(input.uv);
                if (_RealDepth > 0.5)
                {
                    float4 sides = SAMPLE_TEXTURE2D_LOD(_Outline, sampler_LinearClamp, input.uv, 0);
                    bool isFarther = _Layer > 0.5;
                    // What's partly the nearer one's isn't shown on the farther side at all, or its color would line the edge there.
                    // Where the grid is on its way from one side to the other, it's at neither.
                    float side = isFarther ? sides.g : sides.r, most = StepAt(side);
                    float isAt = 1.0 - smoothstep(most, 1.6 * most, abs(input.own - side));
                    if (isFarther)
                    {
                        alpha *= isAt * (1.0 - smoothstep(0.0, 0.4, sides.b) * sides.a);
                    }
                    else
                    {
                        // The nearer layer only gives way where the farther one really is. The sensor blurs a step, so a place by one may be measured in
                        // between the two, where neither is: left out by both, those ran along the edge as thin gaps.
                        float2 grid = SAMPLE_TEXTURE2D_LOD(_Reach, sampler_LinearClamp, input.uv, 0).gb;
                        float off = StepAt(sides.g);
                        float isCovered = step(0.999, grid.y) * (1.0 - smoothstep(off, 1.6 * off, abs(grid.x - sides.g)));
                        alpha *= lerp(1.0, isAt * lerp(1.0, sides.b, sides.a), isCovered);
                    }
                    clip(alpha - 0.02);
                }
                return half4(image, alpha);
            }
            ENDHLSL
        }
    }
}
