using System.Collections.Generic;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardboardXR.Interaction
{
    // Cardboard's gaze input. A ray from the middle of the head picks what the user looks at, and a
    // screen tap, which is what a viewer's button does, clicks it. Targets get the standard UI pointer
    // events (enter, exit, down, up and click), so Buttons on world-space canvases with a GazeCanvas
    // work, and so do colliders with handlers such as GazeHighlight. A tap that lands on screen-space
    // UI goes to that UI instead. Holding the tap invokes OnHold instead of clicking; the calibration
    // scene recenters with it. Real surfaces, such as detected planes, don't hide world-space UI or
    // clickable objects behind them: in VR those are seen and the surfaces aren't, and in passthrough
    // they draw over the surfaces. Other virtual things behind a real surface, like a virtual room's
    // walls, stay hidden, so the surface can still be pointed at. Another ray can point instead
    // of the head (RayOverride), as a game controller's does (ButtonFocus).
    public class GazePointer : MonoBehaviour
    {
        [SerializeField] GazeReticle m_Reticle;
        [Tooltip("Invoked when the screen is held instead of tapped.")]
        [SerializeField] UnityEvent m_OnHold = new();
        [SerializeField] float m_MaxDistance = 20f;
        [SerializeField] LayerMask m_PhysicsMask = Physics.DefaultRaycastLayers;
        [Tooltip("Layers of real surfaces, which don't hide world-space UI or clickable objects behind them.")]
        [SerializeField] LayerMask m_RealSurfaceMask;

        static readonly List<RaycastResult> s_ScreenHits = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        PointerEventData m_EventData;
        PointerEventData m_ScreenEventData;
        GameObject m_Target;
        GameObject m_Pressed;
        bool m_Held;
        bool m_ClickCancelled;
        bool m_TapOnScreenUi;
        float m_PressTime;

        public UnityEvent OnHold => m_OnHold;

        public LayerMask RealSurfaceMask
        {
            get => m_RealSurfaceMask;
            set => m_RealSurfaceMask = value;
        }

        // What the gaze is on: a collider's GameObject or a Graphic's, or null.
        public GameObject Target => m_Target;

        // How long a button counts for a pinch after the gaze slips off it, in seconds.
        public const float k_PinchMemorySeconds = 0.25f;
        GameObject m_LeftButton;
        float m_LeftAt = float.NegativeInfinity;

        // What a pinch is meant for: the target, or a button the gaze left just now if it isn't on
        // another. Head jitter at a button's edge, and the nod that comes with a pinch, lost clicks.
        public GameObject PinchTarget =>
            !IsButton(m_Target) && m_LeftButton != null && m_LeftButton.activeInHierarchy && IsButton(m_LeftButton) &&
            Time.unscaledTime - m_LeftAt <= k_PinchMemorySeconds ? m_LeftButton : m_Target;

        static bool IsButton(GameObject target) =>
            target != null && target.GetComponentInParent<Selectable>() != null && IsInteractive(target);

        // Presses and releases PinchTarget, for a pinch.
        public void ClickPinchTarget()
        {
            var target = PinchTarget;
            if (target == m_Target)
            {
                TriggerDown();
                TriggerUp();
                return;
            }
            m_LeftButton = null;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            Debug.Log($"[Gaze] Clicked {handler.name}, which the gaze had just left");
            ExecuteEvents.Execute(handler, EventData, ExecuteEvents.pointerClickHandler);
        }

        // A click kept for when a pinch ends: what on, and where the gaze was on it.
        public readonly struct HeldClick
        {
            public readonly GameObject Handler;
            public readonly RaycastResult At;

            public HeldClick(GameObject handler, RaycastResult at) => (Handler, At) = (handler, at);
        }

        public HeldClick HoldClick()
        {
            var target = PinchTarget;
            return new HeldClick(target != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) : null, EventData.pointerCurrentRaycast);
        }

        // Clicks what was pinched, wherever the gaze is by now.
        public void Click(HeldClick held)
        {
            if (held.Handler == null || !held.Handler.activeInHierarchy || !IsInteractive(held.Handler))
                return;
            var now = EventData.pointerCurrentRaycast;
            EventData.pointerCurrentRaycast = held.At;
            ExecuteEvents.Execute(held.Handler, EventData, ExecuteEvents.pointerClickHandler);
            EventData.pointerCurrentRaycast = now;
            Debug.Log($"[Gaze] Clicked {held.Handler.name}, as the pinch ended");
        }

        // The distance to the target along the ray, or the maximum distance when there's none.
        public float TargetDistance { get; private set; }


        public GazeReticle Reticle => m_Reticle;

        // Whether something drawn over Unity's picture is where the head points, so nothing here is.
        public System.Func<bool> IsCovered { get; set; }

        // A ray to point with instead of the head's forward line.
        public Ray? RayOverride { get; set; }

        PointerEventData EventData =>
            m_EventData ??= new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        void OnDisable()
        {
            Release(click: false);
            SetTarget(null, default);
        }

        void Update()
        {
            UpdateGaze();
            UpdateTrigger();
        }

        // Finds what the head points at, sends enter and exit events when that changes, and moves the
        // reticle onto it.
        public void UpdateGaze()
        {
            var ray = RayOverride ?? new Ray(transform.position, transform.forward);
            RaycastResult result = default;
            var found = !(IsCovered != null && IsCovered()) && Raycast(ray, out result);
            SetTarget(found ? result.gameObject : null, result);
            TargetDistance = found ? result.distance : m_MaxDistance;
            if (m_Reticle == null)
                return;
            // The reticle sits on the head's forward line, so it hides while another ray points.
            var showReticle = !RayOverride.HasValue;
            if (m_Reticle.gameObject.activeSelf != showReticle)
                m_Reticle.gameObject.SetActive(showReticle);
            m_Reticle.SetTarget(DotDistance(ray, found ? result.distance : float.PositiveInfinity), IsInteractive(m_Target));
        }

        // How far past a window's edge, as a share of its size, the dot is still as far away as the window. Farther out it's as far as the room is there, or one of the two is seen double.
        const float k_BesideWindow = 0.15f;
        GameObject m_DotOn;
        RectTransform m_Window;

        // How far away to show the dot, or 0 to leave it as far away as it was. It used to go to the end of the ray whenever nothing was there, and to the wall
        // behind in the gap between two windows. Each eye sees the dot from its own side, so whenever its distance changes it moves sideways in both, by a
        // degree and a half in the worst case, even with one eye closed: at a window's edge it jumped off whatever was being aimed at.
        float DotDistance(Ray ray, float reach)
        {
            if (m_Target != m_DotOn)
            {
                m_DotOn = m_Target;
                var canvas = m_Target != null ? m_Target.GetComponentInParent<GazeCanvas>() : null;
                if (canvas != null)
                    m_Window = (RectTransform)canvas.transform;
                else if (m_Target != null && IsInteractive(m_Target))
                    m_Window = null;
            }
            if (m_Window != null && m_Window.gameObject.activeInHierarchy && TryBeside(ray, m_Window, out var distance) && distance < reach)
                return distance;
            // AR's planes are only some of the room's surfaces, and often a good way off: what LiDAR sees there is where the room is shown.
            if ((m_Target == null || (m_RealSurfaceMask.value & (1 << m_Target.layer)) != 0) && RoomAhead.TryGet(Time.unscaledTime, out var room))
                return room;
            return float.IsPositiveInfinity(reach) ? 0f : reach;
        }

        // Where a ray meets a window's plane, if that's on it or just beside it. Public, for testing.
        public static bool TryBeside(Ray ray, RectTransform window, out float distance)
        {
            if (!new Plane(window.forward, window.position).Raycast(ray, out distance))
                return false;
            var at = (Vector2)window.InverseTransformPoint(ray.GetPoint(distance)) - window.rect.center;
            var half = window.rect.size * (0.5f + k_BesideWindow);
            return Mathf.Abs(at.x) < half.x && Mathf.Abs(at.y) < half.y;
        }

        // Presses the target, as the viewer's button touching the screen does.
        public void TriggerDown()
        {
            if (m_Held)
                return;

            m_Held = true;
            m_ClickCancelled = false;
            m_PressTime = Time.unscaledTime;
            var eventData = EventData;
            eventData.eligibleForClick = true;
            eventData.pointerPressRaycast = eventData.pointerCurrentRaycast;
            eventData.rawPointerPress = m_Target;
            // Like the UI input modules: the press goes to the nearest down handler up the hierarchy,
            // or else to the click handler.
            m_Pressed = null;
            if (m_Target != null)
            {
                m_Pressed = ExecuteEvents.ExecuteHierarchy(m_Target, eventData, ExecuteEvents.pointerDownHandler);
                if (m_Pressed == null)
                    m_Pressed = ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Target);
            }
            eventData.pointerPress = m_Pressed;
            Debug.Log($"[Gaze] Pressed {(m_Target != null ? m_Target.name : "nothing")} {TargetDistance:F2} m away");
        }

        // Releases the press, and clicks if the gaze is still on what was pressed.
        public void TriggerUp() => Release(click: true);

        void Release(bool click)
        {
            if (!m_Held)
                return;

            m_Held = false;
            var eventData = EventData;
            if (m_Pressed != null)
                ExecuteEvents.Execute(m_Pressed, eventData, ExecuteEvents.pointerUpHandler);

            var clickHandler = m_Target != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Target) : null;
            if (click && !m_ClickCancelled && eventData.eligibleForClick && m_Pressed != null && m_Pressed == clickHandler)
            {
                ExecuteEvents.Execute(clickHandler, eventData, ExecuteEvents.pointerClickHandler);
                Debug.Log($"[Gaze] Clicked {clickHandler.name}");
            }

            eventData.eligibleForClick = false;
            eventData.pointerPress = null;
            eventData.rawPointerPress = null;
            m_Pressed = null;
            // Pressing a Button selects it, which would keep it tinted after the gaze moves on.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        void UpdateTrigger()
        {
            var pointer = Pointer.current;
            if (pointer == null)
                return;

            if (pointer.press.wasPressedThisFrame)
            {
                m_TapOnScreenUi = IsOverScreenUi(pointer.position.ReadValue());
                if (!m_TapOnScreenUi)
                {
                    ReturnToHead();
                    TriggerDown();
                }
            }

            if (m_Held && !m_ClickCancelled && Time.unscaledTime - m_PressTime >= VisionSettings.HoldTime.Value)
            {
                // A hold replaces the click.
                m_ClickCancelled = true;
                m_OnHold.Invoke();
                Debug.Log("[Gaze] Held");
            }

            if (pointer.press.wasReleasedThisFrame && !m_TapOnScreenUi)
                TriggerUp();
        }

        // What a ray would point at.
        public bool TryHit(Ray ray, out GameObject hit)
        {
            var found = Raycast(ray, out var result);
            hit = result.gameObject;
            return found;
        }

        // Points with the head again, once a pinch or tap is used while a game controller has the pointer.
        public void ReturnToHead()
        {
            if (RayOverride == null)
                return;
            RayOverride = null;
            UpdateGaze();
        }

        // The nearest collider or GazeCanvas graphic along the ray, except that a real surface doesn't
        // hide a graphic or clickable object behind it.
        bool Raycast(Ray ray, out RaycastResult result)
        {
            result = default;
            // How far away a graphic can be and still be hit.
            var canvasReach = m_MaxDistance;
            if (PhysicsRaycast(ray, out var hit))
            {
                if (!IsRealSurface(hit.collider))
                    canvasReach = hit.distance;
                result = new RaycastResult
                {
                    gameObject = hit.collider.gameObject,
                    distance = hit.distance,
                    worldPosition = hit.point,
                    worldNormal = hit.normal,
                };
            }

            var canvases = GazeCanvas.Active;
            for (var i = 0; i < canvases.Count; i++)
            {
                if (!canvases[i].Raycast(ray, canvasReach, out var graphic, out var distance))
                    continue;
                canvasReach = distance;
                result = new RaycastResult
                {
                    gameObject = graphic.gameObject,
                    distance = distance,
                    worldPosition = ray.GetPoint(distance),
                    worldNormal = -graphic.transform.forward,
                };
            }

            return result.gameObject != null;
        }

        // The nearest collider along the ray, or, if that's a real surface, the nearest clickable
        // virtual object behind it if there is one.
        bool PhysicsRaycast(Ray ray, out RaycastHit hit)
        {
            hit = default;
            var count = Physics.RaycastNonAlloc(ray, s_Hits, m_MaxDistance, m_PhysicsMask, QueryTriggerInteraction.Ignore);
            var nearest = -1;
            var nearestClickable = -1;
            for (var i = 0; i < count; i++)
            {
                if (nearest < 0 || Nearer(s_Hits[i], s_Hits[nearest]))
                    nearest = i;
                if (!IsRealSurface(s_Hits[i].collider) && IsInteractive(s_Hits[i].collider.gameObject) &&
                    (nearestClickable < 0 || s_Hits[i].distance < s_Hits[nearestClickable].distance))
                    nearestClickable = i;
            }
            if (nearest < 0)
                return false;

            hit = s_Hits[IsRealSurface(s_Hits[nearest].collider) && nearestClickable >= 0 ? nearestClickable : nearest];
            return true;
        }

        bool IsRealSurface(Collider collider) => (m_RealSurfaceMask.value & (1 << collider.gameObject.layer)) != 0;

        // Hits this close along the ray, in meters, count as level, and a real surface wins among
        // them. The virtual room's floor is lined up with the detected one, so the two are coplanar,
        // and which was nearer changed from frame to frame on rounding alone: every change sent exit
        // and enter events, and the floor's highlight flickered. Centimeters, not millimeters, since
        // at a shallow angle a few millimeters
        // between the floors becomes centimeters along the ray.
        const float k_LevelDistance = 0.05f;

        bool Nearer(RaycastHit a, RaycastHit b)
        {
            if (Mathf.Abs(a.distance - b.distance) <= k_LevelDistance && IsRealSurface(a.collider) != IsRealSurface(b.collider))
                return IsRealSurface(a.collider);
            return a.distance < b.distance;
        }

        // Like BaseInputModule.HandlePointerExitAndEnter: objects the gaze left get exit events and
        // the new ones get enter events, up to the ancestor they share.
        void SetTarget(GameObject target, RaycastResult result)
        {
            var eventData = EventData;
            eventData.pointerCurrentRaycast = result;
            if (target == m_Target)
                return;

            if (IsButton(m_Target))
            {
                m_LeftButton = m_Target;
                m_LeftAt = Time.unscaledTime;
            }
            var shared = SharedAncestor(m_Target, target);
            for (var t = m_Target != null ? m_Target.transform : null; t != null && t != shared; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, eventData, ExecuteEvents.pointerExitHandler);

            m_Target = target;
            eventData.pointerEnter = target;
            for (var t = target != null ? target.transform : null; t != null && t != shared; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, eventData, ExecuteEvents.pointerEnterHandler);
        }

        static Transform SharedAncestor(GameObject a, GameObject b)
        {
            if (a == null || b == null)
                return null;
            for (var t = a.transform; t != null; t = t.parent)
            {
                if (b.transform.IsChildOf(t))
                    return t;
            }
            return null;
        }

        // Whether clicking the target would do something, which grows the reticle into a ring.
        static bool IsInteractive(GameObject target)
        {
            if (target == null)
                return false;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            if (handler == null)
                return false;
            return !handler.TryGetComponent<Selectable>(out var selectable) || selectable.IsInteractable();
        }

        // Screen-space UI, such as the viewer setup button, takes taps before the gaze does.
        bool IsOverScreenUi(Vector2 position)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return false;
            m_ScreenEventData ??= new PointerEventData(eventSystem);
            m_ScreenEventData.position = position;
            // World-space canvases have no GraphicRaycaster, so only screen-space UI can be hit.
            eventSystem.RaycastAll(m_ScreenEventData, s_ScreenHits);
            return s_ScreenHits.Count > 0;
        }
    }
}
