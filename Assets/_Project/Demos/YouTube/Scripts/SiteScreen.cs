using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos.YouTube
{
    // YouTube's site as a picture on the panel. A pinch presses what's looked at; pinching and moving
    // the hand up or down pulls the page along, as a finger would. So does pointing at its lower half and swiping
    // (FingerScroll). A screen tap presses too.
    // A game controller steps from link to link, which the page rings itself (site.txt).
    [RequireComponent(typeof(RawImage))]
    public class SiteScreen : MonoBehaviour, IPointerClickHandler, IFocusArea
    {
        // How far the hand moves before it's scrolling rather than pressing, and to scroll one view, in meters.
        public const float k_DragMeters = 0.025f;
        public const float k_MetersPerView = 0.2f;

        Transform m_Eyes;
        RawImage m_Image;
        Texture2D m_Texture;
        byte[] m_Pixels;
        Vector2 m_PressedAt;
        bool m_Pressed;
        bool m_Scrolling;
        Vector3 m_From;
        float m_Sent;
        readonly FingerScroll m_Finger = new();
        float m_Unsent;
        // A game controller is choosing on the page, and which way it last went.
        bool m_Choosing;
        Vector2 m_Way;

        public void Initialize(Transform eyes)
        {
            m_Eyes = eyes;
            m_Image = GetComponent<RawImage>();
            m_Image.color = new Color(0.06f, 0.06f, 0.06f);
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                Destroy(m_Texture);
        }

        // The picture is only taken now and then while another app is in use.
        public bool IsInUse { get; set; } = true;
        // And not at all while its own app rests.
        public bool IsAsleep { get; set; }
        const float k_BackgroundSeconds = 1f;
        float m_NextPicture;

        // Takes the site's latest picture, if there's a new one.
        void Update()
        {
            if (IsAsleep || !IsInUse && Time.unscaledTime < m_NextPicture)
                return;
            m_NextPicture = Time.unscaledTime + k_BackgroundSeconds;
            m_Pixels ??= new byte[YouTubeNative.k_PictureWidth * YouTubeNative.k_PictureHeight * 4];
            if (!YouTubeNative.SitePicture(m_Pixels))
                return;
            if (m_Texture == null)
            {
                m_Texture = new Texture2D(YouTubeNative.k_PictureWidth, YouTubeNative.k_PictureHeight, TextureFormat.RGBA32, false)
                {
                    name = "YouTube Site",
                    wrapMode = TextureWrapMode.Clamp,
                };
                m_Image.texture = m_Texture;
                m_Image.color = Color.white;
                // Its top row comes first, where Unity's textures start at the bottom.
                m_Image.uvRect = new Rect(0f, 1f, 1f, -1f);
            }
            m_Texture.LoadRawTextureData(m_Pixels);
            m_Texture.Apply(false);
        }

        void OnDisable()
        {
            m_Pressed = false;
            m_Finger.Reset();
        }

        // Whether a finger is scrolling the page, which a pinch mustn't press then.
        public bool IsSwiped => m_Finger.IsBusy;

        // Each frame, with the hand's joints in the room, or null without a hand or while it pinches. The finger is where it's
        // seen on the page.
        public void Point(System.Collections.Generic.IReadOnlyList<Vector3> joints)
        {
            float? at = null;
            if (!m_Pressed && FingerScroll.IsPointing(joints))
            {
                var tip = joints[Hands.HandGeometry.IndexTip];
                // A swipe can run past the page's top or bottom, but not its sides.
                if (TryPoint((RectTransform)transform, new Ray(m_Eyes.position, tip - m_Eyes.position), out var on) || on.x is > 0f and < 1f)
                    at = on.y;
            }
            m_Unsent += m_Finger.Update(at, Time.unscaledDeltaTime);
            if (Mathf.Abs(m_Unsent) < 0.002f)
                return;
            YouTubeNative.SiteScroll(m_Unsent, false);
            m_Unsent = 0f;
        }

        public void EnterFocus(Vector2 direction)
        {
            m_Choosing = true;
            YouTubeNative.TakeSiteEdge();
            StepFocus(direction);
        }

        public void StepFocus(Vector2 direction)
        {
            m_Way = direction;
            YouTubeNative.SiteStep(Mathf.RoundToInt(direction.x), -Mathf.RoundToInt(direction.y));
        }

        public void LeaveFocus()
        {
            m_Choosing = false;
            YouTubeNative.SiteStep(0, 0);
        }

        public bool TryTakeWayOut(out Vector2 direction)
        {
            direction = m_Way;
            return YouTubeNative.TakeSiteEdge();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TryLookedAt(out var at))
                YouTubeNative.SiteTap(at);
        }

        // A game controller's press, on the link it has stepped to: false if it's on none, and the head aims.
        public bool TryPressChosen()
        {
            if (m_Choosing)
                YouTubeNative.SitePress();
            return m_Choosing;
        }

        // A pinch began here. hand is where, in the room, or null if the camera only saw that it did.
        public void Begin(Vector3? hand)
        {
            if (!TryLookedAt(out m_PressedAt))
                return;
            if (hand == null)
            {
                YouTubeNative.SiteTap(m_PressedAt);
                return;
            }
            m_Pressed = true;
            m_Scrolling = false;
            m_From = hand.Value;
            m_Sent = 0f;
        }

        // The pinching hand moved.
        public void Move(Vector3 hand)
        {
            if (!m_Pressed)
                return;
            var up = Vector3.Dot(hand - m_From, m_Eyes.up);
            if (!m_Scrolling && Mathf.Abs(up) < k_DragMeters)
                return;
            m_Scrolling = true;
            var share = up / k_MetersPerView;
            if (Mathf.Abs(share - m_Sent) < 0.004f)
                return;
            YouTubeNative.SiteScroll(share - m_Sent, false);
            m_Sent = share;
        }

        public void End()
        {
            if (m_Pressed && !m_Scrolling)
                YouTubeNative.SiteTap(m_PressedAt);
            m_Pressed = false;
        }

        bool TryLookedAt(out Vector2 at) => TryPoint((RectTransform)transform, new Ray(m_Eyes.position, m_Eyes.forward), out at);

        // Where a ray meets the picture, as shares of it from the top left. Pure, for testing.
        public static bool TryPoint(RectTransform picture, Ray ray, out Vector2 at)
        {
            at = default;
            if (!new Plane(picture.forward, picture.position).Raycast(ray, out var distance))
                return false;
            var rect = picture.rect;
            var local = picture.InverseTransformPoint(ray.GetPoint(distance));
            at = new Vector2((local.x - rect.xMin) / rect.width, (rect.yMax - local.y) / rect.height);
            return at.x is >= 0f and <= 1f && at.y is >= 0f and <= 1f;
        }
    }
}
