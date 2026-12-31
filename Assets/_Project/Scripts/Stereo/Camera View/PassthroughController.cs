using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using CardboardXR.UI;
using UnityEngine.XR.ARFoundation;

namespace CardboardXR.Stereo
{
    // Camera passthrough in the viewer. Each new ARCore camera image is drawn with ARCore's own
    // background material into a texture, with its display transform widened so the texture holds
    // the whole camera image instead of the screen-shaped crop ARCore shows. A screen quad in front
    // of the AR camera shows it to both eyes at the angle the camera saw it, so the room appears at
    // true scale, with its colors carried on around it, or what the camera saw earlier if the user wants (RoomMemory). The AR camera's pose driver moves it only with each new ARCore pose, which comes
    // with each new image, so the picture stays fixed to the room as the head turns and only its
    // edges trail. The camera sees less than a Cardboard eye, so the image is a window with a dark
    // border. The Live picture size setting makes it reach further than the camera sees: the middle stays at
    // true scale and the rest is spread outward, more toward the edges (Spread). ARKit tracks with the main
    // lens only, so a wider lens isn't an option. Where the phone measures depth (LiDAR) and the Real room depth setting is on, the image is
    // drawn on a grid pushed out to the depth measured in each place, and the eyes stay apart, so the
    // room, the user's hand and virtual things all have their true depth. Where an eye sees past a near thing to what the
    // camera doesn't see, what it saw there before fills the gap (RoomMemory), or else the colors around it
    // (CardboardXR/PassthroughFill), which alone looked like a blurred shadow of the hand. What follows about a flat image
    // is for phones without it. Passthrough needs 6DoF, since ARCore must run, and hides the virtual environment (every
    // VirtualEnvironment, in whichever scene).
    // Switching to 3DoF turns it off until 6DoF is back. The "passthrough" launch option (1) starts
    // with it on. While it's on, the eyes move onto the camera (HeadPoseFusion.EyesAtCamera), so the
    // image is seen from where it was taken. The image is flat, so things in it only line up in both
    // eyes at its own distance. It stays there: it once came forward to a tracked hand, and there the
    // slightest movement between the head and the image, a centimeter, moved the whole room by degrees,
    // which looked like the camera jolting. Anything else drawn keeps its own depth and fights that flat image, which is seen
    // as doubling, so while passthrough is on the rig's eyes move together (StereoRig.MonoEyes) and
    // the whole view becomes one flat, self-consistent window. In the single phone view the view also
    // takes the AR camera's pose itself, as an ordinary AR app does: the image then sits still on the
    // screen, at the price of the image's delay, which only matters in a viewer.
    public class PassthroughController : MonoBehaviour
    {
        static readonly int k_DisplayTransformId = Shader.PropertyToID("_UnityDisplayTransform");
        static readonly int k_DepthFrustumId = Shader.PropertyToID("_DepthFrustum");
        static readonly int k_SpreadId = Shader.PropertyToID("_Spread");
        static readonly int k_RealDepthId = Shader.PropertyToID("_RealDepth");
        static readonly int k_FlatDistanceId = Shader.PropertyToID("_FlatDistance");
        static readonly int k_ImageFrustumId = Shader.PropertyToID("_ImageFrustum");
        static readonly int k_ImageSpreadId = Shader.PropertyToID("_ImageSpread");
        static readonly int k_ImageDistanceId = Shader.PropertyToID("_ImageDistance");
        static readonly int k_ZWriteId = Shader.PropertyToID("_DepthWrite");
        static readonly int k_ZTestId = Shader.PropertyToID("_DepthTest");
        static readonly int k_RoomMapId = Shader.PropertyToID("_RoomMap");
        static readonly int k_LayerId = Shader.PropertyToID("_Layer");
        static readonly int k_MemoryId = Shader.PropertyToID("_Memory");
        static readonly int k_MemoryNearId = Shader.PropertyToID("_MemoryNear");
        static readonly int k_HasMemoryId = Shader.PropertyToID("_HasMemory");
        static readonly int k_CameraFilterId = Shader.PropertyToID("_CameraFilter");
        static readonly int k_CameraToSessionId = Shader.PropertyToID("_CameraToSession");
        // How much nearer than the room behind it something within reach has to be to count as a hand and not be
        // remembered, in one over the depth: with a hand tracked, and without, when it may be furniture.
        const float k_HandStep = 0.4f;
        const float k_LikelyHandStep = 1f;
        // The grid's cells across and down, finer than which the depth sensor doesn't see.
        const int k_GridWidth = 256;
        const int k_GridHeight = 192;
        // How far away the remembered room around the image is, with the eyes apart and together, in meters.
        const float k_RoomDistance = 3f;
        const float k_FarDistance = 50f;
        // Without a depth image for this long, in seconds, the view goes back to flat.
        const float k_DepthHoldSeconds = 3f;
        // A phone that has measured depth before is about to again: the picture isn't shown flat meanwhile, for at most this long.
        const float k_ExpectDepthSeconds = 1.5f;
        // The nearest the image comes, in meters.
        const float k_MinDistance = 0.2f;
        // How quickly the image follows a change of focus: most of the way in this many seconds.
        const float k_FocusSeconds = 0.25f;

