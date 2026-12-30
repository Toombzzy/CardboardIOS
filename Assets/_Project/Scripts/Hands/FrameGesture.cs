using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    public enum HandFrame
    {
        None,
        // Two cupped hands facing each other, each a C with its thumb below: a photo.
        Photo,
        // Two hands with thumb and index finger in an L, at opposite corners of a rectangle: a screenshot.
        Screenshot,
    }

    // Tells the frame that two hands make from their joints in the camera image. Each hand has to have the shape by itself, and the two
    // have to face each other the right way too, so one hand, or two that happen to be in view, are nothing. Lengths are in palm
    // sizes (HandGeometry.PalmSpan), so it doesn't matter how near the hands are. Pure, for testing.
    public static class FrameGesture
    {
        // The joints both shapes rest on. Without any one of them it's no shape.
        static readonly int[] k_Needed = { 0, 2, 3, 4, 5, 6, 8, 9, 13, 17 };
        static readonly (int knuckle, int tip)[] k_Others = { (9, 12), (13, 16), (17, 20) };
        // A fingertip nearer to its knuckle than this is curled in; one farther than k_Straight is out.
        const float k_Curled = 0.8f;
        const float k_Straight = 1.05f;

        struct Hand
        {
            public float Palm;
            // Where the thumb and index finger part, which way each points, and where their tips are.
            public Vector2 Corner, Index, Thumb, IndexTip, ThumbTip;
            public bool IsC, IsL;
            public Vector2 Opening => (Index + Thumb).normalized;
            public Vector2 Tips => (IndexTip + ThumbTip) / 2f;
        }

        [ThreadStatic] static Vector2[] s_Points;

        // Each hand's 21 joints: x to the right and y up as the user sees them, in the same unit, and how sure each is.
        public static HandFrame Read(IReadOnlyList<Vector3> first, IReadOnlyList<Vector3> second)
        {
            if (!TryRead(first, out var a) || !TryRead(second, out var b) || !(a.IsC && b.IsC || a.IsL && b.IsL))
                return HandFrame.None;
            var palm = (a.Palm + b.Palm) / 2f;
            var across = b.Corner - a.Corner;
            var far = across.magnitude / palm;
            // Two hands are about as large. The model sometimes sees one hand twice, in the same place.
            if (a.Palm > b.Palm * 1.8f || b.Palm > a.Palm * 1.8f || far < 1.5f || far > 12f)
                return HandFrame.None;
            across.Normalize();
            if (a.IsC && b.IsC && Faces(a, b, across, palm))
                return HandFrame.Photo;
            return a.IsL && b.IsL && Corners(a, b, across) ? HandFrame.Screenshot : HandFrame.None;
        }

        // Side by side, each open toward the other, with the thumbs below and the fingertips not past each other.
        static bool Faces(in Hand a, in Hand b, Vector2 across, float palm) =>
            Mathf.Abs(across.y) < 0.5f &&
            Vector2.Dot(a.Opening, across) > 0.7f && Vector2.Dot(b.Opening, -across) > 0.7f &&
            a.IndexTip.y - a.ThumbTip.y > 0.3f * a.Palm && b.IndexTip.y - b.ThumbTip.y > 0.3f * b.Palm &&
            Vector2.Dot(b.Tips - a.Tips, across) > -0.3f * palm;

        // Both sides of each corner go toward the other corner, and run along the other's: one hand is the other turned half around.
        static bool Corners(in Hand a, in Hand b, Vector2 across)
        {
            const float toward = 0.12f, opposite = -0.7f;
            return Vector2.Dot(a.Index, across) > toward && Vector2.Dot(a.Thumb, across) > toward &&
                   Vector2.Dot(b.Index, across) < -toward && Vector2.Dot(b.Thumb, across) < -toward &&
                   (Vector2.Dot(a.Index, b.Index) < opposite && Vector2.Dot(a.Thumb, b.Thumb) < opposite ||
                    Vector2.Dot(a.Index, b.Thumb) < opposite && Vector2.Dot(a.Thumb, b.Index) < opposite);
        }

        static bool TryRead(IReadOnlyList<Vector3> joints, out Hand hand)
        {
            hand = default;
            foreach (var id in k_Needed)
            {
                if (!(joints[id].z >= HandSighting.k_MinConfidence))
                    return false;
            }
            var p = s_Points ??= new Vector2[HandGeometry.JointCount];
            for (var i = 0; i < p.Length; i++)
                p[i] = joints[i];
            var palm = HandGeometry.PalmSpan(p);
            if (!(palm > 1e-4f))
                return false;
            var index = p[8] - p[5];
            var thumb = p[4] - p[2];
            hand = new Hand
            {
                Palm = palm, Corner = (p[2] + p[5]) / 2f, Index = index.normalized, Thumb = thumb.normalized, IndexTip = p[8], ThumbTip = p[4],
            };
            int curled = 0, straight = 0;
            foreach (var (knuckle, tip) in k_Others)
            {
                // One that hides behind the others says nothing.
                if (!(joints[tip].z >= HandSighting.k_MinConfidence))
                    continue;
                var reach = Vector2.Distance(p[tip], p[knuckle]) / palm;
                curled += reach < k_Curled ? 1 : 0;
                straight += reach > k_Straight ? 1 : 0;
            }
            var (indexLength, thumbLength) = (index.magnitude / palm, thumb.magnitude / palm);
            var between = Vector2.Angle(index, thumb);
            var bend = Vector2.Angle(p[6] - p[5], p[8] - p[6]);

            hand.IsL = indexLength > 1f && thumbLength > 0.55f && between is > 50f and < 130f && bend < 30f && curled >= 1 && straight == 0;

            var gap = Vector2.Distance(p[4], p[8]) / palm;
            // Bent toward the thumb, not away from it.
            var inward = Vector2.Dot((p[8] - p[6]).normalized - (p[6] - p[5]).normalized, p[4] - p[5]) > 0f;
            var together = !(joints[12].z >= HandSighting.k_MinConfidence) || Vector2.Distance(p[12], p[8]) < 1.1f * palm;
            hand.IsC = indexLength is > 0.5f and < 2.2f && thumbLength > 0.45f && between < 55f && gap is > 0.4f and < 2.8f &&
                       bend is > 12f and < 110f && inward && together && curled <= 1;
            return true;
        }
    }

    // Turns what each image shows into one gesture: the same frame has to be held still for k_HoldSeconds, a poor image or two in between don't
    // matter, and it only counts once until the hands have let go of it. Pure, for testing.
    public sealed class FrameHold
    {
        public const float k_HoldSeconds = 0.6f;
        const float k_GapSeconds = 0.18f;
        const float k_ReleaseSeconds = 0.5f;
        const float k_FormingSeconds = 0.3f;
        const int k_FewestImages = 6;
        const int k_FormingImages = 3;
        // Moving on by more than this many palm sizes starts it over.
        const float k_Still = 0.8f;

        HandFrame m_Frame;
        double m_Since;
        double m_Last = double.NegativeInfinity;
        int m_Images;
        Vector2 m_At;
        bool m_Done;

        // Whether the hands are at it, for other gestures to keep off.
        public bool IsForming(double time) => m_Frame != HandFrame.None && (m_Images >= k_FormingImages || m_Done) && time - m_Last < k_FormingSeconds;

        // An image taken at a time in seconds: the frame in it, where its middle is and how large a palm. Returns the frame that's been held, once.
        public HandFrame Update(HandFrame seen, Vector2 at, float palm, double time)
        {
            if (seen == HandFrame.None || m_Frame != HandFrame.None && seen != m_Frame)
            {
                if (time - m_Last <= (m_Done ? k_ReleaseSeconds : k_GapSeconds))
                    return HandFrame.None;
                m_Frame = HandFrame.None;
                m_Done = false;
                if (seen == HandFrame.None)
                    return HandFrame.None;
            }
            // Out of sight altogether, with no images in between.
            if (m_Frame != HandFrame.None && time - m_Last > k_ReleaseSeconds)
            {
                m_Frame = HandFrame.None;
                m_Done = false;
            }
            var starts = m_Frame == HandFrame.None;
            m_Frame = seen;
            m_Last = time;
            if (starts || !m_Done && Vector2.Distance(at, m_At) > k_Still * palm)
            {
                m_Since = time;
                m_At = at;
                m_Images = 0;
            }
            m_Images++;
            if (m_Done || time - m_Since < k_HoldSeconds || m_Images < k_FewestImages)
                return HandFrame.None;
            m_Done = true;
            return seen;
        }
    }
}
