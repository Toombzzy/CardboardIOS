// What PassthroughFill's Reach and Outline, and Passthrough, take for a step from one thing to another behind it. Everything is in one over
// the depth, which goes evenly across a flat surface.
#ifndef CARDBOARDXR_PICTURE_STEPS
#define CARDBOARDXR_PICTURE_STEPS

// More than a floor or a desk changes by over a few pixels of the depth map.
float StepAt(float near) { return 0.1 + 0.06 * near; }

// steepest: the most it changes over two pixels there. A side that runs away from the viewer also goes from near to far, but over many: taken for
// a step, it was torn from its own front.
bool IsStep(float near, float far, float steepest) { return min(near - far, steepest) > StepAt(near); }

// From 0 on the farther side to 1 on the nearer.
float SideOf(float here, float near, float far) { return saturate((here - far) / max(near - far, 1e-4)); }

#ifndef PICTURE_STEPS_ONLY
// By the image's own coordinates, as DepthSteady gives it.
TEXTURE2D_FLOAT(_DepthMap);
float4 _DepthMap_TexelSize;
float _Unknown;

float Nearness(float2 uv)
{
    float depth = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_PointClamp, uv, 0).r;
    return depth > 0.05 && depth < 100.0 ? 1.0 / clamp(depth, 0.3, 10.0) : _Unknown;
}

// One over the depth, and how much that changes over two pixels here (the pass Near).
TEXTURE2D(_NearMap);

float2 NearAndSteep(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_NearMap, sampler_PointClamp, uv, 0).rg; }
#endif
#endif
