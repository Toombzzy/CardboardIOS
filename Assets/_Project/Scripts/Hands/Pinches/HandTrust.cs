using UnityEngine;

namespace CardboardXR.Hands
{
    // Whether what the models take for a hand is the user's own and may click. They can be as sure of a foot seen from above, or of somebody
    // else's hand across the room, as of a real one: looking down at two bare feet, the landmarker was 96% sure of a hand whose
    // fingertips already touched, which clicked at once. What gives those away is that they don't open, and how far off they are. So a
    // hand has to be within the user's own reach, has to have shown its thumb and index finger well apart since it came into view, and,
    // where Apple's model looks too, has to be one to that as well, or the size of one by the depth sensor. Pure, for testing.
    public class HandTrust
    {
        // The fingertips this far apart in the hand's 3D shape, in meters, on k_OpenResults results in a row, are open. The pinch study
        // measured 9.5 to 10.4 cm; what the model made of feet came to 5.5 at most.
        public const float k_OpenDistance = 0.065f;
        public const int k_OpenResults = 3;
        // The farthest from the camera the user's own hand gets, in meters, with the viewer on: measured, and estimated from its size.
        public const float k_MeasuredReach = 0.85f;
        public const float k_EstimatedReach = 0.95f;
        // One estimate can be wrong.
        const int k_FarResults = 3;
        // How long Apple's model having seen it counts, in seconds. A pinch or a fist can hide a hand from it for a moment.
        public const float k_WitnessSeconds = 1f;
        // How many times as large as it should be the depth sensor can make it.
        const float k_SizeOff = 1.4f;
        // The model's typical palm (HandTracker) and the image's width over the focal length (PinchGap), for Read.
        const float k_PalmSize = 0.055f;
        const float k_FocalLength = 0.8f;

        int m_Opens;
        int m_Fars;
        bool m_HasOpened;
        bool m_Backed;
        bool m_WasWitnessed;

        // Whether it's within reach and nothing says it isn't a hand, whatever its fingers do.
        public bool IsUsers => m_Fars < k_FarResults && m_Backed;

        public bool MayPinch => IsUsers && m_HasOpened;

        // One result of the hand being followed. tips: how far apart the fingertips are in its 3D shape, NaN if the shape doesn't fit.
        // measured: by the depth sensor, NaN without one. hasWitness: Apple's model is looking; witnessedFor: how long ago it saw this hand.
        public void Add(float tips, float estimated, float measured, bool hasWitness, float witnessedFor)
        {
            // A shape that doesn't fit says nothing, as often happens in the dark.
            if (!float.IsNaN(tips))
                m_Opens = tips >= k_OpenDistance ? m_Opens + 1 : 0;
            m_Fars = IsWithinReach(estimated, measured) ? 0 : m_Fars + 1;
            // Followed from the user's hand to somebody else's: it has to show itself again.
            if (m_Fars >= k_FarResults)
                m_HasOpened = false;
            else if (m_Opens >= k_OpenResults)
                m_HasOpened = true;
            var isWitnessed = hasWitness && witnessedFor <= k_WitnessSeconds;
            m_WasWitnessed |= isWitnessed;
            // One Apple's model has seen before goes on being a hand until the depth sensor says otherwise.
            m_Backed = isWitnessed || IsHandSized(estimated, measured, !hasWitness || m_WasWitnessed);
        }

        public static bool IsWithinReach(float estimated, float measured) =>
            float.IsNaN(measured) ? estimated <= k_EstimatedReach : measured <= k_MeasuredReach;

        // Whether the depth sensor agrees about how far away something this large in the image is, if it's a hand. unmeasured: the answer without it.
        static bool IsHandSized(float estimated, float measured, bool unmeasured) =>
            float.IsNaN(measured) ? unmeasured : measured < estimated * k_SizeOff && estimated < measured * k_SizeOff;

        // Another hand, or none.
        public void Reset()
        {
            m_Opens = m_Fars = 0;
            m_HasOpened = m_Backed = m_WasWitnessed = false;
        }

        // For a camera without AR: how far apart the fingertips are and how far away the hand is, in meters, if it's of a typical size.
        // tips is NaN if the shape doesn't fit the image. shape is the model's joints in the image's axes, in any unit.
        public static void Read(Vector2[] image, Vector3[] shape, Vector2 imageSize, out float tips, out float distance)
        {
            tips = float.NaN;
            distance = 0f;
            var palm = HandGeometry.PalmSize(shape);
            if (!(palm > 1e-5f))
                return;
            var focal = imageSize.x * k_FocalLength;
            var place = HandGeometry.FitPosition(image, shape, HandGeometry.Palm, new Vector2(focal, focal), imageSize / 2f, out var error);
            if (!(error <= PinchGap.k_MaxFitError * imageSize.x))
                return;
            var scale = k_PalmSize / palm;
            distance = place.z * scale;
            tips = Vector3.Distance(shape[HandGeometry.ThumbTip], shape[HandGeometry.IndexTip]) * scale;
        }
    }
}
