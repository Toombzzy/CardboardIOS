using System;
using System.Threading.Tasks;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.Bramble
{
    // Bramble, a pink creature that lives in the user's room as a cat would (BrambleLife). Its window only says what it's up to, and has a button to call it: the animal is out in the
    // room, goes on by itself, and is there to be turned to. Logs [Bramble].
    public class BrambleDemo : Demo
    {
        [SerializeField] Shader m_Fur;
        [SerializeField] Shader m_Solid;
        [SerializeField] Shader m_Catcher;

        static readonly Vector2 k_Size = new(420f, 190f);

        CoreServices m_Core;
        BrambleLife m_Life;
        Task<BrambleShape> m_Shape;
        bool m_IsHidden;
        RectTransform m_Panel;
        TMP_Text m_Status;
        M3Button m_Call, m_Bring;

        public override float BackgroundSeconds => 0.5f;
        public override bool RunsAsleep => true;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            // Made from scratch, beside everything else.
            m_Shape = Task.Run(BrambleShape.Make);
            BuildPanel();
        }

        public override void OnDemoExit(CoreServices core)
        {
            if (m_Life != null)
                Destroy(m_Life.gameObject);
            m_Life = null;
            m_Core = null;
        }

        public override void OnHidden(bool hidden)
        {
            m_IsHidden = hidden;
            if (m_Life != null)
                m_Life.gameObject.SetActive(!hidden);
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Bramble Window", transform, k_Size, M3Theme.k_PanelDistance);
            M3.Text("Title", m_Panel, "Bramble", M3Theme.Type.TitleLarge, new Vector2(0f, 62f), new Vector2(372f, 30f));
            m_Status = M3.Text("Status", m_Panel, "", M3Theme.Type.BodyLarge, new Vector2(0f, 14f), new Vector2(372f, 52f), M3Theme.OnSurfaceVariant);
            m_Call = M3.Button("Call", m_Panel, "Call", M3Button.Variant.Filled, new Vector2(-96f, -52f), () => m_Life.Call(), "pets", 180f);
            m_Bring = M3.Button("Bring", m_Panel, "Put here", M3Button.Variant.Tonal, new Vector2(96f, -52f), () => m_Life.Bring(), "my_location", 180f);
            m_Call.Interactable = m_Bring.Interactable = false;
        }

        void Update()
        {
            if (m_Core == null)
                return;
            if (m_Life == null && m_Shape is { IsCompleted: true })
                Begin();
            var here = m_Life != null && m_Life.IsHere;
            m_Call.Interactable = here;
            m_Bring.Interactable = here;
            var words = m_Shape is { IsFaulted: true } ? "Bramble couldn't come. Close this and open it again."
                : Words(m_Life != null, here, here && m_Life.IsWithUser, here ? m_Life.Goal : Goal.Sit, here && m_Life.IsHigh);
            if (m_Status.text != words)
                m_Status.text = words;
        }

        // Public, for testing.
        public static string Words(bool ready, bool here, bool isWithUser, Goal goal, bool isHigh) =>
            !ready ? "Bramble is on the way…" : !here ? "Look at your floor for a moment, so Bramble has somewhere to stand." : isWithUser ? "Bramble has come to see you." : BrambleMind.Words(goal, isHigh);

        void Begin()
        {
            if (m_Shape.IsFaulted)
            {
                if (m_Life == null && m_Status.text.StartsWith("Bramble is on"))
                    Debug.LogException(m_Shape.Exception);
                return;
            }
            m_Life = new GameObject("Bramble").AddComponent<BrambleLife>();
            m_Life.Initialize(m_Shape.Result, m_Fur, m_Solid, m_Catcher, m_Core.Head, m_Core.RoomMesh, Hand, Environment.TickCount);
            m_Life.gameObject.SetActive(!m_IsHidden);
            m_Shape = null;
        }

        // The middle of the palm.
        Vector3? Hand()
        {
            var tracker = m_Core != null ? m_Core.HandTracker : null;
            if (tracker == null || !tracker.isActiveAndEnabled || !tracker.IsTracking)
                return null;
            var joints = tracker.Joints;
            return (joints[0] + joints[5] + joints[17]) / 3f;
        }
    }
}
