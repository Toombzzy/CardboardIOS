// The feathers, skin, beak and feet of a bird that stands in the real room (ThistleShape). Every feather is a small sheet of its own, so its edge, the shaft and the barbs on it are
// drawn here from where on the feather a point is. Lit and shadowed by the room's light, and covered by what's real in front of it, as CardboardXR/RoomObject is.
Shader "CardboardXR/Feather"
{
    Properties
    {
        // How far its feathers stand up, from 0 to 1.
        _Puff ("Puff", Range(0, 1)) = 0
        // 1 while the phone can't keep up: what's in front of it is then looked up more simply.
        _Rough ("Rough", Float) = 0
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
            half _Puff;
            half _Rough;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            // Its color, and how pale the feather's edge is.
            half4 color : COLOR;
            // On its feather: aside from the shaft and along it, in meters; how near the edge, from 0 to 1; how far along, from 0 to 1.
            float4 place : TEXCOORD0;
            // What it is (0 skin or horn, 1 a feather, 2 a scaly foot), how much it shines, a number of this feather's own, and how far it can stand up, in meters.
            float4 kind : TEXCOORD1;
        };

        float3 Stood(Attributes input)
        {
            return TransformObjectToWorld(input.positionOS) + _Puff * input.kind.w * TransformObjectToWorldNormal(input.normalOS);
        }
        ENDHLSL

        Pass
        {
            Name "Feather"
            Tags { "LightMode" = "UniversalForward" }

            // Solid, but soft where something real covers it: the camera's picture is already behind it.
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            // A wing is seen from below, too.
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RealThings.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 place : TEXCOORD3;
                half3 kind : TEXCOORD4;
                // The light on either side of it, without its color.
                half3 front : TEXCOORD5;
                half3 back : TEXCOORD6;
            };

            // Light wraps around soft feathers. At the corners, a few millimeters apart: for every point it would cost far more and look the same.
            half3 LightAt(half3 normal, half3 toEye, Light light, half shadow)
            {
                half toSun = dot(normal, light.direction);
                half sun = saturate((toSun + 0.3) / 1.3) * lerp(0.4, 1.0, lerp(1.0, shadow, saturate(toSun * 3.5)));
                half rim = pow(saturate(1.0 - dot(normal, toEye)), 3.0) * 0.12;
                return light.color * (sun + rim) + SampleSH(normal) * (0.7 + 0.3 * normal.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = Stood(input);
                half3 normal = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.normalWS = normal;
                output.color = input.color;
                output.place = input.place;
                output.kind = input.kind.xyz;
                half3 toEye = GetWorldSpaceNormalizeViewDir(position);
                Light light = GetMainLight(TransformWorldToShadowCoord(position + 0.006 * normal));
                half shadow = lerp(light.shadowAttenuation, 1.0, GetMainLightShadowFade(position));
                output.front = LightAt(normal, toEye, light, shadow);
                output.back = LightAt(-normal, toEye, light, shadow);
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                half cover;
                UNITY_BRANCH
                if (_Rough > 0.5)
                    cover = RealCoverNear(input.positionWS);
                else
                    cover = RealCover(input.positionWS);
                clip(cover - 0.01);
                half3 color = input.color.rgb;
                half3 light = isFront ? input.front : input.back;
                float side = abs(input.place.x);
                UNITY_BRANCH
                if (input.kind.x > 0.5 && input.kind.x < 1.5)
                {
                    half along = input.place.w, edge = input.place.z;
                    // The barbs lead from the shaft outward and on toward the tip. Where they'd be smaller than the picture's points there are none.
                    float barb = (input.place.y - 1.15 * side) / 0.0009;
                    half near = saturate(1.5 - 2.6 * fwidth(barb));
                    color *= 1.0 + 0.085 * near * sin(6.2832 * barb);
                    half shaft = 1.0 - smoothstep(0.00012, 0.0004, side);
                    color *= 1.0 - 0.28 * shaft * saturate(1.6 - 3000.0 * fwidth(side));
                    // The pale rim that makes a grey look scalloped.
                    half rim = smoothstep(0.5, 0.94, edge) * smoothstep(0.42, 0.8, along) * input.color.a;
                    color = lerp(color, color * 0.55 + 0.42, rim);
                    // Dark where the next one covers it, and no two quite alike.
                    color *= lerp(0.5, 1.07, smoothstep(0.15, 0.85, along)) * (0.93 + 0.14 * input.kind.z);
                }
                else if (input.kind.x >= 1.5)
                {
                    float scale = input.place.y / 0.0017;
                    half gap = abs(frac(scale) - 0.5) * 2.0;
                    color *= lerp(1.0, lerp(0.62, 1.12, smoothstep(0.0, 0.4, 1.0 - gap)), saturate(1.5 - 2.0 * fwidth(scale)));
                }
                half3 lit = color * light;
                UNITY_BRANCH
                if (input.kind.y > 0.01)
                {
                    half3 normal = normalize(input.normalWS) * (isFront ? 1.0 : -1.0);
                    half3 toEye = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    Light sun = GetMainLight();
                    half3 middle = SafeNormalize(sun.direction + toEye);
                    half away = pow(1.0 - saturate(dot(normal, toEye)), 4.0);
                    lit += input.kind.y * (sun.color * 0.3 * pow(saturate(dot(normal, middle)), 34.0) + SampleSH(reflect(-toEye, normal)) * (0.05 + 0.3 * away));
                }
                return half4(lit, cover);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vert(Attributes input) : SV_POSITION
            {
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(Stood(input), TransformObjectToWorldNormal(input.normalOS), _LightDirection)));
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
