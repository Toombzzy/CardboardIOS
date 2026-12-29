using CardboardXR.Hands;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // Recenters when the hand is held rolled into an O (RingHand), as holding a tap or - on a controller does, which puts the windows in front of
    // the user again. A thin ring fills up around the hole meanwhile, so it's plain what's about to happen. CoreServices makes it. Logs [Hands].
    [DefaultExecutionOrder(71)]
    public class RecenterGesture : MonoBehaviour
    {
        // In canvas units.
        const float k_Size = 100f;
        // The ring goes outside of the fingers.
        const float k_Outside = 0.02f;
        // Nothing shows for this much of the time, as a hand that's only passing through an O shouldn't light up.
        const float k_Quiet = 0.2f;

        CoreServices m_Core;
        int m_Seen;
        RectTransform m_Ring;
        Image m_Fill;

        public void Initialize(CoreServices core) => m_Core = core;

        void LateUpdate()
        {
            var hand = m_Core.HandRig.Ring;
            if (hand.Count != m_Seen)
            {
                m_Seen = hand.Count;
                Debug.Log("[Hands] Recentering, by a hand held as an O");
                // Everything: the view with all windows and the menu, and what an app shows by itself, such as YouTube's big screen.
                m_Core.Demos.TryControllerAction(ControllerAction.Recenter);
                m_Core.Gaze.OnHold.Invoke();
            }
            var shown = m_Core.HandRig.isActiveAndEnabled && hand.IsShown && hand.Progress > k_Quiet;
            if (m_Ring == null)
            {
                if (!shown)
                    return;
                Build();
            }
            if (m_Ring.gameObject.activeSelf != shown)
                m_Ring.gameObject.SetActive(shown);
            if (!shown)
                return;
            m_Ring.SetPositionAndRotation(hand.Center, Quaternion.LookRotation(hand.Center - m_Core.Head.position, m_Core.Head.up));
            m_Ring.localScale = Vector3.one * (2f * (hand.Radius + k_Outside) / k_Size);
            m_Fill.fillAmount = Mathf.InverseLerp(k_Quiet, 1f, hand.Progress);
        }

        void Build()
        {
            var ring = new GameObject("Recenter Ring", typeof(RectTransform), typeof(Canvas));
            ring.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            m_Ring = (RectTransform)ring.transform;
            m_Ring.SetParent(transform, false);
            m_Ring.sizeDelta = new Vector2(k_Size, k_Size);
            m_Fill = M3.Surface("Fill", m_Ring, Vector2.zero, Vector2.one * k_Size, M3Theme.Primary, k_Size / 2f);
            m_Fill.sprite = M3Shapes.Ring;
            m_Fill.type = Image.Type.Filled;
            m_Fill.fillMethod = Image.FillMethod.Radial360;
            m_Fill.fillOrigin = (int)Image.Origin360.Top;
            m_Fill.fillClockwise = true;
        }
    }
}
