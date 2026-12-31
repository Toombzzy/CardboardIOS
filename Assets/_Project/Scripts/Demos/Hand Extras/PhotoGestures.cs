using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos
{
    // Two gestures made with both hands (FrameGesture): two Cs facing each other take a photo with the phone's camera, and two Ls that make a
    // rectangle a screenshot. Both are saved to the phone's photos (CardboardXRPhotos.mm) with a shutter's sound, and a word about it shows for a
    // moment. In 6DoF, on iPhones, where Apple's model sees both hands. CoreServices makes it. Logs [Photos].
    public class PhotoGestures : MonoBehaviour
    {
        const float k_ShownSeconds = 1.6f;
        const float k_Pitch = -9f;
        // Saving takes a second or so; the first time iOS asks the user first.
        const float k_WaitSeconds = 60f;

        enum Saving
        {
            Idle,
            Working,
            Saved,
            Failed,
            NotAllowed,
        }

        readonly FrameHold m_Hold = new();
        readonly Vector3[] m_First = new Vector3[HandGeometry.JointCount];
        readonly Vector3[] m_Second = new Vector3[HandGeometry.JointCount];
        CoreServices m_Core;
        RectTransform m_Notice;
        TMP_Text m_Words;
        double m_ImageTime;
        float m_SeenAt;
        float m_ShownUntil;
        bool m_Busy;

        // What it last said, and how many times it has said something, for a page that covers what Unity draws.
        public string Message { get; private set; } = "";
        public int Messages { get; private set; }

        public void Initialize(CoreServices core)
        {
            m_Core = core;
            m_Core.HandTracker.HandsSeen += OnHandsSeen;
        }

        void OnDestroy()
        {
            GestureGuard.Framing = false;
            if (m_Core != null && m_Core.HandTracker != null)
                m_Core.HandTracker.HandsSeen -= OnHandsSeen;
        }

        void OnHandsSeen(IReadOnlyList<HandSighting> hands, long timeNs)
        {
            m_ImageTime = timeNs * 1e-9;
            m_SeenAt = Time.unscaledTime;
            var frame = HandFrame.None;
            var middle = Vector2.zero;
            var palm = 1f;
            if (VisionSettings.PhotoGestures.On && hands.Count == 2)
            {
                m_Core.HandTracker.ToUpright(hands[0], m_First);
                m_Core.HandTracker.ToUpright(hands[1], m_Second);
                frame = FrameGesture.Read(m_First, m_Second);
                middle = (m_First[5] + m_Second[5]) / 2f;
                palm = Vector2.Distance(m_First[0], m_First[9]);
            }
            var held = m_Hold.Update(frame, middle, palm, m_ImageTime);
            if (held == HandFrame.None || m_Busy)
                return;
            Debug.Log($"[Photos] {held} by both hands");
            StartCoroutine(Take(held));
        }

        void Update()
        {
            // Images may stop coming altogether.
            GestureGuard.Framing = m_Hold.IsForming(m_ImageTime + (Time.unscaledTime - m_SeenAt));
            if (m_Notice != null && m_Notice.gameObject.activeSelf && Time.unscaledTime > m_ShownUntil)
                M3Fade.Hide(m_Notice.gameObject);
        }

        IEnumerator Take(HandFrame what)
        {
            m_Busy = true;
            var photo = what == HandFrame.Photo;
            if (photo)
                PhotosNative.Photo(HandTracker.CameraSession(), m_Core.HandTracker.ImageOrientation);
            else
            {
                yield return new WaitForEndOfFrame();
                TakeScreenshot();
            }
            var until = Time.unscaledTime + k_WaitSeconds;
            while (PhotosNative.State() == (int)Saving.Working && Time.unscaledTime < until)
                yield return null;
            var state = (Saving)PhotosNative.State();
            m_Busy = false;
            Say(state switch
            {
                Saving.Saved => photo ? "Photo saved" : "Screenshot saved",
                Saving.NotAllowed => "Allow Photos for this app in iPhone Settings",
                _ => photo ? "The photo failed, try again" : "The screenshot failed, try again",
            });
            if (state != Saving.Saved)
                Debug.LogWarning($"[Photos] Not saved: {state}");
        }

        // What Unity has drawn; the plug-in adds the web pages the phone shows over it.
        static void TakeScreenshot()
        {
            var picture = ScreenCapture.CaptureScreenshotAsTexture();
            PhotosNative.Screenshot(picture.GetPixels32(), picture.width, picture.height);
            Destroy(picture);
        }

        // Words that show for a moment. The recorder's too (ViewRecorder).
        public void Say(string words)
        {
            Message = words;
            Messages++;
            if (m_Notice == null)
            {
                m_Notice = M3.Canvas("Photo Notice", transform, new Vector2(400f, 52f), SavedRoom.k_NoticeDistance,
                    M3Theme.WithAlpha(M3Theme.SurfaceContainerHigh, 0.92f), M3Theme.k_ShapeFull);
                m_Words = M3.Text("Words", m_Notice, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(376f, 28f));
            }
            m_Words.text = words;
            var head = m_Core.Head;
            var at = SavedRoom.NoticeAt(head.position, PanelPlace.HeadYaw(head, 0f), k_Pitch);
            m_Notice.SetPositionAndRotation(at.position, at.rotation);
            M3Fade.Show(m_Notice.gameObject);
            m_ShownUntil = Time.unscaledTime + k_ShownSeconds;
        }
    }

    // Plugins/iOS/CardboardXRPhotos.mm. State is a PhotoGestures.Saving.
    static class PhotosNative
    {
#if UNITY_IOS && !UNITY_EDITOR
        public static void Photo(IntPtr session, int orientation) => CardboardXR_TakePhoto(session, orientation);
        public static void Screenshot(Color32[] pixels, int width, int height) => CardboardXR_TakeScreenshot(pixels, width, height);
        public static int State() => CardboardXR_PhotoState();

        [DllImport("__Internal")] static extern void CardboardXR_TakePhoto(IntPtr session, int orientation);
        [DllImport("__Internal")] static extern void CardboardXR_TakeScreenshot(Color32[] pixels, int width, int height);
        [DllImport("__Internal")] static extern int CardboardXR_PhotoState();
#else
        public static void Photo(IntPtr session, int orientation) { }
        public static void Screenshot(Color32[] pixels, int width, int height) { }
        public static int State() => 3;
#endif
    }
}
