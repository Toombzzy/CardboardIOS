// The passthrough screen: the camera image on a grid in front of the AR camera, placed here from the
// image's frustum and spread outward toward its edges (PassthroughController.Spread). It's the background,
// so it draws first, ignores depth and writes none, and everything virtual draws over it wherever
// it is. The render state is fixed here rather than in material properties, which URP resets from
// the surface type. It has only a forward pass: a depth-only pass would put the quad in URP's depth
// prepass and cut through virtual things behind it.
// It's flat, _FlatDistance away. With _RealDepth on (PassthroughController.ShowDepth) each point is pushed out along
// its line of sight to a depth from one smooth sheet (PictureSheet): near things at their own, and everything else at that of the room. It's
// all one piece, so each eye gets the image once, whole, as it does when it's flat, and never two outlines of anything. It does test and write depth
// then, but squeezed into a sliver at the far end, behind everything virtual.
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
        [HideInInspector] _Sheet ("Sheet", 2D) = "black" {}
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

            #include "PassthroughPicture.hlsl"

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(PictureAt(input.uv));
                if (_RealDepth > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    output.positionCS.z *= 1e-4;
                    #else
                    output.positionCS.z = output.positionCS.w - (output.positionCS.w - output.positionCS.z) * 1e-4;
                    #endif
                }
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 inside = min(input.uv, 1.0 - input.uv);
                half alpha = smoothstep(0.0, 0.06, min(inside.x, inside.y));
                return half4(CameraImage(input.uv), alpha);
            }
            ENDHLSL
        }
    }
}
