using CardboardXR.UI;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CardboardXR.Demos
{
    // A picture of a window as it is now, with the bar under it: taken once, by a camera close in front of it.
    public sealed class WindowPicture
    {
        // As many pixels as the window has dp, which is about what's seen of it.
        const float k_PixelsPerDp = 1f;
        // How far in front of the window and behind it things are in the picture, in meters.
        const float k_Slab = 0.05f;
        // A window fainter than this shows too little of itself.
        const float k_Faintest = 0.4f;

        static Camera s_Camera;

        public RenderTexture Texture { get; private set; }
        // How much of the picture is the window, from its top, and what's under that is the gap and the bar, in dp.
        public Vector2 Window { get; private set; }
        public float Below { get; private set; }

        // Where the window is in the picture, as shares of it, from the bottom left.
        public Rect WindowPart
        {
            get
            {
                var below = Below / (Window.y + Below);
                return new Rect(0f, below, 1f, 1f - below);
            }
        }

        // The middle square of a part, for a picture as wide as it's high. size is the part's, in dp.
        public static Rect Square(Rect part, Vector2 size)
        {
            var side = Mathf.Min(size.x, size.y);
            var share = new Vector2(part.width * side / size.x, part.height * side / size.y);
            return new Rect(part.center - share / 2f, share);
        }

        // Null while there's nothing to see, as the window is hidden or only just coming up.
        public static WindowPicture Take(RectTransform window)
        {
            if (window == null || !window.gameObject.activeInHierarchy || window.TryGetComponent<CanvasGroup>(out var group) && group.alpha < k_Faintest)
                return null;
            var size = window.rect.size;
            var below = (WindowBar.SizeWith(window).y - size.y) / 2f;
            var whole = size + new Vector2(0f, below);
            if (whole.x < 1f || whole.y < 1f)
                return null;
            var picture = new WindowPicture
            {
                Window = size,
                Below = below,
                // No opacity in it, as the window's own would let the room through its picture.
                Texture = new RenderTexture(Mathf.RoundToInt(whole.x * k_PixelsPerDp), Mathf.RoundToInt(whole.y * k_PixelsPerDp), 16,
                    GraphicsFormat.B10G11R11_UFloatPack32) { name = "Window Picture" },
            };
            if (s_Camera == null)
            {
                s_Camera = new GameObject("Window Picture Camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                s_Camera.enabled = false;
                s_Camera.orthographic = true;
                s_Camera.clearFlags = CameraClearFlags.SolidColor;
                s_Camera.backgroundColor = Color.black;
                s_Camera.nearClipPlane = 0.001f;
                s_Camera.allowHDR = s_Camera.allowMSAA = false;
            }
            var scale = window.lossyScale.x;
            var middle = window.TransformPoint(window.rect.center + new Vector2(0f, -below / 2f));
            s_Camera.transform.SetPositionAndRotation(middle - window.forward * k_Slab, window.rotation);
            s_Camera.farClipPlane = 2f * k_Slab;
            s_Camera.cullingMask = 1 << window.gameObject.layer;
            s_Camera.orthographicSize = whole.y * scale / 2f;
            s_Camera.targetTexture = picture.Texture;
            s_Camera.aspect = whole.x / whole.y;
#if UNITY_EDITOR
            // Pictures of what's in a scene that's only a preview.
            s_Camera.scene = Application.isPlaying ? default : window.gameObject.scene;
#endif
            s_Camera.Render();
            s_Camera.targetTexture = null;
            return picture;
        }

        public void Drop()
        {
            if (Texture == null)
                return;
            Texture.Release();
            if (Application.isPlaying)
                Object.Destroy(Texture);
            else
                Object.DestroyImmediate(Texture);
            Texture = null;
        }
    }
}
