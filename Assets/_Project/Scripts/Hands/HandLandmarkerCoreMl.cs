using System.IO;
using System.Runtime.InteropServices;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Hands
{
    // HandTracker's landmark model on the iPhone's Neural Engine (Plugins/iOS/CardboardXRHandLandmarker.mm), rather than on
    // the CPU, where it competes with drawing the view and heats the phone. The same model with the same inputs and
    // outputs, so either can take any image. It loads in the background; until it's ready, if it fails, and everywhere but
    // on iOS, HandTracker uses the CPU. The "handCpu 1" launch option keeps it there, to compare. Logs [Hands].
    public class HandLandmarkerCoreMl
    {
        // Put beside the app's data by the build (IosHandVision).
        public const string FileName = "hand_landmarks_detector.mlmodel";
        // Without an answer for this long, in seconds, something's wrong.
        const float k_PatienceSeconds = 1f;

        enum State
        {
            Failed = -1,
            Loading = 0,
            Ready = 1,
        }

        bool m_Asked;
        bool m_GaveUp;
        bool m_Logged;

        public float Presence { get; private set; }
        public float Handedness { get; private set; }
        // How long the model itself took over the last image, in milliseconds.
        public float Milliseconds { get; private set; }

        public bool IsReady
        {
            get
            {
                if (!m_Asked || m_GaveUp)
                    return false;
                var state = (State)GetState();
                if (state != State.Loading && !m_Logged)
                {
                    m_Logged = true;
                    Debug.Log(state == State.Ready ? "[Hands] The landmarker runs on the Neural Engine (Core ML)" :
                        "[Hands] The landmarker's Core ML model didn't load; staying on the CPU");
                }
                return state == State.Ready;
            }
        }

        public void Load()
        {
            if (m_Asked || !Supported || LaunchOptions.GetInt("handCpu", 0) != 0)
                return;
            var path = Path.Combine(Application.streamingAssetsPath, FileName);
            if (!File.Exists(path))
            {
                Debug.LogWarning($"[Hands] No {FileName} in the app; the landmarker stays on the CPU");
                return;
            }
            m_Asked = true;
            Load(path);
        }

        // Looks at the landmarker's input and fills in its outputs. False if it couldn't, and then it isn't used again.
        public async Awaitable<bool> Look(float[] pixels, float[] landmarks, float[] shape)
        {
            if (Look(pixels) == 0)
                return GiveUp("is still busy");
            var started = Time.realtimeSinceStartup;
            while (true)
            {
                var answered = Take(landmarks, out var presence, out var handedness, shape, out var milliseconds);
                if (answered < 0)
                    return GiveUp("failed");
                if (answered > 0)
                {
                    Presence = presence;
                    Handedness = handedness;
                    Milliseconds = milliseconds;
                    return true;
                }
                if (Time.realtimeSinceStartup - started > k_PatienceSeconds)
                    return GiveUp("doesn't answer");
                await Awaitable.NextFrameAsync();
            }
        }

        bool GiveUp(string why)
        {
            m_GaveUp = true;
            Debug.LogWarning($"[Hands] The Core ML landmarker {why}; going on with the CPU");
            return false;
        }

#if UNITY_IOS && !UNITY_EDITOR
        static bool Supported => true;
        static void Load(string path) => CardboardXR_HandLandmarkerLoad(path);
        static int GetState() => CardboardXR_HandLandmarkerState();
        static int Look(float[] pixels) => CardboardXR_HandLandmarkerLook(pixels);

        static int Take(float[] landmarks, out float presence, out float handedness, float[] shape, out float milliseconds)
        {
            presence = handedness = milliseconds = 0f;
            return CardboardXR_HandLandmarkerTake(landmarks, ref presence, ref handedness, shape, ref milliseconds);
        }

        [DllImport("__Internal")] static extern void CardboardXR_HandLandmarkerLoad(string path);
        [DllImport("__Internal")] static extern int CardboardXR_HandLandmarkerState();
        [DllImport("__Internal")] static extern int CardboardXR_HandLandmarkerLook([In] float[] pixels);
        [DllImport("__Internal")] static extern int CardboardXR_HandLandmarkerTake([In, Out] float[] landmarks, ref float presence,
            ref float handedness, [In, Out] float[] shape, ref float milliseconds);
#else
        static bool Supported => false;
        static void Load(string path) { }
        static int GetState() => (int)State.Failed;
        static int Look(float[] pixels) => 0;

        static int Take(float[] landmarks, out float presence, out float handedness, float[] shape, out float milliseconds)
        {
            presence = handedness = milliseconds = 0f;
            return -1;
        }
#endif
    }
}
