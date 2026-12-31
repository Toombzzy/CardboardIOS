using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // Sets the phone's volume by a thumbs up in 6DoF (ThumbVolume), and shows it beside the hand as a wheel that empties, with
    // the volume in its middle. YouTube's player covers what Unity draws, so YouTubeDemo has it draw the wheel itself.
    // CoreServices makes it. Logs [Volume].
    [DefaultExecutionOrder(70)]
    public class VolumeGesture : MonoBehaviour
    {
        // The wheel's size and how far from the middle of the hand it is, to the right and up, in meters.
        public const float k_Radius = 0.028f;
        const float k_Aside = 0.1f;
        const float k_Above = 0.04f;
        // Not so far aside that the lenses hide it: its share of its distance ahead.
        const float k_WidestAside = 0.45f;
        // It stays for a moment after, with the volume the phone really has.
        const float k_StaySeconds = 1f;
        const float k_SmallestStep = 0.01f;
        // Turning the thumb swings the wrist about, which isn't the hand leaving, in meters a second.
        const float k_Leaving = 0.8f;
        // In canvas units.
        const float k_Size = 100f;
        static readonly Color k_Full = new(0.36f, 0.86f, 0.36f);
        static readonly Color k_Low = new(1f, 0.55f, 0.2f);
        static readonly Color k_Back = new(0.07f, 0.08f, 0.09f, 0.85f);
        static readonly Color k_Empty = new(0.3f, 0.32f, 0.34f, 0.9f);

        readonly ThumbVolume m_Thumb = new();
        readonly HandPose m_Pose = new();
        // How sure of a thumbs up is enough once it's on.
        const float k_StillSure = 0.4f;
        int m_PoseResult = -1;
        CoreServices m_Core;
        RectTransform m_Wheel;
        Image m_Ring;
        TMP_Text m_Number;
        float m_Sent;
        float m_ShownUntil = float.NegativeInfinity;
        int m_Percent = -1;

        public bool IsShown { get; private set; }
        // From 0 to 1, and where the wheel is in the world.
        public float Level { get; private set; }
        public Vector3 Place { get; private set; }

        public void Initialize(CoreServices core) => m_Core = core;

        void LateUpdate()
        {
            var tracker = m_Core.HandTracker;
            var eyes = m_Core.Fusion.TrueEyes;
            var guard = m_Core.HandRig.Guard;
            float? shown = null;
            if (PhoneVolume.Supported && VisionSettings.VolumeByThumb.On && tracker != null && tracker.isActiveAndEnabled && tracker.IsTracking &&
                !GestureGuard.Framing && (m_Thumb.IsOn || m_Core.HandRig.IsUsersHand && !guard.IsOpenBack && !m_Core.HandRig.IsPinching))
            {
                ReadPose(tracker);
                // To begin, nothing the whole hand plainly isn't. Later only an open hand ends it.
                if (Mathf.Max(m_Pose.OpenPalm, m_Thumb.IsOn ? 0f : m_Pose.Pinch) < HandPose.k_Sure)
                {
                    var sure = m_Pose.Thumb > (m_Thumb.IsOn ? k_StillSure : HandPose.k_Sure);
                    var seen = new ThumbVolume.Seen(tracker.OnScreen(2, HandGeometry.ThumbTip), ThumbVolume.Seen.UpFor(m_Core.Head.rotation),
                        tracker.PalmOnScreen);
                    shown = ThumbVolume.Read(tracker.Joints, eyes, m_Thumb.IsOn || sure, sure, seen);
                }
            }
            var wasOn = m_Thumb.IsOn;
            // A fist from behind can pass for an open hand by its joints, which are a guess there, but not by its whole pose.
            var stopped = wasOn && guard.IsOpenBack && m_Pose.Thumb < k_StillSure;
            if (stopped)
                m_Thumb.Cancel();
            if (stopped || m_Thumb.Update(shown, wasOn ? 0f : PhoneVolume.Level, Time.unscaledDeltaTime,
                    wasOn ? guard.Speed > k_Leaving : guard.IsMoving))
            {
                if (!wasOn)
                    m_Sent = m_Thumb.Level;
                Level = m_Thumb.Level;
                if (Mathf.Abs(Level - m_Sent) >= k_SmallestStep || !m_Thumb.IsOn || Level is 0f or 1f && Level != m_Sent)
                {
                    m_Sent = Level;
                    PhoneVolume.Level = Level;
                }
                m_ShownUntil = Time.unscaledTime + k_StaySeconds;
                if (!m_Thumb.IsOn)
                    Debug.Log($"[Volume] Set to {Level:P0} by a thumbs up");
            }
            else if (IsShown && Time.unscaledTime > m_ShownUntil - k_StaySeconds / 2f)
            {
                var real = PhoneVolume.Level;
                if (Mathf.Abs(real - Level) > 0.07f)
                    Debug.LogWarning($"[Volume] The phone is at {real:P0}, not {Level:P0}");
                Level = real;
            }

            IsShown = Time.unscaledTime < m_ShownUntil;
            if (shown.HasValue && IsShown)
                Place = Beside(tracker.Joints[9], eyes, m_Core.Head.rotation);
            Show();
        }

        // The hand's whole pose: a thumbs up by that needn't be as exact.
        void ReadPose(HandTracker tracker)
        {
            if (tracker.ResultCount != m_PoseResult)
            {
                m_PoseResult = tracker.ResultCount;
                m_Pose.Read(tracker.ImageLandmarks);
            }
        }

        // Beside a hand, as the user sees it. Public, for testing.
        public static Vector3 Beside(Vector3 hand, Vector3 eyes, Quaternion head)
        {
            var seen = Quaternion.Inverse(head) * (hand - eyes);
            seen.x = Mathf.Min(seen.x + k_Aside, Mathf.Max(seen.x, k_WidestAside * seen.z));
            seen.y += k_Above;
            return eyes + head * seen;
        }

        void Show()
        {
            if (m_Wheel == null)
            {
                if (!IsShown)
                    return;
                Build();
            }
            if (m_Wheel.gameObject.activeSelf != IsShown)
                m_Wheel.gameObject.SetActive(IsShown);
            if (!IsShown)
                return;
            m_Wheel.SetPositionAndRotation(Place, Quaternion.LookRotation(Place - m_Core.Head.position, m_Core.Head.up));
            m_Ring.fillAmount = Level;
            m_Ring.color = Level < 0.2f ? k_Low : k_Full;
            var percent = Mathf.RoundToInt(Level * 100f);
            if (percent == m_Percent)
                return;
            m_Percent = percent;
            m_Number.text = percent.ToString();
        }

        void Build()
        {
            var wheel = new GameObject("Volume Wheel", typeof(RectTransform), typeof(Canvas));
            wheel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            m_Wheel = (RectTransform)wheel.transform;
            m_Wheel.SetParent(transform, false);
            m_Wheel.sizeDelta = new Vector2(k_Size, k_Size);
            m_Wheel.localScale = Vector3.one * (2f * k_Radius / k_Size);
            Disc("Edge", 1f, k_Back);
            Disc("Empty", 0.9f, k_Empty);
            m_Ring = Disc("Volume", 0.9f, k_Full);
            m_Ring.type = Image.Type.Filled;
            m_Ring.fillMethod = Image.FillMethod.Radial360;
            m_Ring.fillOrigin = (int)Image.Origin360.Top;
            m_Ring.fillClockwise = true;
            Disc("Middle", 0.62f, new Color(k_Back.r, k_Back.g, k_Back.b, 1f));
            m_Number = M3.Text("Number", m_Wheel, "", M3Theme.Type.LabelLarge, Vector2.zero, new Vector2(k_Size, 40f), Color.white);
            m_Number.fontSize = 28f;
        }

        Image Disc(string part, float share, Color color) =>
            M3.Surface(part, m_Wheel, Vector2.zero, Vector2.one * (k_Size * share), color, k_Size * share / 2f);
    }
}
