using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Demos
{
    // A soft dark line right under a large window, its bar of buttons included, as if it stood on something there. Small ones, such as hints and
    // the room scan's, have none. It's part of the window and goes with it; it was once cast on the floor and the furniture, by what the depth
    // sensor saw there, which came and went.
    public class WindowShadow : MonoBehaviour
    {
        // What counts as large, in dp: every app's window and the menu do.
        const float k_LeastWidth = 600f;
        const float k_LeastHeight = 280f;
        // In dp: how far under the lowest edge its middle is, and how high it is with all of its blur. Its length, in windows.
        const float k_Under = 26f;
        const float k_Height = 32f;
        const float k_Length = 0.96f;
        static readonly int k_AlphaId = Shader.PropertyToID("_Alpha");
        static Material s_Material;
        static Mesh s_Quad;

        // What's over this and part of it, if anything: the menu over the toolbar.
        public Func<RectTransform> Over { get; set; }

        readonly List<CanvasGroup> m_Groups = new();
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        float m_Alpha = -1f;
        Canvas m_Canvas;

        void OnEnable()
        {
            GetComponentsInParent(true, m_Groups);
            m_Canvas = GetComponentInParent<Canvas>(true);
        }

        void OnDestroy()
        {
            if (m_Renderer != null)
                DestroyImmediate(m_Renderer.gameObject);
        }

        void LateUpdate() => Refresh();

        public static bool IsLarge(Vector2 size) => size.x >= k_LeastWidth && size.y >= k_LeastHeight;

        // Where the line goes, in dp from the window's middle, for a window this large with this much hanging under it. Public, for testing.
        public static Rect Line(Vector2 window, float below, float width)
        {
            var size = new Vector2(width * k_Length, k_Height);
            return new Rect(new Vector2(0f, -window.y / 2f - below - k_Under) - size / 2f, size);
        }

        // Matches the window as it is now. Public, for pictures taken outside play mode.
        public void Refresh()
        {
            var window = (RectTransform)transform;
            var large = Over?.Invoke() is { } over ? over : window;
            var alpha = VisionSettings.WindowShadows.On && IsLarge(large.rect.size) ? 1f : 0f;
            foreach (var group in m_Groups)
            {
                if (group != null)
                    alpha *= group.alpha;
            }
            if (alpha <= 0.01f)
            {
                if (m_Renderer != null)
                    m_Renderer.enabled = false;
                return;
            }
            if (m_Renderer == null)
                Make();
            var size = window.rect.size;
            // The menu's canvas may be of another scale than the toolbar's.
            var width = large.rect.width * large.lossyScale.x / Mathf.Max(1e-6f, window.lossyScale.x);
            var line = Line(size, (WindowBar.SizeWith(window).y - size.y) / 2f, width);
            var shadow = m_Renderer.transform;
            shadow.localPosition = line.center + window.rect.center;
            shadow.localScale = new Vector3(line.width, line.height, 1f);
            m_Renderer.enabled = true;
            if (m_Canvas != null)
                m_Renderer.sortingOrder = m_Canvas.sortingOrder;
            if (alpha == m_Alpha)
                return;
            m_Alpha = alpha;
            m_Block.SetFloat(k_AlphaId, alpha);
            m_Renderer.SetPropertyBlock(m_Block);
        }

        void Make()
        {
            if (s_Material == null)
                s_Material = new Material(Resources.Load<Shader>("WindowShadow")) { name = "Window Shadow", hideFlags = HideFlags.HideAndDontSave };
            if (s_Quad == null)
                s_Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var made = new GameObject("Shadow", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            made.transform.SetParent(transform, false);
            made.GetComponent<MeshFilter>().sharedMesh = s_Quad;
            m_Renderer = made.GetComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = s_Material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Block = new MaterialPropertyBlock();
        }
    }
}
