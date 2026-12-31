// The user's hand over a window that's behind it (HandCover.cs). It isn't cut out and put somewhere: the same picture of the camera is drawn once more, at the same
// place to the pixel, over the windows, and only where the depth says there's a hand. So it can't be off or doubled; at worst its outline is a little rough.
Shader "CardboardXR/HandCover"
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
            "RenderType" = "Transparent"
            // After the windows, whose sorting order it has.
            "Queue" = "Transparent+100"
        }

        Pass
        {
            Name "HandCover"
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
            #include "PassthroughPicture.hlsl"
            #include "RealThings.hlsl"

            // The part of the picture that the hand is in, from its lower left to its upper right, along the lines of the grid; how far away the hand is at most, in
            // meters; and how much it shows.
            float4 _HandBox;
            float _HandFarthest;
            float _HandShown;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // What's outside of the box shrinks to nothing on its edge, and only the hand's part of the picture is drawn.
                output.uv = clamp(input.uv, _HandBox.xy, _HandBox.zw);
                float3 at = PictureAt(output.uv);
                output.positionCS = TransformObjectToHClip(at);
                // A virtual thing in the hand is in front of it, if only just.
                float4 behind = TransformObjectToHClip(at * 1.04);
                output.positionCS.z = behind.z / behind.w * output.positionCS.w;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Soft at the box's edge, where the arm goes on.
                float2 inside = min(input.uv - _HandBox.xy, _HandBox.zw - input.uv);
                half alpha = _HandShown * smoothstep(0.0, 0.03, min(inside.x, inside.y));
                clip(alpha - 0.01);
                alpha *= RealInFront(input.uv, _HandFarthest, 0.03);
                clip(alpha - 0.01);
                return half4(CameraImage(input.uv), alpha);
            }
            ENDHLSL
        }
    }
}
