using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Stereo
{
    // Picks the AR camera's image format: the tallest-shaped one, 4:3 where the phone has it, at the
    // usual 1920-wide size. A 16:9 format is the same picture with its top and bottom cut off, which
    // is where a raised hand leaves the view and where passthrough's window ends. ARKit's formats
    // for the rear camera are all on one lens, the main wide camera, so this doesn't change lenses.
    // The choice is made once an image has arrived, and again if the session goes back to its default.
    // Put it on the AR camera. Logs [Camera].
    [RequireComponent(typeof(ARCameraManager))]
    public class CameraFormat : MonoBehaviour
    {
        const float k_CheckSeconds = 0.3f;
        const float k_EarlySeconds = 0.1f;
        // The same once it has the right one, which it only loses if the session starts over.
        const float k_SettledSeconds = 5f;
        // Larger images cost more to convert for the hand models, which scale them down anyway, so only Ultra asks for one (CameraQuality).
        public const int k_MaxWidth = 1920;
        const int k_MinWidth = 1280;
        const int k_MinFps = 30;
        // A format the session keeps refusing isn't asked for forever.
        const int k_MaxTries = 3;

        ARCameraManager m_Manager;
        float m_NextCheck;
        int m_Tries;
        bool m_Logged;
        bool m_HasImage;
        float m_NextEarly;
        int m_Width;

        // Whether it has the one it wants, or has given up on it. Changing it starts AR's camera over.
        public bool IsSettled { get; private set; }

        void Awake()
        {
            m_Manager = GetComponent<ARCameraManager>();
            IsSettled = Application.platform != RuntimePlatform.IPhonePlayer;
            gameObject.AddComponent<CameraShutter>();
        }

        void OnEnable()
        {
            if (Application.platform == RuntimePlatform.IPhonePlayer)
                m_Manager.frameReceived += OnFrame;
            VisionSettings.Changed += OnSettingChanged;
        }

        void OnDisable()
        {
            m_Manager.frameReceived -= OnFrame;
            VisionSettings.Changed -= OnSettingChanged;
        }

        void OnSettingChanged(VisionSetting setting)
        {
            // Only between Ultra and the rest: changing the format stops the camera for a moment.
            if (setting != VisionSettings.CameraQuality || CameraQuality.Now.MaxWidth == m_Width)
                return;
            m_Tries = 0;
            m_NextCheck = 0f;
        }

        // Before the first image, if the phone lets it: once the camera runs in its usual format, changing it starts the camera over, which kept the
        // app's start waiting.
        void Update()
        {
            if (m_HasImage || Application.platform != RuntimePlatform.IPhonePlayer || Time.unscaledTime < m_NextEarly || m_Tries > 0)
                return;
            m_NextEarly = Time.unscaledTime + k_EarlySeconds;
            try
            {
                if (m_Manager.subsystem is { running: true })
                    Choose();
            }
            catch (Exception)
            {
                // Too early. It's done with the first image then.
            }
            // Only an image shows that it took.
            IsSettled = false;
            m_NextCheck = 0f;
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            m_HasImage = true;
            if (m_Tries >= k_MaxTries)
                IsSettled = true;
            if (m_Tries >= k_MaxTries || Time.unscaledTime < m_NextCheck)
                return;
            m_NextCheck = Time.unscaledTime + k_CheckSeconds;
            try
            {
                Choose();
            }
            catch (Exception e)
            {
                m_Tries = k_MaxTries;
                Debug.LogWarning($"[Camera] Keeping the default format: {e.Message}");
            }
        }

        void Choose()
        {
            var current = m_Manager.currentConfiguration;
            if (!current.HasValue)
                return;
            using var formats = m_Manager.GetConfigurations(Allocator.Temp);
            if (!formats.IsCreated || formats.Length == 0)
                return;

            var best = current.Value;
            m_Width = CameraQuality.Now.MaxWidth;
            foreach (var format in formats)
            {
                if (IsBetter(format.resolution, format.framerate ?? 0, best.resolution, best.framerate ?? 0, m_Width))
                    best = format;
            }
            if (!m_Logged)
            {
                m_Logged = true;
                foreach (var format in formats)
                    Debug.Log($"[Camera] Offers {format.width}x{format.height} at {format.framerate} fps");
                Debug.Log($"[Camera] Started with {current.Value.width}x{current.Value.height} at {current.Value.framerate} fps");
            }
            if (best == current.Value)
            {
                m_Tries = 0;
                IsSettled = true;
                m_NextCheck = Time.unscaledTime + k_SettledSeconds;
                return;
            }
            m_Tries++;
            IsSettled = false;
            Debug.Log($"[Camera] Switching to {best.width}x{best.height} at {best.framerate} fps");
            m_Manager.currentConfiguration = best;
        }

        // Whether one format suits passthrough and the hands better than another: of a usable size
        // and rate first, then the taller shape, then the faster rate, then the larger image.
        public static bool IsBetter(Vector2Int size, int fps, Vector2Int thanSize, int thanFps, int maxWidth = k_MaxWidth)
        {
            var usable = IsUsable(size, fps, maxWidth);
            if (usable != IsUsable(thanSize, thanFps, maxWidth))
                return usable;
            if (!usable)
                return false;
            var shape = (float)size.y / size.x;
            var thanShape = (float)thanSize.y / thanSize.x;
            if (Mathf.Abs(shape - thanShape) > 0.01f)
                return shape > thanShape;
            if (fps != thanFps)
                return fps > thanFps;
            return size.x > thanSize.x;
        }

        static bool IsUsable(Vector2Int size, int fps, int maxWidth) =>
            size.x >= k_MinWidth && size.x <= maxWidth && size.y > 0 && fps >= k_MinFps;
    }
}
