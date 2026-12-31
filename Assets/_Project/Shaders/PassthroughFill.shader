// The room behind whatever is near in the camera's picture, for the passthrough screen to show where the eyes see past a
// near thing's edge and the camera didn't (PassthroughController.TakeDepth). It gives how far away that is, and a color for
// where the camera never saw what's there (RoomMemory has it otherwise): the colors around the thing, spread in behind it, soft,
// and never the thing's own. A hand is told from the room by it too (RoomMemoryPaint).
//   Shrink makes a small copy of the picture with, in alpha, one over the depth (0 without any). Spread then gives each
// place the average of those around it, by far the most of it from the farthest, in color and in depth.
//   Before both, Steady averages the depth itself with that of the images before (DepthSteady).
//   Reach and Outline tell the two sides of every step from near to far apart, for the picture's layers (PictureLayers).
//   Gather and Smooth make the smooth depth of the whole room, without what's within reach (RoomDepth).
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
                    // What's just beside the thing counts the most, but not so much that the thing's own color, all there is right around a place in
                    // it, comes through.
                    float beside = max(share, 0.15);
                    float weight = exp2(-NEARER * there.a) / (beside * beside);
                    sum += there * weight;
                    count += weight;
                }
                return sum / max(count, 1e-30);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Steady"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D_FLOAT(_DepthMap);
            float4x4 _DepthTransform;
            float4 _DepthMap_TexelSize;
            // The image's middle and size at unit distance, now and before.
            float4 _Frustum;
            float4 _PastFrustum;
            // The steady depth before, and in green how many images are in it.
            TEXTURE2D_FLOAT(_Past);
            float4 _PastSize;
            float4x4 _NowToPast;
            float _HasPast;

            // As many images as count, so a wrong one is gone after a fifth of a second or so.
            #define MOST 12.0
            // How far off the two may be to be the same surface, as a share of the distance: surely, and at most.
            #define SAME 0.025
            #define OTHER 0.05
            // Places beside one, for its average, are on the same surface within this.
            #define BESIDE 0.02

            float DepthOf(float2 uv)
            {
                float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, uv, 0).r;
                return depth > 0.05 && depth < 100.0 ? depth : 0.0;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = mul(float4(input.uv, 1.0, 0.0), _DepthTransform).xy;
                float depth = DepthOf(uv);
                bool known = depth > 0.0;
                if (known)
                {
                    // In pairs across the middle, which leaves a slanted surface where it is.
                    float sum = depth, count = 1.0;
                    static const float2 ways[4] = { float2(1, 0), float2(0, 1), float2(1, 1), float2(1, -1) };
                    for (int i = 0; i < 4; i++)
                    {
                        float2 way = ways[i] * _DepthMap_TexelSize.xy;
                        float a = DepthOf(uv + way), b = DepthOf(uv - way);
                        if (max(abs(a - depth), abs(b - depth)) > BESIDE * depth)
                            continue;
                        sum += a + b;
                        count += 2.0;
                    }
                    depth = sum / count;
                }
                if (_HasPast < 0.5)
                    return float4(depth, known ? 1.0 : 0.0, 0.0, 0.0);

                // Where this was before. Without a reading, only its direction is known.
                float3 here = float3(_Frustum.xy + (input.uv - 0.5) * _Frustum.zw, 1.0) * (known ? depth : 100.0);
                float3 there = mul(_NowToPast, float4(here, 1.0)).xyz;
                if (there.z < 0.05)
                    return float4(depth, known ? 1.0 : 0.0, 0.0, 0.0);
                float2 at = ((there.xy / there.z - _PastFrustum.xy) / _PastFrustum.zw + 0.5) * _PastSize.zw - 0.5;
                float2 corner = floor(at), share = at - corner;
                float past = 0.0, images = 0.0, weight = 0.0;
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                    {
                        float2 place = corner + float2(x, y);
                        if (any(place < 0.0) || any(place >= _PastSize.zw))
                            continue;
                        float2 seen = SAMPLE_TEXTURE2D_LOD(_Past, sampler_PointClamp, (place + 0.5) * _PastSize.xy, 0).rg;
                        if (seen.r <= 0.0)
                            continue;
                        float w = (x > 0 ? share.x : 1.0 - share.x) * (y > 0 ? share.y : 1.0 - share.y);
                        if (known)
                            w *= 1.0 - smoothstep(SAME, OTHER, abs(seen.r - there.z) / there.z);
                        past += w * seen.r;
                        images += w * seen.g;
                        weight += w;
                    }
                if (weight < 1e-3)
                    return float4(depth, known ? 1.0 : 0.0, 0.0, 0.0);
                past /= weight;
                images /= weight;
                if (!known)
                    return images > 1.0 ? float4(past, images - 1.0, 0.0, 0.0) : 0.0;
                // As far as it was, moved as the camera has.
                past += here.z - there.z;
                images *= saturate(weight);
                return float4(lerp(past, depth, 1.0 / (images + 1.0)), min(images + 1.0, MOST), 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Gather"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D_FLOAT(_DepthMap);
            float4x4 _DepthTransform;
            float _Unknown;
            float _Aspect;

            #define PLACES 48
            // How far around a place counts, as a share of the image's width.
            #define REACH 0.16
            // The same as in Passthrough.
            #define WITHIN_REACH 1.3
            #define OUT_OF_REACH 0.9
            // A window's glass, a mirror or a dark corner reads as anything at all. Beyond 5 m a wrong depth no longer shows.
            #define FARTHEST 0.2

            // The room's nearness around here in red, and how much was there to tell it by in green.
            float4 Frag(Varyings input) : SV_Target
            {
                float sum = 0.0, count = 0.0;
                for (int i = 0; i < PLACES; i++)
                {
                    float r = sqrt((i + 0.5) / PLACES);
                    float2 way;
                    sincos(i * 2.399963, way.y, way.x);
                    float2 at = input.uv + way * r * REACH * float2(1.0, _Aspect);
                    if (any(at < 0.0) || any(at > 1.0))
                        continue;
                    float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, mul(float4(at, 1.0, 0.0), _DepthTransform).xy, 0).r;
                    if (!(depth > 0.05 && depth < 100.0))
                        continue;
                    float near = max(1.0 / depth, FARTHEST);
                    float weight = exp(-2.0 * r * r) * (1.0 - smoothstep(OUT_OF_REACH, WITHIN_REACH, near));
                    sum += near * weight;
                    count += weight;
                }
                return float4(count > 0.0 ? sum / count : _Unknown, count / PLACES, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_Gathered);
            float4 _GatheredSize;
            TEXTURE2D(_PastRoom);
            float _HasPast;
            float4x4 _NowToPast;
            float4 _Frustum;
            float4 _PastFrustum;
            float _Unknown;
            // How much of this image goes in.
            float _Share;

            float4 Frag(Varyings input) : SV_Target
            {
                // Next to nothing of a guess, for where there's nothing around to go by.
                float sum = 0.002 * _Unknown, count = 0.002;
                for (int y = -4; y <= 4; y++)
                    for (int x = -4; x <= 4; x++)
                    {
                        float2 seen = SAMPLE_TEXTURE2D_LOD(_Gathered, sampler_PointClamp, saturate(input.uv + float2(x, y) * _GatheredSize.xy), 0).rg;
                        float weight = exp(-(x * x + y * y) / 10.0) * seen.g;
                        sum += seen.r * weight;
                        count += weight;
                    }
                float room = sum / count;
                if (_HasPast < 0.5)
                    return float4(room, 0.0, 0.0, 0.0);
                // The same place in the room, where it was before.
                float3 there = mul(_NowToPast, float4(float3(_Frustum.xy + (input.uv - 0.5) * _Frustum.zw, 1.0) / room, 1.0)).xyz;
                if (there.z < 0.05)
                    return float4(room, 0.0, 0.0, 0.0);
                float2 at = (there.xy / there.z - _PastFrustum.xy) / _PastFrustum.zw + 0.5;
                if (any(at < 0.0) || any(at > 1.0))
                    return float4(room, 0.0, 0.0, 0.0);
                float past = SAMPLE_TEXTURE2D_LOD(_PastRoom, sampler_LinearClamp, at, 0).r;
                past = 1.0 / max(1.0 / max(past, 0.05) + 1.0 / room - there.z, 0.3);
                // Bit by bit out of it at the edges, or what just came into view would show as a line.
                float2 inside = min(at, 1.0 - at);
                float known = smoothstep(0.0, 0.12, min(inside.x, inside.y));
                return float4(lerp(room, past, (1.0 - _Share) * known), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }

        // For the picture's grid: around each place, one over the depth of the nearer side of a step (red) and of the farther (green), the same without
        // a step, and whether one is close by (blue).
        Pass
        {
            Name "Reach"
            HLSLPROGRAM
            #pragma fragment Frag
            #include "PictureSteps.hlsl"

            // How far the sides reach over each other, in pixels of the depth map: more than Outline looks, so that where the grid goes from the one to
            // the other is out of its sight. And how far the farther side has to be drawn.
            #define SIDES 3
            #define CLOSE 5

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float nearest = 0.0, farthest = 1e3, closest = 0.0, farOff = 1e3, steep = 0.0, steepClose = 0.0;
                for (int y = -CLOSE; y <= CLOSE; y++)
                    for (int x = -CLOSE; x <= CLOSE; x++)
                    {
                        float2 found = NearAndSteep(uv + float2(x, y) * _DepthMap_TexelSize.xy);
                        float there = found.x;
                        closest = max(closest, there);
                        farOff = min(farOff, there);
                        steepClose = max(steepClose, found.y);
                        if (max(abs(x), abs(y)) > SIDES)
                            continue;
                        nearest = max(nearest, there);
                        farthest = min(farthest, there);
                        steep = max(steep, found.y);
                    }
                float isClose = IsStep(closest, farOff, steepClose) ? 1.0 : 0.0;
                bool isStep = IsStep(nearest, farthest, steep);
                float2 sum = 0.0, count = 0.0;
                for (int j = -SIDES; j <= SIDES; j++)
                    for (int i = -SIDES; i <= SIDES; i++)
                    {
                        float there = NearAndSteep(uv + float2(i, j) * _DepthMap_TexelSize.xy).x;
                        float side = SideOf(there, nearest, farthest);
                        float2 weight = isStep ? float2(saturate(2.0 * side - 1.0), saturate(1.0 - 2.0 * side)) : 1.0;
                        weight *= exp(-(i * i + j * j) / (isStep ? 6.0 : 1.5));
                        sum += there * weight;
                        count += weight;
                    }
                // In alpha, whether there may be a step where Outline looks, which is nearer by: by the least that any of them is.
                return float4(sum / max(count, 1e-5), isClose, min(closest - farOff, steepClose) > StepAt(0.0) ? 1.0 : 0.0);
            }
            ENDHLSL
        }

        // As fine as the picture: the two sides again, and in blue how much of this place is the nearer one's. The depth map is coarse and off at a
        // step, so the places around vote, those of the same color the most: the outline comes from the picture. In alpha, whether there's a step.
        Pass
        {
            Name "Outline"
            HLSLPROGRAM
            #pragma fragment Frag
            #include "PictureSteps.hlsl"

            TEXTURE2D(_CameraImage);
            TEXTURE2D(_Reach);

            #define AROUND 2

            float4 Frag(Varyings input) : SV_Target
            {
                // By whole pixels of the map, or the outline would have its steps.
                float2 at = input.uv * _DepthMap_TexelSize.zw - 0.5, middle = round(at);
                float2 own = (middle + 0.5) * _DepthMap_TexelSize.xy;
                // Most of the picture is nowhere near a step. Looking all around each place in it for one was most of what the outlines cost.
                UNITY_BRANCH
                if (SAMPLE_TEXTURE2D_LOD(_Reach, sampler_PointClamp, own, 0).a < 0.5)
                {
                    float plain = NearAndSteep(input.uv).x;
                    return float4(plain, plain, 1.0, 0.0);
                }
                float nearest = 0.0, farthest = 1e3, steep = 0.0;
                int x, y;
                for (y = -AROUND; y <= AROUND; y++)
                    for (x = -AROUND; x <= AROUND; x++)
                    {
                        float2 found = NearAndSteep((middle + float2(x, y) + 0.5) * _DepthMap_TexelSize.xy);
                        nearest = max(nearest, found.x);
                        farthest = min(farthest, found.x);
                        steep = max(steep, found.y);
                    }
                if (!IsStep(nearest, farthest, steep))
                {
                    float here = NearAndSteep(input.uv).x;
                    return float4(here, here, 1.0, 0.0);
                }
                float3 color = SAMPLE_TEXTURE2D_LOD(_CameraImage, sampler_LinearClamp, input.uv, 0).rgb;
                float2 sum = 0.0, count = 0.0;
                float votes = 0.0, all = 0.0;
                for (y = -AROUND; y <= AROUND; y++)
                    for (x = -AROUND; x <= AROUND; x++)
                    {
                        float2 place = middle + float2(x, y), off = place - at;
                        float there = NearAndSteep((place + 0.5) * _DepthMap_TexelSize.xy).x;
                        float side = SideOf(there, nearest, farthest);
                        float2 weight = float2(saturate(2.0 * side - 1.0), saturate(1.0 - 2.0 * side));
                        sum += there * weight;
                        count += weight;
                        float3 other = SAMPLE_TEXTURE2D_LOD(_CameraImage, sampler_LinearClamp, input.uv + off * _DepthMap_TexelSize.xy, 0).rgb - color;
                        float vote = exp(-dot(off, off) / 3.0 - dot(other, other) / 0.02) * abs(2.0 * side - 1.0) + 1e-6 * exp(-dot(off, off));
                        votes += side > 0.5 ? vote : 0.0;
                        all += vote;
                    }
                return float4(sum / max(count, 1e-5), smoothstep(0.35, 0.65, votes / all), 1.0);
            }
            ENDHLSL
        }

        // One over the depth, and in green the most it changes from the pixel before to the one after, across or down.
        Pass
        {
            Name "Near"
            HLSLPROGRAM
            #pragma fragment Frag
            #include "PictureSteps.hlsl"

            float4 Frag(Varyings input) : SV_Target
            {
                float2 across = float2(_DepthMap_TexelSize.x, 0.0), down = float2(0.0, _DepthMap_TexelSize.y);
                float steep = max(abs(Nearness(input.uv + across) - Nearness(input.uv - across)), abs(Nearness(input.uv + down) - Nearness(input.uv - down)));
                return float4(Nearness(input.uv), steep, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
