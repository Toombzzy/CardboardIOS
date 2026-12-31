// The surface of the menus an open palm brings up (M3Glass): thick, clear glass with round edges, dark enough to read on. What's behind it shows through soft, and is bent
// at the edges, where the glass curves, with the colors a little apart. A light over the user's left shoulder glints along the edge as the head moves. It takes what's
// behind from the camera's own small picture, which is there already, so nothing of the screen has to be copied, which would cost a frame's wait on a phone.
Shader "CardboardXR/Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // How wide the round edge is, in dp, and how far it bends what's behind.
            #define EDGE 20.0
            #define BEND 0.34

            // Set by PassthroughController.
            TEXTURE2D(_GlassPicture);
            float4x4 _GlassToCamera;
            float4 _GlassFrustum;
            float _GlassOn;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                // Its place on the surface, and the surface's half size, in dp.
                float4 at : TEXCOORD1;
                // The corners' radius, and the opacity that's in the color.
                float4 shape : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 at : TEXCOORD0;
                float3 world : TEXCOORD1;
                nointerpolation float2 shape : TEXCOORD2;
                // The surface's way right and up in the world, and the same as Room takes them.
                nointerpolation float3 right : TEXCOORD3;
                nointerpolation float3 up : TEXCOORD4;
                nointerpolation float4 seenRight : TEXCOORD5;
                nointerpolation float4 seenUp : TEXCOORD6;
            };

            // A way in the world as Room takes it: as the camera sees it, and how far up it goes in w.
            float4 Seen(float3 way)
            {
                return float4(mul((float3x3)_GlassToCamera, way), way.y);
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.color = i.color;
                o.at = i.at;
                o.shape = i.shape.xy;
                o.right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                o.up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                o.seenRight = Seen(o.right);
                o.seenUp = Seen(o.up);
                return o;
            }

            // How far outside the round rectangle a point is, in z, and the way out, in xy.
            float3 Outside(float2 p, float2 half_, float radius)
            {
                float2 side = float2(p.x < 0 ? -1 : 1, p.y < 0 ? -1 : 1);
                float2 q = abs(p) - half_ + radius;
                float2 corner = max(q, 0);
                float far = length(corner);
                float2 way = far > 1e-4 ? corner / far : q.x > q.y ? float2(1, 0) : float2(0, 1);
                return float3(way * side, far + min(max(q.x, q.y), 0) - radius);
            }

            half3 Room(float4 seen)
            {
                // Without the camera's picture: a dim room, lighter above.
                half3 dim = lerp(half3(0.012, 0.013, 0.018), half3(0.075, 0.08, 0.095), smoothstep(-0.5, 0.7, seen.w));
                float2 uv = (seen.xy / max(seen.z, 1e-3) - _GlassFrustum.xy) / max(_GlassFrustum.zw, 1e-3) + 0.5;
                float2 inside = min(uv, 1 - uv);
                float there = _GlassOn * step(1e-3, seen.z) * smoothstep(0, 0.06, min(inside.x, inside.y));
                return lerp(dim, SAMPLE_TEXTURE2D_LOD(_GlassPicture, sampler_LinearClamp, uv, 0).rgb, there);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float opacity = max(i.shape.y, 1e-3), shown = saturate(i.color.a / opacity);
                float3 away = Outside(i.at.xy, i.at.zw, i.shape.x);
                float soft = max(fwidth(away.z), 1e-3);
                float cover = saturate(0.5 - away.z / soft);
                // Nothing of it shows here: outside the round corners, or faded out.
                if (cover * shown <= 0)
                    return 0;
                // From 0, where it's flat, to 1 at the very edge.
                float t = saturate(1 + away.z / EDGE);
                float curve = t * t * t;

                float3 right = i.right, up = i.up;
                float3 out_ = right * away.x + up * away.y, toUser = -normalize(cross(right, up));
                float3 n = normalize(toUser + out_ * curve * 1.6);
                float3 look = normalize(i.world - _WorldSpaceCameraPos);

                // The edge gathers what's farther in, as a lens does.
                float4 seen = Seen(look), seenRight = i.seenRight, seenUp = i.seenUp;
                float4 bend = -(seenRight * away.x + seenUp * away.y) * curve * BEND;
                half3 behind;
                if (t > 0)
                    behind = half3(Room(seen + bend * 0.92).r, Room(seen + bend).g, Room(seen + bend * 1.09).b);
                else
                    behind = 0;
                // Soft inside, from two rings around it, and clear in the edge.
                half frost = 1 - smoothstep(0, 0.5, t);
                if (frost > 0)
                {
                    float4 a1 = seenRight * 0.034 + seenUp * 0.014, a2 = seenUp * 0.034 - seenRight * 0.014, b1 = (seenRight + seenUp) * 0.013, b2 = (seenUp - seenRight) * 0.013;
                    half3 soft_ = Room(seen + a1) + Room(seen - a1) + Room(seen + a2) + Room(seen - a2) + Room(seen + b1) + Room(seen - b1) + Room(seen + b2) + Room(seen - b2);
                    behind = lerp(behind, soft_ * 0.125, frost);
                }
                // A bright wall or window behind mustn't drown the words.
                behind *= 1 / (1 + 1.6 * dot(behind, half3(0.21, 0.72, 0.07)) * (1 - 0.6 * curve));

                // Dark in the middle, where the words are, and clearer toward the edge.
                half dark = lerp(1 - (1 - opacity) * 0.45, opacity * 0.5, curve);
                half3 color = lerp(behind * 1.15, i.color.rgb, dark);
                half cloud = lerp(max(opacity, 0.94), 1, t);

                // Light on it: a glint that moves with the head, a sheen toward grazing, and the thin bright line glass has at its edge, top left and bottom right.
                const float3 light = normalize(float3(-0.45, 0.8, -0.4));
                float glint = pow(saturate(dot(reflect(look, n), light)), 26);
                float grazing = pow(1 - saturate(dot(n, -look)), 4);
                float lineUp = saturate(1 - abs(away.z + 1.4) / 1.4);
                float along = away.x * -0.55 + away.y * 0.83;
                half3 lit = glint * 0.5 * curve + grazing * curve * 0.16 + lineUp * (0.05 + 0.42 * pow(saturate(along), 1.5) + 0.2 * pow(saturate(-along), 2.5));
                // A very faint fall of light over all of it.
                lit += 0.012 * saturate(i.at.y / max(i.at.w, 1) * 0.5 + 0.5);
                half a = cover * shown;
                return half4((color * cloud + lit) * a, cloud * a);
            }
            ENDHLSL
        }
    }
}
