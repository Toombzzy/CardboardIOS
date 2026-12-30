using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Tells a hand's pose from its 21 landmarks in the image: a small network that learned it from a million photos of hands
    // (Tools/train_hand_pose.py). It sees how all the fingers are, where the pinch rules only measure two fingertips, so it can
    // tell a thumbs up or an open palm from a pinch, and be sure of a pinch sooner. The photos are of hands seen from the front, so it
    // also learned from made-up hands seen from their owner's eyes (Tools/owner_hands.py): it knows
    // 81 to 95% of 418 recorded thumbs up, by where they're seen from; it knew 64% of those held out level before most of the made-up hands were. It's still one witness beside the others: nothing rests on it alone. Runs on the
    // phone's processor, some 9,000 multiplications a hand.
    public sealed class HandPose
    {
        // How sure it must be to have a say.
        public const float k_Sure = 0.8f;

        static readonly int[] k_Sizes = { HandGeometry.JointCount * 2, 96, 48, 5 };
        static float[][] s_Weights;
        static float[][] s_Biases;

        readonly float[][] m_Layers = Array.ConvertAll(k_Sizes, size => new float[size]);

        // The chances, from 0 to 1. A pinch with the other fingers open or curled; a thumb up or down over curled fingers.
        public float OpenPalm => m_Layers[^1][1];
        public float Pinch => m_Layers[^1][2] + m_Layers[^1][3];
        public float Thumb => m_Layers[^1][4];
        // The hand's palm side is open: with the fingers straight, whether it pinches or not.
        public float OpenHand => m_Layers[^1][1] + m_Layers[^1][2];

        public float Chance(int pose) => m_Layers[^1][pose];

        public void Reset() => Array.Clear(m_Layers[^1], 0, m_Layers[^1].Length);

        // Whether this can't be the pinch another rule reads: the hand is plainly in another pose, and its fingertips aren't
        // together in the image either.
        public bool Denies(float imageGap, float closeRatio) => imageGap >= closeRatio && Mathf.Max(OpenPalm, Thumb) > k_Sure;

        // Reads a hand from its landmarks in the image, in pixels, x right and y down. Either hand, from either side, however it's turned.
        public void Read(IReadOnlyList<Vector2> landmarks)
        {
            if (s_Weights == null)
                Load();
            if (!Fill(landmarks, m_Layers[0]))
            {
                Reset();
                return;
            }
            for (var layer = 0; layer < s_Weights.Length; layer++)
            {
                var from = m_Layers[layer];
                var to = m_Layers[layer + 1];
                var weights = s_Weights[layer];
                Array.Copy(s_Biases[layer], to, to.Length);
                for (var i = 0; i < from.Length; i++)
                {
                    var value = from[i];
                    // Half of them, after the first layer.
                    if (value == 0f)
                        continue;
                    var row = i * to.Length;
                    for (var j = 0; j < to.Length; j++)
                        to[j] += value * weights[row + j];
                }
                if (layer == s_Weights.Length - 1)
                    break;
                for (var j = 0; j < to.Length; j++)
                    to[j] = Mathf.Max(0f, to[j]);
            }
            var last = m_Layers[^1];
            var most = Mathf.Max(last);
            var sum = 0f;
            for (var i = 0; i < last.Length; i++)
                sum += last[i] = Mathf.Exp(last[i] - most);
            for (var i = 0; i < last.Length; i++)
                last[i] /= sum;
        }

        // From the wrist, with the middle finger's knuckle straight up, in palm widths; as in training.
        static bool Fill(IReadOnlyList<Vector2> landmarks, float[] into)
        {
            var wrist = landmarks[0];
            var up = landmarks[9] - wrist;
            var span = 0f;
            var pairs = 0;
            for (var a = 0; a < HandGeometry.Palm.Length; a++)
            {
                for (var b = a + 1; b < HandGeometry.Palm.Length; b++, pairs++)
                    span += Vector2.Distance(landmarks[HandGeometry.Palm[a]], landmarks[HandGeometry.Palm[b]]);
            }
            span /= pairs;
            if (!(span > 1e-3f) || up.sqrMagnitude < 1e-6f)
                return false;
            up.Normalize();
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var p = (landmarks[i] - wrist) / span;
                into[i * 2] = p.y * up.x - p.x * up.y;
                into[i * 2 + 1] = p.x * up.x + p.y * up.y;
            }
            return true;
        }

        static void Load()
        {
            var bytes = Convert.FromBase64String(HandPoseWeights.k_Layers);
            var at = 0;
            float[] Take(int count)
            {
                var values = new float[count];
                for (var i = 0; i < count; i++, at += 2)
                    values[i] = Mathf.HalfToFloat((ushort)(bytes[at] | bytes[at + 1] << 8));
                return values;
            }
            var layers = k_Sizes.Length - 1;
            var weights = new float[layers][];
            s_Biases = new float[layers][];
            for (var i = 0; i < layers; i++)
            {
                weights[i] = Take(k_Sizes[i] * k_Sizes[i + 1]);
                s_Biases[i] = Take(k_Sizes[i + 1]);
            }
            s_Weights = weights;
        }
    }
}
