using UnityEngine;

namespace CardboardXR.Hands
{
    // Hides the step the shown hand would make each time a new result corrects where it was thought to
    // be. The step is kept as an offset that fades away over the next few frames, while the hand under
    // it goes on moving, so nothing waits: only the correction is spread out. It fades faster the faster
    // the hand moves, where a step shows less than a hand that trails. Pure, for testing.
    public class StepEasing
    {
        // Time constants, in seconds, for a still hand and one moving at k_FastSpeed or more.
        public const float k_StillSeconds = 0.035f;
        public const float k_FastSeconds = 0.012f;
        const float k_FastSpeed = 0.8f;
        // A larger step, in meters, isn't a correction: the hand was found somewhere else.
        public const float k_MaxStep = 0.08f;

        readonly Vector3[] m_Offsets = new Vector3[HandGeometry.JointCount];

        // The joints as they were being shown, and as the new result has them, at the same moment.
        public void Correct(Vector3[] shown, Vector3[] corrected)
        {
            var palm = Vector3.zero;
            foreach (var id in HandGeometry.Palm)
                palm += shown[id] - corrected[id];
            if ((palm / HandGeometry.Palm.Length).magnitude > k_MaxStep)
            {
                Reset();
                return;
            }
            for (var i = 0; i < m_Offsets.Length; i++)
                m_Offsets[i] = Vector3.ClampMagnitude(shown[i] - corrected[i], k_MaxStep);
        }

        // Once a frame.
        public void Fade(float seconds, float handSpeed)
        {
            var keep = Mathf.Exp(-seconds / Mathf.Lerp(k_StillSeconds, k_FastSeconds, handSpeed / k_FastSpeed));
            for (var i = 0; i < m_Offsets.Length; i++)
                m_Offsets[i] *= keep;
        }

        public Vector3 Apply(int joint, Vector3 place) => place + m_Offsets[joint];

        public void Reset() => System.Array.Clear(m_Offsets, 0, m_Offsets.Length);
    }
}
