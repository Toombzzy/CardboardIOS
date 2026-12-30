using UnityEngine;

namespace CardboardXR.UI
{
    // Marks a bar of buttons that hangs under a window or menu, as part of it (WorldUi.Bar).
    public class WindowBar : MonoBehaviour
    {
        // A window's size with room for its bar under it, and as much over it, so its middle stays the middle. In dp.
        public static Vector2 SizeWith(RectTransform window)
        {
            var below = 0f;
            foreach (var bar in window.GetComponentsInChildren<WindowBar>())
            {
                var rect = (RectTransform)bar.transform;
                below = Mathf.Max(below, rect.rect.height / 2f - rect.anchoredPosition.y);
            }
            return window.rect.size + new Vector2(0f, 2f * below);
        }
    }
}
