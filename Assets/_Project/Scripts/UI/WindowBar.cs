using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.UI
{
    // Marks a bar of buttons that hangs under a window or menu, as part of it (WorldUi.Bar).
    [ExecuteAlways]
    public class WindowBar : MonoBehaviour
    {
        // Those that show. A window's size is asked for every frame, and looking through all that's in it each time was slow.
        static readonly List<WindowBar> s_Shown = new();

        void OnEnable() => s_Shown.Add(this);

        void OnDisable() => s_Shown.Remove(this);

        // A window's size with room for its bar under it, and as much over it, so its middle stays the middle. In dp.
        public static Vector2 SizeWith(RectTransform window)
        {
            var below = 0f;
            foreach (var bar in s_Shown)
            {
                if (!bar.transform.IsChildOf(window))
                    continue;
                var rect = (RectTransform)bar.transform;
                below = Mathf.Max(below, rect.rect.height / 2f - rect.anchoredPosition.y);
            }
            return window.rect.size + new Vector2(0f, 2f * below);
        }
    }
}
