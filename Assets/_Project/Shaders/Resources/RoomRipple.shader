// The room's shape while it's scanned (RoomMeshScanner): waves run out from where the scan began, over the walls, the floor and the furniture.
// What the first one has passed stays faintly there, as facets with fine lines, over the camera's picture. Each crest lifts it a little.
Shader "CardboardXR/RoomRipple"
{
    Properties
    {
        _Color ("Color", Color) = (0.72, 0.56, 1, 1)
        _Fill ("Opacity", Range(0, 1)) = 0.1
        _Crest ("Crest Opacity", Range(0, 1)) = 0.26
        _Lift ("Crest Lift (m)", Float) = 0.03
        _Width ("Crest Width (m)", Float) = 0.45
        _Apart ("Between Crests (m)", Float) = 3
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            // Under every window.
            "Queue" = "Transparent-10"
        }

        Pass
        {
            Name "RoomRipple"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Fill;
                float _Crest;
                float _Lift;
                float _Width;
                float _Apart;
                // Where the waves come from, how far the first one has got, and how much all of it shows.
                float4 _Origin;
                float _Reach;
                float _Shown;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            // How near a place is to a crest, from 0 to 1.
            float CrestAt(float3 world)
            {
                float behind = _Reach - distance(world, _Origin.xyz);
                if (behind < -_Width)
                    return 0.0;
                float nearest = behind - _Apart * max(0.0, round(behind / _Apart));
                float crest = saturate(1.0 - abs(nearest) / _Width);
                return crest * crest * (3.0 - 2.0 * crest);
            }

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.world = TransformObjectToWorld(positionOS.xyz);
                float3 toEye = normalize(_WorldSpaceCameraPos - output.world);
                output.positionCS = TransformWorldToHClip(output.world + toEye * _Lift * CrestAt(output.world));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.world;
                float revealed = smoothstep(-_Width, 0.0, _Reach - distance(p, _Origin.xyz));
                float crest = CrestAt(p);
                float3 n = normalize(cross(ddy(p), ddx(p)));
                // Each triangle a little lighter or darker, by the way it faces.
                float facet = 0.6 + 0.4 * abs(dot(n, normalize(float3(0.4, 0.8, 0.45))));
                // Lines every 20 cm along the axes that lie in the surface, gone where they'd be too fine to see.
                float3 cell = p * 5.0, across = max(fwidth(cell), 1e-4);
                float3 near = abs(frac(cell - 0.5) - 0.5) / across;
                float3 lines = saturate(1.3 - near) * step(abs(n), 0.7) * saturate(1.0 - across * 2.5);
                float mesh = max(lines.x, max(lines.y, lines.z));
                float alpha = _Fill * facet + _Crest * crest + mesh * (0.14 + 0.3 * crest);
                return half4(_Color.rgb * (0.8 + 0.2 * facet) + 0.25 * crest, saturate(alpha) * revealed * _Shown);
            }
            ENDHLSL
        }
    }
}
