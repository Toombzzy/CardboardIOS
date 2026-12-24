using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Demos
{
    // Puts the user's hand in front of menus and screens that are farther away than it, and behind nearer ones. In
    // passthrough it's the real hand: its shape, from the tracked joints, is cut out of everything virtual behind it, so
    // the camera's picture shows there (HandShape, CardboardXR/HandMask). In VR it's the drawn hand (HandJointsView), which
    // drew over everything, near or far: it's drawn just before the menus instead, and they then hide what's
    // behind them. One small mesh without color, so it costs next to nothing.
    public class HandInFront : MonoBehaviour
    {
        // After the room boundary's grid, which ignores depth, and before menus, at 3000. The grid's sorting order
        // puts it first anyway (SurfaceMesh.SortingOrder).
        const int k_DrawnHandQueue = 2990;

        [SerializeField] HandTracker m_Tracker;
        [SerializeField] PassthroughController m_Passthrough;
        [SerializeField] HandJointsView m_DrawnHand;
        [SerializeField] Material m_MaskMaterial;

        readonly Vector3[] m_Points = new Vector3[HandShape.k_Points];
        Mesh m_Mesh;
        MeshRenderer m_Mask;
        Material m_Material;
        bool m_HasDrawnHand;

        void Awake()
        {
            var mask = new GameObject("Hand Mask");
            m_Mesh = HandShape.CreateMesh();
            mask.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Mask = mask.AddComponent<MeshRenderer>();
            m_Mask.sharedMaterial = m_Material = new Material(m_MaskMaterial);
            m_Mask.shadowCastingMode = ShadowCastingMode.Off;
            m_Mask.receiveShadows = false;
            m_Mask.enabled = false;
        }

        void OnEnable() => Application.onBeforeRender += PlaceMask;

        void OnDisable()
        {
            Application.onBeforeRender -= PlaceMask;
            if (m_Mask != null)
                m_Mask.enabled = false;
        }

        void OnDestroy()
        {
            Destroy(m_Mesh);
            Destroy(m_Material);
            if (m_Mask != null)
                Destroy(m_Mask.gameObject);
        }

        void LateUpdate()
        {
            // HandJointsView makes its parts when it starts, all with one material.
            if (!m_HasDrawnHand)
            {
                var part = m_DrawnHand.GetComponentInChildren<MeshRenderer>(true);
                if (part != null)
                {
                    part.sharedMaterial.renderQueue = k_DrawnHandQueue;
                    m_HasDrawnHand = true;
                }
            }
            var show = m_Passthrough.IsLive && m_Tracker.isActiveAndEnabled && m_Tracker.IsTracking;
            if (m_Mask.enabled != show)
                m_Mask.enabled = show;
            if (!show)
                return;
            HandShape.Build(m_Tracker.Joints, m_Points);
            m_Mesh.SetVertices(m_Points);
            m_Mesh.RecalculateBounds();
        }

        // Once the AR camera has its pose for the frame.
        [BeforeRenderOrder(200)]
        void PlaceMask()
        {
            if (m_Mask.enabled)
                m_Passthrough.DescribeImage(m_Material);
        }
    }
}
