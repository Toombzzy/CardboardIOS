#ifndef CARDBOARDXR_PASSTHROUGH_PICTURE
#define CARDBOARDXR_PASSTHROUGH_PICTURE

// The camera's picture, and where each part of it is drawn: for the room itself (Passthrough.shader) and for a hand over a window (HandCover.shader), which has
// to be the very same picture at the very same place.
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
CBUFFER_END

// One over how far out each part of the image is drawn (PictureSheet).
TEXTURE2D(_Sheet);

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

// Where a part of the image is drawn, in the camera's own space.
float3 PictureAt(float2 uv)
{
    float2 fromMiddle = 2.0 * uv - 1.0;
    float2 squared = fromMiddle * fromMiddle;
    float2 ray = _DepthFrustum.xy + 0.5 * fromMiddle * _DepthFrustum.zw * (1.0 + _Spread * length(squared));
    float nearness = 1.0 / _FlatDistance;
    if (_RealDepth > 0.5)
        nearness = max(SAMPLE_TEXTURE2D_LOD(_Sheet, sampler_LinearClamp, uv, 0).r, 0.02);
    return float3(ray, 1.0) / nearness;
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

#endif