        [SerializeField] HeadPoseFusion m_Fusion;
        [Tooltip("The stereo rig: its eyes move together while passthrough is on, so nothing drawn has " +
                 "a depth the one flat image can't match.")]
        [SerializeField] StereoRig m_Rig;
        [Tooltip("The AR camera. Its ARCameraManager supplies the images and its TrackedPoseDriver places the screen.")]
        [SerializeField] Camera m_ArCamera;
        [Tooltip("A unit quad, a child of the AR camera, that shows the camera image.")]
        [SerializeField] Renderer m_Screen;
        [Tooltip("The panel's toggle, shown selected while passthrough is on.")]
        [SerializeField] M3Button m_Toggle;
        // 1440 is all of the iPhone's image (CameraFormat). It was once halved to 720, which looked soft and grainy.
        [Tooltip("Height of the passthrough texture in pixels; its width follows the camera image's shape.")]
        [SerializeField] int m_TextureHeight = 1440;
        [Tooltip("Optional: shows what the camera saw earlier around the live image.")]
        [SerializeField] RoomMemory m_Memory;
        [Tooltip("Makes the room behind near things (CardboardXR/PassthroughFill).")]
        [SerializeField] Material m_FillMaterial;

        ARCameraManager m_CameraManager;
        TrackedPoseDriver m_PoseDriver;
        Material m_CameraMaterial;
        Mesh m_Quad;
        CommandBuffer m_Commands;
        RenderTexture m_Texture;
        bool m_On;
        // 3DoF turned passthrough off, so it comes back with 6DoF.
        bool m_ResumeWithSixDof;
        // ArDebugView drives the AR camera itself.
        bool m_ArViewActive;
        // The image's frustum at unit distance, in the AR camera's x and y, once an image arrived.
        Vector2 m_FrustumCenter;
        Vector2 m_FrustumSize;
        bool m_HasImage;
        // One has arrived since it was last turned on.
        bool m_IsLive;
        float m_LastImage = float.NegativeInfinity;
        // An image older than this, in seconds, isn't what the camera sees now.
        const float k_LiveSeconds = 1f;
        // An image arrived this frame that the room memory hasn't taken.
        bool m_NewImage;
        float? m_FocusDistance;
        AROcclusionManager m_Occlusion;
        MeshFilter m_ScreenFilter;
        Mesh m_Grid;
        bool m_RealDepth;
        float m_LastDepth = float.NegativeInfinity;
        bool m_HasHadDepth;
        float m_TurnedOn;
        bool m_Logged;
        CameraFormat m_Format;
        float m_ShownDistance;
        // The picture's other layers: what's behind near things, and the farther side of every step (CardboardXR/Passthrough).
        readonly (MeshRenderer shown, Material material)[] m_Others = new (MeshRenderer, Material)[2];
        PictureLayers m_Layers;
        DepthSteady m_Steady;
        RoomDepth m_RoomDepth;
        // This image's depth, until the camera has its place.
        Texture m_NewDepth;
        // The depth shown last, for images that come without any.
        Texture m_ShownDepth;
        Matrix4x4 m_ImageToDepth;

        // How far in front of the camera the image is shown without a focus: the user's Room distance.
        // It's one flat image, so everything in it appears at this depth.
        static float Distance => VisionSettings.RoomDistance.Value;

        public bool IsOn => m_On;

        // Whether it's on and showing what the camera sees now, which takes a moment, or longer from 3DoF.
        public bool IsLive => m_On && m_IsLive && Time.unscaledTime - m_LastImage < k_LiveSeconds;

        // Whether the camera has the image size it's going to keep: changing it starts AR's camera over.
        public bool HasSettledFormat => m_Format == null || m_Format.IsSettled;

        bool ExpectsDepth => m_On && m_HasHadDepth && !m_RealDepth && VisionSettings.RealDepth.On && m_Rig != null && !m_Rig.IsMono &&
                             Time.unscaledTime - m_TurnedOn < k_ExpectDepthSeconds;

        // For the log, when it isn't.
        public string CameraState => $"passthrough {(m_On ? "on" : "off")}, camera {(m_CameraManager.enabled ? "on" : "off")}, allowed " +
            $"{m_CameraManager.permissionGranted}, AR {ARSession.state}, {ARSession.notTrackingReason}, last image " +
            (float.IsNegativeInfinity(m_LastImage) ? "never" : $"{Time.unscaledTime - m_LastImage:F1} s ago");

