#ifndef CARDBOARDXR_REAL_THINGS
#define CARDBOARDXR_REAL_THINGS

// Whether something real, such as a hand or a table's edge, is in front of a virtual thing, by the depth measured for the camera's picture (RealThings.cs).
// Include it after Core.hlsl. It only costs something where the virtual thing itself is drawn.
float _RealThings;
// Whether they cover virtual things too, by its setting.
float _RealThingsCover;
float4x4 _RealThingsFrom;
float4 _RealThingsFrustum;
float _RealThingsSpread;
TEXTURE2D_FLOAT(_RealThingsDepth);
float4 _RealThingsDepth_TexelSize;
TEXTURE2D(_RealThingsSheet);
TEXTURE2D(_RealThingsPicture);

// How far behind the real surface something has to be to go, in meters and as a share of the distance, as the sensor is off by about that; and over how
// much it does.
#define REAL_SLACK 0.015
#define REAL_SLACK_SHARE 0.012
#define REAL_SOFT 0.02
// Beyond this the sensor isn't to be trusted, in meters.
#define REAL_FARTHEST 5.0

// Where a point in front of the camera is in its picture.
float2 RealPlace(float3 at)
{
    float2 seen = 2.0 * (at.xy / max(at.z, 0.01) - _RealThingsFrustum.xy) / _RealThingsFrustum.zw;
    float2 fromMiddle = seen;
    [unroll]
    for (int i = 0; i < 2; i++)
        fromMiddle = seen / (1.0 + _RealThingsSpread * length(fromMiddle * fromMiddle));
    return 0.5 * fromMiddle + 0.5;
}

// How much of a part of the picture is something real nearer than this, in meters from the camera, from 0 to 1. The sensor's outlines are coarse, up to a finger's
// width off and mixed over the edge, and the picture's aren't: so of the depths measured around, those count the most whose part of the picture has the
// same color as this one. That puts the outline where the picture has it, and it doesn't crawl with the sensor's noise.
float RealInFront(float2 uv, float limit, float soft)
{
    float2 size = _RealThingsDepth_TexelSize.xy;
    float3 own = SAMPLE_TEXTURE2D_LOD(_RealThingsPicture, sampler_LinearClamp, uv, 0).rgb;
    // In a dark room all colors are close: how far apart they are is by how light it is there.
    float light = dot(own, 0.333) + 0.04;
    float sum = 0.0, total = 0.0;
    [unroll]
    for (int y = -1; y <= 1; y++)
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 at = uv + float2(x, y) * 2.0 * size;
            float there = SAMPLE_TEXTURE2D_LOD(_RealThingsDepth, sampler_PointClamp, at, 0).r;
            float3 apart = (SAMPLE_TEXTURE2D_LOD(_RealThingsPicture, sampler_LinearClamp, at, 0).rgb - own) / light;
            // The one right here counts least: next to an outline it's as likely the other side's, and those around with this color know better.
            float weight = (x == 0 && y == 0 ? 0.3 : 1.0) * exp(-6.0 * min(dot(apart, apart), 1.5));
            sum += weight * (there > 0.05 && there < REAL_FARTHEST ? saturate((limit - there) / soft) : 0.0);
            total += weight;
        }
    return smoothstep(0.35, 0.65, sum / total);
}

// 1 where a point of a virtual thing is seen, 0 where something real covers it.
float RealCover(float3 positionWS)
{
    UNITY_BRANCH
    if (_RealThings < 0.5 || _RealThingsCover < 0.5)
        return 1.0;
    float3 thing = mul(_RealThingsFrom, float4(positionWS, 1.0)).xyz;
    float2 uv = RealPlace(thing);
    UNITY_BRANCH
    if (_RealThings > 1.5)
    {
        // The picture is drawn at the depth of its sheet (Passthrough.shader), from the eye rather than the camera: which part of it is in this very pixel.
        // Found by going to where the sheet is along the line of sight, a few times over. So what covers ends exactly where the picture of it does.
        float3 eye = mul(_RealThingsFrom, float4(GetCameraPositionWS(), 1.0)).xyz;
        float3 way = (thing - eye) / max(thing.z - eye.z, 0.01);
        [unroll]
        for (int i = 0; i < 4; i++)
        {
            float out_ = 1.0 / max(SAMPLE_TEXTURE2D_LOD(_RealThingsSheet, sampler_LinearClamp, uv, 0).r, 0.02);
            uv = RealPlace(eye + way * (out_ - eye.z));
        }
    }
    if (any(uv < 0.0) || any(uv > 1.0))
        return 1.0;
    return 1.0 - RealInFront(uv, thing.z - REAL_SLACK - REAL_SLACK_SHARE * thing.z, REAL_SOFT);
}

#endif
