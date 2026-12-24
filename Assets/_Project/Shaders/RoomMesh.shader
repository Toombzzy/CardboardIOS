// The scanned room (RoomMeshView, RoomMeshScanner): walls, floor and ceiling told apart by which way they face, with a
// line every half meter, so its shape and size are easy to see without any texture or light. While scanning it's
// see-through, over the camera's picture.
Shader "CardboardXR/RoomMesh"
{
    Properties
    {
        _Alpha ("Alpha", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "RoomMesh"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Alpha;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.world;
                float3 toEye = _WorldSpaceCameraPos - p;
                float3 n = normalize(cross(ddy(p), ddx(p)));
                n = dot(n, toEye) < 0.0 ? -n : n;
                half3 color = lerp(half3(0.36, 0.40, 0.52), half3(0.46, 0.42, 0.54), saturate(0.5 + 0.5 * n.x));
                color = lerp(color, half3(0.50, 0.43, 0.36), smoothstep(0.5, 0.9, n.y));
                color = lerp(color, half3(0.62, 0.62, 0.66), smoothstep(0.5, 0.9, -n.y));
                color *= 0.75 + 0.25 * abs(n.z);
                // Lines along the two axes that lie in the surface.
                float3 cell = p * 2.0;
                float3 near = abs(frac(cell - 0.5) - 0.5) / max(fwidth(cell), 1e-4);
                float3 lines = saturate(1.2 - near) * step(abs(n), 0.7) * saturate(1.0 - fwidth(cell) * 2.0);
                color += 0.16 * max(lines.x, max(lines.y, lines.z));
                color *= 1.0 / (1.0 + 0.012 * dot(toEye, toEye));
                return half4(color, _Alpha);
            }
            ENDHLSL
        }
    }
}
