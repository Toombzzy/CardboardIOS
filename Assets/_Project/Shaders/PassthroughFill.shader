// Everything made of the measured depth before the picture is drawn at it (Passthrough). First, the room behind whatever is near in the camera's
// picture, by which a hand is told from the room, so that it isn't remembered as part of it (RoomMemoryPaint): how far away that is, and the colors
// around the thing, spread in behind it, soft, and never the thing's own.
//   Shrink makes a small copy of the picture with, in alpha, one over the depth (0 without any). Spread then gives each
// place the average of those around it, by far the most of it from the farthest, in color and in depth.
//   Before both, Steady averages the depth itself with that of the images before (DepthSteady).
//   Near, Widen and Sheet make how far out the picture is drawn everywhere (PictureSheet).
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
            // The same as in Near.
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

        // For the sheet: one over the depth of what's near, and where nothing is, that of the smooth room (or its own, without one).
        Pass
        {
            Name "Near"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D_FLOAT(_DepthMap);
            TEXTURE2D(_RoomMap);
            float4 _SheetSize;
            float _Unknown;

            // Things nearer than the first of these, in one over the depth, keep their own depth, and beyond the second they're part of the
            // room: 0.77 and 1.1 m. The same as in Gather.
            #define WITHIN_REACH 1.3
            #define OUT_OF_REACH 0.9
            // A thing this much nearer than the smooth room, in one over the depth, stands in front of it, and keeps its own depth too: at the first a
            // little, at the second in full. More than the sensor is off by at a fold, and less than what's within reach is in front of any wall.
            #define IN_FRONT 0.1
            #define WELL_IN_FRONT 0.25

            float4 Frag(Varyings input) : SV_Target
            {
                float room = SAMPLE_TEXTURE2D_LOD(_RoomMap, sampler_LinearClamp, input.uv, 0).r;
                // The third nearest of nine places here: a speck the sensor has wrong isn't a thing.
                float3 nearest = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, input.uv + float2(x, y) * _SheetSize.xy / 3.0, 0).r;
                        float near = depth > 0.05 && depth < 100.0 ? 1.0 / clamp(depth, 0.3, 10.0) : room > 0.0 ? room : _Unknown;
                        nearest = near > nearest.x ? float3(near, nearest.xy) : near > nearest.y ? float3(nearest.x, near, nearest.y) : float3(nearest.xy, max(near, nearest.z));
                    }
                float own = nearest.z;
                float isNear = max(smoothstep(OUT_OF_REACH, WITHIN_REACH, own), smoothstep(IN_FRONT, WELL_IN_FRONT, own - room));
                return float4(room > 0.0 ? max(room, lerp(room, own, isNear)) : own, 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }

        // Has every near thing reach out past its edges: first at its own depth, a little way, so the edge itself is as near as the thing, then straight down to the
        // room, as steeply as either eye can have it. So the room only bends close by. (Down in a curve, it bent twice as much of it.) First across, then down.
        //   One slope for both eyes, though each could have its own, steeper where the thing covers the room for it: that bends only a tenth less, and has the eyes
        // disagree about how far away and how high up the same place is.
        Pass
        {
            Name "Widen"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_NearMap);
            float4 _Way;
            float4 _Frustum;
            // The eyes from the camera, in meters: the middle between them across and up, how far back they are, and half of what's between them.
            float4 _Eyes;

            // How much of the picture's width may be squeezed away, how much it may be stretched, and how far a line across it may lean. Squeezed by all of it,
            // it would fold over itself, and where it changes by more than this from one eye to the other the two can't be seen as one.
            #define SQUEEZED 0.8
            #define STRETCHED 0.7
            #define LEANING 0.8
            // In one over the depth, over a distance at unit distance.
            #define STEEPEST 45.0
            #define PLACES 32
            // How far past its edges a thing keeps its own depth, at unit distance (PictureSheet.EdgeFor).
            float _Edge;

            // How steep it may be on a side (-1 or 1), where a change of 1 in one over the depth moves the picture by this much for each eye.
            float Steep(float2 moves, float side)
            {
                float2 squeezes = moves * side;
                float2 most = (squeezes > 0.0 ? SQUEEZED : STRETCHED) / max(abs(squeezes), 1e-3);
                return min(STEEPEST, min(most.x, most.y));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 at = _Frustum.xy + (input.uv - 0.5) * _Frustum.zw;
                float2 across = _Eyes.x + float2(-_Eyes.w, _Eyes.w) + _Eyes.z * at.x;
                float2 up = _Eyes.y + _Eyes.z * at.y;
                bool isAcross = _Way.x > 0.0;
                float2 leans = LEANING / max(abs(isAcross ? up : across), 1e-3);
                float lean = min(leans.x, leans.y);
                // Toward what's further along, and what's before.
                float after = min(lean, Steep(isAcross ? across : up, 1.0)), before = min(lean, Steep(isAcross ? across : up, -1.0));
                float near = 0.0;
                for (int i = -PLACES; i <= PLACES; i++)
                {
                    float off = max(abs(i * _Way.z) - _Edge, 0.0);
                    near = max(near, SAMPLE_TEXTURE2D_LOD(_NearMap, sampler_PointClamp, input.uv + i * _Way.xy, 0).r - (i > 0 ? after : before) * off);
                }
                return float4(near, 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }

        // The sheet itself: what Widen gave, without its creases, and most of the way there from where it was.
        Pass
        {
            Name "Sheet"
            HLSLPROGRAM
            #pragma fragment Frag

            TEXTURE2D(_NearMap);
            float4 _SheetSize;
            TEXTURE2D(_PastRoom);
            float _HasPast;
            float4x4 _NowToPast;
            float4 _Frustum;
            float4 _PastFrustum;
            // How much of this image goes in, where it's nearer than before and where it's farther.
            float4 _Shares;

            float4 Frag(Varyings input) : SV_Target
            {
                float sum = 0.0, count = 0.0;
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++)
                    {
                        float weight = exp(-(x * x + y * y) / 2.5);
                        sum += SAMPLE_TEXTURE2D_LOD(_NearMap, sampler_PointClamp, input.uv + float2(x, y) * _SheetSize.xy, 0).r * weight;
                        count += weight;
                    }
                float now = max(sum / count, 0.02);
                if (_HasPast < 0.5)
                    return float4(now, 0.0, 0.0, 0.0);
                // The same place in the room, where it was before.
                float3 there = mul(_NowToPast, float4(float3(_Frustum.xy + (input.uv - 0.5) * _Frustum.zw, 1.0) / now, 1.0)).xyz;
                if (there.z < 0.05)
                    return float4(now, 0.0, 0.0, 0.0);
                float2 at = (there.xy / there.z - _PastFrustum.xy) / _PastFrustum.zw + 0.5;
                float past = SAMPLE_TEXTURE2D_LOD(_PastRoom, sampler_LinearClamp, at, 0).r;
                // Bit by bit out of it at the edges, or what just came into view would show as a line.
                float2 inside = min(at, 1.0 - at);
                float known = smoothstep(0.0, 0.08, min(inside.x, inside.y));
                return float4(lerp(now, past, (1.0 - (now > past ? _Shares.x : _Shares.y)) * known), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
