using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Hands
{
    // Apple's hand pose model, looking at the same camera images as HandTracker's own
    // (Plugins/iOS/CardboardXRHandVision.mm). It works beside the app on its own thread and gives 2D
    // joints only, so it can't place a hand by itself: HandTracker uses it to find the hand, to keep it
    // and to move it on sooner, and HandSubsystemFeed as a second opinion on pinches. Only in iOS
    // players; elsewhere it sees nothing. Logs [Hands].
    public class HandVision
    {
        const int k_Hands = 2;

        readonly float[] m_Values = new float[k_Hands * HandGeometry.JointCount * 3];
        readonly List<XRSessionSubsystem> m_Sessions = new();
        int m_Orientation = 1;
        long m_Next;

        // How long the model took over the last image taken, in milliseconds.
        public float Milliseconds { get; private set; }

        // How many stops brighter to make the image for the model, from how many times ImageSampler had to brighten it, which is in
        // the picture's own numbers and not in light. 0 where it's light enough: it costs a little.
        public static float Stops(float brightened) => brightened < k_Dim ? 0f : Mathf.Min(k_MostStops, 2.2f * Mathf.Log(brightened, 2f));
        const float k_Dim = 2f;
        const float k_MostStops = 6f;

        // Has the model look at the newest camera image, lying this way up (HandSighting.Orientation), so many stops brighter.
        public void Look(int orientation, float stops = 0f)
        {
            if (!Supported)
                return;
            m_Orientation = orientation;
            SubsystemManager.GetSubsystems(m_Sessions);
            foreach (var session in m_Sessions)
            {
                if (!session.running)
                    continue;
                Look(session.nativePtr, orientation, stops);
                return;
            }
        }

        // The next answer, if there is one: its image's time and the hands in it, which may be none.
        public bool TryTake(out long timeNs, List<HandSighting> hands)
        {
            hands.Clear();
            var count = Take(ref m_Next, out timeNs, out var milliseconds, m_Values);
            if (count < 0)
                return false;
            Milliseconds = milliseconds;
            for (var hand = 0; hand < count; hand++)
            {
                var sighting = new HandSighting { TimeNs = timeNs };
                for (var i = 0; i < HandGeometry.JointCount; i++)
                {
                    var at = (hand * HandGeometry.JointCount + i) * 3;
                    var place = HandSighting.ToCameraImage(new Vector2(m_Values[at], m_Values[at + 1]), m_Orientation);
                    sighting.Joints[i] = new Vector3(place.x, place.y, m_Values[at + 2]);
                }
                hands.Add(sighting);
            }
            return true;
        }

#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
        public static int Failures => CardboardXR_HandVisionFailures();

        static void Look(IntPtr session, int orientation, float stops) => CardboardXR_HandVisionLook(session, orientation, stops);

        static int Take(ref long next, out long timeNs, out float milliseconds, float[] joints) =>
            CardboardXR_HandVisionTake(ref next, out timeNs, out milliseconds, joints);

        [DllImport("__Internal")] static extern int CardboardXR_HandVisionLook(IntPtr session, int orientation, float stops);
        [DllImport("__Internal")] static extern int CardboardXR_HandVisionTake(ref long next, out long timeNs, out float milliseconds, [Out] float[] joints);
        [DllImport("__Internal")] static extern int CardboardXR_HandVisionFailures();
#else
        public static bool Supported => false;
        public static int Failures => 0;

        static void Look(IntPtr session, int orientation, float stops) { }

        static int Take(ref long next, out long timeNs, out float milliseconds, float[] joints)
        {
            timeNs = 0;
            milliseconds = 0f;
            return -1;
        }
#endif
    }
}
