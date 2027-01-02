using System.Collections.Generic;
using System.IO;
using System.Linq;
using CardboardXR.Demos;
using CardboardXR.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectBootstrap
{
    // Renders the Material UI as the phone's mono view would show it, without a phone: Core's settings
    // panel and app library as built for the app, each demo's panels, and scanned surfaces, seen from
    // the head's starting point. For reviewing
    // spacing, shapes, type and icons. Writes PNGs to the folder given after -previewPath.
    // Invoke with: -executeMethod ProjectBootstrap.UiPreview.Capture -previewPath <folder>
    // That rebuilds Core and exits, so it's for a closed Editor. In an open one, CardboardXR > Preview UI
    // (CaptureInEditor) pictures the settings panel, app library and YouTube panel without either.
    public static class UiPreview
    {
        const string k_MenuPath = "CardboardXR/Preview UI";
        const string k_DesktopFolder = "CardboardXR UI Preview";

        // Not in play mode, where the panels would wake up and start running.
        [MenuItem(k_MenuPath, true)]
        static bool CanCaptureInEditor() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        // Writes PNGs to a folder on the Desktop, replacing the last ones. The open scenes stay open and
        // unsaved changes stay unsaved: the panels are made in the active scene, since Unity makes
        // objects nowhere else, but moved at once to a preview scene, which is closed when done.
        [MenuItem(k_MenuPath)]
        public static void CaptureInEditor()
        {
            if (!CanCaptureInEditor())
            {
                Debug.LogWarning("[UiPreview] Stop play mode and let scripts compile first");
                return;
            }
            var folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory), k_DesktopFolder);
            Directory.CreateDirectory(folder);
            // Adds icons named since the icon font was made, as a build does; otherwise changes nothing.
            MaterialAssets.Ensure();
            var catalog = DemoScenes.CopyWithMissingEntries();
            if (catalog == null)
                return;

            var active = SceneManager.GetActiveScene();
            var before = new HashSet<GameObject>(active.GetRootGameObjects());
            var preview = EditorSceneManager.NewPreviewScene();
            void MoveNew()
            {
                foreach (var root in active.GetRootGameObjects())
                {
                    if (!before.Contains(root))
                        SceneManager.MoveGameObjectToScene(root, preview);
                }
            }
            try
            {
                var camera = PreviewCamera();
                camera.enabled = false;
                camera.scene = preview;
                var (panel, library, core) = StereoBuilder.BuildPanelForPreview(catalog);
                MoveNew();
                RenderSettings(camera, preview, folder, panel, library);
                var youTube = Demo("CardboardXR.Demos.YouTube.YouTubeDemo, CardboardXR.Demos.YouTube");
                if (youTube != null)
                {
                    Set(youTube, "m_Core", core);
                    Call(youTube, "BuildPanel");
                    MoveNew();
                    Show(youTube, "m_Panel", M3Theme.k_PanelDistance, M3Theme.k_PanelPitch);
                    RenderYouTube(camera, preview, folder, youTube);
                }
                var crunchyroll = Demo("CardboardXR.Demos.Crunchyroll.CrunchyrollDemo, CardboardXR.Demos.Crunchyroll");
                if (crunchyroll != null)
                {
                    Set(crunchyroll, "m_Core", core);
                    Call(crunchyroll, "Build");
                    MoveNew();
                    if (youTube != null)
                        ((RectTransform)Get(youTube, "m_Panel")).gameObject.SetActive(false);
                    Show(crunchyroll, "m_Panel", M3Theme.k_PanelDistance, 0f);
                    Render(camera, Path.Combine(folder, "crunchyroll.png"), 0f, 0f, preview);
                    Call(crunchyroll, "ShowSearch", true);
                    Render(camera, Path.Combine(folder, "crunchyroll-search.png"), 0f, 0f, preview);
                    ((RectTransform)Get(crunchyroll, "m_Panel")).gameObject.SetActive(false);
                }
                var netflix = Demo("CardboardXR.Demos.Netflix.NetflixDemo, CardboardXR.Demos.Netflix");
                if (netflix != null)
                {
                    Set(netflix, "m_Core", core);
                    Call(netflix, "Build");
                    MoveNew();
                    Show(netflix, "m_Panel", M3Theme.k_PanelDistance, 0f);
                    Render(camera, Path.Combine(folder, "netflix.png"), 0f, 0f, preview);
                    // With a film on: the bar it shares with YouTube, in the window, full screen and in the cinema.
                    var bar = (CardboardXR.Demos.YouTube.PlayerBar)Get(netflix, "m_Player");
                    bar.Root.gameObject.SetActive(true);
                    ((RectTransform)Get(netflix, "m_BrowseBar")).gameObject.SetActive(false);
                    ((TMP_Text)Get(netflix, "m_Words")).text = "";
                    bar.Show(true, 1812f, 6240f);
                    Render(camera, Path.Combine(folder, "netflix-player.png"), 0f, 0f, preview);
                    bar.ShowFull(true, true);
                    RenderCinema(camera, preview, folder, (RectTransform)Get(netflix, "m_Panel"));
                    ((RectTransform)Get(netflix, "m_Panel")).gameObject.SetActive(false);
                }
                var disney = Demo("CardboardXR.Demos.Disney.DisneyDemo, CardboardXR.Demos.Disney");
                if (disney != null)
                {
                    Set(disney, "m_Core", core);
                    Call(disney, "Build");
                    MoveNew();
                    Show(disney, "m_Panel", M3Theme.k_PanelDistance, 0f);
                    Render(camera, Path.Combine(folder, "disney.png"), 0f, 0f, preview);
                    ((RectTransform)Get(disney, "m_Panel")).gameObject.SetActive(false);
                }
                var spotify = Demo("CardboardXR.Demos.Spotify.SpotifyDemo, CardboardXR.Demos.Spotify");
                if (spotify != null)
                {
                    Set(spotify, "m_Core", core);
                    Call(spotify, "Build");
                    MoveNew();
                    Show(spotify, "m_Panel", M3Theme.k_PanelDistance, 0f);
                    ((TMP_Text)Get(spotify, "m_Title")).text = "A Song With Quite a Long Name";
                    ((TMP_Text)Get(spotify, "m_Artist")).text = "Somebody, Somebody Else";
                    Call(spotify, "ShowPlayer", true);
                    Render(camera, Path.Combine(folder, "spotify-player.png"), 0f, 0f, preview);
                    ((RectTransform)Get(spotify, "m_Panel")).gameObject.SetActive(false);
                }
                var maps = Demo("CardboardXR.Demos.Maps.MapsDemo, CardboardXR.Demos.Maps");
                if (maps != null)
                {
                    Set(maps, "m_Core", core);
                    Call(maps, "Build");
                    MoveNew();
                    Show(maps, "m_Panel", M3Theme.k_PanelDistance, 0f);
                    Render(camera, Path.Combine(folder, "maps.png"), 0f, 0f, preview);
                    ((RectTransform)Get(maps, "m_Panel")).gameObject.SetActive(false);
                }
                var games = Demo("CardboardXR.Demos.Games.GamesDemo, CardboardXR.Demos.Games");
                if (games != null)
                {
                    Set(core, "m_Demos", core.GetComponent<DemoManager>());
                    Set(games, "m_Core", core);
                    Call(games, "BuildPanel");
                    MoveNew();
                    RenderGames(camera, preview, folder, games);
                }
                foreach (var window in preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<M3Canvas>()))
                    window.gameObject.SetActive(false);
                RenderDemoPanels(camera, folder, preview, MoveNew, core);
                RenderShadow(camera, preview, folder);
                Debug.Log($"[UiPreview] Wrote previews to {folder}");
            }
            finally
            {
                // Whatever a failure left behind goes too.
                MoveNew();
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(catalog);
            }
        }

        // The settings panel alone, then with each page of the app library above it.
        static void RenderSettings(Camera camera, Scene scene, string folder, RectTransform panel, AppLibrary library)
        {
            // As the app does as it starts.
            CardboardXR.Demos.Steam.SteamHome.Shelve();
            var above = (RectTransform)panel.Find("App Library");
            CardboardXR.Hands.SettingsSummoner.Place(panel, above, Vector3.zero, 0f);
            Render(camera, Path.Combine(folder, "settings-bar.png"), -12f, 0f, scene);
            var music = panel.gameObject.AddComponent<MusicLine>();
            NowPlaying.Set(music, "A Song With Quite a Long Name", "Somebody, Somebody Else", true, null, null, null, "spotify");
            Call(music, "Update");
            Render(camera, Path.Combine(folder, "settings-bar-music.png"), -12f, 0f, scene);
            NowPlaying.Clear(music);
            Call(music, "Update");
            library.Show(true);
            for (var page = 0; page < library.PageCount; page++)
            {
                // Not by the arrow button: its click only works in play mode.
                Call(library, "ShowPage", page);
                Render(camera, Path.Combine(folder, $"app-library-{page + 1}.png"), -6f, 0f, scene);
            }

            RenderOverRoom(camera, Path.Combine(folder, "app-library-glass.png"), scene);
            WindowBadge.Add(above, () => { });
            var record = RecordButton.Add(above);
            Render(camera, Path.Combine(folder, "record.png"), -6f, 0f, scene);
            record.Show(0f, 1f);
            Render(camera, Path.Combine(folder, "record-on.png"), -6f, 0f, scene);
            Object.DestroyImmediate(record.gameObject);
            library.ShowOriginals();
            for (var page = 0; page < library.PageCount; page++)
            {
                Call(library, "ShowPage", page);
                Render(camera, Path.Combine(folder, $"app-library-originals-{page + 1}.png"), -6f, 0f, scene);
            }

            // The games: none yet, then samples.
            library.ShowGames(true);
            Render(camera, Path.Combine(folder, "app-library-games-none.png"), -6f, 0f, scene);
            var samples = new List<InstalledGame> { new() { App = "mario", Title = "Mario 64", Console = "Nintendo 64", Tint = new Color(0.78f, 0.12f, 0.12f) } };
            WithSampleGames(files => samples.AddRange(CardboardXR.Demos.Games.GameFile.In(files).ConvertAll(game => game.Installed())));
            GameShelf.Add("games", () => samples);
            library.ShowGames(true);
            GameShelf.Remove("games");
            for (var page = 0; page < library.PageCount; page++)
            {
                Call(library, "ShowPage", page);
                Render(camera, Path.Combine(folder, $"app-library-games-{page + 1}.png"), -6f, 0f, scene);
            }
            library.ShowGames(false);
            RenderSteamPage(camera, folder, library, scene);

            // Off at once: fading out only works in play mode.
            above.gameObject.SetActive(false);
            library.Show(false);

            // Each page of the settings menu, with this computer's own values: the defaults, unless
            // they were changed in play mode here.
            var menu = library.GetComponent<VisionPanel>();
            menu.Show(true);
            CardboardXR.Hands.SettingsSummoner.Place(panel, (RectTransform)panel.Find("Settings Menu"), Vector3.zero, 0f);
            foreach (CardboardXR.Stereo.VisionPage page in System.Enum.GetValues(typeof(CardboardXR.Stereo.VisionPage)))
            {
                menu.ShowPage(page);
                Render(camera, Path.Combine(folder, $"settings-{page.ToString().ToLowerInvariant()}.png"), -8f, 0f, scene);
            }
            menu.ShowPage(CardboardXR.Stereo.VisionPage.Controllers);
            menu.ShowControllers(new[]
            {
                new CardboardXR.Hands.Pad { Name = "Joy-Con (L)", Battery = 0.8f },
                new CardboardXR.Hands.Pad { Name = "Joy-Con (R)", Battery = 0.65f, Charging = true, Buttons = CardboardXR.Hands.PadButtons.A | CardboardXR.Hands.PadButtons.ZR },
            });
            Render(camera, Path.Combine(folder, "settings-controllers-connected.png"), -8f, 0f, scene);
            // With the controller's ring, two steps up from the panel's Apps button.
            var pointer = camera.gameObject.AddComponent<CardboardXR.Interaction.GazePointer>();
            var focus = new CardboardXR.Interaction.ButtonFocus(pointer);
            foreach (var step in new[] { Vector2.down, Vector2.left, Vector2.left, Vector2.left, Vector2.left, Vector2.left, Vector2.up, Vector2.up })
            {
                focus.Step(step, panel);
                Debug.Log($"[UiPreview] Controller ring on {(focus.Target != null ? focus.Target.name : "nothing")}");
            }
            Render(camera, Path.Combine(folder, "settings-controller-ring.png"), -8f, 0f, scene);
            focus.Clear();
            Object.DestroyImmediate(pointer);
            panel.gameObject.SetActive(false);
        }

        // Where the demo puts it, before anything has been watched and with sample recent videos (not
        // the ones saved on this computer).
        static void RenderYouTube(Camera camera, Scene scene, string folder, Component youTube)
        {
            Call(youTube, "ShowRecents");
            Render(camera, Path.Combine(folder, "youtube-first-run.png"), M3Theme.k_PanelPitch, 0f, scene);
            ShowSampleVideos(youTube);
            Render(camera, Path.Combine(folder, "youtube.png"), M3Theme.k_PanelPitch, 0f, scene);
            Call(youTube, "ShowPage", CardboardXR.Demos.YouTube.YouTubeDemo.Page.Keyboard);
            Render(camera, Path.Combine(folder, "youtube-keyboard.png"), M3Theme.k_PanelPitch, 0f, scene);
            Call(youTube, "ShowPage", CardboardXR.Demos.YouTube.YouTubeDemo.Page.Site);
            Render(camera, Path.Combine(folder, "youtube-site.png"), M3Theme.k_PanelPitch, 0f, scene);
            Call(youTube, "ShowPage", CardboardXR.Demos.YouTube.YouTubeDemo.Page.Player);
            Render(camera, Path.Combine(folder, "youtube-player.png"), M3Theme.k_PanelPitch, 0f, scene);
            Set(youTube, "m_IsUpright", true);
            Call(youTube, "ShapeWindow");
            Render(camera, Path.Combine(folder, "youtube-short.png"), M3Theme.k_PanelPitch, 0f, scene);
            Set(youTube, "m_IsUpright", false);
            Call(youTube, "ShapeWindow");
        }

        // The menus' glass with a room of light and dark stripes behind it, as PassthroughController gives it the camera's picture.
        static void RenderOverRoom(Camera camera, string path, Scene scene)
        {
            var room = new Texture2D(256, 128, TextureFormat.RGBA32, false, true);
            for (var y = 0; y < room.height; y++)
            {
                for (var x = 0; x < room.width; x++)
                    room.SetPixel(x, y, x / 16 % 2 == 0 ? new Color(0.75f, 0.6f, 0.4f) : y / 16 % 2 == 0 ? new Color(0.1f, 0.25f, 0.5f) : new Color(0.05f, 0.05f, 0.06f));
            }
            room.Apply();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SceneManager.MoveGameObjectToScene(wall, scene);
            wall.transform.SetPositionAndRotation(Vector3.forward * 10f, Quaternion.identity);
            wall.transform.localScale = new Vector3(24f, 12f, 1f);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { mainTexture = room };
            wall.GetComponent<MeshRenderer>().sharedMaterial = material;
            Shader.SetGlobalTexture("_GlassPicture", room);
            Shader.SetGlobalVector("_GlassFrustum", new Vector4(0f, 0f, 2.4f, 1.2f));
            Shader.SetGlobalMatrix("_GlassToCamera", Matrix4x4.identity);
            Shader.SetGlobalFloat("_GlassOn", 1f);
            Render(camera, path, -6f, 0f, scene);
            Shader.SetGlobalFloat("_GlassOn", 0f);
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(room);
        }

        // From the user's seat, and looking around in it.
        static void RenderCinema(Camera camera, Scene scene, string folder, RectTransform window)
        {
            var far = Cinema.Far(Cinema.k_Rows);
            var meters = 2f * Cinema.k_HalfWidth / window.rect.width;
            var bar = (WindowBar.SizeWith(window).y - window.rect.height) / 2f * meters;
            var half = window.rect.height / 2f * meters;
            window.GetComponent<M3Canvas>().SetDistance(meters / M3Theme.DpToMeters(1f, 1f));
            window.SetPositionAndRotation(new Vector3(0f, bar / 2f, far), Quaternion.identity);
            var hall = Cinema.Open(Pose.identity, new Rect(-Cinema.k_HalfWidth, -bar / 2f - half, 2f * Cinema.k_HalfWidth, 2f * half + bar), far, Cinema.k_Rows, camera.transform);
            SceneManager.MoveGameObjectToScene(hall.gameObject, scene);
            foreach (var (name, pitch, yaw) in new[] { ("", 0f, 0f), ("-left", 4f, -70f), ("-down", -45f, 15f), ("-behind", 0f, 180f) })
                Render(camera, Path.Combine(folder, $"cinema{name}.png"), pitch, yaw, scene);
            Object.DestroyImmediate(hall.gameObject);
        }

        // YouTube's first page with made-up recent videos.
        internal static void ShowSampleVideos(Component youTube)
        {
            var recents = Get(youTube, "m_Recents");
            var videos = (List<CardboardXR.Demos.YouTube.YouTubeDemo.Video>)recents.GetType().GetField("Videos").GetValue(recents);
            foreach (var title in new[]
                     {
                         "Sample video", "Another sample video, with a title long enough to be cut off at the end of its row", "A third sample",
                     })
                videos.Add(new CardboardXR.Demos.YouTube.YouTubeDemo.Video { Id = "sample", Title = title });
            Call(youTube, "ShowRecents");
        }

        // A window over a floor and the end of a table, with the line under it, locked; then the room as the camera sees it, and a scan's waves over it.
        static void RenderShadow(Camera camera, Scene scene, string folder)
        {
            foreach (var root in scene.GetRootGameObjects())
                root.SetActive(root == camera.gameObject);
            var paint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.62f, 0.56f, 0.5f) };
            GameObject Box(Vector3 at, Vector3 size)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.position = at;
                box.transform.localScale = size;
                box.GetComponent<MeshRenderer>().sharedMaterial = paint;
                SceneManager.MoveGameObjectToScene(box, scene);
                return box;
            }
            Box(new Vector3(0f, -1.35f, 2f), new Vector3(6f, 0.1f, 6f));
            Box(new Vector3(0.75f, -0.8f, 1.7f), new Vector3(1f, 0.05f, 0.7f));
            var window = WorldUi.Panel("Shadow Window", null, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            window.position = new Vector3(0f, 0f, M3Theme.k_PanelDistance);
            SceneManager.MoveGameObjectToScene(window.gameObject, scene);
            window.GetComponent<WindowShadow>().Refresh();
            var grab = window.GetComponent<PanelGrab>();
            grab.Lock(true);
            foreach (var badge in window.GetComponentsInChildren<WindowBadge>())
                badge.Refresh();
            Render(camera, Path.Combine(folder, "window-shadow.png"), -22f, 0f, scene);
            Render(camera, Path.Combine(folder, "window-locked.png"), 0f, 0f, scene);
            var volume = VolumeSlider.Add(window);
            volume.SetVolume(0.35f);
            volume.gameObject.SetActive(true);
            volume.GetComponent<CanvasGroup>().alpha = 1f;
            var close = System.Array.Find(window.GetComponentsInChildren<WindowBadge>(), badge => !badge.IsLock && !badge.IsFullScreen);
            ((WindowBadge)Get(close, "m_Sound")).gameObject.SetActive(true);
            Call(close, "PlaceLock");
            Call(close, "ShowVolume", 0.35f);
            Render(camera, Path.Combine(folder, "window-volume.png"), 8f, 0f, scene);
            Object.DestroyImmediate(volume.gameObject);
            RenderResting(camera, scene, folder, window);
            foreach (var root in scene.GetRootGameObjects())
                root.SetActive(root == camera.gameObject || root == window.gameObject);
            RenderCameraRoom(camera, scene, folder);
        }

        // A window whose app rests, with a picture of it in its place, and without one; then the menu of open apps.
        static void RenderResting(Camera camera, Scene scene, string folder, RectTransform window)
        {
            M3.Text("Sample", window, "A sample window", M3Theme.Type.HeadlineSmall, new Vector2(0f, 60f), new Vector2(500f, 40f));
            M3.Button("Sample Button", window, "Button", M3Button.Variant.Filled, new Vector2(0f, -40f), null);
            var bar = WorldUi.Bar("Sample Bar", window, 84f);
            M3.Button("Bar Button", bar, "In the bar", M3Button.Variant.Tonal, Vector2.zero, null);
            foreach (var text in window.GetComponentsInChildren<TMP_Text>())
                text.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            window.GetComponent<WindowShadow>().Refresh();
            var picture = WindowPicture.Take(window);
            var catalog = AssetDatabase.LoadAssetAtPath<DemoCatalog>("Assets/_Project/Demos/DemoCatalog.asset");
            foreach (var (name, shown) in new[] { ("window-resting.png", picture), ("window-resting-no-picture.png", null) })
            {
                window.gameObject.SetActive(true);
                var still = WindowStill.Make(window, catalog.Demos[1], shown, () => 0.4f);
                SceneManager.MoveGameObjectToScene(still.gameObject, scene);
                Call(still, "LateUpdate");
                var shadow = still.gameObject.AddComponent<WindowShadow>();
                Call(shadow, "OnEnable");
                shadow.Refresh();
                window.gameObject.SetActive(false);
                Render(camera, Path.Combine(folder, name), 0f, 0f, scene);
                // The next picture still needs the texture.
                still.gameObject.SetActive(false);
            }
            var open = Object.FindObjectsByType<OpenAppsPanel>(FindObjectsInactive.Include).FirstOrDefault(found => found.gameObject.scene == scene) ??
                       scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<OpenAppsPanel>(true)).FirstOrDefault(found => found != null);
            if (open != null)
            {
                var menu = (RectTransform)Get(open, "m_Root");
                var panel = (RectTransform)menu.parent;
                panel.gameObject.SetActive(true);
                menu.gameObject.SetActive(true);
                foreach (var count in new[] { 0, 3, 6 })
                {
                    open.Fill(catalog.Demos.Take(count).ToList());
                    if (count > 0)
                        open.Show(catalog.Demos[0], picture);
                    CardboardXR.Hands.SettingsSummoner.Place(panel, menu, Vector3.zero, 0f, CardboardXR.Hands.SettingsSummoner.k_NearDistance);
                    Render(camera, Path.Combine(folder, $"open-apps-{count}.png"), -8f, 0f, scene);
                }
                panel.gameObject.SetActive(false);
            }
            picture?.Drop();
            window.gameObject.SetActive(true);
        }

        // The camera's picture of a striped room with a sensor's depth, at an eye 9 cm away: the stripes should be straight. The floor is 1.3 m down,
        // with a table.
        static void RenderCameraRoom(Camera camera, Scene scene, string folder)
        {
            const int w = 256, h = 192, detail = 4;
            var frustum = new Vector4(0f, 0f, 1.5f, 1.125f);
            var tilt = Quaternion.Euler(22f, 0f, 0f);
            Random.InitState(4);
            // The true distance along a ray, and what's there.
            float Hit(Vector3 way, out Color color)
            {
                var (nearest, floor) = (1e9f, way.y < 0f ? -1.3f / way.y : 1e9f);
                color = Color.gray;
                if (floor < nearest)
                {
                    var at = way * floor;
                    (nearest, color) = (floor, (Mathf.FloorToInt(at.x * 4f) + Mathf.FloorToInt(at.z * 4f) & 1) == 0 ? new Color(0.7f, 0.65f, 0.6f) : new Color(0.55f, 0.5f, 0.45f));
                }
                if (way.y < 0f && way * (-0.775f / way.y) is var on && on.x is > 0.25f and < 1.25f && on.z is > 1.35f and < 2.05f)
                    (nearest, color) = (-0.775f / way.y, new Color(0.5f, 0.35f, 0.2f));
                // A curtain in folds, 2.6 m away.
                if (way.z > 0f && 2.6f / way.z < nearest)
                {
                    var x = way.x * 2.6f / way.z;
                    (nearest, color) = (2.6f / way.z, Mathf.FloorToInt(x * 10f) % 2 == 0 ? new Color(0.3f, 0.35f, 0.6f) : new Color(0.75f, 0.75f, 0.85f));
                }
                return nearest;
            }
            Vector3 Ray(float x, float y, int width, int height) =>
                tilt * new Vector3(((x + 0.5f) / width - 0.5f) * frustum.z, ((y + 0.5f) / height - 0.5f) * frustum.w, 1f);
            var depth = new Texture2D(w, h, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
            var meters = new float[w * h];
            for (var i = 0; i < meters.Length; i++)
            {
                var way = Ray(i % w, i / w, w, h);
                meters[i] = Hit(way, out _) * Random.Range(0.99f, 1.01f);
                // Off at the curtain's folds, and at a stretch of glass.
                var x = way.x / way.z * 2.6f;
                if (meters[i] * way.z > 2.5f)
                    meters[i] *= x is > -1.1f and < -0.6f ? 2.5f : 1f + 0.12f * Mathf.Sin(x * 25f);
            }
            depth.SetPixelData(meters, 0);
            depth.Apply(false);
            var picture = new Texture2D(w * detail, h * detail, TextureFormat.RGBA32, false);
            var colors = new Color[picture.width * picture.height];
            for (var i = 0; i < colors.Length; i++)
                Hit(Ray(i % picture.width, i / picture.width, picture.width, picture.height), out colors[i]);
            picture.SetPixels(colors);
            picture.Apply(false);

            var fill = new Material(Shader.Find("CardboardXR/PassthroughFill"));
            using var room = new CardboardXR.Stereo.RoomDepth(fill);
            using var sheet = new CardboardXR.Stereo.PictureSheet(fill);
            sheet.Add(picture, depth, null, frustum, Matrix4x4.identity, 1f / 3f, 0f);
            var material = new Material(Shader.Find("CardboardXR/Passthrough")) { mainTexture = picture };
            sheet.Show(material);
            material.SetVector("_DepthFrustum", frustum);
            material.SetFloat("_RealDepth", 1f);
            material.SetFloat("_DepthWrite", 1f);
            material.SetFloat("_DepthTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            material.SetFloat("_FlatDistance", 3f);
            var screen = new GameObject("Screen", typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(screen, scene);
            screen.transform.rotation = tilt;
            screen.GetComponent<MeshFilter>().sharedMesh = CardboardXR.Stereo.PassthroughController.CreateGrid(CardboardXR.Stereo.PassthroughController.k_GridWidth, CardboardXR.Stereo.PassthroughController.k_GridHeight);
            screen.GetComponent<MeshRenderer>().sharedMaterial = material;
            var from = camera.transform.position;
            camera.transform.position = new Vector3(0.05f, 0.03f, -0.07f);
            // As it was, every edge of the depth in it, and now.
            Render(camera, Path.Combine(folder, "camera-room-own-depth.png"), -22f, 0f, scene);
            var smooth = room.Add(depth, Matrix4x4.identity, frustum, Matrix4x4.identity, 1f / 3f, 0f);
            sheet.Reset();
            sheet.Add(picture, depth, smooth, frustum, Matrix4x4.identity, 1f / 3f, 1f);
            sheet.Show(material);
            Render(camera, Path.Combine(folder, "camera-room.png"), -22f, 0f, scene);
            // The same by the lowest and the highest camera quality.
            foreach (var level in new[] { 0, CardboardXR.Stereo.CameraQuality.Names.Length - 1 })
            {
                Shader.SetGlobalFloat("_CameraFilter", CardboardXR.Stereo.CameraQuality.At(level).Filter);
                Render(camera, Path.Combine(folder, $"camera-room-{CardboardXR.Stereo.CameraQuality.Names[level].ToLowerInvariant()}.png"), -22f, 0f, scene);
            }
            Shader.SetGlobalFloat("_CameraFilter", 0f);

            var ripple = new Material(Resources.Load<Shader>("RoomRipple"));
            ripple.SetVector("_Origin", Vector3.zero);
            ripple.SetFloat("_Reach", 2.9f);
            ripple.SetFloat("_Shown", 1f);
            foreach (var (at, size) in new[] { (new Vector3(0f, -1.3f, 1.3f), new Vector3(6f, 0.01f, 2.6f)), (new Vector3(0f, 0.2f, 2.6f), new Vector3(6f, 3f, 0.01f)), (new Vector3(0.75f, -0.8f, 1.7f), new Vector3(1f, 0.05f, 0.7f)) })
            {
                var part = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
                SceneManager.MoveGameObjectToScene(part, scene);
                part.transform.position = at;
                part.transform.localScale = size;
                part.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                part.GetComponent<MeshRenderer>().sharedMaterial = ripple;
                part.GetComponent<MeshRenderer>().sortingOrder = CardboardXR.Stereo.RoomMeshScanner.k_SortingOrder;
            }
            Render(camera, Path.Combine(folder, "scan-ripple.png"), -22f, 0f, scene);
            camera.transform.position = from;
        }

        static void WithSampleGames(System.Action<string> use)
        {
            var folder = Path.Combine(Path.GetTempPath(), "cardboardxr-sample-games");
            Directory.CreateDirectory(folder);
            foreach (var name in new[] { "Sample One (USA).nds", "Sample Two.gba", "Third Sample With a Long Name.sfc", "Fourth.gb", "Fifth.cue", "Sixth.nes", "Seventh.cci" })
                File.WriteAllText(Path.Combine(folder, name), "");
            try
            {
                use(folder);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        // Without a game, and a game's two screens in the window and full screen, plain white.
        static void RenderGames(Camera camera, Scene scene, string folder, Component games)
        {
            var sound = new GameObject("Console Sound", typeof(AudioSource)).AddComponent<CardboardXR.Demos.Games.ConsoleSound>();
            SceneManager.MoveGameObjectToScene(sound.gameObject, scene);
            Set(games, "m_Sound", sound);
            Show(games, "m_Panel", M3Theme.k_PanelDistance, 0f);
            Call(games, "Say", "Pick a game: Games, below the apps");
            Call(games, "LayOut");
            Render(camera, Path.Combine(folder, "games-none.png"), 0f, 0f, scene);
            WithSampleGames(files => ((CardboardXR.Demos.Games.GamesDemo)games).OnGame(Path.Combine(files, "Sample One (USA).nds")));
            // Here it can only say that it needs an iPhone.
            Call(games, "Say", "");
            Set(games, "m_Problem", null);
            Call(games, "LayOut");
            Render(camera, Path.Combine(folder, "games-two-screens.png"), 0f, 0f, scene);
            foreach (var order in new[] { CardboardXR.Demos.Games.ScreenOrder.SameSize, CardboardXR.Demos.Games.ScreenOrder.Stacked })
            {
                Set(games, "m_Order", order);
                Call(games, "LayOut");
                ((UnityEngine.UI.RawImage)Get(games, "m_Upper")).color = Color.gray;
                Render(camera, Path.Combine(folder, $"games-{order.ToString().ToLowerInvariant()}.png"), 0f, 0f, scene);
            }
            Set(games, "m_Order", CardboardXR.Demos.Games.ScreenOrder.OneSmaller);
            Set(games, "m_IsFull", true);
            ((UnityEngine.UI.RawImage)Get(games, "m_Upper")).color = Color.gray;
            Call(games, "LayOut");
            Render(camera, Path.Combine(folder, "games-full.png"), 0f, 0f, scene);
            Set(games, "m_IsFull", false);
            WithSampleGames(files => ((CardboardXR.Demos.Games.GamesDemo)games).OnGame(Path.Combine(files, "Seventh.cci")));
            Call(games, "Say", "");
            Set(games, "m_Problem", null);
            Set(games, "m_Aspect", 400f / 480f);
            foreach (var order in new[] { CardboardXR.Demos.Games.ScreenOrder.OneSmaller, CardboardXR.Demos.Games.ScreenOrder.SameSize, CardboardXR.Demos.Games.ScreenOrder.Stacked })
            {
                Set(games, "m_Order", order);
                Call(games, "LayOut");
                ((UnityEngine.UI.RawImage)Get(games, "m_Upper")).color = Color.gray;
                Render(camera, Path.Combine(folder, $"games-3ds-{order.ToString().ToLowerInvariant()}.png"), 0f, 0f, scene);
            }
            Set(games, "m_Order", CardboardXR.Demos.Games.ScreenOrder.OneSmaller);
        }

        static Camera PreviewCamera()
        {
            var camera = new GameObject("Preview Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            return camera;
        }

        public static void Capture()
        {
            var folder = ArgumentAfter("-previewPath") ?? Path.Combine(Path.GetTempPath(), "cardboardxr-preview");
            Directory.CreateDirectory(folder);
            StereoBuilder.BuildScenes();

            var camera = PreviewCamera();

            // The settings panel as SettingsSummoner opens it, below eye level, with the app library at
            // eye level above it, one app looked at.
            var panel = (RectTransform)GameObject.Find("Gaze Panel").transform;
            var above = (RectTransform)panel.Find("App Library");
            CardboardXR.Hands.SettingsSummoner.Place(panel, above, Vector3.zero, 0f);
            Render(camera, Path.Combine(folder, "toolbar.png"), -12f, 0f);
            var library = Object.FindAnyObjectByType<AppLibrary>();
            library.Show(true);
            Render(camera, Path.Combine(folder, "library.png"), -6f, 0f);
            panel.GetComponentsInChildren<AppTileGaze>()[1].OnPointerEnter(null);
            Render(camera, Path.Combine(folder, "library-gaze.png"), -6f, 0f);
            panel.gameObject.SetActive(false);
            RenderDemoPanels(camera, folder);
            RenderSurfaces(camera, folder);
            Debug.Log($"[UiPreview] Wrote previews to {folder}");
            EditorApplication.Exit(0);
        }

        // Each demo's panels, built as the demo builds them (its private Build methods, by reflection:
        // they need nothing from Core) and filled with sample content, straight ahead.
        static void RenderDemoPanels(Camera camera, string folder, Scene? scene = null, System.Action made = null, CoreServices core = null)
        {
            var video = Demo("CardboardXR.Demos.Video.VideoDemo, CardboardXR.Demos.Video");
            if (video != null)
            {
                Call(video, "BuildPanel");
                made?.Invoke();
                var library = (System.Collections.IList)Get(video, "m_Library");
                var entryType = library.GetType().GetGenericArguments()[0];
                foreach (var (title, file, drive) in new[]
                         {
                             ("Sample_360", "Sample_360.mp4", false), ("Sample_180_sbs", "Sample_180_sbs.mp4", false),
                             ("Beach walk", "beach_360_tb.mp4", false), ("Concert", "concert_180.mp4", true),
                         })
                {
                    var entry = System.Activator.CreateInstance(entryType);
                    entryType.GetField("Title").SetValue(entry, title);
                    var format = entryType.GetField("Format").FieldType.GetMethod("FromFileName")?.Invoke(null, new object[] { file });
                    if (format != null)
                        entryType.GetField("Format").SetValue(entry, format);
                    entryType.GetField(drive ? "DriveId" : "Url").SetValue(entry, file);
                    library.Add(entry);
                }
                Set(video, "m_Current", 1);
                ((RectTransform)Get(video, "m_ControlsPage")).gameObject.SetActive(false);
                Call(video, "UpdateLibraryLabels");
                var panel = Show(video, "m_Panel", 1.5f, -12f);
                Render(camera, Path.Combine(folder, "video-library.png"), -12f, 0f, scene);
                ((RectTransform)Get(video, "m_LibraryPage")).gameObject.SetActive(false);
                ((RectTransform)Get(video, "m_ControlsPage")).gameObject.SetActive(true);
                ((TMP_Text)Get(video, "m_Title")).text = "Sample_180_sbs";
                ((TMP_Text)Get(video, "m_FormatLine")).text = "180 3D side by side";
                ((TMP_Text)Get(video, "m_Time")).text = "0:42 / 2:10";
                ((M3Slider)Get(video, "m_Seek")).Value = 0.32f;
                Render(camera, Path.Combine(folder, "video-controls.png"), -12f, 0f, scene);
                panel.gameObject.SetActive(false);
            }

            var paint = Demo("CardboardXR.Demos.Paint.PaintDemo, CardboardXR.Demos.Paint");
            if (paint != null)
            {
                Call(paint, "BuildPanel");
                made?.Invoke();
                ((M3Button)((System.Collections.IList)Get(paint, "m_Swatches"))[5]).Selected = true;
                ((M3Button[])Get(paint, "m_BrushButtons"))[0].Selected = true;
                ((M3Button[])Get(paint, "m_SizeButtons"))[1].Selected = true;
                var panel = Show(paint, "m_Panel", 1.1f, 0f);
                Render(camera, Path.Combine(folder, "paint.png"), 0f, 0f, scene);
                panel.gameObject.SetActive(false);
                RenderStrokes(camera, folder, (CardboardXR.Demos.Paint.PaintDemo)paint, scene, made);
            }

            var rush = Demo("CardboardXR.Demos.Rush.RushDemo, CardboardXR.Demos.Rush");
            if (rush != null)
            {
                Call(rush, "BuildMenu");
                Call(rush, "BuildPauseMenu");
                Call(rush, "BuildHud");
                made?.Invoke();
                ((TMP_Text)Get(rush, "m_MenuBody")).text = "Orbs fly toward you: hit them with your hand as they reach the rings.\n" +
                                                           "Face the way you want to play, then press Start.\nBest score 1240";
                var menu = Show(rush, "m_Menu", 1.6f, -8f);
                Render(camera, Path.Combine(folder, "rush-menu.png"), -8f, 0f, scene);
                menu.gameObject.SetActive(false);
                ((TMP_Text)Get(rush, "m_PauseBody")).text = "Score 860, 34 s left";
                var pause = Show(rush, "m_PauseMenu", 1.6f, -8f);
                Render(camera, Path.Combine(folder, "rush-pause.png"), -8f, 0f, scene);
                pause.gameObject.SetActive(false);
                ((TMP_Text)Get(rush, "m_HudText")).text = "860    Combo 12 ×2    0:34";
                ((TMP_Text)Get(rush, "m_Callout")).text = "Perfect";
                ((TMP_Text)Get(rush, "m_Callout")).color = M3Theme.Primary;
                Show(rush, "m_Hud", 2.4f, 10f);
                Render(camera, Path.Combine(folder, "rush-hud.png"), 0f, 0f, scene);
            }
            if (core == null)
                return;
            var portal = Demo("CardboardXR.Demos.Portal.PortalDemo, CardboardXR.Demos.Portal");
            if (portal != null)
            {
                if (rush != null)
                    ((RectTransform)Get(rush, "m_Hud")).gameObject.SetActive(false);
                Call(portal, "BuildPanel");
                made?.Invoke();
                ((TMP_Text)Get(portal, "m_Hint")).text = "Walk through the portal to step into the other world.";
                var panel = Show(portal, "m_Panel", 1.5f, 0f);
                Render(camera, Path.Combine(folder, "portal.png"), 0f, 0f, scene);
                panel.gameObject.SetActive(false);
            }
            var room = Demo("CardboardXR.Demos.MyRoom.MyRoomDemo, CardboardXR.Demos.MyRoom");
            if (room != null)
            {
                Set(core, "m_Room", core.gameObject.AddComponent<CardboardXR.Stereo.SavedRoom>());
                Set(room, "m_Core", core);
                Call(room, "BuildPanel");
                made?.Invoke();
                ((TMP_Text)Get(room, "m_Status")).text = "This is your room. The walls and furniture are where the real ones are, but things may have moved since the scan.";
                var panel = Show(room, "m_Panel", 1.5f, 0f);
                foreach (var button in panel.GetComponentsInChildren<M3Button>())
                {
                    if (button.name == "Show")
                        button.Text = "Living room, 28 Dec, you're here";
                }
                Render(camera, Path.Combine(folder, "my-room.png"), 0f, 0f, scene);
                panel.gameObject.SetActive(false);
            }
            if (Demo("CardboardXR.Demos.MyRoom.GapCards, CardboardXR.Demos.MyRoom") is { } cards)
            {
                var gaps = new[] { new CardboardXR.Stereo.RoomGap { position = new Vector3(0f, 0f, 1.8f), rotation = Quaternion.identity, size = new Vector2(0.9f, 0.7f) } };
                Call(cards, "Show", gaps, false, Pose.identity, Vector3.zero, null);
                made?.Invoke();
                Render(camera, Path.Combine(folder, "gaps.png"), 0f, 0f, scene);
                Object.DestroyImmediate(cards.gameObject);
            }
            var pets = Demo("CardboardXR.Demos.Pets.PetsDemo, CardboardXR.Demos.Pets");
            if (pets != null)
            {
                Call(pets, "BuildPanel");
                made?.Invoke();
                // One of them in the room, and the other not.
                Call(pets, "Preview", 0, "About to jump up");
                var panel = Show(pets, "m_Panel", 1.5f, 0f);
                foreach (var button in panel.GetComponentsInChildren<M3Button>())
                    button.Interactable = true;
                Render(camera, Path.Combine(folder, "pets.png"), 0f, 0f, scene);
                panel.gameObject.SetActive(false);
            }
            var steam = Demo("CardboardXR.Demos.Steam.SteamDemo, CardboardXR.Demos.Steam");
            if (steam != null)
            {
                Call(steam, "BuildPanel");
                made?.Invoke();
                var panel = Show(steam, "m_Panel", 1.5f, 0f);
                Call(steam, "Say", "Opening Steam Big Picture on your PC…");
                Render(camera, Path.Combine(folder, "steam-stream.png"), 0f, 0f, scene);
                ((Component)Get(steam, "m_Again")).gameObject.SetActive(true);
                Call(steam, "Say", CardboardXR.Demos.Steam.SteamWords.InWindow(CardboardXR.Demos.Steam.SteamState.Failed, CardboardXR.Demos.Steam.SteamProblem.NoAnswer, "GAMING-PC"));
                Render(camera, Path.Combine(folder, "steam-asleep.png"), 0f, 0f, scene);
                ((Component)Get(steam, "m_Again")).gameObject.SetActive(false);
                // Over a bright game.
                ((GameObject)Get(steam, "m_NumbersBack")).SetActive(true);
                ((TMP_Text)Get(steam, "m_Numbers")).text = "60 fps   38 ms delay   15.2 Mb/s   late: PC 12, network 10   lost 0";
                ((TMP_Text)Get(steam, "m_Words")).text = "";
                ((UnityEngine.UI.RawImage)Get(steam, "m_Picture")).color = new Color(0.8f, 0.85f, 0.9f);
                Render(camera, Path.Combine(folder, "steam-numbers.png"), 0f, 0f, scene);
                panel.gameObject.SetActive(false);
            }
        }

        // Steam's page in the app library: how to connect, the PIN, and what the PC can start.
        static void RenderSteamPage(Camera camera, string folder, AppLibrary library, Scene? scene)
        {
            var page = Get(library, "m_Page");
            var before = (CardboardXR.Demos.Steam.SteamPc.Apps, PlayerPrefs.GetString("Steam.Address", ""));
            void As(string file, CardboardXR.Demos.Steam.SteamState state, CardboardXR.Demos.Steam.SteamProblem problem, string pin, int delay)
            {
                library.ShowAppsPage();
                Call(page, "Show", state, problem, pin, "GAMING-PC", delay, 140, true);
                Call(library, "ShowPageOfApp");
                Render(camera, Path.Combine(folder, file), -6f, 0f, scene);
            }
            CardboardXR.Demos.Steam.SteamPc.Address = default;
            As("steam-first.png", CardboardXR.Demos.Steam.SteamState.Off, CardboardXR.Demos.Steam.SteamProblem.None, "", 0);
            CardboardXR.Demos.Steam.PcAddress.TryParse("100.101.102.103", out var address);
            CardboardXR.Demos.Steam.SteamPc.Address = address;
            As("steam-pin.png", CardboardXR.Demos.Steam.SteamState.Pairing, CardboardXR.Demos.Steam.SteamProblem.None, "1234", 0);
            As("steam-off.png", CardboardXR.Demos.Steam.SteamState.Failed, CardboardXR.Demos.Steam.SteamProblem.NotAllowed, "", 0);
            CardboardXR.Demos.Steam.SteamPc.Set(CardboardXR.Demos.Steam.PcApp.Parse("1\tDesktop\n2\tLow Res Desktop\n3\tSteam Big Picture"));
            As("steam-apps.png", CardboardXR.Demos.Steam.SteamState.Ready, CardboardXR.Demos.Steam.SteamProblem.None, "", 62);
            ((HomePage)page).WantsOwn = true;
            As("steam-pc.png", CardboardXR.Demos.Steam.SteamState.Ready, CardboardXR.Demos.Steam.SteamProblem.None, "", 62);
            ((HomePage)page).WantsOwn = false;
            Call(page, "Type");
            // It only takes the whole window where the library is open.
            Set(library, "m_PageShows", true);
            Call(library, "ShowPageOfApp");
            Render(camera, Path.Combine(folder, "steam-address.png"), -6f, 0f, scene);
            Set(page, "m_IsTyping", false);
            Call(library, "ShowPageOfApp");
            Set(library, "m_PageShows", false);
            CardboardXR.Demos.Steam.PcAddress.TryParse(before.Item2, out var kept);
            CardboardXR.Demos.Steam.SteamPc.Address = kept;
            CardboardXR.Demos.Steam.SteamPc.Set(before.Apps);
            library.ShowGames(false);
        }

        // Detected surfaces as a scan shows them: a floor and a table-height patch, mid-wave and after.
        // A curl with each of the drawing app's pencils, close by.
        static void RenderStrokes(Camera camera, string folder, CardboardXR.Demos.Paint.PaintDemo paint, Scene? scene, System.Action made)
        {
            var strokes = new List<GameObject>();
            var colors = new[] { new Color(0.75f, 0.75f, 0.78f), new Color(0.3f, 0.45f, 1f), new Color(1f, 0.25f, 0.25f), new Color(1f, 0.8f, 0.35f), new Color(0.2f, 0.9f, 1f) };
            var styles = new[] { "Pencil", "Ink", "Tube", "Metal", "Glow" };
            for (var i = 0; i < styles.Length; i++)
            {
                var style = (CardboardXR.Demos.Paint.BrushStyle)System.Enum.Parse(typeof(CardboardXR.Demos.Paint.BrushStyle), styles[i]);
                var stroke = new GameObject($"Stroke {styles[i]}", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<CardboardXR.Demos.Paint.PaintStroke>();
                strokes.Add(stroke.gameObject);
                stroke.Begin(style, i == 0 ? 0.006f : 0.014f, colors[i], paint.MaterialFor(style));
                for (var t = 0f; t < 1f; t += 0.008f)
                    stroke.Add(new Vector3(-0.24f + 0.48f * t + 0.03f * Mathf.Sin(t * 26f), 0.16f - i * 0.08f + 0.025f * Mathf.Cos(t * 26f), 0.6f), Vector3.back);
            }
            made?.Invoke();
            Render(camera, Path.Combine(folder, "paint-strokes.png"), 0f, 0f, scene);
            foreach (var stroke in strokes)
                Object.DestroyImmediate(stroke);
        }

        static void RenderSurfaces(Camera camera, string folder)
        {
            var material = new Material(Shader.Find("CardboardXR/Boundary"));
            Surface(material, new Vector3(0f, -1.3f, 2f), new[]
            {
                new Vector2(-2f, -1.2f), new Vector2(1.6f, -1.6f), new Vector2(2.2f, 1.4f), new Vector2(-0.4f, 2.2f), new Vector2(-2.4f, 1f),
            });
            Surface(material, new Vector3(0.6f, -0.6f, 1.3f), new[]
            {
                new Vector2(-0.45f, -0.3f), new Vector2(0.45f, -0.3f), new Vector2(0.45f, 0.3f), new Vector2(-0.45f, 0.3f),
            });
            Shader.SetGlobalMatrix("_BoundaryWorldToSession", Matrix4x4.identity);
            Shader.SetGlobalFloat("_BoundaryRadius", 0f);
            Shader.SetGlobalFloat("_BoundaryScan", 1f);
            Shader.SetGlobalVector("_BoundaryWave", new Vector4(0f, 0f, 0f, 2.4f));
            Render(camera, Path.Combine(folder, "surfaces-wave.png"), -35f, 0f);
            Shader.SetGlobalVector("_BoundaryWave", new Vector4(0f, 0f, 0f, 100f));
            Render(camera, Path.Combine(folder, "surfaces.png"), -35f, 0f);

            // Passthrough: a lit cube on the table patch, its shadow caught on the camera image (a
            // flat gray here), after the scan has faded.
            var catcher = new Material(Shader.Find("CardboardXR/ShadowCatcher"));
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer.name != "Preview Surface")
                    continue;
                renderer.sharedMaterials = new[] { catcher, material };
                renderer.sortingOrder = CardboardXR.Stereo.SurfaceMesh.SortingOrder(renderer.transform.position.y);
            }
            var light = new GameObject("Preview Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(60f, -40f, 0f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0.6f, -0.55f, 1.3f);
            cube.transform.localScale = Vector3.one * 0.1f;
            cube.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"))
            {
                color = new Color(1f, 0.75f, 0.2f),
            };
            Shader.SetGlobalFloat("_BoundaryScan", 0f);
            Shader.SetGlobalFloat("_ShadowCatcherStrength", 0.55f);
            var background = camera.backgroundColor;
            camera.backgroundColor = new Color(0.55f, 0.52f, 0.48f);
            Render(camera, Path.Combine(folder, "shadows.png"), -35f, 15f);
            camera.backgroundColor = background;
        }

        static void Surface(Material material, Vector3 position, Vector2[] boundary)
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var fades = new System.Collections.Generic.List<Vector2>();
            var triangles = new System.Collections.Generic.List<int>();
            CardboardXR.Stereo.SurfaceMesh.Build(boundary, Vector2.zero, 0.15f, vertices, fades, triangles);
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(1, fades);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var surface = new GameObject("Preview Surface", typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.position = position;
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            surface.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        internal static Component Demo(string typeName)
        {
            var type = System.Type.GetType(typeName);
            if (type == null)
            {
                Debug.LogWarning($"[UiPreview] No {typeName}");
                return null;
            }
            return new GameObject(type.Name).AddComponent(type);
        }

        const System.Reflection.BindingFlags k_Private = System.Reflection.BindingFlags.Instance |
                                                          System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        internal static void Call(object target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, k_Private).Invoke(target, arguments);

        internal static object Get(object target, string field) => Field(target, field).GetValue(target);

        internal static void Set(object target, string field, object value) => Field(target, field).SetValue(target, value);

        // Private ones of what it's built on too.
        static System.Reflection.FieldInfo Field(object target, string name)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                if (type.GetField(name, k_Private) is { } field)
                    return field;
            }
            throw new System.MissingFieldException(target.GetType().Name, name);
        }

        // A panel straight ahead at a distance and pitch, facing away from the camera as GazeCanvas expects.
        static RectTransform Show(Component target, string field, float distance, float pitch)
        {
            var panel = (RectTransform)Get(target, field);
            var direction = Quaternion.Euler(-pitch, 0f, 0f) * Vector3.forward;
            panel.SetPositionAndRotation(direction * distance, Quaternion.LookRotation(direction, Vector3.up));
            panel.gameObject.SetActive(true);
            return panel;
        }

        // The scene is for a preview scene, whose objects FindObjectsByType leaves out.
        static void Render(Camera camera, string path, float pitch, float yaw, Scene? scene = null)
        {
            camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-pitch, yaw, 0f));
            var texts = scene.HasValue
                ? scene.Value.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMP_Text>())
                : Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
            foreach (var text in texts)
                text.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            foreach (var window in scene.HasValue
                         ? scene.Value.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<M3Window>())
                         : Object.FindObjectsByType<M3Window>(FindObjectsInactive.Exclude))
                window.Refresh();
            // A landscape phone's shape.
            var texture = new RenderTexture(1600, 720, 24) { antiAliasing = 4 };
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(image);
        }

        static string ArgumentAfter(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                    return args[i + 1];
            }
            return null;
        }
    }
}
