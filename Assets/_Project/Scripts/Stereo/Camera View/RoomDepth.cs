using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CardboardXR.Stereo
{
    // How far away the room is, smooth across the whole image and steady in time, for the camera's picture to be drawn at
    // (CardboardXR/Passthrough). The depth sensor is centimeters off along edges and folds and far off at glass, and drawn at that, straight
    // lines bend. An eye is only some 9 cm from the camera, so a real step across the room hardly shows, but a wrong one does.
    // What's within reach isn't in it: that's drawn at its own depth (PictureSheet). Each new image goes in little by little, on what was there
    // before, moved as the camera has. Works on the GPU (CardboardXR/PassthroughFill, Gather and Smooth).
    public sealed class RoomDepth : IDisposable
    {
        public const int k_Width = 64;
        public const int k_Height = 48;
        const int k_GatherPass = 3;
        const int k_SmoothPass = 4;
        // How long most of a change takes to show, in seconds.
        const float k_Seconds = 0.4f;
        static readonly int k_DepthMapId = Shader.PropertyToID("_DepthMap");
        static readonly int k_DepthTransformId = Shader.PropertyToID("_DepthTransform");
        static readonly int k_UnknownId = Shader.PropertyToID("_Unknown");
        static readonly int k_AspectId = Shader.PropertyToID("_Aspect");
        static readonly int k_GatheredId = Shader.PropertyToID("_Gathered");
        static readonly int k_GatheredSizeId = Shader.PropertyToID("_GatheredSize");
        static readonly int k_PastRoomId = Shader.PropertyToID("_PastRoom");
        static readonly int k_HasPastId = Shader.PropertyToID("_HasPast");
        static readonly int k_NowToPastId = Shader.PropertyToID("_NowToPast");
        static readonly int k_FrustumId = Shader.PropertyToID("_Frustum");
        static readonly int k_PastFrustumId = Shader.PropertyToID("_PastFrustum");
        static readonly int k_ShareId = Shader.PropertyToID("_Share");

        // Its own copy: DepthSteady and the fill use settings of the same names.
        readonly Material m_Material;
        readonly RenderTexture[] m_Maps = new RenderTexture[2];
        RenderTexture m_Gathered;
        CommandBuffer m_Commands;
        int m_Latest;
        bool m_HasPast;
        Matrix4x4 m_CameraToSession;
        Vector4 m_Frustum;
        float m_Time;

        // material: of the shader CardboardXR/PassthroughFill.
        public RoomDepth(Material material) => m_Material = new Material(material) { hideFlags = HideFlags.HideAndDontSave };

        // One over the depth, by the image's coordinates, or null before the first.
        public RenderTexture Map => m_HasPast ? m_Maps[m_Latest] : null;

        public void Reset() => m_HasPast = false;

        // Adds an image's depth, as DepthSteady.Add. unknown: one over the depth where nothing tells it. time: in seconds.
        public RenderTexture Add(Texture depth, Matrix4x4 imageToDepth, Vector4 frustum, Matrix4x4 cameraToSession, float unknown, float time)
        {
            if (m_Gathered == null)
            {
                m_Gathered = Make("Room Depth Gathered");
                m_Maps[0] = Make("Room Depth");
                m_Maps[1] = Make("Room Depth");
            }
            var past = m_Maps[m_Latest];
            var now = m_Maps[m_Latest = 1 - m_Latest];
            m_Material.SetTexture(k_DepthMapId, depth);
            m_Material.SetMatrix(k_DepthTransformId, imageToDepth);
            m_Material.SetFloat(k_UnknownId, unknown);
            m_Material.SetFloat(k_AspectId, frustum.w > 0f ? frustum.z / frustum.w : 1f);
            m_Material.SetTexture(k_GatheredId, m_Gathered);
            m_Material.SetVector(k_GatheredSizeId, new Vector4(1f / k_Width, 1f / k_Height, k_Width, k_Height));
            m_Material.SetTexture(k_PastRoomId, past);
            m_Material.SetFloat(k_HasPastId, m_HasPast ? 1f : 0f);
            m_Material.SetMatrix(k_NowToPastId, m_CameraToSession.inverse * cameraToSession);
            m_Material.SetVector(k_FrustumId, frustum);
            m_Material.SetVector(k_PastFrustumId, m_Frustum);
            m_Material.SetFloat(k_ShareId, 1f - Mathf.Exp(-Mathf.Max(0f, time - m_Time) / k_Seconds));
            m_Commands ??= new CommandBuffer { name = "Room Depth" };
            m_Commands.Clear();
            m_Commands.SetRenderTarget(m_Gathered);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Material, k_GatherPass, MeshTopology.Triangles, 3);
            m_Commands.SetRenderTarget(now);
            m_Commands.DrawProcedural(Matrix4x4.identity, m_Material, k_SmoothPass, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(m_Commands);
            m_CameraToSession = cameraToSession;
            m_Frustum = frustum;
            m_Time = time;
            m_HasPast = true;
            return now;
        }

        static RenderTexture Make(string name) => new(k_Width, k_Height, 0, RenderTextureFormat.RGHalf)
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
            m_HasPast = false;
            foreach (var made in new Object[] { m_Gathered, m_Maps[0], m_Maps[1], m_Material })
            {
                if (made != null)
                    Release(made);
            }
            m_Gathered = null;
            m_Commands?.Release();
            m_Commands = null;
        }
    }
}
