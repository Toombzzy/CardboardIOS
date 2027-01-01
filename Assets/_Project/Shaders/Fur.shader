// The fur of an animal that stands in the real room (BrambleShape). It's drawn several times, each a little farther out than the last, and each shows only the hairs that
// reach that far: the first is the skin. Matt, lit and shadowed by the room's light, and covered by what's real in front of it, as CardboardXR/RoomObject is.
Shader "CardboardXR/Fur"
{
    Properties
    {
        // How far out this one is, from 0 to 1.
        _Shell ("Shell", Range(0, 1)) = 0
        // 1 while the phone can't keep up: what's in front of it is then looked up more simply.
        _Rough ("Rough", Float) = 0
        // Off for hairs, which never hide what's behind them altogether.
        [HideInInspector] _ZWrite ("Writes Depth", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Shell;
            half _Rough;
            float _ZWrite;
        CBUFFER_END
        // BrambleShape.k_LongestFur, in meters.
        #define LONGEST 0.03
        ENDHLSL

        Pass
        {
            Name "Fur"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RealThings.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                // The way the hairs lie.
                float4 tangentOS : TANGENT;
                // Its color, and how long the fur is there.
                half4 color : COLOR;
                // Where it is on the animal at rest, in meters, which doesn't change as it moves.
                float3 rest : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 rest : TEXCOORD3;
                half cover : TEXCOORD4;
                // The light on it, without its color.
                half3 light : TEXCOORD5;
            };

            // Light goes some way into fur, so it wraps around; none of it shines. Where it only just gets to, the animal's own shadow would be a hard line across that.
            // At the skin's points, 6 mm apart: for every pixel of every layer it took most of the phone's time.
            half3 LightAt(float3 position, half3 normal)
            {
                half3 toEye = GetWorldSpaceNormalizeViewDir(position);
                Light light = GetMainLight(TransformWorldToShadowCoord(position + 0.006 * normal));
                half shadow = lerp(light.shadowAttenuation, 1.0, GetMainLightShadowFade(position));
                half toSun = dot(normal, light.direction);
                half sun = saturate((toSun + 0.35) / 1.35) * lerp(0.42, 1.0, lerp(1.0, shadow, saturate(toSun * 3.5)));
                half sky = 0.72 + 0.28 * normal.y;
                half rim = pow(saturate(1.0 - dot(normal, toEye)), 3.0) * 0.22;
                return light.color * (sun + rim) + SampleSH(normal) * sky;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = TransformObjectToWorld(input.positionOS);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                float3 comb = TransformObjectToWorldDir(input.tangentOS.xyz);
                float length = input.color.a * LONGEST;
                position += length * (normal * _Shell * (1.0 - 0.3 * _Shell) + comb * 0.6 * _Shell * _Shell);
                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normalWS = normal;
                output.color = input.color;
                output.rest = input.rest;
                output.light = LightAt(position, normal);
                // For hairs, where each corner is will do, and one look; the skin under them has the exact outline.
                output.cover = _Shell > 0.0 ? RealCoverNear(position) : 1.0;
                return output;
            }

            float3 Hash3(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half cover = input.cover;
                UNITY_BRANCH
                if (_Shell <= 0.0)
                {
                    UNITY_BRANCH
                    if (_Rough > 0.5)
                        cover = RealCoverNear(input.positionWS);
                    else
                        cover = RealCover(input.positionWS);
                }
                clip(cover - 0.01);
                // One hair to each small cube of the animal. The cubes lie askew and in waves, or they'd show as rows of dots in short fur.
                float3 at = mul(float3x3(0.36, 0.48, -0.80, -0.80, 0.60, 0.00, 0.48, 0.64, 0.60), input.rest * 520.0);
                at += 0.55 * sin(at.yzx * 0.61 + 1.7 * sin(at.zxy * 0.23));
                float3 cube = floor(at);
                float3 own = Hash3(cube + 100.0);
                // From here on hairs are smaller than the picture's points: then it's how much of it they'd fill.
                float fine = max(length(ddx(at)), length(ddy(at)));
                half near = saturate(1.6 - fine);
                half hair = 1.0;
                if (_Shell > 0.0)
                {
                    clip(input.color.a - 0.02);
                    float tall = 0.35 + 0.65 * own.x;
                    float off = length(frac(at) - 0.5 - 0.35 * (own - 0.5));
                    float wide = 0.62 * saturate(1.0 - _Shell / tall);
                    half one = saturate((wide - off) / max(fine, 0.06) + 0.5) * step(_Shell, tall);
                    half all = 0.75 * pow(saturate(1.0 - _Shell), 1.6);
                    hair = lerp(all, one, near);
                    clip(hair - 0.02);
                }
                // Darker down between the hairs, and no two quite alike; less so in short fur, where that would be dots.
                half deep = saturate(input.color.a * 2.5);
                half3 color = input.color.rgb * lerp(1.0, 1.0 + (0.36 * own.y - 0.18) * (0.25 + 0.75 * deep), _Shell > 0.0 ? near : 0.0)
                            * lerp(1.0, lerp(0.8, 1.12, _Shell > 0.0 ? _Shell : saturate(1.0 - input.color.a * 3.0)), 0.3 + 0.7 * deep);
                return half4(color * input.light, hair * cover);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, half4 color : COLOR) : SV_POSITION
            {
                float3 normal = TransformObjectToWorldNormal(normalOS);
                // As large as with its fur.
                float3 position = TransformObjectToWorld(positionOS) + 0.6 * LONGEST * color.a * normal;
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
