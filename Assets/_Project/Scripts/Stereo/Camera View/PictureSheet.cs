using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo
{
    // How far out each part of the camera's picture is drawn (CardboardXR/Passthrough): like one rubber sheet with the picture printed on it, pushed
    // toward the viewer where something is near. Near things keep their own depth, a little beyond their edges, and from there it slopes back
    // to the smooth depth of the room (RoomDepth). So each eye gets every part of the picture exactly once. Near things were once cut out along their edges, with
    // the room behind them filled in from elsewhere: the sensor's edges are coarse and a little late, and whatever they were off by showed as a
    // second outline beside every hand. Here only a thin strip beside a hand is stretched. It changes over a few images, so it
    // doesn't shiver with the sensor. Works on the GPU (CardboardXR/PassthroughFill), once for every image, for both eyes.
    public sealed class PictureSheet : IDisposable
    {
        const int k_ShrinkPass = 0;
        const int k_SpreadPass = 1;
        const int k_NearPass = 5;
        const int k_WidenPass = 6;
        const int k_SheetPass = 7;
        // The small picture and the room behind near things, in pixels. They're blurred, so they need no more.
        const int k_FillWidth = 192;
        const int k_FillHeight = 144;
        // The sheet: as fine as the sensor's own map, as the whole bend beside a near thing is within a few of these. Finer would need more points than a mesh has room for.
        public const int k_Width = 256;
        public const int k_Height = 192;
        // How long most of a change takes to show, in seconds: at once when something comes near, as a hand does, or its edge would move out from under its own depth and bend;
        // and slower as it goes.
        const float k_NearerSeconds = 0.008f;
        const float k_FartherSeconds = 0.12f;
        static readonly int k_CameraImageId = Shader.PropertyToID("_CameraImage");
        static readonly int k_DepthMapId = Shader.PropertyToID("_DepthMap");
        static readonly int k_DepthTransformId = Shader.PropertyToID("_DepthTransform");
        static readonly int k_SmallId = Shader.PropertyToID("_Small");
        static readonly int k_SmallSizeId = Shader.PropertyToID("_SmallSize");
        static readonly int k_UnknownId = Shader.PropertyToID("_Unknown");
        static readonly int k_RoomMapId = Shader.PropertyToID("_RoomMap");
        static readonly int k_SheetId = Shader.PropertyToID("_Sheet");
        static readonly int k_SheetSizeId = Shader.PropertyToID("_SheetSize");
        static readonly int k_NearMapId = Shader.PropertyToID("_NearMap");
        static readonly int k_WayId = Shader.PropertyToID("_Way");
        static readonly int k_PastRoomId = Shader.PropertyToID("_PastRoom");
        static readonly int k_HasPastId = Shader.PropertyToID("_HasPast");
        static readonly int k_NowToPastId = Shader.PropertyToID("_NowToPast");
        static readonly int k_FrustumId = Shader.PropertyToID("_Frustum");
        static readonly int k_PastFrustumId = Shader.PropertyToID("_PastFrustum");
        static readonly int k_EyesId = Shader.PropertyToID("_Eyes");
        static readonly int k_EdgeId = Shader.PropertyToID("_Edge");
        static readonly int k_SharesId = Shader.PropertyToID("_Shares");

        // Its own copy: DepthSteady uses settings of the same names.
        readonly Material m_Material;
        readonly RenderTexture[] m_Sheets = new RenderTexture[2];
        readonly RenderTexture m_Near;
        readonly RenderTexture m_Across;
        readonly RenderTexture m_Widened;
        CommandBuffer m_Commands;
        int m_Latest;
        bool m_HasPast;
        Matrix4x4 m_CameraToSession;
        Vector4 m_Frustum;
        float m_Time;

        // The image, small, with one over its depth in alpha; and the room behind near things, alike, if it was asked for.
        public RenderTexture Small { get; }
        public RenderTexture Fill { get; }

        // Where the middle between the eyes is from the camera, and how far they are apart, in meters: the less, the closer to things the picture can bend.
        public Vector3 Eyes { get; set; } = new(0f, 0f, -0.066f);
        public float Apart { get; set; } = 0.063f;

        // How far past its edges a near thing keeps its own depth, at unit distance.
        public float Edge { get; set; } = k_LeastEdge;
        const float k_LeastEdge = 0.011f;
        const float k_MostEdge = 0.1f;
        // And as far as a hand gets while the sensor is an image late, and most of the way again, by how quickly it crosses the view, in radians a second. The less there is of
        // it, the less of the room bends.
        const float k_LateSeconds = 1.8f / 60f;
        public static float EdgeFor(float speed) => Mathf.Min(k_LeastEdge + speed * k_LateSeconds, k_MostEdge);

        // One over how far out the picture is drawn, by the image's own coordinates.
        public RenderTexture Map => m_Sheets[m_Latest];

        // material: of the shader CardboardXR/PassthroughFill.
        public PictureSheet(Material material)
        {
            m_Material = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
            Small = Make("Picture Small", k_FillWidth, k_FillHeight, RenderTextureFormat.ARGBHalf);
            Fill = Make("Picture Behind", k_FillWidth, k_FillHeight, RenderTextureFormat.ARGBHalf);
            m_Near = Make("Picture Near", k_Width, k_Height, RenderTextureFormat.RGHalf);
            m_Across = Make("Picture Near Across", k_Width, k_Height, RenderTextureFormat.RGHalf);
            m_Widened = Make("Picture Near Widened", k_Width, k_Height, RenderTextureFormat.RGHalf);
            for (var i = 0; i < 2; i++)
                m_Sheets[i] = Make("Picture Sheet", k_Width, k_Height, RenderTextureFormat.RGHalf);
        }

        // Forgets where it was, as after a pause.
        public void Reset() => m_HasPast = false;

        // Takes an image and its depth, by the image's own coordinates. room: the smooth depth of the room (RoomDepth), or null for each place's own.
        // frustum: the image's middle and size at unit distance. unknown: one over the depth where there's none. time: in seconds. withFill: also makes Fill.
        public void Add(Texture image, Texture depth, Texture room, Vector4 frustum, Matrix4x4 cameraToSession, float unknown, float time, bool withFill = false)
        {
            var past = m_Sheets[m_Latest];
            var now = m_Sheets[m_Latest = 1 - m_Latest];
            var since = Mathf.Max(0f, time - m_Time);
            m_Material.SetTexture(k_CameraImageId, image);
            m_Material.SetTexture(k_DepthMapId, depth);
            m_Material.SetMatrix(k_DepthTransformId, Matrix4x4.identity);
            m_Material.SetVector(k_SmallSizeId, new Vector4(1f / k_FillWidth, 1f / k_FillHeight, k_FillWidth, k_FillHeight));
            m_Material.SetVector(k_SheetSizeId, new Vector4(1f / k_Width, 1f / k_Height, k_Width, k_Height));
            m_Material.SetFloat(k_UnknownId, unknown);
            m_Material.SetTexture(k_SmallId, Small);
            m_Material.SetTexture(k_RoomMapId, room != null ? room : Texture2D.blackTexture);
            m_Material.SetTexture(k_PastRoomId, past);
            m_Material.SetFloat(k_HasPastId, m_HasPast ? 1f : 0f);
            m_Material.SetMatrix(k_NowToPastId, m_CameraToSession.inverse * cameraToSession);
            m_Material.SetVector(k_FrustumId, frustum);
            m_Material.SetVector(k_PastFrustumId, m_Frustum);
            m_Material.SetVector(k_EyesId, new Vector4(Eyes.x, Eyes.y, -Eyes.z, Mathf.Max(Apart, 0.001f) / 2f));
            m_Material.SetFloat(k_EdgeId, Edge);
            m_Material.SetVector(k_SharesId, new Vector4(1f - Mathf.Exp(-since / k_NearerSeconds), 1f - Mathf.Exp(-since / k_FartherSeconds)));
            m_Commands ??= new CommandBuffer { name = "Picture Sheet" };
            m_Commands.Clear();
            Draw(Small, k_ShrinkPass);
            if (withFill)
                Draw(Fill, k_SpreadPass);
            Draw(m_Near, k_NearPass);
            Widen(m_Near, m_Across, new Vector4(1f / k_Width, 0f, frustum.z / k_Width));
            Widen(m_Across, m_Widened, new Vector4(0f, 1f / k_Height, frustum.w / k_Height));
            m_Commands.SetGlobalTexture(k_NearMapId, m_Widened);
            Draw(now, k_SheetPass);
            Graphics.ExecuteCommandBuffer(m_Commands);
            m_CameraToSession = cameraToSession;
            m_Frustum = frustum;
            m_Time = time;
            m_HasPast = true;
        }

        // way: from one place looked at to the next, and in z how far that is at unit distance.
        void Widen(RenderTexture from, RenderTexture to, Vector4 way)
        {
            m_Commands.SetGlobalTexture(k_NearMapId, from);
            m_Commands.SetGlobalVector(k_WayId, way);
            Draw(to, k_WidenPass);
        }

        void Draw(RenderTexture target, int pass)
        {
            m_Commands.SetRenderTarget(target, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Material, pass, MeshTopology.Triangles, 3);
        }

        // Has the screen's material use what the last image gave.
        public void Show(Material screen) => screen.SetTexture(k_SheetId, Map);

        static RenderTexture Make(string name, int width, int height, RenderTextureFormat format) => new(width, height, 0, format)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
        };

        static void Release(Object made)
        {
            if (made is RenderTexture texture)
                texture.Release();
            if (Application.isPlaying)
                Object.Destroy(made);
            else
                Object.DestroyImmediate(made);
        }

        public void Dispose()
        {
            foreach (var made in new Object[] { Small, Fill, m_Near, m_Across, m_Widened, m_Sheets[0], m_Sheets[1], m_Material })
            {
                if (made != null)
                    Release(made);
            }
            m_Commands?.Release();
            m_Commands = null;
        }
    }
}
