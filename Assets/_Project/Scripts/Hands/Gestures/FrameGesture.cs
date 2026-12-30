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
        // The joints each shape rests on. Without any one of them it's no shape. A C is seen from its thumb's side, where the other fingers
        // hide behind the index finger, knuckles and all.
        static readonly int[] k_NeededForL = { 0, 2, 3, 4, 5, 6, 8, 9, 13, 17 };
        static readonly int[] k_NeededForC = { 0, 2, 4, 5, 6, 8 };
        // The palm's size by the wrist and the index finger's knuckle, for a hand seen from its side: it's narrow there, not small.
        const float k_WristToIndex = 0.62f;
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
            // The middle of the palm as far as it's seen, and from where the two fingers part to between their tips: what a C is open to.
            public Vector2 Middle, Mouth;
            public float Bend;
            public Vector2 Tips => (IndexTip + ThumbTip) / 2f;
        }

        [ThreadStatic] static Vector2[] s_Points;

        // Each hand's 21 joints: x to the right and y up as the user sees them, in the same unit, and how sure each is.
        public static HandFrame Read(IReadOnlyList<Vector3> first, IReadOnlyList<Vector3> second)
        {
            if (TryReadC(first, out var a) && TryReadC(second, out var b) && AreApart(a, b, b.Middle - a.Middle, 9f, out var across) &&
                Faces(a, b, across))
                return HandFrame.Photo;
            return TryReadL(first, out a) && TryReadL(second, out b) && AreApart(a, b, b.Corner - a.Corner, 12f, out across) &&
                   Corners(a, b, across)
                ? HandFrame.Screenshot
                : HandFrame.None;
        }

        // Two hands are about as large. The model sometimes sees one hand twice, in the same place.
        static bool AreApart(in Hand a, in Hand b, Vector2 across, float farthest, out Vector2 direction)
        {
            var far = across.magnitude / ((a.Palm + b.Palm) / 2f);
            direction = across.normalized;
            return a.Palm < b.Palm * 1.8f && b.Palm < a.Palm * 1.8f && far > 1.5f && far < farthest;
        }

        // Side by side, each open toward the other. The fingers of the two together are bent more than those of flat hands. Tried on recordings of
        // real hands turned as they're held for this: it knows 78% of the images, where a stricter rule knew 13%.
        static bool Faces(in Hand a, in Hand b, Vector2 across) =>
            Mathf.Abs(across.y) < 0.5f && Opens(a, across) && Opens(b, -across) && a.Bend + b.Bend > 20f &&
            Vector2.Dot(b.Tips - a.Tips, across) > -0.15f * (a.Palm + b.Palm);

        static bool Opens(in Hand hand, Vector2 to)
        {
            var toward = Vector2.Dot(hand.Mouth, to);
            return toward > 0.3f * hand.Palm && toward > 0.35f * hand.Mouth.magnitude;
        }

        // Both sides of each corner go toward the other corner, and run along the other's: one hand is the other turned half around.
        static bool Corners(in Hand a, in Hand b, Vector2 across)
        {
            const float toward = 0.12f, opposite = -0.7f;
            return Vector2.Dot(a.Index, across) > toward && Vector2.Dot(a.Thumb, across) > toward &&
                   Vector2.Dot(b.Index, across) < -toward && Vector2.Dot(b.Thumb, across) < -toward &&
                   (Vector2.Dot(a.Index, b.Index) < opposite && Vector2.Dot(a.Thumb, b.Thumb) < opposite ||
                    Vector2.Dot(a.Index, b.Thumb) < opposite && Vector2.Dot(a.Thumb, b.Index) < opposite);
        }

        static bool AreSeen(IReadOnlyList<Vector3> joints, int[] needed)
        {
            foreach (var id in needed)
            {
                if (!IsSeen(joints, id))
                    return false;
            }
            return true;
        }

        static bool IsSeen(IReadOnlyList<Vector3> joints, int id) => joints[id].z >= HandSighting.k_MinConfidence;

        static Vector2[] Flat(IReadOnlyList<Vector3> joints)
        {
            var p = s_Points ??= new Vector2[HandGeometry.JointCount];
            for (var i = 0; i < p.Length; i++)
                p[i] = joints[i];
            return p;
        }

        // Thumb below and index finger above, apart, with the other fingers along with the index finger.
        static bool TryReadC(IReadOnlyList<Vector3> joints, out Hand hand)
        {
            hand = default;
            if (!AreSeen(joints, k_NeededForC))
                return false;
            var p = Flat(joints);
            var palm = k_WristToIndex * Vector2.Distance(p[0], p[5]);
            var middle = (p[0] + p[5]) / 2f;
            if (IsSeen(joints, 9) && IsSeen(joints, 13) && IsSeen(joints, 17))
            {
                palm = Mathf.Max(palm, HandGeometry.PalmSpan(p));
                middle = (p[0] + p[5] + p[9] + p[13] + p[17]) / 5f;
            }
            if (!(palm > 1e-4f))
                return false;
            var curled = 0;
            foreach (var (knuckle, tip) in k_Others)
                curled += IsSeen(joints, knuckle) && IsSeen(joints, tip) && Vector2.Distance(p[tip], p[knuckle]) < 0.5f * palm ? 1 : 0;
            var gap = Vector2.Distance(p[4], p[8]);
            var up = p[8].y - p[4].y;
            var together = !IsSeen(joints, 12) || Vector2.Distance(p[12], p[8]) < 1.15f * palm;
            hand = new Hand
            {
                Palm = palm, Middle = middle, IndexTip = p[8], ThumbTip = p[4], Mouth = (p[8] + p[4]) / 2f - (p[2] + p[5]) / 2f,
                Bend = Vector2.Angle(p[6] - p[5], p[8] - p[6]),
                IsC = Vector2.Distance(p[8], p[5]) > 0.5f * palm && Vector2.Distance(p[4], p[2]) > 0.35f * palm &&
                      gap > 0.4f * palm && gap < 2.6f * palm && up > 0.3f * palm && up > 0.45f * gap && together && curled < 2,
            };
            return hand.IsC;
        }

        static bool TryReadL(IReadOnlyList<Vector3> joints, out Hand hand)
        {
            hand = default;
            if (!AreSeen(joints, k_NeededForL))
                return false;
            var p = Flat(joints);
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
                if (!IsSeen(joints, tip))
                    continue;
                var reach = Vector2.Distance(p[tip], p[knuckle]) / palm;
                curled += reach < k_Curled ? 1 : 0;
                straight += reach > k_Straight ? 1 : 0;
            }
            hand.IsL = index.magnitude > palm && thumb.magnitude > 0.55f * palm && Vector2.Angle(index, thumb) is > 50f and < 130f &&
                       Vector2.Angle(p[6] - p[5], p[8] - p[6]) < 30f && curled >= 1 && straight == 0;
            return hand.IsL;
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
