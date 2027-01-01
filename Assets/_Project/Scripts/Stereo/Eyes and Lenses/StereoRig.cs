using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // Renders the scene once per eye and warps both images onto the screen through the viewer's lens
    // distortion, like the Cardboard SDK. Put it on the head transform that head tracking moves. The
    // eye cameras, their textures and the compositor are created at runtime.
    // Mono draws the scene once instead, straight to the whole screen with an ordinary perspective and
    // no distortion, for using the phone without a viewer: head tracking, passthrough, the hands and
    // the gaze reticle all work the same, only the presentation changes. The "mono" launch option (1)
    // starts in it, and SetMono switches at runtime.
    // The user's settings (VisionSettings) adjust the viewer's lens numbers, the picture and its quality.
    public class StereoRig : MonoBehaviour
    {
        // Only the compositor camera draws this layer, and the eye cameras never see it.
        public const int CompositorLayer = 31;
        // Seen by only one eye, for stereo images such as 3D video, where each eye has its own
        // picture. The mono view shows the left eye's.
        public const int LeftEyeOnlyLayer = 27;
        public const int RightEyeOnlyLayer = 28;

        // The camera's view of the room: the live image and what it saw earlier (PassthroughController).
        public const int PassthroughLayer = 29;

        [SerializeField] ViewerParams m_Viewer = ViewerParams.CardboardV1;
        [Tooltip("Physical landscape screen size in meters. Zero uses the size the device reports.")]
        [SerializeField] Vector2 m_ScreenSizeOverride;
        [SerializeField] Shader m_DistortionShader;
        [SerializeField] float m_NearClip = 0.05f;
        [SerializeField] float m_FarClip = 1000f;
        [SerializeField] Color m_BackgroundColor = new(0.1f, 0.1f, 0.12f);
        [Tooltip("Keep the CPU at most one frame ahead of the GPU: lower latency, a little less throughput.")]
        [SerializeField] bool m_LowLatency = true;
        [Tooltip("Cardboard's alignment marker: a line up from the bottom center that lines up with the middle of the viewer.")]
        [SerializeField] bool m_AlignmentMarker = true;
        [Tooltip("Draw one full-screen view without the viewer's lens distortion. The \"mono\" launch option sets it.")]
        [SerializeField] bool m_Mono;

        static readonly int k_GradeId = Shader.PropertyToID("_Grade");
        static readonly int k_EdgeFadeId = Shader.PropertyToID("_EdgeFade");
        static readonly int k_CrispId = Shader.PropertyToID("_Crisp");
        // For the camera's view, which is softer than what's drawn (Passthrough.shader).
        static readonly int k_CameraCrispId = Shader.PropertyToID("_CameraCrisp");

        // Eye texture resolution relative to half the screen each, and its anti-aliasing samples.
        float m_RenderScale = 1f;
        int m_Msaa = 2;
        // The viewer with the user's lens settings, which is what's drawn for.
        ViewerParams m_Adjusted;
        // A setting that needs the eyes made again changed. Once a frame does, however many did.
        bool m_RebuildNeeded;

        readonly Camera[] m_EyeCameras = new Camera[2];
        readonly Vector3[] m_EyeOffsets = new Vector3[2];
        bool m_MonoEyes;
        float m_FlatDistance = 2f;
        bool m_OnlyPassthrough;
        readonly RenderTexture[] m_EyeTextures = new RenderTexture[2];
        readonly Mesh[] m_Meshes = new Mesh[2];
        readonly Material[] m_Materials = new Material[2];
        Mesh m_MarkerMesh;
        Material m_MarkerMaterial;
        Texture2D m_MarkerTexture;
        GameObject m_Compositor;
        LensDistortion m_Lens;

        // Whether the scene is drawn once to the whole screen, instead of once per eye through the
        // viewer's lenses.
        public bool IsMono => m_Mono;

        // Puts both eyes at one point, so nothing the eye cameras draw has any disparity. Passthrough
        // turns it on: its picture is one flat image shown to both eyes at a single depth, and virtual
        // objects drawn with real depth fight it, which is seen as doubling. With the eyes together the
        // whole view agrees with itself, as a flat window (FlatDistance away). It costs the stereo depth of
        // virtual objects, so VR leaves it off, and so does passthrough where the room's depth is measured. Each eye keeps its own lens frustum, which its distortion
        // expects; only the separation goes.
        public bool MonoEyes
        {
            get => m_MonoEyes;
            set
            {
                if (m_MonoEyes == value)
                    return;
                m_MonoEyes = value;
                PlaceEyes();
            }
        }

        // How far away the view seems while MonoEyes, in meters. With both eyes at one point and nothing
        // more, everything has the eyes looking straight ahead, as at the horizon, while its size says it's
        // near, which feels wrong. Each eye's picture is shifted as a flat window this far away would be.
        public float FlatDistance
        {
            get => m_FlatDistance;
            set
            {
                value = Mathf.Max(0.3f, value);
                if (Mathf.Abs(value - m_FlatDistance) < 0.005f)
                    return;
                m_FlatDistance = value;
                if (m_MonoEyes)
                    PlaceEyes();
            }
        }

        // Shifts a projection as if its eye were offset sideways by offset meters, for things distance away.
        public static Matrix4x4 Converge(Matrix4x4 projection, float offset, float distance)
        {
            projection.m02 += projection.m00 * offset / distance;
            return projection;
        }

        // Draws the camera's view of the room and nothing else, for under a page that covers Unity and
        // draws the rest itself (YouTubeDemo).
        public bool OnlyPassthrough
        {
            get => m_OnlyPassthrough;
            set
            {
                m_OnlyPassthrough = value;
                for (var i = 0; i < 2; i++)
                {
                    if (m_EyeCameras[i] != null)
                        m_EyeCameras[i].cullingMask = EyeMask((Eye)i);
                }
            }
        }

        // What an eye sees; the phone view's one eye is the left.
        int EyeMask(Eye eye) => m_OnlyPassthrough
            ? 1 << PassthroughLayer
            : ~(1 << CompositorLayer | 1 << (eye == Eye.Left ? RightEyeOnlyLayer : LeftEyeOnlyLayer));

        public ViewerParams Viewer
        {
            // As adjusted by the user, which anything else drawing for the lenses should match.
            get => m_Adjusted ?? m_Viewer;
            set
            {
                m_Viewer = value;
                m_Adjusted = null;
                VisionSettings.Viewer = value;
                if (isActiveAndEnabled)
                    Rebuild();
            }
        }

        void OnEnable()
        {
            VisionSettings.Changed += OnSettingChanged;
            ApplyFrameRate();
            ReadQuality();
            m_Mono = LaunchOptions.GetInt("mono", m_Mono ? 1 : 0) != 0;
            // One frame at a time is the least delay, for as long as a frame fits in its time (FramePace). (What once held it at 60 fps was Unity's
            // CADisplayLink, each frame waiting for the last to reach the screen; the Metal display
            // link setting in ProjectSetup fixed that.)
            // As the app starts that's too early on an iPhone, and KeepPace does it from the first frame on.
            if (m_LowLatency && DeviceState.TakesOneFrame)
                QualitySettings.maxQueuedFrames = 1;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Viewers hold the phone landscape-left. With auto-rotation allowed, Unity switched
            // Screen.orientation to Portrait when the phone tilted in a viewer.
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Debug.Log($"[Stereo] Target {k_FrameRate} fps, max queued frames {QualitySettings.maxQueuedFrames}, " +
                      $"render scale {m_RenderScale:F2}, MSAA {m_Msaa}x, {(m_Mono ? "mono" : "stereo")}");
            Rebuild();
        }

        void OnDisable()
        {
            VisionSettings.Changed -= OnSettingChanged;
            Teardown();
        }

        void Update()
        {
            if (m_RebuildNeeded)
                Rebuild();
            KeepPace();
        }

        readonly FramePace m_Pace = new();
        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        GyroHeadTracker m_Tracker;
        float m_NextPaceCheck;
        bool m_IsHot;

        // What the graphics took for the last picture that's known, in milliseconds, for what can be drawn more simply (FurBudget). 0 until then.
        public static float GraphicsMs { get; private set; }

        // Which frame rate is kept with one frame at a time or two, and by how large the eyes are drawn.
        void KeepPace()
        {
            var graphics = FrameTimingManager.GetLatestTimings(1, m_Timing) > 0 ? (float)m_Timing[0].gpuFrameTime : 0f;
            GraphicsMs = graphics;
            var changed = m_Pace.Update(Time.unscaledDeltaTime, graphics, m_IsHot, m_RenderScale);
            var news = DeviceState.FrameBegan(out var freeFor);
            if (news != DeviceState.News.None)
            {
                changed |= m_Pace.Queue < 2;
                m_Pace.Spare();
                Debug.Log($"[Stereo] {news}: this frame took {Time.unscaledDeltaTime * 1000f:F0} ms, {freeFor * 1000f:F0} of them waiting for the screen with nothing else to do; a spare frame for {FramePace.k_SpareSeconds:F0} s");
            }
            if (!changed && Time.unscaledTime < m_NextPaceCheck)
                return;
            m_NextPaceCheck = Time.unscaledTime + 1f;
            m_IsHot = DeviceState.IsHot;
            // About to overheat, iOS has Unity draw half as often, and one at a time was the slower then. Before that only late frames count: warm alone, two
            // at once was a frame of delay for nothing.
            var queue = FramePace.Allowed(m_IsHot || !m_LowLatency ? 2 : m_Pace.Queue, QualitySettings.maxQueuedFrames, DeviceState.TakesOneFrame);
            if (QualitySettings.maxQueuedFrames != queue)
                QualitySettings.maxQueuedFrames = queue;
            DeviceState.SetFrameLatency(queue);
            // A frame more on its way to the screen is a frame more to look ahead.
            if (m_Tracker == null)
                TryGetComponent(out m_Tracker);
            if (m_Tracker != null)
                m_Tracker.QueuedSeconds = (queue - 1f) / k_FrameRate;
            if (!changed)
                return;
            if (!m_Mono)
                ResizeEyes();
            Debug.Log($"[Stereo] Keeping {k_FrameRate} fps: {queue} frame{(queue > 1 ? "s" : "")} at once, eyes at scale {m_Pace.Scale(m_RenderScale):F2} of {m_RenderScale:F2}, graphics {graphics:F1} ms");
        }

        // Only the pictures: the cameras and the lenses stay as they are.
        void ResizeEyes()
        {
            for (var i = 0; i < 2; i++)
            {
                var old = m_EyeTextures[i];
                if (old == null || m_EyeCameras[i] == null)
                    continue;
                var size = EyeSize((Eye)i);
                if (old.width == size.x && old.height == size.y)
                    continue;
                m_EyeTextures[i] = MakeEyeTexture((Eye)i, size);
                m_EyeCameras[i].targetTexture = m_EyeTextures[i];
                if (m_Materials[i] != null)
                    m_Materials[i].mainTexture = m_EyeTextures[i];
                old.Release();
                Destroy(old);
            }
        }

        Vector2Int EyeSize(Eye eye) => EyeTextureSize(m_Lens.GetFieldOfView(eye), m_Adjusted.screenToLensDistance, m_PixelsPerMeter, m_Pace.Scale(m_RenderScale));

        RenderTexture MakeEyeTexture(Eye eye, Vector2Int size) => new(size.x, size.y, 24)
        {
            name = $"{eye} Eye",
            antiAliasing = m_Msaa,
        };

        float m_PixelsPerMeter;

        // Always this, however fast the display is: it's the camera's own rate, so the room and what's drawn over it move together, the
        // hand models fit in a frame, and the phone stays cooler than at 120.
        public const int k_FrameRate = 60;

        const float k_MaxEyePixels = 3072f;

        static void ApplyFrameRate()
        {
            Application.targetFrameRate = k_FrameRate;
            // The frame-rate target doesn't switch the panel's refresh rate by itself.
            DisplayRefreshRate.Request(k_FrameRate);
        }

        // Both cost fill rate and bandwidth, which is heat. They're launch options too (renderScale,
        // msaa), so a run can be compared against another while the phone is unplugged.
        void ReadQuality()
        {
            m_RenderScale = Mathf.Clamp(VisionSettings.Sharpness.Value / 100f * CameraQuality.Now.Eyes, 0.25f, 2f);
            var samples = VisionSettings.Smoothing.Value;
            // A render texture takes 1, 2, 4 or 8 samples and throws on anything else.
            m_Msaa = samples >= 8 ? 8 : samples >= 4 ? 4 : samples >= 2 ? 2 : 1;
        }

        void OnSettingChanged(VisionSetting setting)
        {
            if (setting == VisionSettings.Sharpness || setting == VisionSettings.Smoothing || setting == VisionSettings.CameraQuality)
            {
                var (scale, samples) = (m_RenderScale, m_Msaa);
                ReadQuality();
                m_RebuildNeeded |= scale != m_RenderScale || samples != m_Msaa;
            }
            else if (VisionSettings.IsLens(setting))
            {
                m_RebuildNeeded = true;
            }
            else if (setting == VisionSettings.Depth)
            {
                PlaceEyes();
            }
            else if (setting == VisionSettings.PhoneZoom)
            {
                if (m_Mono && m_EyeCameras[0] != null)
                    m_EyeCameras[0].fieldOfView = setting.Value;
            }
            else if (setting.Page == VisionPage.Picture || setting == VisionSettings.EdgeFade || setting == VisionSettings.Crispness)
            {
                foreach (var material in m_Materials)
                    ApplyPicture(material);
            }
        }

        // The picture settings, which the distortion shader draws with. The shader's own defaults leave
        // the picture as it is, which the alignment marker keeps.
        static void ApplyPicture(Material material)
        {
            if (material == null)
                return;
            material.SetVector(k_GradeId, new Vector4(VisionSettings.Brightness.Value / 100f, VisionSettings.Contrast.Value / 100f,
                VisionSettings.Saturation.Value / 100f, VisionSettings.Warmth.Value / 100f));
            material.SetFloat(k_EdgeFadeId, VisionSettings.EdgeFade.Value / 100f);
            material.SetFloat(k_CrispId, VisionSettings.Crispness.Value / 100f);
            Shader.SetGlobalFloat(k_CameraCrispId, VisionSettings.Crispness.Value / 100f);
        }

        // The left eye's picture as last drawn, before it's bent for the lens, and where its middle of view is, as shares from the bottom left. False without
        // one, as while something else draws the view. In mono it's what's on the screen.
        public bool TryGetEyePicture(out Texture picture, out Vector2 middle)
        {
            picture = m_Mono ? null : m_EyeTextures[0];
            middle = new Vector2(0.5f, 0.5f);
            if (picture == null || !isActiveAndEnabled)
                return false;
            var view = m_Lens.GetFieldOfView(Eye.Left);
            var (left, right, bottom, top) = (Mathf.Tan(view.x), Mathf.Tan(view.y), Mathf.Tan(view.z), Mathf.Tan(view.w));
            middle = new Vector2(left / (left + right), bottom / (bottom + top));
            return true;
        }

        // Switches between the two eyes through the viewer's lenses and one view on the whole screen.
        // How many of an eye's pixels something straight ahead is across that's this wide for its distance, or 0 if it isn't drawn for two eyes.
        public float PixelsAcross(float widthForDistance)
        {
            var eye = m_Mono ? null : m_EyeTextures[0];
            if (eye == null)
                return 0f;
            var view = m_Lens.GetFieldOfView(Eye.Left);
            return widthForDistance * eye.width / (Mathf.Tan(view.x) + Mathf.Tan(view.y));
        }

        // Where an eye sees a point of the world on the phone's screen, through its lens: shares from the bottom left. False if it's
        // behind the eye or far out of its view. In mono either eye is the one view.
        public bool TryToScreen(Eye eye, Vector3 world, out Vector2 at)
        {
            at = default;
            var eyeCamera = m_EyeCameras[m_Mono ? 0 : (int)eye];
            if (eyeCamera == null)
                return false;
            var seen = eyeCamera.WorldToViewportPoint(world);
            if (seen.z < 0.05f || Mathf.Abs(seen.x - 0.5f) > 2f || Mathf.Abs(seen.y - 0.5f) > 2f)
                return false;
            at = m_Mono ? (Vector2)seen : m_Lens.TextureUvToScreenUv(seen, eye);
            return true;
        }

        public void ToggleMono() => SetMono(!m_Mono);

        public void SetMono(bool mono)
        {
            if (mono == m_Mono)
                return;
            m_Mono = mono;
            Debug.Log($"[Stereo] {(mono ? "Mono: one view on the whole screen, no viewer needed" : "Stereo: one view per eye through the viewer")}");
            if (isActiveAndEnabled)
                Rebuild();
        }

        void Rebuild()
        {
            m_RebuildNeeded = false;
            Teardown();

            string source;
            Vector2 screenSize;
            if (m_ScreenSizeOverride.x > 0f && m_ScreenSizeOverride.y > 0f)
            {
                screenSize = m_ScreenSizeOverride;
                source = "override";
            }
            else
            {
                screenSize = ScreenMetrics.GetScreenSizeMeters(out source);
            }

            var viewer = m_Adjusted = VisionSettings.Adjusted(m_Viewer, screenSize.y);
            m_Lens = new LensDistortion(viewer, screenSize.x, screenSize.y);
            var fov = m_Lens.GetFieldOfView(Eye.Left) * Mathf.Rad2Deg;
            Debug.Log($"[Stereo] {viewer.model}: screen {screenSize.x:F4} x {screenSize.y:F4} m ({source}), " +
                      $"left eye fov L{fov.x:F1} R{fov.y:F1} B{fov.z:F1} T{fov.w:F1}");
            // In full, for Tools/record_eye.py, which undoes the lens distortion in screen recordings.
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log("[Stereo] Viewer lens: " + string.Format(invariant,
                "screenToLens {0:F4} interLens {1:F4} trayToLens {2:F4} alignment {3} fov {4} k {5}",
                viewer.screenToLensDistance, viewer.interLensDistance, viewer.trayToLensDistance, (int)viewer.verticalAlignment,
                string.Join(",", System.Array.ConvertAll(viewer.leftEyeFieldOfViewAngles, a => a.ToString("F2", invariant))),
                string.Join(",", System.Array.ConvertAll(viewer.distortionCoefficients, c => c.ToString("F5", invariant)))));

            if (m_Mono)
            {
                // One camera on the whole screen: no eye textures to warp, so no compositor, no
                // distortion meshes and no alignment marker, and the scene is drawn once instead of
                // twice. It sits midway between where the eyes would be.
                CreateMonoEye();
                return;
            }

            CreateEye(Eye.Left, screenSize.y);
            CreateEye(Eye.Right, screenSize.y);
            PlaceEyes();
            CreateCompositor(screenSize);
        }

        // The mono view: an ordinary perspective camera drawing straight to the screen, kept in
        // m_EyeCameras[0] so Teardown clears it like any other eye.
        void CreateMonoEye()
        {
            var eyeObject = new GameObject("Mono Eye");
            eyeObject.transform.SetParent(transform, false);
            eyeObject.transform.localPosition = (m_Lens.GetEyeOffset(Eye.Left) + m_Lens.GetEyeOffset(Eye.Right)) / 2f;

            var eyeCamera = eyeObject.AddComponent<Camera>();
            eyeCamera.stereoTargetEye = StereoTargetEyeMask.None;
            eyeCamera.clearFlags = CameraClearFlags.SolidColor;
            eyeCamera.backgroundColor = m_BackgroundColor;
            eyeCamera.nearClipPlane = m_NearClip;
            eyeCamera.farClipPlane = m_FarClip;
            eyeCamera.cullingMask = EyeMask(Eye.Left);
            // The viewer's own is far wider, which only makes sense seen through its lenses.
            eyeCamera.fieldOfView = VisionSettings.PhoneZoom.Value;
            eyeCamera.depth = 0;
            m_EyeCameras[0] = eyeCamera;
        }

        // How large to draw an eye's picture, so that scale 1 is one pixel for each of the screen's in the middle of the lens,
        // where it's looked at the most. It goes by how much the eye sees: with a fixed size, a wider view was a softer one.
        // view is in radians, as LensDistortion gives it. Pure, for testing.
        public static Vector2Int EyeTextureSize(Vector4 view, float focalLength, float pixelsPerMeter, float scale)
        {
            var perTangent = pixelsPerMeter * focalLength * scale;
            var size = perTangent * new Vector2(Mathf.Tan(view.x) + Mathf.Tan(view.y), Mathf.Tan(view.z) + Mathf.Tan(view.w));
            // Smaller as a whole if it's too large, to keep its shape.
            size *= Mathf.Min(1f, k_MaxEyePixels / Mathf.Max(size.x, size.y));
            return new Vector2Int(Mathf.Max(16, Mathf.RoundToInt(size.x)), Mathf.Max(16, Mathf.RoundToInt(size.y)));
        }

        void CreateEye(Eye eye, float screenHeight)
        {
            var index = (int)eye;
            m_PixelsPerMeter = Screen.height / screenHeight;
            var size = EyeSize(eye);
            Debug.Log($"[Stereo] {eye} eye drawn at {size.x}x{size.y}");
            m_EyeTextures[index] = MakeEyeTexture(eye, size);

            var eyeObject = new GameObject($"{eye} Eye");
            eyeObject.transform.SetParent(transform, false);
            m_EyeOffsets[index] = m_Lens.GetEyeOffset(eye);
            eyeObject.transform.localPosition = m_EyeOffsets[index];

            var eyeCamera = eyeObject.AddComponent<Camera>();
            eyeCamera.stereoTargetEye = StereoTargetEyeMask.None;
            eyeCamera.clearFlags = CameraClearFlags.SolidColor;
            eyeCamera.backgroundColor = m_BackgroundColor;
            eyeCamera.nearClipPlane = m_NearClip;
            eyeCamera.farClipPlane = m_FarClip;
            eyeCamera.cullingMask = EyeMask(eye);
            eyeCamera.depth = -1;
            eyeCamera.targetTexture = m_EyeTextures[index];
            // Asymmetric frustum from the lens field of view; set after the clip planes.
            eyeCamera.projectionMatrix = m_Lens.GetProjectionMatrix(eye, m_NearClip, m_FarClip);
            m_EyeCameras[index] = eyeCamera;
        }

        // Each eye at its lens offset, more or less apart for the user's 3D depth, or both at the point
        // between them while MonoEyes. The phone view's one eye is already there.
        void PlaceEyes()
        {
            if (m_Mono)
                return;
            var together = (m_EyeOffsets[0] + m_EyeOffsets[1]) / 2f;
            var depth = VisionSettings.Depth.Value / 100f;
            for (var i = 0; i < 2; i++)
            {
                if (m_EyeCameras[i] == null)
                    continue;
                m_EyeCameras[i].transform.localPosition = m_MonoEyes ? together : Vector3.LerpUnclamped(together, m_EyeOffsets[i], depth);
                var projection = m_Lens.GetProjectionMatrix((Eye)i, m_NearClip, m_FarClip);
                m_EyeCameras[i].projectionMatrix =
                    m_MonoEyes ? Converge(projection, (m_EyeOffsets[i].x - together.x) * depth, m_FlatDistance) : projection;
            }
        }

        void CreateCompositor(Vector2 screenSize)
        {
            m_Compositor = new GameObject("Distortion Compositor") { layer = CompositorLayer };
            var compositorCamera = m_Compositor.AddComponent<Camera>();
            compositorCamera.stereoTargetEye = StereoTargetEyeMask.None;
            compositorCamera.clearFlags = CameraClearFlags.SolidColor;
            compositorCamera.backgroundColor = Color.black;
            compositorCamera.cullingMask = 1 << CompositorLayer;
            compositorCamera.orthographic = true;
            compositorCamera.nearClipPlane = 0.01f;
            compositorCamera.farClipPlane = 10f;
            compositorCamera.allowHDR = false;
            compositorCamera.allowMSAA = false;
            compositorCamera.depth = 0;

            for (var i = 0; i < 2; i++)
            {
                var eye = (Eye)i;
                m_Meshes[i] = m_Lens.CreateDistortionMesh(eye);
                m_Materials[i] = new Material(m_DistortionShader)
                {
                    name = $"{eye} Distortion",
                    mainTexture = m_EyeTextures[i],
                };
                ApplyPicture(m_Materials[i]);
                AddCompositorMesh($"{eye} Distortion Mesh", m_Meshes[i], m_Materials[i]);
            }

            if (m_AlignmentMarker)
                CreateAlignmentMarker(screenSize);
        }

        // A solid line through the same shader, drawn after the eye images so it covers their edges.
        void CreateAlignmentMarker(Vector2 screenSize)
        {
            m_MarkerMesh = AlignmentMarker.CreateMesh(new Vector2Int(Screen.width, Screen.height), screenSize);
            m_MarkerTexture = new Texture2D(1, 1) { name = "Alignment Marker" };
            m_MarkerTexture.SetPixel(0, 0, AlignmentMarker.DefaultColor);
            m_MarkerTexture.Apply();
            m_MarkerMaterial = new Material(m_DistortionShader)
            {
                name = "Alignment Marker",
                mainTexture = m_MarkerTexture,
                renderQueue = (int)RenderQueue.Overlay + 1,
            };
            AddCompositorMesh("Alignment Marker", m_MarkerMesh, m_MarkerMaterial);
        }

        void AddCompositorMesh(string name, Mesh mesh, Material material)
        {
            // The shader places vertices on the screen itself, so the transform is irrelevant;
            // huge bounds keep the renderer from being culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            var meshObject = new GameObject(name) { layer = CompositorLayer };
            meshObject.transform.SetParent(m_Compositor.transform, false);
            meshObject.transform.localPosition = Vector3.forward;
            meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = meshObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        void Teardown()
        {
            for (var i = 0; i < 2; i++)
            {
                if (m_EyeCameras[i] != null)
                    Destroy(m_EyeCameras[i].gameObject);
                if (m_EyeTextures[i] != null)
                {
                    m_EyeTextures[i].Release();
                    Destroy(m_EyeTextures[i]);
                }
                if (m_Meshes[i] != null)
                    Destroy(m_Meshes[i]);
                if (m_Materials[i] != null)
                    Destroy(m_Materials[i]);
                m_EyeCameras[i] = null;
                m_EyeTextures[i] = null;
                m_Meshes[i] = null;
                m_Materials[i] = null;
            }

            if (m_MarkerMesh != null)
                Destroy(m_MarkerMesh);
            if (m_MarkerMaterial != null)
                Destroy(m_MarkerMaterial);
            if (m_MarkerTexture != null)
                Destroy(m_MarkerTexture);
            m_MarkerMesh = null;
            m_MarkerMaterial = null;
            m_MarkerTexture = null;

            if (m_Compositor != null)
                Destroy(m_Compositor);
            m_Compositor = null;
        }
    }
}
