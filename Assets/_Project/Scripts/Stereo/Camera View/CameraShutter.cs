using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine.XR.ARKit;
#endif

namespace CardboardXR.Stereo
{
    // Keeps the camera's picture from smearing as the head turns: the user's Motion blur setting is the longest the camera may
    // take over one image. In a dim room it would take all the time there is between two, 17 ms, in which a turning head moves the
    // picture by a degree or two. The camera makes up for a shorter time with gain, which is grain, and once that runs out the picture is darker, so
    // with less light it may take longer than that after all, a step at a time (ExposureLimit). In a dark room (DarkRoom, which it measures) the phone's own light comes on if the user allows it.
    //   ARKit lets its camera be set from iOS 16 on, while it runs. A new format forgets the limit, so it's looked at again every second. Added by CameraFormat. Logs [Camera].
    [RequireComponent(typeof(ARCameraManager))]
    public class CameraShutter : MonoBehaviour
    {
        // The longest an image should take in good light, in seconds, for the setting's percentage of the time between two images. Public, for testing.
        public static float Longest(float percent) => ExposureLimit.k_Image * Mathf.Clamp(percent, 1f, 100f) / 100f;

#if UNITY_IOS && !UNITY_EDITOR
        const float k_CheckSeconds = 1f;
        const float k_LogSeconds = 20f;

        ARCameraManager m_Manager;
        float m_NextCheck;
        float m_NextLog;
        // How bright the phone's light is, of all it can: enough for the room, and not too hot.
        const float k_LightLevel = 0.35f;
        bool m_Failed;
        float m_LastMeasure;
        bool m_WasDark;
        bool m_LightOn;
        readonly ExposureLimit m_Limit = new();
        float m_Flicker;
        float Limit => m_Limit.Seconds(Longest(VisionSettings.MotionBlur.Value), m_Flicker);
        // For the log: how often the picture went from brighter to darker by this much, in stops, and back, which is what flashing is.
        const float k_Swing = 0.5f;
        float m_Extreme;
        bool m_Rising;
        int m_Swings;
        float m_MostSwing;

        readonly DarkPictures m_Dark = new();
        // Only for so long before each line of the log: flashing goes on, and every picture has to be fetched for it.
        const float k_DarkSeconds = 5f;

        // By a few places in its gray half.
        void CountDark()
        {
            if (m_Failed || Time.unscaledTime < m_NextLog - k_DarkSeconds || !m_Manager.TryAcquireLatestCpuImage(out var image))
                return;
            using (image)
            {
                if (image.planeCount < 1)
                    return;
                var gray = image.GetPlane(0);
                var sum = 0;
                const int across = 12, down = 9;
                for (var y = 0; y < down; y++)
                    for (var x = 0; x < across; x++)
                        sum += gray.data[(2 * y + 1) * image.height / (2 * down) * gray.rowStride + (2 * x + 1) * image.width / (2 * across) * gray.pixelStride];
                m_Dark.Add(sum / (255f * across * down));
            }
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            CountDark();
            if (!args.exposureOffset.HasValue)
                return;
            var offset = (float)args.exposureOffset.Value;
            if (m_Rising ? offset > m_Extreme : offset < m_Extreme)
            {
                m_Extreme = offset;
                return;
            }
            var swing = Mathf.Abs(offset - m_Extreme);
            if (swing < k_Swing)
                return;
            m_MostSwing = Mathf.Max(m_MostSwing, swing);
            m_Swings++;
            m_Rising = !m_Rising;
            m_Extreme = offset;
        }

        void OnEnable() => m_Manager.frameReceived += OnFrame;
        // Too hot for the light, or without one: not asked for again until then.
        float m_NoLightUntil;
        const float k_NoLightSeconds = 60f;

        void Awake()
        {
            m_Manager = GetComponent<ARCameraManager>();
            m_Flicker = ExposureLimit.FlickerHere();
            VisionSettings.Changed += OnSettingChanged;
        }

