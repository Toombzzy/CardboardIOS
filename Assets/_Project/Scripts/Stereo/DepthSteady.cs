using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo
{
    // Steadies the depth sensor's map from image to image. By itself every one is a little different, by a percent or so, and the
    // room drawn at it shimmers. Here each place is found again in the map before, by how the camera has moved since, and where the two
    // agree they're averaged, over up to a dozen images. Where they don't, something moved, such as a hand, and the new one
    // counts at once: ARKit's own smoothing lags there. Works on the GPU (CardboardXR/PassthroughFill, Steady).
    public sealed class DepthSteady : IDisposable
    {
        const int k_Pass = 2;
        static readonly int k_DepthMapId = Shader.PropertyToID("_DepthMap");
        static readonly int k_DepthTransformId = Shader.PropertyToID("_DepthTransform");
        static readonly int k_FrustumId = Shader.PropertyToID("_Frustum");
        static readonly int k_PastFrustumId = Shader.PropertyToID("_PastFrustum");
        static readonly int k_PastId = Shader.PropertyToID("_Past");
        static readonly int k_PastSizeId = Shader.PropertyToID("_PastSize");
        static readonly int k_NowToPastId = Shader.PropertyToID("_NowToPast");
        static readonly int k_HasPastId = Shader.PropertyToID("_HasPast");

        readonly Material m_Material;
        readonly RenderTexture[] m_Maps = new RenderTexture[2];
        CommandBuffer m_Commands;
        int m_Latest;
        bool m_HasPast;
        Matrix4x4 m_CameraToSession;
        Vector4 m_Frustum;

        // material: of the shader CardboardXR/PassthroughFill.
        public DepthSteady(Material material) => m_Material = material;

        // Forgets what it has seen, as after a pause.
        public void Reset() => m_HasPast = false;

        // Adds an image's depth, in meters along the camera's axis, which imageToDepth takes the image's coordinates to. frustum: the image's
        // middle and size at unit distance. Gives the steady depth in red, by the image's own coordinates.
        public RenderTexture Add(Texture depth, Matrix4x4 imageToDepth, Vector4 frustum, Matrix4x4 cameraToSession)
        {
            if (m_Maps[0] == null || m_Maps[0].width != depth.width || m_Maps[0].height != depth.height)
            {
                Release();
                for (var i = 0; i < 2; i++)
                    m_Maps[i] = new RenderTexture(depth.width, depth.height, 0, RenderTextureFormat.RGFloat)
                    {
                        name = "Steady Depth",
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                    };
            }
            var past = m_Maps[m_Latest];
            var now = m_Maps[m_Latest = 1 - m_Latest];
            m_Material.SetTexture(k_DepthMapId, depth);
            m_Material.SetMatrix(k_DepthTransformId, imageToDepth);
            m_Material.SetVector(k_FrustumId, frustum);
            m_Material.SetVector(k_PastFrustumId, m_Frustum);
            m_Material.SetTexture(k_PastId, past);
            m_Material.SetVector(k_PastSizeId, new Vector4(1f / past.width, 1f / past.height, past.width, past.height));
            m_Material.SetMatrix(k_NowToPastId, m_CameraToSession.inverse * cameraToSession);
            m_Material.SetFloat(k_HasPastId, m_HasPast ? 1f : 0f);
            m_Commands ??= new CommandBuffer { name = "Steady Depth" };
            m_Commands.Clear();
            m_Commands.SetRenderTarget(now);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Material, k_Pass, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(m_Commands);
            m_CameraToSession = cameraToSession;
            m_Frustum = frustum;
            m_HasPast = true;
            return now;
        }

        void Release()
        {
            m_HasPast = false;
            for (var i = 0; i < 2; i++)
            {
                if (m_Maps[i] == null)
                    continue;
                m_Maps[i].Release();
                if (Application.isPlaying)
                    Object.Destroy(m_Maps[i]);
                else
                    Object.DestroyImmediate(m_Maps[i]);
                m_Maps[i] = null;
            }
        }

        public void Dispose()
        {
            Release();
            m_Commands?.Release();
            m_Commands = null;
        }
    }
}