        // How far away a hand in the image is, in meters, or null without one. The room memory isn't painted
        // over with it.
        public float? FocusDistance
        {
            get => m_FocusDistance;
            set
            {
                if (value.HasValue != m_FocusDistance.HasValue && m_On)
                    Debug.Log(value.HasValue ? $"[Passthrough] Hand in the image, {value.Value:F2} m away" : "[Passthrough] No hand in the image");
                m_FocusDistance = value;
            }
        }

        void Awake()
        {
            m_CameraManager = m_ArCamera.GetComponent<ARCameraManager>();
            m_PoseDriver = m_ArCamera.GetComponent<TrackedPoseDriver>();
            m_Occlusion = m_ArCamera.GetComponent<AROcclusionManager>();
            m_Format = m_ArCamera.GetComponent<CameraFormat>();
            m_ScreenFilter = m_Screen.GetComponent<MeshFilter>();
            m_ShownDistance = Distance;
            Shader.SetGlobalFloat(k_CameraFilterId, CameraQuality.Now.Filter);
            VisionSettings.Changed += OnSettingChanged;
        }

        void OnSettingChanged(VisionSetting setting)
        {
            if (setting == VisionSettings.FillEdges && m_Memory != null)
                m_Memory.Show(m_On, setting.On);
            // The picture's own size goes with the next image.
            if (setting == VisionSettings.CameraQuality)
                Shader.SetGlobalFloat(k_CameraFilterId, CameraQuality.Now.Filter);
        }

        // After the other components' OnEnable, so the mode set here sticks.
        void Start()
        {
            m_ArViewActive = LaunchOptions.GetInt("arView", 0) != 0;
            if (LaunchOptions.GetInt("passthrough", 0) != 0)
                SetPassthrough(true);
        }

        void OnDestroy()
        {
            VisionSettings.Changed -= OnSettingChanged;
            if (m_On)
                m_CameraManager.frameReceived -= OnCameraFrame;
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
            if (m_CameraMaterial != null)
                Destroy(m_CameraMaterial);
            if (m_Quad != null)
                Destroy(m_Quad);
            if (m_Grid != null)
                Destroy(m_Grid);
            foreach (var (_, material) in m_Others)
            {
                if (material != null)
                    Destroy(material);
            }
            m_Layers?.Dispose();
            m_Commands?.Release();
            m_Steady?.Dispose();
            m_RoomDepth?.Dispose();
        }

        public void Toggle()
        {
            Choose(!m_On);
            if (!m_On)
                ToggledOff?.Invoke();
        }

        // By its button, which may have been pressed by mistake.
        public event System.Action ToggledOff;

        // Looks after the picture while it's on: a new beginning takes a moment off and then on again.
        readonly PictureWatch m_Watch = new();
        PictureWatch.Step m_Stopped;
        float m_StartsAt;
        const float k_OffSeconds = 0.4f;

