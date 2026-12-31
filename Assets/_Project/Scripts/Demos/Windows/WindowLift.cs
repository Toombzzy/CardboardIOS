using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The two small arrows above a window, which move it straight up or down and nothing else: carried by hand it also comes nearer or goes away. Look at one
    // and pinch for a small step, or keep the pinch closed to keep it moving. PanelGrab sees the pinch. A locked window and a full one don't show them.
    // WorldUi.Panel adds them.
    public class WindowLift : MonoBehaviour
    {
        // In dp, as the circles' beside them (WindowBadge).
        const float k_Size = 28f;
        const float k_Target = 46f;
        const float k_Above = 26f;
        const float k_NextRow = 48f;
        const float k_Apart = 23f;
        const float k_FadeSeconds = 0.12f;
        // A pinch moves it this far, in meters; kept closed this long it goes on, this fast, in m/s, gliding.
        public const float k_Step = 0.04f;
        const float k_HoldSeconds = 0.3f;
        const float k_Speed = 0.35f;
        const float k_GlideSeconds = 0.06f;

        RectTransform m_Window;
        RectTransform m_Rect;
        PanelGrab m_Grab;
        WindowBadge m_Badge;
        readonly Image[] m_Targets = new Image[2];
        readonly Image[] m_Circles = new Image[2];
        readonly TMP_Text[] m_Icons = new TMP_Text[2];
        readonly float[] m_Bright = { -1f, -1f };
        int m_Way;
        float m_HeldFor;
        float m_Left;

        public bool IsHeld => m_Way != 0;

        // badge: the window's circle that closes, which knows how far the others reach.
        public static WindowLift Add(RectTransform window, PanelGrab grab, WindowBadge badge)
        {
            var root = M3.Group("Up and Down", window, Vector2.zero, new Vector2(2f * k_Target, k_Target));
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            var lift = root.gameObject.AddComponent<WindowLift>();
            lift.m_Window = window;
            lift.m_Rect = root;
            lift.m_Grab = grab;
            lift.m_Badge = badge;
            for (var i = 0; i < 2; i++)
            {
                lift.m_Targets[i] = M3.Surface(i == 0 ? "Move Up" : "Move Down", root, new Vector2(i == 0 ? -k_Apart : k_Apart, 0f), Vector2.one * k_Target, Color.clear,
                    M3Theme.k_ShapeFull, raycastTarget: true);
                var target = lift.m_Targets[i].rectTransform;
                lift.m_Circles[i] = M3.Surface("Circle", target, Vector2.zero, Vector2.one * k_Size, Color.clear, M3Theme.k_ShapeFull);
                lift.m_Icons[i] = M3.Icon("Icon", target, i == 0 ? "keyboard_arrow_up" : "keyboard_arrow_down", 22f, Vector2.zero, Color.clear);
                lift.Paint(i, 0f);
            }
            lift.Refresh();
            return lift;
        }

        // 1 for the arrow up, -1 for the one down, 0 for anything else.
        public static int WayOf(GameObject target)
        {
            if (target == null || target.transform.parent == null || !target.transform.parent.TryGetComponent<WindowLift>(out var lift))
                return 0;
            return target == lift.m_Targets[0].gameObject ? 1 : target == lift.m_Targets[1].gameObject ? -1 : 0;
        }

        public void Begin(int way)
        {
            m_Way = way;
            m_HeldFor = 0f;
            m_Left = way * k_Step;
        }

        // Each frame it's held: how far up to move the window, in meters.
        public float Pull(float deltaTime)
        {
            m_HeldFor += deltaTime;
            if (m_HeldFor > k_HoldSeconds)
                m_Left += m_Way * k_Speed * deltaTime;
            var by = m_Left * (1f - Mathf.Exp(-deltaTime / k_GlideSeconds));
            m_Left -= by;
            return by;
        }

        // Returns what a short pinch still had to go.
        public float LetGo()
        {
            var left = m_HeldFor > k_HoldSeconds ? 0f : m_Left;
            m_Way = 0;
            m_Left = 0f;
            return left;
        }

        void OnDisable() => LetGo();

        RectTransform m_Beside;

        // Puts them at the two ends of the upright menu at the window's side instead, up at its top and down at its bottom, while that shows: for a window
        // that's too narrow for them above it.
        public void PlaceAtEnds(RectTransform sideBar)
        {
            m_Beside = sideBar;
            Refresh();
        }

        // Beside the circles, or over them where the window is too narrow for both. Public, for pictures taken outside play mode.
        public void Refresh()
        {
            var fits = m_Badge == null || m_Window.rect.width / 2f - k_Target > m_Badge.Reach;
            var at = new Vector2(0f, fits ? k_Above : k_Above + k_NextRow);
            if (m_Rect.anchoredPosition != at)
                m_Rect.anchoredPosition = at;
            var ends = m_Beside != null && m_Beside.gameObject.activeSelf;
            for (var i = 0; i < 2; i++)
            {
                var place = new Vector3(i == 0 ? -k_Apart : k_Apart, 0f);
                if (ends)
                {
                    var bar = m_Beside.rect;
                    place = m_Rect.InverseTransformPoint(m_Beside.TransformPoint(new Vector3(bar.center.x, i == 0 ? bar.yMax + k_Above : bar.yMin - k_Above)));
                }
                var target = m_Targets[i].rectTransform;
                if ((target.localPosition - place).sqrMagnitude > 1e-4f)
                    target.localPosition = place;
            }
        }

        void LateUpdate()
        {
            var core = CoreServices.Instance;
            if (core == null)
                return;
            Refresh();
            var shown = !m_Grab.IsLocked && !m_Grab.PlacedByOwner && (core.Demos == null || !core.Demos.IsFull(gameObject.scene));
            for (var i = 0; i < 2; i++)
            {
                if (m_Targets[i].gameObject.activeSelf != shown)
                    m_Targets[i].gameObject.SetActive(shown);
                var isOn = IsHeld ? m_Way == (i == 0 ? 1 : -1) : core.Gaze.Target == m_Targets[i].gameObject;
                var bright = Mathf.MoveTowards(m_Bright[i], shown && isOn ? 1f : 0f, Time.unscaledDeltaTime / k_FadeSeconds);
                if (bright != m_Bright[i])
                    Paint(i, bright);
            }
        }

        void Paint(int which, float bright)
        {
            m_Bright[which] = bright;
            m_Circles[which].color = Color.Lerp(WindowBadge.k_Gray, WindowBadge.k_LookedAt, bright);
            m_Icons[which].color = Color.Lerp(WindowBadge.k_Cross, Color.black, bright);
        }
    }
}
