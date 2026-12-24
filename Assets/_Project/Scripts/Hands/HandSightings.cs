using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // The last few sightings of the followed hand by Apple's model, oldest first. Pure, for testing.
    public class HandSightings
    {
        // Two camera images' times count as the same within this.
        const long k_MatchNs = 1_000_000;
        const int k_Kept = 24;
        // The followed hand can be this many of its region's sizes from where it was last seen.
        const float k_SameHandSizes = 0.75f;

        readonly List<HandSighting> m_Sightings = new();

        public int Count => m_Sightings.Count;
        public HandSighting Latest => m_Sightings.Count > 0 ? m_Sightings[^1] : null;
        public HandSighting this[int index] => m_Sightings[index];

        public void Add(HandSighting sighting)
        {
            m_Sightings.Add(sighting);
            if (m_Sightings.Count > k_Kept)
                m_Sightings.RemoveAt(0);
        }

        public void Clear() => m_Sightings.Clear();

        // The latest, if its image is at most this much older or newer than a time.
        public HandSighting Near(long timeNs, long withinNs)
        {
            var latest = Latest;
            return latest != null && Math.Abs(timeNs - latest.TimeNs) <= withinNs ? latest : null;
        }

        // The palm in the image taken at a time, in pixels: from that very image, or between the ones on
        // either side of it. False if the model didn't see the hand around then.
        public bool TryPalmAt(long timeNs, int width, int height, long maxGapNs, out Vector2 palm)
        {
            palm = default;
            for (var i = m_Sightings.Count - 1; i >= 0; i--)
            {
                var sighting = m_Sightings[i];
                if (Math.Abs(sighting.TimeNs - timeNs) <= k_MatchNs)
                {
                    palm = sighting.Palm(width, height);
                    return true;
                }
                if (sighting.TimeNs > timeNs)
                    continue;
                if (i == m_Sightings.Count - 1)
                    return false;
                var after = m_Sightings[i + 1];
                var gap = after.TimeNs - sighting.TimeNs;
                if (gap > maxGapNs)
                    return false;
                palm = Vector2.Lerp(sighting.Palm(width, height), after.Palm(width, height),
                    (float)((double)(timeNs - sighting.TimeNs) / gap));
                return true;
            }
            return false;
        }

        // Which of the hands in an image is the one being followed: the one nearest where it was, if near
        // enough. With none followed (where is null), the largest, which is the nearest to the camera.
        public static HandSighting Pick(IReadOnlyList<HandSighting> hands, int width, int height, HandRegion? where)
        {
            HandSighting best = null;
            var bestScore = float.PositiveInfinity;
            foreach (var hand in hands)
            {
                if (!hand.HasPalm)
                    continue;
                float score;
                if (where is { } region)
                {
                    score = Vector2.Distance(hand.Palm(width, height), region.center);
                    if (score > region.size * k_SameHandSizes)
                        continue;
                }
                else
                {
                    var points = new Vector2[HandGeometry.JointCount];
                    hand.ToPixels(width, height, points);
                    score = -HandGeometry.PalmSpan(points);
                }
                if (score >= bestScore)
                    continue;
                bestScore = score;
                best = hand;
            }
            return best;
        }
    }
}
