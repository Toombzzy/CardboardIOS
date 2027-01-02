using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos
{
    // While the gaze is on an app's tile: its tagline at the bottom of the library, a ring around it, and its name in
    // the accent color. The settings use it too, for their hints alone.
    public class AppTileGaze : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        TMP_Text m_Target;
        string m_Tagline;
        System.Func<string> m_Prompt;
        TMP_Text m_Name;
        GameObject m_Ring;

        public void Initialize(TMP_Text target, string tagline, string prompt, TMP_Text name = null, GameObject ring = null) => Initialize(target, tagline, () => prompt, name, ring);

        // prompt: what to go back to, which may be another by then.
        public void Initialize(TMP_Text target, string tagline, System.Func<string> prompt, TMP_Text name = null, GameObject ring = null)
        {
            m_Target = target;
            m_Tagline = tagline;
            m_Prompt = prompt;
            m_Name = name;
            m_Ring = ring;
            Mark(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            m_Target.text = m_Tagline;
            Mark(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (m_Target.text == m_Tagline)
                m_Target.text = m_Prompt();
            Mark(false);
        }

        // Its page was turned, or the library closed.
        void OnDisable() => Mark(false);

        void Mark(bool looked)
        {
            if (m_Ring == null)
                return;
            m_Ring.SetActive(looked);
            m_Name.color = looked ? M3Theme.Primary : M3Theme.OnSurfaceVariant;
        }
    }
}
