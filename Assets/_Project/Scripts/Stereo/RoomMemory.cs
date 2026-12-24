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
    // directions not seen yet are painted, or the hand would stay behind in the room.
    public class RoomMemory : MonoBehaviour
    {
        static readonly int k_CameraImageId = Shader.PropertyToID("_CameraImage");
        static readonly int k_SessionToCameraId = Shader.PropertyToID("_SessionToCamera");
        static readonly int k_FrustumId = Shader.PropertyToID("_Frustum");
        static readonly int k_SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int k_DstBlendId = Shader.PropertyToID("_DstBlend");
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
        Material m_Paint;
        CommandBuffer m_Commands;
        float m_NextPaint;

        void Awake() => m_Surround.enabled = false;

        void OnDestroy()
        {
            if (m_Map != null)
            {
                m_Map.Release();
                Destroy(m_Map);
            }
            if (m_Paint != null)
                Destroy(m_Paint);
            m_Commands?.Release();
        }

        // From the eyes to where the camera's images are taken from, in the head's axes: the directions are from there.
        public Vector3 HeadToCamera { get; set; }

        // How far away it seems to eyes that are apart, in meters: far enough to be the room behind.
        public void SetDistance(float meters) => m_Surround.transform.localScale = Vector3.one * (2f * meters);

        public void Show(bool shown)
        {
            if (shown)
                EnsureMap();
            m_Surround.enabled = shown;
        }

        // Paints the image, seen by a camera with this rotation in session space and this frustum at
        // unit distance (its center, then its size).
        public void Paint(Texture image, Quaternion cameraRotation, Vector2 center, Vector2 size, bool onlyUnseen)
        {
            if (Time.unscaledTime < m_NextPaint || size.x <= 0f || size.y <= 0f)
                return;
            m_NextPaint = Time.unscaledTime + k_PaintSeconds;
            EnsureMap();
            m_Paint.SetTexture(k_CameraImageId, image);
            m_Paint.SetMatrix(k_SessionToCameraId, Matrix4x4.Rotate(Quaternion.Inverse(cameraRotation)));
            m_Paint.SetVector(k_FrustumId, new Vector4(center.x, center.y, size.x, size.y));
            // The map holds premultiplied color, and in alpha how much has been seen. New over old,
            // or new under old.
            m_Paint.SetFloat(k_SrcBlendId, (float)(onlyUnseen ? BlendMode.OneMinusDstAlpha : BlendMode.One));
            m_Paint.SetFloat(k_DstBlendId, (float)(onlyUnseen ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m_Commands.Clear();
            m_Commands.SetRenderTarget(m_Map);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Paint, 0, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        void EnsureMap()
        {
            if (m_Paint == null)
                m_Paint = new Material(m_PaintMaterial) { name = "Room Memory Paint" };
            m_Commands ??= new CommandBuffer { name = "Room Memory" };
            if (m_Map != null && m_Map.IsCreated())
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
                m_Surround.material.mainTexture = m_Map;
            }
            // New, or lost while the app was in the background: nothing has been seen.
            m_Map.Create();
            m_Commands.Clear();
            m_Commands.SetRenderTarget(m_Map);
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
