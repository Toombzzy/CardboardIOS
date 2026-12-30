using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos.Video
{
    // The surface a 360 or 180 video is drawn on: a large sphere, or its front half, around the
    // viewer, textured from the inside. A 3D video gets one per eye, each on a layer only that eye's
    // camera draws (StereoRig.LeftEyeOnlyLayer and RightEyeOnlyLayer) and showing that eye's part
    // of the frame. It stays centered on the head, turning with nothing, so moving the phone never
    // shows the video as a ball around you: only turning looks around. While a video shows, the
    // whole sphere is clickable (Clicked), for toggling the controls with a tap anywhere.
    public class VideoSphere : MonoBehaviour
    {
        const int k_Rings = 48;
        const int k_Segments = 96;

        [Tooltip("An unlit material whose main texture the video is drawn into. Copied for each eye.")]
        [SerializeField] Material m_Material;
        [Tooltip("Meters. Beyond anything else drawn in the demo, such as its panels, and within the gaze's reach " +
                 "(GazePointer's max distance, 20 m) so a tap on it registers.")]
        [SerializeField] float m_Radius = 15f;

        readonly MeshRenderer[] m_Eyes = new MeshRenderer[2];
        readonly Material[] m_Materials = new Material[2];
        Mesh m_Full;
        Mesh m_Half;
        GameObject m_ClickSurface;
        Texture m_Picture;
        Mesh m_Mesh;
        static readonly int k_NearId = Shader.PropertyToID("_Near");
        bool m_IsAround;
        UnityEngine.Rendering.CommandBuffer m_Commands;

        // A tap or pinch with the gaze on the video, rather than on a panel.
        public event Action Clicked;

        void Awake()
        {
            m_Full = BuildMesh(Projection.Full360, m_Radius);
            m_Half = BuildMesh(Projection.Half180, m_Radius);
            var shader = Resources.Load<Shader>("VideoAround");
            for (var eye = 0; eye < 2; eye++)
            {
                var eyeObject = new GameObject(eye == 0 ? "Left Eye" : "Right Eye");
                eyeObject.transform.SetParent(transform, false);
                eyeObject.AddComponent<MeshFilter>();
                m_Eyes[eye] = eyeObject.AddComponent<MeshRenderer>();
                m_Eyes[eye].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m_Eyes[eye].receiveShadows = false;
                m_Materials[eye] = new Material(m_Material) { name = $"Video {eyeObject.name}" };
                if (shader != null)
                    m_Materials[eye].shader = shader;
                m_Eyes[eye].sharedMaterial = m_Materials[eye];
                eyeObject.SetActive(false);
            }

            // Always the whole sphere, so a tap anywhere counts, even outside a 180 video. It faces
            // inward, which is the side the gaze's ray meets.
            m_ClickSurface = new GameObject("Click Surface");
            m_ClickSurface.transform.SetParent(transform, false);
            m_ClickSurface.AddComponent<MeshCollider>().sharedMesh = m_Full;
            m_ClickSurface.AddComponent<ClickRelay>().Clicked += () => Clicked?.Invoke();
            m_ClickSurface.SetActive(false);
        }

        void OnDestroy()
        {
            foreach (var material in m_Materials)
                Destroy(material);
            m_Commands?.Release();
            Destroy(m_Full);
            Destroy(m_Half);
        }

        void LateUpdate()
        {
            // The user's Full screen size, as it's changed. In a window it's as filmed.
            foreach (var material in m_Materials)
                material.SetFloat(k_NearId, m_IsAround ? Stereo.VisionSettings.VideoSize.Value / 100f : 1f);
            var core = CoreServices.Instance;
            if (core != null)
                transform.SetPositionAndRotation(core.Head.position, Quaternion.identity);
        }

        // Shows the texture in the format, or hides the sphere for null. Not around the user, it's only there for DrawView.
        public void Show(Texture texture, VideoFormat format, bool around)
        {
            var picture = texture;
            m_Picture = picture;
            m_Mesh = format.Projection == Projection.Full360 ? m_Full : m_Half;
            if (!around)
            {
                texture = null;
                SetPicture(0, picture, format);
            }
            m_IsAround = around;
            m_ClickSurface.SetActive(texture != null);
            for (var eye = 0; eye < 2; eye++)
            {
                var shown = texture != null && (eye == 0 || format.IsStereo);
                m_Eyes[eye].gameObject.SetActive(shown);
                if (!shown)
                    continue;
                // A 2D video is on the ordinary layer, for both eyes; a 3D one gives each eye its own.
                m_Eyes[eye].gameObject.layer = !format.IsStereo ? 0
                    : eye == 0 ? Stereo.StereoRig.LeftEyeOnlyLayer : Stereo.StereoRig.RightEyeOnlyLayer;
                m_Eyes[eye].GetComponent<MeshFilter>().sharedMesh = format.Projection == Projection.Full360 ? m_Full : m_Half;
                SetPicture(eye, texture, format);
            }
        }

        void SetPicture(int eye, Texture texture, VideoFormat format)
        {
            var rect = format.EyeRect(eye);
            m_Materials[eye].mainTexture = texture;
            m_Materials[eye].mainTextureScale = rect.size;
            m_Materials[eye].mainTextureOffset = rect.position;
        }

        // How much of the video a window shows, from its bottom to its top, in degrees.
        public const float k_ViewHeight = 55f;

        // Where a window looks in the video: further the way the head is turned from the window's middle than it's turned, so all
        // that's around can be reached without looking away from the window. Public, for testing.
        public static Quaternion ViewFrom(Vector3 headForward, Quaternion window, Projection projection)
        {
            var from = Quaternion.Inverse(window) * headForward;
            var yaw = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg * k_Turn;
            var pitch = Mathf.Asin(Mathf.Clamp(from.y, -1f, 1f)) * Mathf.Rad2Deg * k_Turn;
            if (projection == Projection.Half180)
                yaw = Mathf.Clamp(yaw, -45f, 45f);
            return Quaternion.Euler(-Mathf.Clamp(pitch, -60f, 60f), yaw, 0f);
        }

        const float k_Turn = 3f;

        // Draws what's seen that way into a flat picture. The left eye's, for a 3D video.
        public void DrawView(RenderTexture target, Quaternion view)
        {
            m_Commands ??= new UnityEngine.Rendering.CommandBuffer { name = "Video Window" };
            m_Commands.Clear();
            m_Commands.SetRenderTarget(target);
            m_Commands.ClearRenderTarget(true, true, Color.black);
            if (m_Picture != null)
            {
                m_Commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Rotate(Quaternion.Inverse(view)),
                    Matrix4x4.Perspective(k_ViewHeight, target.width / (float)target.height, 0.1f, m_Radius * 2f));
                m_Commands.DrawMesh(m_Mesh, Matrix4x4.identity, m_Materials[0], 0, 0);
            }
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        // The texture coordinate for a direction given as longitude (0 ahead, positive to the right)
        // and latitude (positive up), in radians. Equirectangular: across is longitude and up is
        // latitude, with straight ahead in the middle of the frame. A 180 video spans only the
        // front half.
        public static Vector2 Uv(float longitude, float latitude, Projection projection)
        {
            var span = projection == Projection.Full360 ? 2f * Mathf.PI : Mathf.PI;
            return new Vector2(0.5f + longitude / span, 0.5f + latitude / Mathf.PI);
        }

        public static Vector3 Direction(float longitude, float latitude) =>
            new(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Cos(longitude));

        // A sphere or its front half, facing inward. The seam repeats its column of vertices so the
        // texture doesn't wrap backwards across one strip.
        public static Mesh BuildMesh(Projection projection, float radius)
        {
            var half = projection == Projection.Half180;
            var segments = half ? k_Segments / 2 : k_Segments;
            var span = half ? Mathf.PI : 2f * Mathf.PI;
            var vertices = new Vector3[(k_Rings + 1) * (segments + 1)];
            var uvs = new Vector2[vertices.Length];
            for (var ring = 0; ring <= k_Rings; ring++)
            {
                var latitude = -Mathf.PI / 2f + Mathf.PI * ring / k_Rings;
                for (var segment = 0; segment <= segments; segment++)
                {
                    var longitude = -span / 2f + span * segment / segments;
                    var index = ring * (segments + 1) + segment;
                    vertices[index] = Direction(longitude, latitude) * radius;
                    uvs[index] = Uv(longitude, latitude, projection);
                }
            }

            var triangles = new int[k_Rings * segments * 6];
            var t = 0;
            for (var ring = 0; ring < k_Rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var a = ring * (segments + 1) + segment;
                    var b = a + segments + 1;
                    // Clockwise as seen from the center, which Unity draws as the front.
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }

            var mesh = new Mesh
            {
                name = half ? "Video Hemisphere" : "Video Sphere",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = vertices,
                uv = uvs,
                triangles = triangles,
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // Passes a gaze click on this collider to whoever listens.
    public class ClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public event Action Clicked;

        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
    }
}
