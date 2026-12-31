using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.UI
{
    // Marks a bar of buttons that hangs under a window or menu, or stands at its left, as part of it (WorldUi.Bar and SideBar).
    [ExecuteAlways]
    public class WindowBar : MonoBehaviour
    {
        // Those that show. A window's size is asked for every frame, and looking through all that's in it each time was slow.
        static readonly List<WindowBar> s_Shown = new();

        // At the window's left.
        public bool IsBeside { get; set; }

        void OnEnable() => s_Shown.Add(this);

        void OnDisable() => s_Shown.Remove(this);

        // A window's size with room for its bar under it, and as much over it, so its middle stays the middle; and the same for one at its left. In dp.
        public static Vector2 SizeWith(RectTransform window)
        {
            var below = 0f;
            var beside = 0f;
            foreach (var bar in s_Shown)
            {
                if (!bar.transform.IsChildOf(window))
                    continue;
                var rect = (RectTransform)bar.transform;
                if (bar.IsBeside)
                    beside = Mathf.Max(beside, rect.rect.width / 2f - rect.anchoredPosition.x);
                else
                    below = Mathf.Max(below, rect.rect.height / 2f - rect.anchoredPosition.y);
            }
            return window.rect.size + new Vector2(2f * beside, 2f * below);
        }
    }
}
