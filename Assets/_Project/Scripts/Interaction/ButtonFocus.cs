using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Interaction
{
    // Something with places of its own to step between, such as a web page shown as a picture. Directions
    // are one unit right, left, up or down.
    public interface IFocusArea
    {
        // The focus arrived, going this way.
        void EnterFocus(Vector2 direction);
        void StepFocus(Vector2 direction);
        void LeaveFocus();
        // Once after a step that had nowhere to go in the area: which way to leave it.
        bool TryTakeWayOut(out Vector2 direction);
    }

    // Moves from button to button without looking at them, for a game controller. The button it's on has a
    // ring, and the gaze pointer points at it instead of where the head does (GazePointer.RayOverride), so
    // it's hovered and clicked, and says its hint, just as if it were looked at. It takes any button the
    // head could point at from here, of whatever panel, so panels need do nothing for it. It lets go when
    // the button goes away, when a pinch or tap uses the gaze, and when it's left alone and the head turns.
    public class ButtonFocus
    {
        const float k_RingGap = 3f;
        const float k_DefaultRadius = 20f;
        const int k_RingSize = 128;
        const float k_RingPixels = 8f;
        const float k_IdleSeconds = 5f;
        const float k_IdleDegrees = 10f;
        // Going on from where a button went away, as when it opened another page, only counts for so long.
        const float k_GoneSeconds = 15f;
        // How far to the side a button can be, for how far ahead it is, unless there's nothing better.
        const float k_Cone = 2f;
        const float k_ConeStart = 0.05f;

        static readonly Vector3[] s_Corners = new Vector3[4];
        static Sprite s_RingSprite;

        readonly GazePointer m_Gaze;
        readonly List<Component> m_Found = new();
        readonly List<Rect> m_Rects = new();
        Component m_Target;
        Image m_Ring;
        // Where the last button was, in the room, for going on from there.
        Vector3 m_Point;
        float m_PointAt = float.NegativeInfinity;
        float m_UsedAt;
        Vector3 m_UsedForward;

        public ButtonFocus(GazePointer gaze) => m_Gaze = gaze;

        // The button or area it's on, or null.
        public Component Target => m_Target;

        // One step, to a button under this root, or anywhere if it's null. The first goes from the button
        // looked at, or to the one nearest to where the head points.
        public void Step(Vector2 direction, Transform root = null)
        {
            Update();
            Use();
            if (m_Target is IFocusArea area)
            {
                area.StepFocus(direction);
                return;
            }
            Move(direction, root);
        }

        void Move(Vector2 direction, Transform root)
        {
            var from = m_Target != null ? m_Target : Pressable(m_Gaze.Target);
            if (from != null && root != null && !from.transform.IsChildOf(root))
                from = null;
            var eyes = m_Gaze.transform.position;
            var toward = from != null ? Center(from) - eyes
                : Time.unscaledTime - m_PointAt < k_GoneSeconds ? m_Point - eyes : m_Gaze.transform.forward;
            var view = Quaternion.LookRotation(toward, Vector3.up);
            Find(root, from, eyes, view);
            int next;
            if (from != null && TryRect(from, eyes, view, out var start))
                next = Pick(start, m_Rects, direction);
            else
                next = Nearest(m_Rects);
            if (next >= 0)
                Set(m_Found[next], direction);
            else if (from != null && m_Target == null)
                Set(from, direction);
        }

        // Each frame, before the gaze pointer's own Update.
        public void Update()
        {
            if (ReferenceEquals(m_Target, null))
                return;
            if (m_Target == null)
            {
                Clear();
                return;
            }
            // A pinch or tap took the pointer back.
            if (m_Gaze.RayOverride == null)
            {
                Clear();
                m_PointAt = float.NegativeInfinity;
                return;
            }
            var ray = RayTo(m_Target);
            if (!m_Target.gameObject.activeInHierarchy || !m_Gaze.TryHit(ray, out var hit) || Pressable(hit) != m_Target)
            {
                Clear();
                return;
            }
            if (Time.unscaledTime - m_UsedAt > k_IdleSeconds && Vector3.Angle(m_UsedForward, m_Gaze.transform.forward) > k_IdleDegrees)
            {
                Clear();
                m_PointAt = float.NegativeInfinity;
                return;
            }
            m_Gaze.RayOverride = ray;
            m_Point = Center(m_Target);
            m_PointAt = Time.unscaledTime;
            if (m_Target is IFocusArea area && area.TryTakeWayOut(out var way))
                Move(way, null);
        }

        // It's in use, so looking around doesn't let go of it yet.
        public void Use()
        {
            m_UsedAt = Time.unscaledTime;
            m_UsedForward = m_Gaze.transform.forward;
        }

        public void Clear()
        {
            if (m_Target is IFocusArea area && m_Target != null)
                area.LeaveFocus();
            m_Target = null;
            m_Gaze.RayOverride = null;
            if (m_Ring != null)
                m_Ring.gameObject.SetActive(false);
        }

        void Set(Component target, Vector2 direction)
        {
            if (target == m_Target)
                return;
            Clear();
            m_Target = target;
            m_Gaze.RayOverride = RayTo(target);
            m_Point = Center(target);
            m_PointAt = Time.unscaledTime;
            if (target is IFocusArea area)
                area.EnterFocus(direction);
            else
                ShowRing((RectTransform)target.transform);
        }

        Ray RayTo(Component target)
        {
            var eyes = m_Gaze.transform.position;
            return new Ray(eyes, (Center(target) - eyes).normalized);
        }

        static Vector3 Center(Component target)
        {
            var rect = (RectTransform)target.transform;
            return rect.TransformPoint(rect.rect.center);
        }

        // The button or area that something hit is part of.
        static Component Pressable(GameObject hit)
        {
            if (hit == null)
                return null;
            var selectable = hit.GetComponentInParent<Selectable>();
            if (selectable != null)
                return selectable;
            return hit.GetComponentInParent<IFocusArea>() as Component;
        }

        // Everything there is to step to: buttons that work and aren't behind anything.
        void Find(Transform root, Component except, Vector3 eyes, Quaternion view)
        {
            m_Found.Clear();
            m_Rects.Clear();
            foreach (var canvas in GazeCanvas.Active)
            {
                if (root != null && !canvas.transform.IsChildOf(root))
                    continue;
                foreach (var selectable in canvas.GetComponentsInChildren<Selectable>())
                {
                    if (selectable.IsInteractable())
                        Add(selectable);
                }
                foreach (var area in canvas.GetComponentsInChildren<IFocusArea>())
                    Add((Component)area);
            }

            void Add(Component target)
            {
                if (target == except || target.transform is not RectTransform || !TryRect(target, eyes, view, out var rect))
                    return;
                if (!m_Gaze.TryHit(RayTo(target), out var hit) || Pressable(hit) != target)
                    return;
                m_Found.Add(target);
                m_Rects.Add(rect);
            }
        }

        // Where it is as the eyes see it, around the direction viewed: how far across and up for each
        // meter ahead.
        static bool TryRect(Component target, Vector3 eyes, Quaternion view, out Rect rect)
        {
            rect = default;
            ((RectTransform)target.transform).GetWorldCorners(s_Corners);
            var back = Quaternion.Inverse(view);
            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            foreach (var corner in s_Corners)
            {
                var at = back * (corner - eyes);
                if (at.z < 0.05f)
                    return false;
                var seen = new Vector2(at.x / at.z, at.y / at.z);
                min = Vector2.Min(min, seen);
                max = Vector2.Max(max, seen);
            }
            rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }

        // The best to step to from here going this way (one unit), or -1: the nearest, with being off to the
        // side counting for more than being far. Right and left stay in the row while it has any more. Up and
        // down take one far to the side if there's no other, such as a lone button under a row. Pure, for
        // testing.
        public static int Pick(Rect from, IReadOnlyList<Rect> to, Vector2 direction)
        {
            var sideways = Mathf.Abs(direction.x) > 0.5f;
            var best = -1;
            var bestScore = float.PositiveInfinity;
            var fallback = -1;
            var fallbackScore = float.PositiveInfinity;
            for (var i = 0; i < to.Count; i++)
            {
                var each = to[i];
                var ahead = direction.x > 0.5f ? each.xMin - from.xMax : direction.x < -0.5f ? from.xMin - each.xMax
                    : direction.y > 0f ? each.yMin - from.yMax : from.yMin - each.yMax;
                var slack = (sideways ? Mathf.Min(from.width, each.width) : Mathf.Min(from.height, each.height)) * 0.3f;
                if (ahead < -slack - 1e-5f || Vector2.Dot(each.center - from.center, direction) <= 1e-5f)
                    continue;
                ahead = Mathf.Max(0f, ahead);
                var aside = sideways
                    ? Mathf.Max(0f, each.yMin - from.yMax, from.yMin - each.yMax)
                    : Mathf.Max(0f, each.xMin - from.xMax, from.xMin - each.xMax);
                var off = Mathf.Abs(sideways ? each.center.y - from.center.y : each.center.x - from.center.x);
                var score = ahead + 3f * aside + 0.2f * off;
                if (sideways ? aside <= 0f : aside <= k_Cone * ahead + k_ConeStart)
                {
                    if (score < bestScore)
                        (best, bestScore) = (i, score);
                }
                else if ((!sideways || aside <= k_Cone * ahead + k_ConeStart) && score < fallbackScore)
                {
                    (fallback, fallbackScore) = (i, score);
                }
            }
            return best >= 0 ? best : fallback;
        }

        // The nearest to the middle of the view, or -1. Pure, for testing.
        public static int Nearest(IReadOnlyList<Rect> to)
        {
            var best = -1;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < to.Count; i++)
            {
                var inside = new Vector2(Mathf.Clamp(0f, to[i].xMin, to[i].xMax), Mathf.Clamp(0f, to[i].yMin, to[i].yMax));
                var distance = inside.magnitude + 0.01f * to[i].center.magnitude;
                if (distance < bestDistance)
                    (best, bestDistance) = (i, distance);
            }
            return best;
        }

        // Around the button, as a part of it, so it moves, fades and goes with it.
        void ShowRing(RectTransform button)
        {
            if (m_Ring == null)
            {
                m_Ring = new GameObject("Focus Ring", typeof(RectTransform)).AddComponent<Image>();
                m_Ring.sprite = RingSprite();
                m_Ring.type = Image.Type.Sliced;
                m_Ring.raycastTarget = false;
                m_Ring.color = M3Theme.Primary;
                m_Ring.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            var ring = m_Ring.rectTransform;
            ring.SetParent(button, false);
            ring.SetAsLastSibling();
            ring.gameObject.layer = button.gameObject.layer;
            ring.anchorMin = Vector2.zero;
            ring.anchorMax = Vector2.one;
            ring.offsetMin = Vector2.one * -k_RingGap;
            ring.offsetMax = Vector2.one * k_RingGap;
            // The button's own corners, if its shape fills it.
            var radius = k_DefaultRadius;
            foreach (var image in button.GetComponentsInChildren<Image>())
            {
                if (image != m_Ring && image.type == Image.Type.Sliced && Mathf.Abs(image.rectTransform.rect.width - button.rect.width) < 8f &&
                    Mathf.Abs(image.rectTransform.rect.height - button.rect.height) < 8f)
                {
                    radius = M3Shapes.k_Radius / image.pixelsPerUnitMultiplier;
                    break;
                }
            }
            m_Ring.pixelsPerUnitMultiplier = M3Shapes.PixelsPerUnitMultiplier(radius + k_RingGap);
            m_Ring.gameObject.SetActive(true);
        }

        // As M3Shapes makes its circle, but hollow.
        static Sprite RingSprite()
        {
            if (s_RingSprite != null)
                return s_RingSprite;
            const float radius = k_RingSize / 2f;
            var texture = new Texture2D(k_RingSize, k_RingSize, TextureFormat.RGBA32, true)
            {
                name = "Focus Ring",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[k_RingSize * k_RingSize];
            for (var y = 0; y < k_RingSize; y++)
            {
                for (var x = 0; x < k_RingSize; x++)
                {
                    var away = new Vector2(x + 0.5f - radius, y + 0.5f - radius).magnitude;
                    var coverage = Mathf.Clamp01(radius - away + 0.5f) * Mathf.Clamp01(away - (radius - k_RingPixels) + 0.5f);
                    pixels[y * k_RingSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            s_RingSprite = Sprite.Create(texture, new Rect(0, 0, k_RingSize, k_RingSize), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * (radius - 1f));
            s_RingSprite.hideFlags = HideFlags.DontSave;
            return s_RingSprite;
        }
    }
}