        void WatchPicture()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer)
                return;
            if (m_Stopped != PictureWatch.Step.None)
            {
                if (Time.unscaledTime >= m_StartsAt)
                    StartAgain();
                return;
            }
            var step = m_Watch.Update(m_NewImage, m_CameraManager.permissionGranted && Application.isFocused, Time.unscaledDeltaTime);
            if (step == PictureWatch.Step.None)
                return;
            Debug.LogWarning($"[Passthrough] No camera picture, starting {(step == PictureWatch.Step.Session ? "AR" : "it")} again: {CameraState}");
            m_Stopped = step;
            m_StartsAt = Time.unscaledTime + k_OffSeconds;
            if (step == PictureWatch.Step.Session)
                m_Fusion.RunAr(false);
            else
                m_CameraManager.enabled = false;
            // Made anew from the next image.
            if (m_CameraMaterial != null)
                Destroy(m_CameraMaterial);
            m_CameraMaterial = null;
        }

        void StartAgain()
        {
            var stopped = m_Stopped;
            m_Stopped = PictureWatch.Step.None;
            if (m_Fusion.CurrentMode != HeadPoseFusion.Mode.SixDof)
                return;
            if (stopped == PictureWatch.Step.Session)
                m_Fusion.RunAr(true);
            else if (stopped == PictureWatch.Step.Picture)
                m_CameraManager.enabled = true;
        }

        // Turns it on or off as the user's own choice, so 3DoF turning it off doesn't bring it back
        // with 6DoF later.
        public void Choose(bool on)
        {
            m_ResumeWithSixDof = false;
            SetPassthrough(on);
        }

        public void SetPassthrough(bool on)
        {
            if (m_ArViewActive || on == m_On)
                return;

            m_On = on;
            m_IsLive = false;
            m_TurnedOn = Time.unscaledTime;
            // The last picture from before is an old one.
            m_HasImage = false;
            if (on)
            {
                m_Fusion.SetMode(HeadPoseFusion.Mode.SixDof);
                m_CameraManager.frameReceived += OnCameraFrame;
            }
            else
            {
                m_CameraManager.frameReceived -= OnCameraFrame;
            }

            m_PoseDriver.enabled = on;
            m_Fusion.EyesAtCamera = on;
            m_Fusion.ViewFrom = Vector3.zero;
            m_LastDepth = float.NegativeInfinity;
            m_NewDepth = null;
            m_Steady?.Reset();
            m_RoomDepth?.Reset();
            SetRealDepth(false);
            if (m_Rig != null)
                m_Rig.MonoEyes = on && !ExpectsDepth;
            // Shown once the first image has arrived.
            m_Screen.enabled = false;
            m_NewImage = false;
            m_ShownDepth = null;
            if (m_Memory != null)
            {
                m_Memory.Show(on, VisionSettings.FillEdges.On);
                m_Memory.ShowLive(null, Quaternion.identity, Vector4.one);
            }
            VirtualEnvironment.SetAllHidden(on);
            if (m_Toggle != null)
                m_Toggle.Selected = on;
            Debug.Log(on ? "[Passthrough] On" : "[Passthrough] Off");
        }

        void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            var source = m_CameraManager.cameraMaterial;
            if (source == null || args.textures == null || args.textures.Count == 0 ||
                !args.displayMatrix.HasValue || !args.projectionMatrix.HasValue)
                return;
            // Always the whole camera image, in both views. Mono once cropped it to ARCore's
            // screen-shaped rectangle so it filled the screen, as an ordinary AR app does, but seeing
            // everything the camera saw was better even at the price of a border around it.
            if (!TryWidenDisplayTransform(args.displayMatrix.Value, out var widened, out var min, out var max))
                return;

            if (m_CameraMaterial == null)
            {
                m_CameraMaterial = new Material(source) { name = "Passthrough Camera" };
                EnableRenderPipelineKeyword();
            }
            for (var i = 0; i < args.textures.Count; i++)
                m_CameraMaterial.SetTexture(args.propertyNameIds[i], args.textures[i]);
            m_CameraMaterial.SetMatrix(k_DisplayTransformId, widened);

            var size = max - min;
            EnsureTexture(Screen.width * size.x / (Screen.height * size.y), args.textures[0]);
            DrawCameraImage();

            // Screen UV maps to NDC as 2uv - 1, which ARCore's projection maps to camera space at unit
            // distance as (ndc + p02) / p00 across and (ndc + p12) / p11 up.
            var projection = args.projectionMatrix.Value;
            m_FrustumSize = new Vector2(2f * size.x / projection.m00, 2f * size.y / projection.m11);
            m_FrustumCenter = new Vector2(
                (min.x + max.x - 1f + projection.m02) / projection.m00,
                (min.y + max.y - 1f + projection.m12) / projection.m11);
            TakeDepth(widened);
            m_NewImage = true;
            m_IsLive = true;
            m_LastImage = Time.unscaledTime;
            if (m_HasImage)
                return;

            m_HasImage = true;
            if (m_Logged)
                return;
            m_Logged = true;
            Debug.Log($"[Passthrough] Camera image {m_Texture.width}x{m_Texture.height}, " +
                      $"{2f * Mathf.Atan(m_FrustumSize.x / 2f) * Mathf.Rad2Deg:F0} x " +
                      $"{2f * Mathf.Atan(m_FrustumSize.y / 2f) * Mathf.Rad2Deg:F0} deg");
            LogCameraMaterial(args);
        }

        // Takes the depth measured for this image, if the phone measures it, for LateUpdate to show.
        void TakeDepth(Matrix4x4 widened)
        {
            if (!VisionSettings.RealDepth.On || m_Rig == null || m_Rig.IsMono || m_Occlusion == null || !m_Occlusion.isActiveAndEnabled ||
                Application.platform != RuntimePlatform.IPhonePlayer || !m_Occlusion.TryGetEnvironmentDepthTexture(out var depth) || depth == null)
                return;
            m_NewDepth = depth;
            m_ImageToDepth = widened;
        }

        // Pushes the image out to a depth map, in meters along the camera's axis, by the image's own coordinates. Public, for trying it
        // without a phone.
        public void ShowDepth(Texture depth)
        {
            m_LastDepth = Time.unscaledTime;
            m_HasHadDepth = true;
            m_ShownDepth = depth;
            if (!m_RealDepth)
                SetRealDepth(true);
            m_RoomDepth ??= new RoomDepth(m_FillMaterial);
            var camera = m_ArCamera.transform;
            m_RoomDepth.Add(depth, Matrix4x4.identity, Frustum, Matrix4x4.TRS(camera.localPosition, camera.localRotation, Vector3.one),
                1f / Distance, Time.unscaledTime);
            var outline = CameraQuality.Now.Outline;
            if (m_Layers != null && m_Layers.OutlineWidth != outline)
            {
                m_Layers.Dispose();
                m_Layers = null;
            }
            m_Layers ??= new PictureLayers(m_FillMaterial, outline);
            m_Layers.Add(m_Texture != null ? m_Texture : m_Screen.material.mainTexture, depth, 1f / Distance);
        }

        Vector4 Frustum => new(m_FrustumCenter.x, m_FrustumCenter.y, m_FrustumSize.x, m_FrustumSize.y);

        // The screen itself is the last layer, over these two, each a copy of it.
        void ShowOthers(bool shown)
        {
            for (var i = 0; i < m_Others.Length; i++)
            {
                if (m_Others[i].shown == null && shown && m_FillMaterial != null)
                {
                    var layer = m_Others.Length - i;
                    var copy = new GameObject($"Passthrough Layer {layer}", typeof(MeshFilter), typeof(MeshRenderer)) { layer = m_Screen.gameObject.layer };
                    copy.transform.SetParent(m_Screen.transform, false);
                    copy.GetComponent<MeshFilter>().sharedMesh = m_Grid;
                    var renderer = copy.GetComponent<MeshRenderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    var material = new Material(m_Screen.material) { name = copy.name, renderQueue = (int)RenderQueue.Background + i };
                    material.SetFloat(k_LayerId, layer);
                    material.SetFloat(k_RealDepthId, 1f);
                    // What's behind near things hides nothing.
                    material.SetFloat(k_ZWriteId, layer == PictureLayers.k_Behind ? 0f : 1f);
                    material.SetFloat(k_ZTestId, (float)CompareFunction.LessEqual);
                    renderer.sharedMaterial = material;
                    m_Others[i] = (renderer, material);
                }
                if (m_Others[i].shown != null)
                    m_Others[i].shown.enabled = shown;
            }
            m_Screen.material.renderQueue = (int)RenderQueue.Background + m_Others.Length;
        }

        // Where the screen's shader puts the image.
        void PlaceScreen(Vector2 center, Vector2 size, float distance, float spread)
        {
            Place(m_Screen.material);
            foreach (var (shown, material) in m_Others)
            {
                if (shown != null && shown.enabled)
                    Place(material);
            }

            void Place(Material material)
            {
                PlaceImage(material, center, size, distance, spread);
                if (!m_RealDepth || m_Layers == null)
                    return;
                material.mainTexture = m_Screen.material.mainTexture;
                m_Layers.Show(material);
                material.SetTexture(k_RoomMapId, m_RoomDepth?.Map);
                var memory = m_Memory != null ? m_Memory.Behind : null;
                material.SetFloat(k_HasMemoryId, memory != null ? 1f : 0f);
                material.SetTexture(k_MemoryId, memory);
                material.SetTexture(k_MemoryNearId, m_Memory != null ? m_Memory.NearMap : null);
                material.SetMatrix(k_CameraToSessionId, Matrix4x4.Rotate(m_ArCamera.transform.localRotation));
            }
        }

        static void PlaceImage(Material material, Vector2 center, Vector2 size, float distance, float spread)
        {
            material.SetFloat(k_FlatDistanceId, distance);
            material.SetVector(k_DepthFrustumId, new Vector4(center.x, center.y, size.x, size.y));
            material.SetFloat(k_SpreadId, spread);
        }

        // Between the grid at its measured depths, with the eyes apart, and the flat image.
        void SetRealDepth(bool real)
        {
            if (m_RealDepth != real)
                Debug.Log(real ? "[Passthrough] Showing the room at its measured depth" : "[Passthrough] Showing the room flat");
            m_RealDepth = Stability.DepthOn = real;
            if (m_Grid == null)
                m_ScreenFilter.sharedMesh = m_Grid = CreateGrid(k_GridWidth, k_GridHeight);
            var material = m_Screen.material;
            material.SetFloat(k_RealDepthId, real ? 1f : 0f);
            // Near parts of the grid hide far ones, but nothing virtual (see the shader).
            material.SetFloat(k_ZWriteId, real ? 1f : 0f);
            material.SetFloat(k_ZTestId, (float)(real ? CompareFunction.LessEqual : CompareFunction.Always));
            ShowOthers(real);
            // The remembered room meets the image's edges about where the walls are, not at the horizon.
            if (m_Memory != null)
                m_Memory.SetDistance(real ? k_RoomDistance : k_FarDistance);
            if (m_Rig != null)
                m_Rig.MonoEyes = m_On && !real && !ExpectsDepth;
        }

        // Where the room is seen from, from the camera, with its depth measured: as far back as the eyes are, so everything is as large as it should be,
        // but level with the camera, or only some of the way (share) to the eyes. What's wrong with the picture there grows with the way each eye is from the
        // camera: with the camera at the phone's end one eye was three times as far off as the other, and what it saw beside near things, which the camera
        // hadn't, was a wide blur. From here both are as near as they can be. Public, for testing.
        public static Vector3 ViewFrom(Vector3 cameraToEyes, float share) => new(cameraToEyes.x * share, cameraToEyes.y * share, cameraToEyes.z);

        // Where a point of the image goes, in the camera's x and y at unit distance, for an image with this
        // frustum that reaches 1 + spread times as far as the camera saw: the middle where it was seen, and
        // the edges that much further out. The shader does the same.
        public static Vector2 Spread(Vector2 uv, Vector2 center, Vector2 size, float spread)
        {
            var fromMiddle = 2f * uv - Vector2.one;
            var x = fromMiddle.x * fromMiddle.x;
            var y = fromMiddle.y * fromMiddle.y;
            return center + Vector2.Scale(fromMiddle, size) / 2f * (1f + spread * Mathf.Sqrt(x * x + y * y));
        }

        // A unit quad of this many cells, whose shader places its points, so it's never culled.
        public static Mesh CreateGrid(int width, int height)
        {
            var points = new Vector3[(width + 1) * (height + 1)];
            var uvs = new Vector2[points.Length];
            for (var y = 0; y <= height; y++)
            {
                for (var x = 0; x <= width; x++)
                {
                    var uv = new Vector2(x / (float)width, y / (float)height);
                    uvs[y * (width + 1) + x] = uv;
                    points[y * (width + 1) + x] = uv - Vector2.one / 2f;
                }
            }
            var triangles = new int[width * height * 6];
            var t = 0;
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * (width + 1) + x;
                    triangles[t++] = i;
                    triangles[t++] = i + width + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + width + 1;
                    triangles[t++] = i + width + 2;
                }
            }
            var mesh = new Mesh { name = "Passthrough Grid" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return mesh;
        }

        // ARCore's background shader maps screen UV to camera-texture UV as
        // tex = u * (m00, m01) + v * (m10, m11) + (m20, m21), and only screen UV 0 to 1 is drawn: a
        // crop of the camera image shaped like the screen. This finds the screen-UV rectangle the
        // whole texture covers, from min to max, and widens the transform so that screen UV 0 to 1
        // covers all of it.
        public static bool TryWidenDisplayTransform(Matrix4x4 display, out Matrix4x4 widened, out Vector2 min, out Vector2 max)
        {
            widened = display;
            min = max = Vector2.zero;
            var c0 = new Vector2(display.m00, display.m01);
            var c1 = new Vector2(display.m10, display.m11);
            var c2 = new Vector2(display.m20, display.m21);
            var determinant = c0.x * c1.y - c1.x * c0.y;
            if (Mathf.Abs(determinant) < 1e-6f)
                return false;

            Vector2 ScreenUv(Vector2 texture)
            {
                var t = texture - c2;
                return new Vector2((c1.y * t.x - c1.x * t.y) / determinant, (c0.x * t.y - c0.y * t.x) / determinant);
            }

            var a = ScreenUv(new Vector2(0f, 0f));
            var b = ScreenUv(new Vector2(1f, 0f));
            var c = ScreenUv(new Vector2(0f, 1f));
            var d = ScreenUv(new Vector2(1f, 1f));
            min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            var size = max - min;
            widened.m00 = c0.x * size.x;
            widened.m01 = c0.y * size.x;
            widened.m10 = c1.x * size.y;
            widened.m11 = c1.y * size.y;
            var offset = min.x * c0 + min.y * c1 + c2;
            widened.m20 = offset.x;
            widened.m21 = offset.y;
            return true;
        }

        void EnsureTexture(float aspect, Texture camera)
        {
            // Held sideways, the camera's image is as high as the phone's short side.
            var height = Mathf.Max(16, CameraQuality.Now.Height(m_TextureHeight, camera != null ? Mathf.Min(camera.width, camera.height) : 0));
            var width = Mathf.Max(16, Mathf.RoundToInt(height * aspect));
            if (m_Texture != null && m_Texture.width == width && m_Texture.height == height)
                return;
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
            }
            // With a depth buffer, because both providers' background shaders declare ZWrite On and
            // write SV_Depth. Metal drops the draw when the target has no depth to write to, which
            // left the texture on the clear colour; GLES on Android tolerated it, so this only ever
            // showed up on the iPhone, as a black passthrough image with nothing logged.
            m_Texture = new RenderTexture(width, height, 24) { name = "Passthrough" };
            m_Screen.material.mainTexture = m_Texture;
        }

        // Reads one pixel back from the middle of the passthrough texture, once. A black quad in the
        // viewer has two quite different causes, and the frame rate and logs look identical for both:
        // either the camera image never reaches this texture, or it does and the screen that shows it
        // is what fails. This says which half of the pipeline to look at.
        Color SampleTextureCentre()
        {
            var previous = RenderTexture.active;
            var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = m_Texture;
                probe.ReadPixels(new Rect(m_Texture.width / 2f, m_Texture.height / 2f, 1f, 1f), 0, 0);
                probe.Apply();
                return probe.GetPixel(0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(probe);
            }
        }

        // ARKit ships one background shader for both render pipelines and chooses between them with a
        // keyword. Without it the shader takes its built-in-pipeline branch, which draws black in a
        // URP project: the image arrives, the draw succeeds, and nothing reports a failure. AR
        // Foundation sets this on its own background renderer feature, which we bypass by drawing the
        // camera image ourselves. ARCore needs nothing here, because it ships a shader per pipeline,
        // so this asks the shader whether it has the keyword rather than assuming a platform.
        void EnableRenderPipelineKeyword()
        {
            if (GraphicsSettings.currentRenderPipeline == null)
                return;

            // Looked up rather than constructed: constructing one the shader lacks, as ARCore's does,
            // logs an error on Android.
            var keyword = m_CameraMaterial.shader.keywordSpace.FindKeyword("ARKIT_BACKGROUND_URP");
            if (keyword.isValid)
                m_CameraMaterial.EnableKeyword(keyword);
        }

        // What the provider actually handed us, logged once. The two platforms differ here more than
        // anywhere else: ARCore gives one RGB texture, ARKit two (luma and chroma) that its own shader
        // converts, and a variant of that shader that didn't survive into the build draws black
        // without failing. Shader, keywords and textures together say which of those is the case.
        void LogCameraMaterial(ARCameraFrameEventArgs args)
        {
            var shader = m_CameraMaterial.shader;
            var keywords = m_CameraMaterial.shaderKeywords;
            var textures = new string[args.textures.Count];
            for (var i = 0; i < args.textures.Count; i++)
            {
                var texture = args.textures[i];
                textures[i] = texture == null
                    ? "null"
                    : $"{texture.width}x{texture.height} {texture.graphicsFormat}";
            }

            Debug.Log($"[Passthrough] Shader {shader.name}, supported {shader.isSupported}, " +
                      $"passes {m_CameraMaterial.passCount}, " +
                      $"keywords {(keywords.Length == 0 ? "none" : string.Join(" ", keywords))}, " +
                      $"{args.textures.Count} textures: {string.Join(", ", textures)}");
            Debug.Log($"[Passthrough] Texture centre reads {SampleTextureCentre()}, " +
                      $"display transform {m_CameraMaterial.GetMatrix(k_DisplayTransformId).GetRow(0)} " +
                      $"{m_CameraMaterial.GetMatrix(k_DisplayTransformId).GetRow(1)}");
        }

        // Draws the camera image into the texture the way ARCameraBackground draws the screen: a unit
        // quad through an orthographic projection.
        void DrawCameraImage()
        {
            if (m_Quad == null)
                m_Quad = CreateUnitQuad();
            m_Commands ??= new CommandBuffer { name = "Passthrough Camera Image" };
            m_Commands.Clear();
            // The depth is only there to be drawn with (EnsureTexture), so it never has to leave the GPU for memory, which
            // would be some 10 MB both ways for every image.
            m_Commands.SetRenderTarget(m_Texture, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                RenderBufferLoadAction.DontCare, RenderBufferStoreAction.DontCare);
            m_Commands.ClearRenderTarget(true, true, Color.black);
            m_Commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -0.1f, 9.9f));
            m_Commands.DrawMesh(m_Quad, Matrix4x4.identity, m_CameraMaterial);
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        static Mesh CreateUnitQuad()
        {
            var mesh = new Mesh { name = "Passthrough Quad" };
            mesh.SetVertices(new[]
            {
                new Vector3(0f, 0f, 0.1f), new Vector3(0f, 1f, 0.1f), new Vector3(1f, 1f, 0.1f), new Vector3(1f, 0f, 0.1f),
            });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            return mesh;
        }

        static readonly int k_GlassPictureId = Shader.PropertyToID("_GlassPicture");
        static readonly int k_GlassToCameraId = Shader.PropertyToID("_GlassToCamera");
        static readonly int k_GlassFrustumId = Shader.PropertyToID("_GlassFrustum");
        static readonly int k_GlassOnId = Shader.PropertyToID("_GlassOn");

        // What the menus' glass shows of the room (Glass.shader): the small picture made for the depth, or none.
        void ShowInGlass(bool on)
        {
            on &= m_RealDepth && m_Layers != null;
            Shader.SetGlobalFloat(k_GlassOnId, on ? 1f : 0f);
            if (!on)
                return;
            Shader.SetGlobalTexture(k_GlassPictureId, m_Layers.Small);
            Shader.SetGlobalVector(k_GlassFrustumId, Frustum);
            Shader.SetGlobalMatrix(k_GlassToCameraId, Matrix4x4.Rotate(Quaternion.Inverse(m_ArCamera.transform.rotation)));
        }

        void LateUpdate()
        {
            ShowInGlass(m_On && m_HasImage);
            // In the single phone view the view takes the camera's own pose, the one the image was taken
            // from, so the image sits still on the screen instead of shaking between the fused head
            // pose and each frame's (HeadPoseFusion.FollowPose). In the viewer it stays fused.
            var follow = m_On && m_Rig != null && m_Rig.IsMono ? m_ArCamera.transform : null;
            if (m_Fusion.FollowPose != follow)
            {
                m_Fusion.FollowPose = follow;
                Debug.Log(follow != null ? "[Passthrough] Phone view: the view follows the camera's pose" :
                    "[Passthrough] The view follows the fused head pose");
            }
            var sixDof = m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            if (!m_On)
            {
                if (m_Stopped != PictureWatch.Step.None)
                    StartAgain();
                if (m_ResumeWithSixDof && sixDof)
                {
                    m_ResumeWithSixDof = false;
                    SetPassthrough(true);
                }
                return;
            }
            // Switching to 3DoF turns ARCore, and so the camera, off.
            if (!sixDof)
            {
                m_Stopped = PictureWatch.Step.None;
                SetPassthrough(false);
                m_ResumeWithSixDof = true;
                return;
            }
            WatchPicture();
            if (!m_HasImage)
                return;

            // Not as it arrives: steadying it takes where the camera was, which it may not have yet then.
            if (m_NewImage && m_NewDepth != null && m_FillMaterial != null)
            {
                m_Steady ??= new DepthSteady(m_FillMaterial);
                var camera = m_ArCamera.transform;
                ShowDepth(m_Steady.Add(m_NewDepth, m_ImageToDepth, Frustum,
                    Matrix4x4.TRS(camera.localPosition, camera.localRotation, Vector3.one)));
            }
            // Its colors and outlines come from the picture, which would otherwise be the one before in them.
            else if (m_NewImage && m_RealDepth && m_ShownDepth != null && m_Layers != null)
            {
                m_Layers.Add(m_Texture, m_ShownDepth, 1f / Distance);
            }
            m_NewDepth = null;
            if (m_RealDepth && (Time.unscaledTime - m_LastDepth > k_DepthHoldSeconds || !VisionSettings.RealDepth.On || m_Rig.IsMono))
                SetRealDepth(false);
            // Only its measured depth lets the image be shown from anywhere but the camera. Through a moment without
            // depth the eyes stay, rather than go to the camera and back.
            var measured = VisionSettings.RealDepth.On && m_Rig != null && !m_Rig.IsMono && (!float.IsNegativeInfinity(m_LastDepth) || ExpectsDepth);
            var waits = ExpectsDepth;
            if (m_Rig != null)
                m_Rig.MonoEyes = !m_RealDepth && !waits;
            m_Screen.enabled = !waits;
            m_Fusion.ViewFrom = measured ? ViewFrom(HeadPoseFusion.TrueCameraToEyes, VisionSettings.SideView.Value / 100f) : Vector3.zero;
            if (m_Memory != null)
                m_Memory.HeadToCamera = -m_Fusion.ShownCameraToEyes;
            // Eased in proportion, so moving from 2 m to 0.3 m takes as long as 0.3 m to 0.045 m would.
            if (m_Memory != null)
                m_Memory.ShowLive(waits ? null : m_RealDepth && m_Layers != null ? m_Layers.Small : m_Texture, m_ArCamera.transform.localRotation, Frustum);
            var target = Mathf.Max(Distance, k_MinDistance);
            var step = 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_FocusSeconds);
            m_ShownDistance = Mathf.Exp(Mathf.Lerp(Mathf.Log(m_ShownDistance), Mathf.Log(target), step));
            var d = m_ShownDistance;
            if (m_Rig != null)
                m_Rig.FlatDistance = d;
            // The shader places the grid, from the camera itself.
            PlaceScreen(m_FrustumCenter, m_FrustumSize, d, VisionSettings.LiveView.Value / 100f - 1f);
            var screen = m_Screen.transform;
            screen.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            screen.localScale = Vector3.one;

            // Here rather than as the image arrives, when the AR camera may not have its pose yet.
            // A focus means a hand is in the image. The room behind near things comes from the memory too, so with
            // measured depth it's kept even when it isn't shown around the image.
            if (m_NewImage && m_Memory != null && (VisionSettings.FillEdges.On || m_RealDepth))
            {
                m_Memory.KeepNear(m_ArCamera.transform.localPosition);
                var hasHand = m_FocusDistance.HasValue;
                if (m_RealDepth && m_Layers != null)
                    m_Memory.Paint(m_Texture, m_ArCamera.transform.localRotation, m_FrustumCenter, m_FrustumSize, false,
                        m_Layers.Small, m_Layers.Fill, hasHand ? k_HandStep : k_LikelyHandStep);
                else
                    m_Memory.Paint(m_Texture, m_ArCamera.transform.localRotation, m_FrustumCenter, m_FrustumSize, hasHand);
            }
            m_NewImage = false;
        }
    }
}
