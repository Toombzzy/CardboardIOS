using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // Passthrough all around, though the camera sees only part of the view: remembers what the
    // camera has already seen in each direction and shows it around the live image, so turning the
    // head fills the room in and there's no dark border where the camera has looked. The memory is
    // a map of directions (an equirectangular texture, in AR session space). PassthroughController
    // paints each camera image into it and draws the live image over it.
    // It keeps directions, not distances, so it's right for a turning head and drifts for near
    // things when the user walks; looking that way again repaints it. While a hand is tracked only
    // directions not seen yet are painted, or the hand would stay behind in the room. Where depth is measured
    // the hand is told apart by that instead, tracked or not, and everything around it is painted. The
    // By default none of it shows around the image: what's there is then the edge of the live picture, blurred and fading (ShowLive), as an old
    // picture of the room beside the live one looked like frames left behind. Behind near things it's still used, but only what was
    // seen from about where the camera is now (KeepNear). The
    // passthrough screen then takes from here what the hand hides from the camera but not from an eye. Other near things are remembered
    // like the room, with how near they were (NearMap), as they'd otherwise be shown a second time behind themselves.
    public class RoomMemory : MonoBehaviour
    {
        static readonly int k_CameraImageId = Shader.PropertyToID("_CameraImage");
        static readonly int k_SessionToCameraId = Shader.PropertyToID("_SessionToCamera");
        static readonly int k_FrustumId = Shader.PropertyToID("_Frustum");
        static readonly int k_SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int k_DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int k_SmallId = Shader.PropertyToID("_Small");
        static readonly int k_BehindId = Shader.PropertyToID("_Behind");
        static readonly int k_HandStepId = Shader.PropertyToID("_HandStep");
        static readonly int k_AroundId = Shader.PropertyToID("_Around");
        // Enough to look continuous as the head turns, at a third of the camera's rate.
        const float k_PaintSeconds = 1f / 20f;

        [Tooltip("The surrounding shape the memory is drawn on, a cube around the eyes.")]
        [SerializeField] Renderer m_Surround;
        [Tooltip("Paints a camera image into the memory (CardboardXR/RoomMemoryPaint).")]
        [SerializeField] Material m_PaintMaterial;
        [Tooltip("The eyes, which the surround stays centered on.")]
        [SerializeField] Transform m_Head;
        [SerializeField] int m_Width = 2048;

        RenderTexture m_Map;
        RenderTexture m_NearMap;
        RenderTargetIdentifier[] m_Maps;
        Material m_Paint;
        Material m_PaintAround;
        CommandBuffer m_Commands;
        float m_NextPaint;

        // Walking this far, in meters, puts what's remembered in the wrong direction.
        const float k_WalkedAway = 0.12f;
        static readonly int k_LiveId = Shader.PropertyToID("_Live");
        static readonly int k_LiveImageId = Shader.PropertyToID("_LiveImage");
        static readonly int k_LiveFrustumId = Shader.PropertyToID("_LiveFrustum");
        static readonly int k_LiveSessionToCameraId = Shader.PropertyToID("_SessionToCamera");
        bool m_ShowsPast;
        Vector3 m_SeenFrom;
        bool m_IsEmpty = true;

        void Awake() => m_Surround.enabled = false;

        void OnDestroy()
        {
            foreach (var map in new[] { m_Map, m_NearMap })
            {
                if (map == null)
                    continue;
                map.Release();
                Destroy(map);
            }
            if (m_Paint != null)
                Destroy(m_Paint);
            if (m_PaintAround != null)
                Destroy(m_PaintAround);
            m_Commands?.Release();
        }

        // From the eyes to where the camera's images are taken from, in the head's axes: the directions are from there.
        public Vector3 HeadToCamera { get; set; }

        // What's been seen, by direction from the camera in session space, or null before anything was.
        public Texture Map => m_Map;

        // How near each of those was, as CardboardXR/RoomMemoryPaint has it.
        public Texture NearMap => m_NearMap;

        // How far away it seems to eyes that are apart, in meters: far enough to be the room behind.
        public void SetDistance(float meters) => m_Surround.transform.localScale = Vector3.one * (2f * meters);

        // past: with what was seen earlier, rather than the live picture's own colors.
        public void Show(bool shown, bool past)
        {
            if (shown)
                EnsureMap();
            // From before it was turned off, or walked about in.
            if (shown && !past)
                Forget();
            m_ShowsPast = past;
            m_Surround.enabled = shown;
            m_Surround.sharedMaterial.SetFloat(k_LiveId, past ? 0f : 1f);
        }

        // The image the colors around it come from, small or not, or null for none; its camera's rotation in session space, and frustum.
        public void ShowLive(Texture image, Quaternion cameraRotation, Vector4 frustum)
        {
            if (m_ShowsPast || !m_Surround.enabled)
                return;
            var material = m_Surround.sharedMaterial;
            material.SetTexture(k_LiveImageId, image != null ? image : Texture2D.blackTexture);
            material.SetVector(k_LiveFrustumId, frustum);
            material.SetMatrix(k_LiveSessionToCameraId, Matrix4x4.Rotate(Quaternion.Inverse(cameraRotation)));
        }

        // What there is to show behind near things, or null while nothing's been seen from here.
        public Texture Behind => m_IsEmpty ? null : m_Map;

        // Before an image taken from here, in session space, is painted: forgets what was seen from elsewhere, unless that's to be shown.
        public void KeepNear(Vector3 camera)
        {
            if (m_ShowsPast)
                return;
            if (m_IsEmpty)
                m_SeenFrom = camera;
            else if (IsElsewhere(m_SeenFrom, camera))
                Forget();
        }

        // Public, for testing.
        public static bool IsElsewhere(Vector3 seenFrom, Vector3 camera) => (camera - seenFrom).sqrMagnitude > k_WalkedAway * k_WalkedAway;

        void Forget()
        {
            if (m_IsEmpty || m_Map == null)
                return;
            m_IsEmpty = true;
            // The next image goes in at once.
            m_NextPaint = 0f;
            Clear();
        }

        // Paints the image, seen by a camera with this rotation in session space and this frustum at
        // unit distance (its center, then its size). small and behind are the image's depth and the room behind near
        // things (CardboardXR/PassthroughFill), and handStep how much nearer a hand is, in one over the depth; 0 without.
        public void Paint(Texture image, Quaternion cameraRotation, Vector2 center, Vector2 size, bool onlyUnseen,
            Texture small = null, Texture behind = null, float handStep = 0f)
        {
            if (Time.unscaledTime < m_NextPaint || size.x <= 0f || size.y <= 0f)
                return;
            m_NextPaint = Time.unscaledTime + k_PaintSeconds;
            EnsureMap();
            m_IsEmpty = false;
            if (small == null || behind == null)
                handStep = 0f;
            m_Commands.Clear();
            m_Commands.SetRenderTarget(m_Maps, m_Map);
            Draw(m_Paint, onlyUnseen, false);
            // Nothing has been seen behind the hand yet in some places: the colors around it, until something is.
            if (handStep > 0f)
                Draw(m_PaintAround, true, true);
            Graphics.ExecuteCommandBuffer(m_Commands);

            void Draw(Material paint, bool under, bool around)
            {
                paint.SetTexture(k_CameraImageId, image);
                paint.SetMatrix(k_SessionToCameraId, Matrix4x4.Rotate(Quaternion.Inverse(cameraRotation)));
                paint.SetVector(k_FrustumId, new Vector4(center.x, center.y, size.x, size.y));
                paint.SetTexture(k_SmallId, small);
                paint.SetTexture(k_BehindId, behind);
                paint.SetFloat(k_HandStepId, handStep);
                paint.SetFloat(k_AroundId, around ? 1f : 0f);
                // The map holds premultiplied color, and in alpha how much has been seen. New over old,
                // or new under old.
                paint.SetFloat(k_SrcBlendId, (float)(under ? BlendMode.OneMinusDstAlpha : BlendMode.One));
                paint.SetFloat(k_DstBlendId, (float)(under ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                m_Commands.DrawProcedural(Matrix4x4.identity, paint, 0, MeshTopology.Triangles, 3);
            }
        }

        void EnsureMap()
        {
            if (m_Paint == null)
                m_Paint = new Material(m_PaintMaterial) { name = "Room Memory Paint" };
            if (m_PaintAround == null)
                m_PaintAround = new Material(m_PaintMaterial) { name = "Room Memory Paint Around" };
            m_Commands ??= new CommandBuffer { name = "Room Memory" };
            if (m_Map != null && m_Map.IsCreated() && m_NearMap.IsCreated())
                return;
            if (m_Map == null)
            {
                m_Map = new RenderTexture(m_Width, m_Width / 2, 0)
                {
                    name = "Room Memory",
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                m_NearMap = new RenderTexture(m_Width, m_Width / 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Room Memory Nearness",
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                m_Maps = new RenderTargetIdentifier[] { m_Map, m_NearMap };
                m_Surround.sharedMaterial.mainTexture = m_Map;
            }
            // New, or lost while the app was in the background: nothing has been seen.
            m_Map.Create();
            m_NearMap.Create();
            m_IsEmpty = true;
            Clear();
        }

        void Clear()
        {
            m_Commands.Clear();
            m_Commands.SetRenderTarget(m_Maps, m_Map);
            m_Commands.ClearRenderTarget(false, true, Color.clear);
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        void LateUpdate()
        {
            // The surround is a child of the camera's parent, so its axes are the session's.
            if (m_Surround.enabled)
                m_Surround.transform.position = m_Head.TransformPoint(HeadToCamera);
        }
    }
}
