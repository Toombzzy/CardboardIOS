using System;
using CardboardXR.Interaction;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // What's in the place of an app's window while the app rests (DemoManager.Rest): the last picture of it, dulled. Looking at it for as long as at any
    // other window (WindowFocus), or a pinch on it, wakes the app. It goes wherever the window does, which is still there but can't be seen.
    public class WindowStill : MonoBehaviour
    {
        const float k_LineHeight = 4f;
        const float k_IconSize = 96f;
        static readonly Color k_Dull = new(0.6f, 0.6f, 0.62f);

        // Taken while the window was faint already.
        static readonly Color k_DullPicture = new(0.85f, 0.85f, 0.88f);

        RectTransform m_Window;
        M3Canvas m_WindowCanvas;
        M3Canvas m_Canvas;
        RectTransform m_Line;
        Func<float> m_Progress;
        float m_Shown;

        public WindowPicture Picture { get; private set; }

        // picture may be null: then it's the app's icon and name. progress: how much of the look that wakes it has gone by.
        public static WindowStill Make(RectTransform window, DemoCatalog.Entry entry, WindowPicture picture, Func<float> progress)
        {
            var size = window.rect.size;
            window.TryGetComponent<M3Canvas>(out var canvas);
            var root = M3.Canvas($"{entry.Title} Still", null, size, canvas != null ? canvas.Distance : M3Theme.k_PanelDistance,
                picture != null ? Color.black : Color.Lerp(entry.Tint, Color.black, 0.65f), WorldUi.k_Radius);
            root.gameObject.AddComponent<GazeCanvas>();
            root.GetComponent<Canvas>().sortingOrder = window.TryGetComponent<Canvas>(out var over) ? over.sortingOrder : 0;
            if (canvas != null)
                root.GetComponent<M3Canvas>().Larger = canvas.Larger;
            var still = root.gameObject.AddComponent<WindowStill>();
            still.m_Window = window;
            still.m_WindowCanvas = canvas;
            still.m_Canvas = root.GetComponent<M3Canvas>();
            still.m_Progress = progress;
            still.Picture = picture;
            if (picture != null)
            {
                Part("Window", root, picture, Vector2.zero, size, picture.WindowPart);
                foreach (var bar in window.GetComponentsInChildren<WindowBar>())
                {
                    var rect = (RectTransform)bar.transform;
                    var middle = (Vector2)window.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                    var whole = new Vector2(size.x, size.y + picture.Below);
                    var from = new Vector2(middle.x - rect.rect.width / 2f + whole.x / 2f, middle.y - rect.rect.height / 2f + size.y / 2f + picture.Below);
                    var shown = Part("Bar", root, picture, middle, rect.rect.size, new Rect(from / whole, rect.rect.size / whole));
                    // Part of the still as the bar is of the window, so the shadow goes under it.
                    shown.anchorMin = shown.anchorMax = new Vector2(0.5f, 0f);
                    shown.anchoredPosition = middle + new Vector2(0f, size.y / 2f);
                    shown.gameObject.AddComponent<WindowBar>();
                }
            }
            else
            {
                if (AppLogo.Put(root, entry.Id, k_IconSize, new Vector2(0f, 24f)) is { } logo)
                    logo.color = k_Dull;
                else
                    M3.Icon("Icon", root, entry.Icon, k_IconSize, new Vector2(0f, 24f), k_Dull);
                M3.Text("Title", root, entry.Title, M3Theme.Type.TitleLarge, new Vector2(0f, -56f), new Vector2(size.x - 48f, 30f), k_Dull);
            }
            var words = M3.Surface("Words", root, new Vector2(0f, -size.y / 2f + 34f), new Vector2(264f, 32f), new Color(0f, 0f, 0f, 0.7f), M3Theme.k_ShapeFull);
            M3.Text("Text", words.rectTransform, "Resting. Keep looking to go on", M3Theme.Type.LabelLarge, Vector2.zero, new Vector2(256f, 24f));
            still.m_Line = M3.Surface("Line", root, new Vector2(0f, -size.y / 2f + k_LineHeight / 2f), new Vector2(0f, k_LineHeight), M3Theme.Primary, 0f).rectTransform;
            still.Follow();
            return still;
        }

        static RectTransform Part(string name, RectTransform root, WindowPicture picture, Vector2 at, Vector2 size, Rect part)
        {
            var rect = M3.Group(name, root, at, size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = picture.Texture;
            image.uvRect = part;
            image.color = k_DullPicture;
            image.raycastTarget = false;
            return rect;
        }

        void Follow()
        {
            if (m_Window == null)
                return;
            transform.SetPositionAndRotation(m_Window.position, m_Window.rotation);
            if (m_WindowCanvas != null && m_Canvas.Distance != m_WindowCanvas.Distance)
                m_Canvas.SetDistance(m_WindowCanvas.Distance);
            if (m_WindowCanvas != null)
                m_Canvas.Larger = m_WindowCanvas.Larger;
        }

        void LateUpdate()
        {
            Follow();
            var progress = m_Progress?.Invoke() ?? 0f;
            if (progress == m_Shown)
                return;
            m_Shown = progress;
            m_Line.sizeDelta = new Vector2(((RectTransform)transform).rect.width * progress, k_LineHeight);
        }

        void OnDestroy() => Picture?.Drop();
    }
}
