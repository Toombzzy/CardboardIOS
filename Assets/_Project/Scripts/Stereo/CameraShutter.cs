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
    // picture by a degree or two. The camera makes up for a shorter time with gain, which is grain, and once that runs out the picture is darker.
    //   ARKit lets its camera be set from iOS 16 on, while it runs. A new format forgets the limit, so it's looked at again every second. Added by CameraFormat. Logs [Camera].
    [RequireComponent(typeof(ARCameraManager))]
    public class CameraShutter : MonoBehaviour
    {
        // The time between two images, which is the longest one can take.
        const float k_ImageSeconds = 1f / 60f;

        // The longest an image may take, in seconds, for the setting's percentage, or 0 for as long as the camera likes. Public, for testing.
        public static float Longest(float percent) => percent >= 99.5f ? 0f : k_ImageSeconds * Mathf.Max(percent, 1f) / 100f;

#if UNITY_IOS && !UNITY_EDITOR
        const float k_CheckSeconds = 1f;
        const float k_LogSeconds = 60f;

        ARCameraManager m_Manager;
        float m_NextCheck;
        float m_NextLog;
        // What it was limited to, once it has been.
        float? m_Limit;
        bool m_Failed;

        void Awake()
        {
            m_Manager = GetComponent<ARCameraManager>();
            VisionSettings.Changed += OnSettingChanged;
        }

        void OnDestroy() => VisionSettings.Changed -= OnSettingChanged;

        void OnSettingChanged(VisionSetting setting)
        {
            if (setting == VisionSettings.MotionBlur)
                m_NextCheck = m_NextLog = 0f;
        }

        void Update()
        {
            if (m_Failed || Time.unscaledTime < m_NextCheck || !m_Manager.enabled)
                return;
            m_NextCheck = Time.unscaledTime + k_CheckSeconds;
            var longest = Longest(VisionSettings.MotionBlur.Value);
            // Never limited, there's nothing to take back.
            if (longest <= 0f && m_Limit is not > 0f)
                return;
            if (m_Manager.subsystem is not ARKitCameraSubsystem camera || !camera.advancedCameraConfigurationSupported ||
                !camera.TryGetLockedCamera(out var locked))
                return;
            using (locked)
            {
                if (!CardboardXR_LimitExposure(locked.AsIntPtr(), longest, out var now, out var gain))
                {
                    m_Failed = true;
                    Debug.LogWarning("[Camera] Motion blur can't be changed on this phone");
                    return;
                }
                m_Limit = longest;
                if (Time.unscaledTime < m_NextLog)
                    return;
                m_NextLog = Time.unscaledTime + k_LogSeconds;
                Debug.Log($"[Camera] An image takes {now * 1000.0:F1} ms at gain {gain:F0}, at most {(longest > 0f ? $"{longest * 1000f:F1} ms" : "what the camera likes")}");
            }
        }

        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CardboardXR_LimitExposure(IntPtr camera, double seconds, out double now, out float gain);
#endif
    }
}
