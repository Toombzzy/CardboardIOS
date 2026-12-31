using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The small button just off the top right corner of the menu that an open palm brings up, which records what the user sees (ViewRecorder). As the iPhone's own: a
    // white ring around a dot, and all of it red while it records.
    public class RecordButton : MonoBehaviour
    {
        // In dp: the ring, how thick it is, the dot, what the gaze can hit, and where the middle is from the menu's corner.
        const float k_Ring = 32f;
        const float k_Line = 2.5f;
        const float k_Dot = 19f;
        const float k_Target = 48f;
        static readonly Vector2 k_At = new(30f, -20f);
        const float k_FadeSeconds = 0.15f;
        static readonly Color k_Red = new(1f, 0.23f, 0.19f);

        Image m_Backing;
        Image m_Ring;
        Image m_Dot;
        GameObject m_Target;
        float m_Bright = -1f;
        float m_On;

        public static RecordButton Add(RectTransform menu)
        {
            var target = M3.Surface("Record", menu, Vector2.zero, Vector2.one * k_Target, Color.clear, M3Theme.k_ShapeFull, raycastTarget: true);
            var rect = target.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.anchoredPosition = k_At;
            var record = target.gameObject.AddComponent<RecordButton>();
            record.m_Target = target.gameObject;
            record.m_Ring = M3.Surface("Ring", rect, Vector2.zero, Vector2.one * k_Ring, Color.white, M3Theme.k_ShapeFull);
            // Dark between the ring and the dot, so both show over a bright room.
            record.m_Backing = M3.Surface("Backing", rect, Vector2.zero, Vector2.one * (k_Ring - 2f * k_Line), new Color(0.11f, 0.11f, 0.12f), M3Theme.k_ShapeFull);
            record.m_Dot = M3.Surface("Dot", rect, Vector2.zero, Vector2.one * k_Dot, Color.white, M3Theme.k_ShapeFull);
            var button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(() =>
            {
                if (ViewRecorder.Instance != null)
                    ViewRecorder.Instance.Toggle();
            });
            record.Show(0f, 0f);
            return record;
        }

        void Update()
        {
            var core = CoreServices.Instance;
            if (core == null || core.Gaze == null)
                return;
            var step = Time.unscaledDeltaTime / k_FadeSeconds;
            var bright = Mathf.MoveTowards(m_Bright, core.Gaze.Target == m_Target ? 1f : 0f, step);
            var on = Mathf.MoveTowards(m_On, ViewRecorder.Instance != null && ViewRecorder.Instance.IsRecording ? 1f : 0f, step);
            if (bright != m_Bright || on != m_On)
                Show(bright, on);
        }

        // Public, for pictures taken outside play mode.
        public void Show(float bright, float on)
        {
            m_Bright = bright;
            m_On = on;
            var color = Color.Lerp(Color.white, k_Red, on);
            color.a = Mathf.Lerp(0.8f, 1f, Mathf.Max(bright, on));
            m_Ring.color = m_Dot.color = color;
            m_Ring.transform.localScale = Vector3.one * (1f + 0.1f * bright);
            m_Backing.transform.localScale = m_Ring.transform.localScale;
        }
    }
}
