using System;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // How far away the room is where the head points, as LiDAR measures it, for the gaze's dot. The dot used to stay as far away as the last window over a bare wall, where
    // nothing else says how far it is: the two eyes then saw either it or the wall double (2027-01-01). RoomFinder measures it.
    public static class RoomAhead
    {
        // The nearest the dot goes, and the longest a measurement is of use, in meters and seconds.
        const float k_Nearest = 0.35f;
        const float k_Keeps = 0.7f;
        // What a surface's depth wavers by, as a share of it.
        const float k_Wavers = 0.04f;

        static float s_Distance;
        static float s_At = float.NegativeInfinity;

        public static void See(float distance, float now)
        {
            s_Distance = Steady(now - s_At < k_Keeps ? s_Distance : 0f, Mathf.Max(k_Nearest, distance));
            s_At = now;
        }

        public static void Forget() => s_At = float.NegativeInfinity;

        // Only while the room is shown at its measured depth: shown flat it's all as far away.
        public static bool TryGet(float now, out float distance)
        {
            distance = s_Distance;
            return Stability.DepthOn && now - s_At < k_Keeps;
        }

        // was: 0 for nothing before. Pure, for testing.
        public static float Steady(float was, float now) => was > 0f && Mathf.Abs(now - was) < was * k_Wavers ? was : now;

        // The middle one of the first count, which is sorted for it: one at an edge sees both what's near and what's behind. Pure, for testing.
        public static float Middle(float[] depths, int count)
        {
            if (count <= 0)
                return 0f;
            Array.Sort(depths, 0, count);
            return depths[count / 2];
        }
    }
}
