using CardboardXR.Hands;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.__NAME__
{
    // __TITLE__: __DESCRIPTION__ Logs [__NAME__].
    //   Takes the pinches that no button does while it's in use (TryBeginPinch). Remove that, and the interface, if it only uses
    // buttons. Set ObjectPrefab to have pinches on real surfaces place something (see PortalDemo).
    public class __NAME__Demo : Demo, IPinchHandler
    {
        CoreServices m_Core;
        RectTransform m_Panel;
        TMP_Text m_Hint;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildPanel();
            Debug.Log("[__NAME__] Ready");
        }

        // DemoManager puts back Core's state and placed objects. Anything the demo
        // parented into Core (such as under core.Boundary.transform) or subscribed to there is the
        // demo's to undo here.
        public override void OnDemoExit(CoreServices core)
        {
            Debug.Log("[__NAME__] Leaving");
        }

        // A pinch began, with the gaze on gazeTarget (or nothing): true to take it. A Camera pinch
        // (3DoF) has no hand position, so turn it down if the demo needs one.
        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            return false;
        }

        // The pinch this took ended: the fingers opened, or the hand was lost. Losing the hand isn't
        // letting go, so end what the pinch was doing cleanly rather than undoing it.
        public void EndPinch()
        {
        }

        // The demo's window, with what to do. DemoManager puts it beside the other apps', and its circle closes the demo.
        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("__NAME__ Panel", transform, new Vector2(440f, 120f), M3Theme.k_PanelDistance);
            m_Hint = M3.Text("Hint", m_Panel, "__TAGLINE__", M3Theme.Type.BodyLarge, Vector2.zero, new Vector2(392f, 72f));
        }
    }
}
