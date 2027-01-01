using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace CardboardXR.Stereo
{
    // Keeps a detected plane out of the way until it's big enough to matter, and gives it a thin box
    // collider over its rectangle so the gaze and the hand's ray can land on it. ARCore finds many
    // small surfaces, such as books, chair seats and bits of wall, that clutter the view and catch the
    // pointer; below m_MinArea a plane has no grid, no mesh updates and no collider. A MeshCollider
    // would follow the outline exactly, but its physics shape is rebuilt on the main thread every time
    // ARCore changes the outline, which stalls frames; the box is only resized. Its top face is the
    // plane's surface. Goes on the plane prefab, after its SurfaceMesh.
    [RequireComponent(typeof(ARPlane), typeof(BoxCollider))]
    public class PlaneCollider : MonoBehaviour
    {
        const float k_Thickness = 0.01f;

        [Tooltip("Planes smaller than this, in square meters, are left out.")]
        [SerializeField] float m_MinArea = 0.2f;

        // This near it, in meters, in most of its places, it's the scanned room's own surface. That's looked at again every so often: the room may only be recognized later.
        const float k_SameSurface = 0.06f;
        const float k_LookSeconds = 1f;
        static readonly Vector2[] k_Places = { new(0f, 0f), new(0.35f, 0.35f), new(-0.35f, 0.35f), new(0.35f, -0.35f), new(-0.35f, -0.35f) };

        ARPlane m_Plane;
        float m_LookAt;
        BoxCollider m_Box;
        SurfaceMesh m_Visualizer;

        void Awake()
        {
            m_Plane = GetComponent<ARPlane>();
            m_Box = GetComponent<BoxCollider>();
            m_Visualizer = GetComponent<SurfaceMesh>();
            m_Plane.boundaryChanged += OnBoundaryChanged;
            Fit();
        }

        void Update()
        {
            if (Time.unscaledTime < m_LookAt)
                return;
            m_LookAt = Time.unscaledTime + k_LookSeconds;
            LeaveOut(m_Box);
        }

        // Has things pass through a surface where the scanned room has it too. The gaze and the hand's ray still land on it. Public, for testing.
        public static void LeaveOut(BoxCollider box)
        {
            var same = 0;
            if (box.enabled && RoomSurfaces.Scanned != null)
            {
                var at = box.transform;
                foreach (var place in k_Places)
                {
                    var top = at.TransformPoint(box.center + new Vector3(place.x * box.size.x, box.size.y / 2f, place.y * box.size.z));
                    same += RoomSurfaces.IsScanned(top, at.up, k_SameSurface) ? 1 : 0;
                }
            }
            LayerMask things = same * 2 > k_Places.Length ? 1 : 0;
            if (box.excludeLayers != things)
                box.excludeLayers = things;
        }

        void OnDestroy() => m_Plane.boundaryChanged -= OnBoundaryChanged;

        void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs args) => Fit();

        void Fit()
        {
            var size = m_Plane.size;
            var usable = size.x * size.y >= m_MinArea;
            // The mesh shows only while it's enabled, and stops rebuilding while it isn't; enabled
            // again, it rebuilds.
            if (m_Visualizer != null && m_Visualizer.enabled != usable)
                m_Visualizer.enabled = usable;
            m_Box.enabled = usable;
            if (!usable)
                return;

            // Plane space's x and y are the plane's local x and z.
            var center = m_Plane.centerInPlaneSpace;
            m_Box.center = new Vector3(center.x, -k_Thickness / 2f, center.y);
            m_Box.size = new Vector3(size.x, k_Thickness, size.y);
        }
    }
}
