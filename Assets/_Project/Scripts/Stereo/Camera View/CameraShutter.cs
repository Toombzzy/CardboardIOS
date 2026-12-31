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
    //   In a dark room (DarkRoom, which it measures) the light matters more than the smear, both to AR and to the hands: the limit is lifted, and the
    // phone's own light comes on if the user allows it.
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
        // How bright the phone's light is, of all it can: enough for the room, and not too hot.
        const float k_LightLevel = 0.35f;
        bool m_Failed;
        float m_LastMeasure;
        bool m_WasDark;
        bool m_LightOn;
        // Too hot for the light, or without one: not asked for again until then.
        float m_NoLightUntil;
        const float k_NoLightSeconds = 60f;

        void Awake()
        {
            m_Manager = GetComponent<ARCameraManager>();
            VisionSettings.Changed += OnSettingChanged;
        }

        void OnDestroy()
        {
            VisionSettings.Changed -= OnSettingChanged;
            TurnLightOff();
        }

        void OnDisable() => TurnLightOff();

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
            var longest = DarkRoom.IsDark ? 0f : Longest(VisionSettings.MotionBlur.Value);
            if (m_Manager.subsystem is not ARKitCameraSubsystem camera || !camera.advancedCameraConfigurationSupported ||
                !camera.TryGetLockedCamera(out var locked))
                return;
            using (locked)
            {
                if (!CardboardXR_LimitExposure(locked.AsIntPtr(), longest, out var now, out var gain, out var under))
                {
                    m_Failed = true;
                    Debug.LogWarning("[Camera] Motion blur can't be changed on this phone");
                    return;
                }
                // Its first pictures are still finding their brightness.
                var since = Time.unscaledTime - m_LastMeasure;
                m_LastMeasure = Time.unscaledTime;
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
                    // The longest time an image may take changes with it.
                    m_NextCheck = 0f;
                    Debug.Log(m_WasDark ? "[Camera] The room is dark" : "[Camera] The room is light again");
                }
                if (Time.unscaledTime < m_NextLog)
                    return;
                m_NextLog = Time.unscaledTime + k_LogSeconds;
                Debug.Log($"[Camera] An image takes {now * 1000.0:F1} ms at gain {gain:F0}, {under:F1} stops too dark, at most {(longest > 0f ? $"{longest * 1000f:F1} ms" : "what the camera likes")}");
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
