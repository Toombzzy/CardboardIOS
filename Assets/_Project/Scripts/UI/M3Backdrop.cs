using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.UI
{
    // The surface of a window, its bar or a menu, as see-through as the user has it (the Window opacity setting). What's on it stays solid.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public class M3Backdrop : MonoBehaviour
    {
        public const float k_DefaultOpacity = 0.8f;

        // For one that opens in front of another, whose words would show through its own.
        [SerializeField] float m_AtLeast;

        static readonly List<M3Backdrop> s_Shown = new();
        static float s_Opacity = k_DefaultOpacity;

        // Of them all, from 0 to 1.
        public static float Opacity
        {
            get => s_Opacity;
            set
            {
                s_Opacity = Mathf.Clamp01(value);
                foreach (var backdrop in s_Shown)
                    backdrop.Apply();
            }
        }

        public void SetAtLeast(float opacity)
        {
            m_AtLeast = opacity;
            Apply();
        }

        void OnEnable()
        {
            s_Shown.Add(this);
            Apply();
        }

        void OnDisable() => s_Shown.Remove(this);

        void Apply()
        {
            var image = GetComponent<Image>();
            image.color = M3Theme.WithAlpha(image.color, Mathf.Max(s_Opacity, m_AtLeast));
        }
    }
}