        void OnDestroy()
        {
            VisionSettings.Changed -= OnSettingChanged;
            TurnLightOff();
        }

        void OnDisable()
        {
            if (m_Manager != null)
                m_Manager.frameReceived -= OnFrame;
            TurnLightOff();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                TurnLightOff();
        }

        // Without AR, or out of sight, it never stays on.
        void TurnLightOff()
        {
            if (m_LightOn)
                CardboardXR_LightOff();
            m_LightOn = false;
            DarkRoom.Reset();
        }

        void OnSettingChanged(VisionSetting setting)
        {
            if (setting == VisionSettings.MotionBlur)
                m_Limit.Reset();
            if (setting == VisionSettings.MotionBlur || setting == VisionSettings.NightLight)
                m_NextCheck = m_NextLog = 0f;
        }

        void Update()
        {
            if (!m_Manager.enabled)
            {
                TurnLightOff();
                return;
            }
            if (m_Failed || Time.unscaledTime < m_NextCheck)
                return;
            m_NextCheck = Time.unscaledTime + k_CheckSeconds;
            if (m_Manager.subsystem is not ARKitCameraSubsystem camera || !camera.advancedCameraConfigurationSupported ||
                !camera.TryGetLockedCamera(out var locked))
                return;
            using (locked)
            {
                if (!CardboardXR_LimitExposure(locked.AsIntPtr(), Limit, out var now, out var gain, out var under))
                {
                    m_Failed = true;
                    Debug.LogWarning("[Camera] Motion blur can't be changed on this phone");
                    return;
                }
                // Its first pictures are still finding their brightness.
                var since = Time.unscaledTime - m_LastMeasure;
                m_LastMeasure = Time.unscaledTime;
                if (since < 2f * k_CheckSeconds)
                {
                    if (m_Limit.Update((float)now, gain, under, Longest(VisionSettings.MotionBlur.Value), m_Flicker))
                    {
                        m_NextCheck = m_NextLog = 0f;
                        Debug.Log($"[Camera] An image may take {Limit * 1000f:F1} ms now, for the light there is");
                    }
                }
                if (since < 2f * k_CheckSeconds)
                    DarkRoom.Measure((float)now * gain, under, VisionSettings.NightLight.On && Time.unscaledTime >= m_NoLightUntil, since);
                if (DarkRoom.WantsLight || m_LightOn)
                {
                    var lit = CardboardXR_Light(locked.AsIntPtr(), DarkRoom.WantsLight ? k_LightLevel : 0f);
                    if (lit != m_LightOn)
                        Debug.Log(lit ? "[Camera] The phone's light is on" : "[Camera] The phone's light is off");
                    m_LightOn = lit;
                    if (DarkRoom.WantsLight && !lit)
                        m_NoLightUntil = Time.unscaledTime + k_NoLightSeconds;
                }
                if (m_WasDark != DarkRoom.IsDark)
                {
                    m_WasDark = DarkRoom.IsDark;
                    m_NextLog = 0f;
                    Debug.Log(m_WasDark ? "[Camera] The room is dark" : "[Camera] The room is light again");
                }
                if (Time.unscaledTime < m_NextLog)
                    return;
                m_NextLog = Time.unscaledTime + k_LogSeconds;
                Debug.Log($"[Camera] An image takes {now * 1000.0:F1} ms at gain {gain:F0}, {under:F1} stops too dark, at most {Limit * 1000f:F1} ms; its brightness swung {m_Swings} times since the last line, by {m_MostSwing:F1} stops at most; {m_Dark.Count} of the last {m_Dark.All} pictures came out dark");
                m_Dark.Restart();
                m_Swings = 0;
                m_MostSwing = 0f;
            }
        }

        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CardboardXR_LimitExposure(IntPtr camera, double seconds, out double now, out float gain, out float under);

        // Gives whether it's on.
        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CardboardXR_Light(IntPtr camera, float level);

        [DllImport("__Internal")]
        static extern void CardboardXR_LightOff();
#endif
    }
}
