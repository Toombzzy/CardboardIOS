using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // A list in a menu that's longer than there's room for. It's pulled along by a pinch on any of it, which then presses nothing
    // (PinchPull), or moved on by the small arrows that show where there's more. With a game controller it follows the button that's stepped to. Put what's in it on Content,
    // which is as tall as all of it, by its middle as everywhere else.
    public class MenuScroll : MonoBehaviour, IPinchScroll
    {
        // How far the hand moves to pull it by as much as shows, in meters.
        public const float k_MetersPerView = 0.14f;
        const float k_Arrow = 30f;
        // How much of what shows an arrow moves it on.
        const float k_ArrowShare = 0.7f;
        const float k_EaseSeconds = 0.09f;
        // It runs on after it's let go, for about this long, in seconds.
        const float k_GlideSeconds = 0.25f;
        const int k_Soft = 10;

        RectTransform m_View;
        M3Button m_Up;
        M3Button m_Down;
        float m_Offset;
        // Where it's going to by itself, or null.
        float? m_To;
        float m_Speed;
        readonly PinchPull m_Pull = new();
        GameObject m_Followed;

        public RectTransform Content { get; private set; }

        // How far down it is, in dp.
        public float Offset
        {
            get => m_Offset;
            set
            {
                m_Offset = Mathf.Clamp(value, 0f, Most);
                Content.anchoredPosition = new Vector2(0f, (m_View.rect.height - Content.rect.height) / 2f + m_Offset);
                m_Up.gameObject.SetActive(m_Offset > 1f);
                m_Down.gameObject.SetActive(m_Offset < Most - 1f);
            }
        }

        public float Most => Mathf.Max(0f, Content.rect.height - m_View.rect.height);
        public bool CanScroll => Most > 1f;

        public static MenuScroll Add(string name, RectTransform parent, Vector2 at, Vector2 size, float height)
        {
            var group = M3.Group(name, parent, at, size);
            var scroll = group.gameObject.AddComponent<MenuScroll>();
            // Clear, but the gaze stops at it, so a pinch between two buttons pulls too.
            scroll.m_View = M3.Surface("View", group, Vector2.zero, size, Color.clear, 0f, raycastTarget: true).rectTransform;
            scroll.m_View.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, k_Soft);
            scroll.Content = M3.Group("Content", scroll.m_View, Vector2.zero, new Vector2(size.x, height));
            var y = size.y / 2f - k_Arrow / 2f;
            scroll.m_Up = M3.IconButton("Scroll Up", group, "keyboard_arrow_up", M3Button.Variant.Tonal, new Vector2(0f, y), () => scroll.Turn(-1), k_Arrow);
            scroll.m_Down = M3.IconButton("Scroll Down", group, "keyboard_arrow_down", M3Button.Variant.Tonal, new Vector2(0f, -y), () => scroll.Turn(1), k_Arrow);
            scroll.Offset = 0f;
            return scroll;
        }

        // Whether a pinch on this pulls a list along, so it's not for moving the menu.
        public static bool IsOn(GameObject target) => target != null && target.GetComponentInParent<MenuScroll>() is { CanScroll: true };

        public void Turn(int way) => m_To = Mathf.Clamp((m_To ?? m_Offset) + way * k_ArrowShare * m_View.rect.height, 0f, Most);

        // Moves it as little as shows an item with some of its neighbors, at once or over a moment.
        public void BringIntoView(RectTransform item, bool atOnce = false)
        {
            var (top, bottom) = Span(item);
            var beside = Mathf.Min(bottom - top, (m_View.rect.height - (bottom - top)) / 2f);
            var to = Mathf.Clamp(m_To ?? m_Offset, bottom + beside - m_View.rect.height, top - beside);
            to = Mathf.Clamp(to, 0f, Most);
            if (atOnce)
            {
                m_To = null;
                Offset = to;
            }
            else if (Mathf.Abs(to - (m_To ?? m_Offset)) > 0.5f)
            {
                m_To = to;
            }
        }

        // From the content's top, in dp.
        (float top, float bottom) Span(RectTransform item)
        {
            var high = Content.InverseTransformPoint(item.TransformPoint(new Vector3(0f, item.rect.yMax))).y;
            var low = Content.InverseTransformPoint(item.TransformPoint(new Vector3(0f, item.rect.yMin))).y;
            return (Content.rect.yMax - high, Content.rect.yMax - low);
        }

        public bool BeginPull()
        {
            var core = CoreServices.Instance;
            return core != null && core.HandTracker.IsTracking && BeginPull(core.HandTracker.PinchPoint);
        }

        // Public, for testing.
        public bool BeginPull(Vector3 hand)
        {
            if (!CanScroll)
                return false;
            m_Pull.Begin(hand, Time.unscaledTime);
            m_Speed = 0f;
            m_To = null;
            return true;
        }

        public void Pull(Vector3 hand, Vector3 up, float deltaTime)
        {
            var before = m_Offset;
            Offset = m_Offset + m_Pull.Move(hand, up, deltaTime) / k_MetersPerView * m_View.rect.height;
            if (deltaTime > 0f)
                m_Speed = Mathf.Lerp(m_Speed, (m_Offset - before) / deltaTime, 1f - Mathf.Exp(-deltaTime / 0.05f));
        }

        public bool EndPull(bool lost) => m_Pull.End(Time.unscaledTime, lost);

        void OnDisable()
        {
            m_Pull.Reset();
            m_Speed = 0f;
            if (m_To is not { } to)
                return;
            m_To = null;
            Offset = to;
        }

        void Update()
        {
            var core = CoreServices.Instance;
            if (core == null || !CanScroll)
                return;
            var deltaTime = Time.unscaledDeltaTime;
            var tracker = core.HandTracker;
            var tracked = tracker.isActiveAndEnabled && tracker.IsTracking;
            if (m_Pull.IsHeld)
            {
                if (tracked)
                    Pull(tracker.PinchPoint, core.Head.up, deltaTime);
                return;
            }
            FollowController(core.Gaze);
            Glide(deltaTime);
        }

        void Glide(float deltaTime)
        {
            if (m_To is { } to)
            {
                Offset = Mathf.Lerp(m_Offset, to, 1f - Mathf.Exp(-deltaTime / k_EaseSeconds));
                if (Mathf.Abs(m_Offset - to) > 0.5f)
                    return;
                Offset = to;
                m_To = null;
                return;
            }
            if (Mathf.Abs(m_Speed) < 4f)
            {
                m_Speed = 0f;
                return;
            }
            Offset = m_Offset + m_Speed * deltaTime;
            m_Speed *= Mathf.Exp(-deltaTime / k_GlideSeconds);
        }

        void FollowController(GazePointer gaze)
        {
            var target = gaze.RayOverride.HasValue ? gaze.Target : null;
            if (target == m_Followed)
                return;
            m_Followed = target;
            var button = target != null ? target.GetComponentInParent<Selectable>() : null;
            if (button != null && button.transform.IsChildOf(Content))
                BringIntoView((RectTransform)button.transform);
        }
    }
}
