using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos.Paint
{
    // 3Dpencil: draw in the air with your hand, like Tilt Brush, in lines that take light as things in the room do (Stroke.shader). Pinch anywhere to paint: the stroke follows
    // the point between your thumb and index fingertip for as long as the pinch lasts. A small ball
    // there shows the brush's color and size before you start. The tool panel, a window among the others,
    // picks the color, brush (Pencil, Ink, Paint, Metal, Glow) and size, and has Undo, Reset (press twice), the room
    // (VR or passthrough); look at it and pinch. Only its buttons and the bar under it are
    // pressed: anywhere else on it a pinch draws, since the window is what's behind most of what's drawn in front of the user, and lines weren't
    // begun at all there once. The bar moves it. Strokes are kept in the room's space (under the XR Origin),
    // so they stay put as tracking corrects itself, and are removed on leaving. Runs in 6DoF, starting
    // in passthrough (painting in your own room); Room switches to VR, on a dark floor grid. Logs [Paint].
    public class PaintDemo : Demo, IPinchHandler
    {
        static readonly Color[] k_Colors =
        {
            Color.white,
            new(1f, 0.25f, 0.25f),
            new(1f, 0.6f, 0.15f),
            new(1f, 0.92f, 0.2f),
            new(0.3f, 0.95f, 0.4f),
            new(0.2f, 0.9f, 1f),
            new(0.3f, 0.45f, 1f),
            new(0.95f, 0.35f, 0.95f),
        };
        static readonly (string label, float width)[] k_Sizes = { ("S", 0.004f), ("M", 0.01f), ("L", 0.022f) };
        // In the panel's order.
        static readonly (string name, BrushStyle style, float width)[] k_Brushes =
        {
            ("Pencil", BrushStyle.Pencil, 0.6f), ("Ink", BrushStyle.Ink, 1f), ("Paint", BrushStyle.Tube, 1f), ("Metal", BrushStyle.Metal, 1f),
            // A little wider, since its edges fade.
            ("Glow", BrushStyle.Glow, 1.6f),
        };
        static readonly int k_Look = Shader.PropertyToID("_Look");
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        const float k_PanelDistance = 1.1f;
        // Lower than the other windows: it's only for its tools.
        const float k_PanelHeight = 232f;
        const float k_BarHeight = 84f;
        const float k_ResetConfirmSeconds = 3f;
        // The brush tip moving farther than this in one frame is the tracker's estimate jumping (most
        // often in depth), not the hand: the stroke ends there and a new one starts where the tip is,
        // rather than a straight streak across the room. It allows at least k_MaxHandSpeed, so a
        // quick flick or a slow frame isn't cut. On the Pixel, streaks of 26-48 cm in a single step
        // showed up in the first session.
        const float k_JumpDistance = 0.06f;
        const float k_MaxHandSpeed = 3f;
        // A stroke shorter and quicker than these is a pinch that flickered on for a moment as the
        // fingers moved, not a mark: dropped. The first session had eight of 1-3 cm in about 0.1 s.
        const float k_BlipLength = 0.03f;
        const float k_BlipSeconds = 0.2f;

        [Tooltip("Opaque unlit, double-sided, for Ink and Tube.")]
        [SerializeField] Material m_SolidMaterial;
        [Tooltip("Additive unlit, for Glow.")]
        [SerializeField] Material m_GlowMaterial;

        CoreServices m_Core;
        Transform m_StrokesRoot;
        readonly List<PaintStroke> m_Strokes = new();
        PaintStroke m_Current;
        float m_StrokeStart;
        // Smooths the fingertips' point on top of the tracker's own smoothing: at a pinch the tips
        // hide each other, and their point jumps by several millimeters a result.
        readonly OneEuroFilter m_Smoothing = new(2f, 1.5f);
        bool m_WasTracking;

        // Blue to start (k_Colors[6]).
        int m_Color = 6;
        int m_Brush;
        int m_Size = 1;

        Transform m_Cursor;
        MaterialPropertyBlock m_CursorBlock;
        MeshRenderer m_CursorRenderer;

        RectTransform m_Panel;
        M3Button m_Reset;
        M3Button m_Room;
        readonly List<M3Button> m_Swatches = new();
        M3Button[] m_BrushButtons;
        M3Button[] m_SizeButtons;
        float m_ResetArmedUntil = float.NegativeInfinity;

        // In a scanned room, the scan holds them in place.
        readonly RoomHold m_Hold = new();

        void LateUpdate()
        {
            if (m_Core != null && m_StrokesRoot != null)
                m_Hold.Update(m_StrokesRoot, m_Core.Room, Time.deltaTime);
        }

        float Width => k_Sizes[m_Size].width * k_Brushes[m_Brush].width;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_StrokesRoot = new GameObject("Paint Strokes").transform;
            // In the room's space, which the XR Origin is.
            m_StrokesRoot.SetParent(core.Boundary.transform, false);
            m_Hold.Release();
            BuildCursor();
            BuildPanel();
            UpdatePanel();
            Debug.Log("[Paint] Ready: pinch in the air to paint");
        }

        public override void OnDemoExit(CoreServices core)
        {
            FinishStroke("");
            Debug.Log($"[Paint] Leaving with {m_Strokes.Count} strokes");
            if (m_StrokesRoot != null)
                Destroy(m_StrokesRoot.gameObject);
        }

        // The room holds the strokes every frame, in use or not.
        public override float BackgroundSeconds => 0f;
        public override bool RunsAsleep => true;

        public override void OnUseChanged(bool inUse)
        {
            if (!inUse)
                FinishStroke(", ended by another app");
        }

        public override void OnHidden(bool hidden)
        {
            if (m_StrokesRoot != null)
                m_StrokesRoot.gameObject.SetActive(!hidden);
        }

        // Whether a pinch with the gaze there draws: not on a bar, which moves its window, nor on another app's window. Buttons have had it before this
        // (PinchRouter). Public, for testing.
        public static bool IsAir(GameObject target, Transform own) => target == null || target.GetComponentInParent<Canvas>() == null ||
            own != null && target.transform.IsChildOf(own) && target.GetComponentInParent<WindowBar>() == null;

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            // Painting needs the hand's position, which only hand tracking has.
            if (source != PinchSource.Hand || !IsAir(gazeTarget, m_Panel))
            {
                Debug.Log($"[Paint] A {source} pinch on {(gazeTarget != null ? gazeTarget.name : "nothing")} doesn't draw");
                return false;
            }
            BeginStroke(TipPosition(), log: true);
            return true;
        }

        public void EndPinch() => FinishStroke("");

        // The app library stays open beside a window, and nothing could be drawn until it was closed.
        public bool WorksBesideMenus => true;

        // Ends the current stroke, dropping it if it's a blip.
        void FinishStroke(string why)
        {
            if (m_Current == null)
                return;
            var stroke = m_Current;
            m_Current = null;
            var seconds = Time.unscaledTime - m_StrokeStart;
            var length = stroke.Length;
            if (stroke.PointCount < 2 || (length < k_BlipLength && seconds < k_BlipSeconds))
            {
                m_Strokes.Remove(stroke);
                Destroy(stroke.gameObject);
                if (stroke.PointCount >= 2)
                    Debug.Log($"[Paint] Dropped a blip: {length * 100f:F1} cm in {seconds:F2} s");
                return;
            }
            Debug.Log($"[Paint] Stroke {m_Strokes.Count}: {k_Brushes[m_Brush].name}, {stroke.PointCount} points, " +
                      $"{length * 100f:F0} cm in {seconds:F1} s{why}");
        }

        // Lit ones, made as they're first used, or the plain ones of the scene without their shader. Public, for pictures of them taken outside play mode.
        public Material MaterialFor(BrushStyle style)
        {
            if (m_Materials.TryGetValue(style, out var made) && made != null)
                return made;
            var shader = Resources.Load<Shader>("Stroke");
            if (shader == null)
                return style == BrushStyle.Glow ? m_GlowMaterial : m_SolidMaterial;
            made = new Material(shader) { name = $"Stroke {style}" };
            made.SetFloat(k_Look, style switch { BrushStyle.Pencil => 0f, BrushStyle.Ink => 1f, BrushStyle.Tube => 2f, BrushStyle.Metal => 3f, _ => 4f });
            if (style == BrushStyle.Glow)
            {
                made.SetFloat("_To", 1f);
                made.SetFloat("_ZWrite", 0f);
                made.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return m_Materials[style] = made;
        }

        readonly Dictionary<BrushStyle, Material> m_Materials = new();

        void OnDestroy()
        {
            foreach (var made in m_Materials.Values)
                Destroy(made);
        }

        void BeginStroke(Vector3 start, bool log)
        {
            var strokeObject = new GameObject($"Stroke {m_Strokes.Count + 1}", typeof(MeshFilter), typeof(MeshRenderer));
            strokeObject.transform.SetParent(m_StrokesRoot, false);
            var stroke = strokeObject.AddComponent<PaintStroke>();
            stroke.Begin(k_Brushes[m_Brush].style, Width, k_Colors[m_Color], MaterialFor(k_Brushes[m_Brush].style));
            stroke.Add(start, TowardPainter(start));
            m_Strokes.Add(stroke);
            m_Current = stroke;
            if (log)
                m_StrokeStart = Time.unscaledTime;
        }

        void Update()
        {
            if (m_Core == null)
                return;
            var tracker = m_Core.HandTracker;
            var tracking = IsInUse && tracker != null && tracker.isActiveAndEnabled && tracker.IsTracking;
            if (tracking && !m_WasTracking)
                m_Smoothing.Reset();
            m_WasTracking = tracking;

            var tip = tracking ? TipPosition() : Vector3.zero;
            if (m_Current != null && tracking)
            {
                var jump = Vector3.Distance(tip, m_Current.LastPoint);
                if (jump > Mathf.Max(k_JumpDistance, k_MaxHandSpeed * Time.unscaledDeltaTime))
                {
                    FinishStroke($", ended where the tip jumped {jump * 100f:F0} cm");
                    BeginStroke(tip, log: true);
                }
                m_Current.Add(tip, TowardPainter(tip));
                // A very long stroke carries on as a new one from where it got to.
                if (m_Current.IsFull)
                    BeginStroke(m_Current.LastPoint, log: false);
            }

            m_Cursor.gameObject.SetActive(tracking);
            if (tracking)
            {
                m_Cursor.position = tip;
                m_Cursor.localScale = Vector3.one * Mathf.Max(Width, 0.008f);
            }

            if (m_Reset != null && Time.unscaledTime > m_ResetArmedUntil && m_Reset.Text != "Reset")
                m_Reset.Text = "Reset";
        }

        Vector3 TipPosition() => m_Smoothing.Filter(m_Core.HandTracker.PinchPoint, Time.unscaledTimeAsDouble);

        Vector3 TowardPainter(Vector3 point)
        {
            var toward = m_Core.Head.position - point;
            return toward.sqrMagnitude > 1e-6f ? toward.normalized : -m_Core.Head.forward;
        }

        void Undo()
        {
            if (m_Current != null || m_Strokes.Count == 0)
                return;
            var last = m_Strokes[^1];
            m_Strokes.RemoveAt(m_Strokes.Count - 1);
            Destroy(last.gameObject);
            Debug.Log($"[Paint] Undo: {m_Strokes.Count} strokes left");
        }

        // The first press asks, the second within k_ResetConfirmSeconds clears everything. (Not named
        // Reset: Unity calls that in the Editor when the component is added.)
        void ClearAll()
        {
            if (Time.unscaledTime > m_ResetArmedUntil)
            {
                m_ResetArmedUntil = Time.unscaledTime + k_ResetConfirmSeconds;
                m_Reset.Text = "Sure?";
                return;
            }
            m_ResetArmedUntil = float.NegativeInfinity;
            m_Reset.Text = "Reset";
            EndPinch();
            foreach (var stroke in m_Strokes)
                Destroy(stroke.gameObject);
            Debug.Log($"[Paint] Reset: cleared {m_Strokes.Count} strokes");
            m_Strokes.Clear();
        }

        void ToggleRoom()
        {
            m_Core.Passthrough.Toggle();
            UpdatePanel();
        }

        void BuildCursor()
        {
            var cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cursor.name = "Brush Tip";
            Destroy(cursor.GetComponent<Collider>());
            cursor.transform.SetParent(transform, false);
            m_CursorRenderer = cursor.GetComponent<MeshRenderer>();
            m_CursorRenderer.sharedMaterial = MaterialFor(BrushStyle.Tube);
            m_CursorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_CursorBlock = new MaterialPropertyBlock();
            m_Cursor = cursor.transform;
            cursor.SetActive(false);
        }

        // A Material panel, laid out in dp: the colors as swatches, the brush and size as segmented
        // buttons, and under it a bar with Undo, Reset (which asks "Sure?" itself) and the room toggle.
        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Paint Tools", transform, new Vector2(WorldUi.k_WindowWidth, k_PanelHeight), k_PanelDistance);
            m_Panel.GetComponent<PanelGrab>().OnlyByBar = true;

            for (var i = 0; i < k_Colors.Length; i++)
            {
                var index = i;
                var position = new Vector2(-280f + i * 80f, 74f);
                m_Swatches.Add(M3.Swatch($"Color {i}", m_Panel, k_Colors[i], position, 56f, () => SetColor(index)));
            }
            m_BrushButtons = M3.Segments("Brush", m_Panel, System.Array.ConvertAll(k_Brushes, brush => brush.name), new Vector2(0f, 2f), 120f, SetBrush);
            var sizes = new string[k_Sizes.Length];
            for (var i = 0; i < sizes.Length; i++)
                sizes[i] = k_Sizes[i].label;
            m_SizeButtons = M3.Segments("Size", m_Panel, sizes, new Vector2(0f, -66f), 204f, SetSize);

            var bar = WorldUi.Bar("Buttons", m_Panel, k_BarHeight);
            const float width = WorldUi.k_InnerWidth / 3f;
            M3.ToolbarItem("Undo", bar, "undo", "Undo", new Vector2(-width, 0f), width, Undo);
            m_Reset = M3.ToolbarItem("Reset", bar, "delete", "Reset", Vector2.zero, width, ClearAll);
            m_Room = M3.ToolbarItem("Room", bar, "visibility", "Room", new Vector2(width, 0f), width, ToggleRoom);
        }

        void SetColor(int index)
        {
            m_Color = index;
            UpdatePanel();
        }

        void SetBrush(int brush)
        {
            m_Brush = brush;
            UpdatePanel();
        }

        void SetSize(int index)
        {
            m_Size = index;
            UpdatePanel();
        }

        // Marks the chosen color, brush and size, and colors the brush tip to match.
        void UpdatePanel()
        {
            for (var i = 0; i < m_Swatches.Count; i++)
                m_Swatches[i].Selected = i == m_Color;
            for (var i = 0; i < m_BrushButtons.Length; i++)
                m_BrushButtons[i].Selected = i == m_Brush;
            for (var i = 0; i < m_SizeButtons.Length; i++)
                m_SizeButtons[i].Selected = i == m_Size;
            // Selected while the room shows (passthrough).
            m_Room.Selected = m_Core.Passthrough.IsOn;
            m_CursorBlock.SetColor(k_BaseColor, k_Colors[m_Color]);
            m_CursorRenderer.SetPropertyBlock(m_CursorBlock);
        }

    }
}
