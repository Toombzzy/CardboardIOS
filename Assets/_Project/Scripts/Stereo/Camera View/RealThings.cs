using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // Lets real things cover virtual ones: gives RealThings.hlsl the depth measured for the camera's picture, and where that picture is drawn. Only while
    // something in the room wants it (RoomObject), or a hand is over a window (HandCover); otherwise nothing is measured, copied or set for it. PassthroughController tells it of every frame.
    public static class RealThings
    {
        static readonly int k_OnId = Shader.PropertyToID("_RealThings");
        static readonly int k_CoversId = Shader.PropertyToID("_RealThingsCover");
        static readonly int k_FromId = Shader.PropertyToID("_RealThingsFrom");
        static readonly int k_FrustumId = Shader.PropertyToID("_RealThingsFrustum");
        static readonly int k_SpreadId = Shader.PropertyToID("_RealThingsSpread");
        static readonly int k_DepthId = Shader.PropertyToID("_RealThingsDepth");
        static readonly int k_PictureId = Shader.PropertyToID("_RealThingsPicture");
        static readonly int k_SheetId = Shader.PropertyToID("_RealThingsSheet");

        static int s_Wanting;
        static bool s_IsShown;
        static Transform s_Screen;

        public static bool IsWanted => s_Wanting > 0;

        // Domain reloads may be off in the editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            s_Wanting = 0;
            Hide();
        }

        public static void Want() => s_Wanting++;

        public static void LetGo()
        {
            s_Wanting = Mathf.Max(0, s_Wanting - 1);
            if (s_Wanting == 0)
                Hide();
        }

        // picture: the camera's own. depth: in meters along the camera's axis, by the picture's own coordinates. sheet: one over how far out the picture is drawn (PictureSheet), or null when it's
        // flat and seen from the camera itself. screen: what the picture is drawn from.
        public static void Show(Texture picture, Texture depth, Texture sheet, Vector4 frustum, float spread, Transform screen)
        {
            s_Screen = screen;
            Shader.SetGlobalTexture(k_PictureId, picture);
            Shader.SetGlobalTexture(k_DepthId, depth);
            if (sheet != null)
                Shader.SetGlobalTexture(k_SheetId, sheet);
            Shader.SetGlobalFloat(k_CoversId, VisionSettings.RealInFront.On ? 1f : 0f);
            Shader.SetGlobalVector(k_FrustumId, frustum);
            Shader.SetGlobalFloat(k_SpreadId, spread);
            Shader.SetGlobalFloat(k_OnId, sheet != null ? 2f : 1f);
            Place();
            if (s_IsShown)
                return;
            s_IsShown = true;
            // The camera's pose may still change right before the eyes are drawn.
            RenderPipelineManager.beginContextRendering += OnRendering;
        }

        public static void Hide()
        {
            if (s_IsShown)
                RenderPipelineManager.beginContextRendering -= OnRendering;
            s_IsShown = false;
            s_Screen = null;
            Shader.SetGlobalFloat(k_OnId, 0f);
        }

        static void OnRendering(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras) => Place();

        static void Place()
        {
            if (s_Screen != null)
                Shader.SetGlobalMatrix(k_FromId, s_Screen.worldToLocalMatrix);
        }
    }
}
