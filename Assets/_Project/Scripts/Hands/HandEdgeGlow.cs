using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Hands
{
    // A soft light at the side of the view where the hand is about to leave the camera's picture, which
    // is much narrower than the view feels: it brightens as the hand nears the edge, and stays for
    // k_LingerSeconds once the hand has gone, to show which way it went. 6DoF only, where HandTracker
    // follows the hand. The Raise hand reminder setting turns it off too. Put it on a world-space canvas
    // under the head, with the light as a child, which it places.
    public class HandEdgeGlow : MonoBehaviour
    {
        const float k_LingerSeconds = 0.8f;
        const float k_FadeInSeconds = 0.12f;
        const float k_FadeOutSeconds = 0.3f;
        const int k_TextureSize = 64;

        [SerializeField] HandTracker m_Tracker;
        [SerializeField] RawImage m_Glow;
        [Tooltip("How far from the middle of the canvas the light sits, sideways and up or down, in canvas units.")]
        [SerializeField] Vector2 m_Reach = new(340f, 250f);
        [SerializeField] Color m_Color = new(1f, 0.72f, 0.25f, 0.8f);

        Texture2D m_Texture;
        float m_Shown;
        float m_Target;
        float m_LastWarned = float.NegativeInfinity;

        void Awake()
        {
            m_Texture = CreateTexture();
            m_Glow.texture = m_Texture;
            m_Glow.enabled = false;
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                Destroy(m_Texture);
        }

        void Update()
        {
            var now = Time.unscaledTime;
            if (!VisionSettings.HandHint.On || !m_Tracker.isActiveAndEnabled || m_Tracker.IsPaused)
            {
                m_Target = 0f;
            }
            else if (m_Tracker.IsTracking)
            {
                m_Target = m_Tracker.NearestEdge(out var way);
                if (m_Target > 0f)
                {
                    m_LastWarned = now;
                    Place(way);
                }
            }
            else if (now - m_LastWarned > k_LingerSeconds)
            {
                m_Target = 0f;
            }

            m_Shown = Mathf.MoveTowards(m_Shown, m_Target,
                Time.unscaledDeltaTime / (m_Target > m_Shown ? k_FadeInSeconds : k_FadeOutSeconds));
            var visible = m_Shown > 0.001f;
            if (m_Glow.enabled != visible)
                m_Glow.enabled = visible;
            if (visible)
                m_Glow.color = new Color(m_Color.r, m_Color.g, m_Color.b, m_Color.a * m_Shown);
        }

        // Long side along the edge.
        void Place(Vector2 way)
        {
            var rect = m_Glow.rectTransform;
            rect.anchoredPosition = Vector2.Scale(way, m_Reach);
            rect.localRotation = Mathf.Abs(way.x) > Mathf.Abs(way.y) ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);
        }

        // White, fading to nothing from the middle.
        static Texture2D CreateTexture()
        {
            var texture = new Texture2D(k_TextureSize, k_TextureSize, TextureFormat.RGBA32, false)
            {
                name = "Hand Edge Glow",
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[k_TextureSize * k_TextureSize];
            var middle = (k_TextureSize - 1) / 2f;
            for (var y = 0; y < k_TextureSize; y++)
            {
                for (var x = 0; x < k_TextureSize; x++)
                {
                    var away = Mathf.Clamp01(new Vector2(x - middle, y - middle).magnitude / middle);
                    var light = (1f - away) * (1f - away);
                    pixels[y * k_TextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * light));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
