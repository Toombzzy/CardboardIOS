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
                var games = Demo("CardboardXR.Demos.Games.GamesDemo, CardboardXR.Demos.Games");
                if (games != null)
                {
                    Set(core, "m_Demos", core.GetComponent<DemoManager>());
                    Set(games, "m_Core", core);
                    Call(games, "BuildPanel");
                    MoveNew();
                    RenderGames(camera, preview, folder, games);
                }
                RenderFloorShadow(camera, preview, folder);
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
            var above = (RectTransform)panel.Find("App Library");
            CardboardXR.Hands.SettingsSummoner.Place(panel, above, Vector3.zero, 0f);
            Render(camera, Path.Combine(folder, "settings-bar.png"), -12f, 0f, scene);
            library.Show(true);
            for (var page = 0; page < library.PageCount; page++)
            {
                // Not by the arrow button: its click only works in play mode.
                Call(library, "ShowPage", page);
                Render(camera, Path.Combine(folder, $"app-library-{page + 1}.png"), -6f, 0f, scene);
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
            var recents = Get(youTube, "m_Recents");
            var videos = (List<CardboardXR.Demos.YouTube.YouTubeDemo.Video>)recents.GetType().GetField("Videos").GetValue(recents);
            foreach (var title in new[]
                     {
                         "Sample video", "Another sample video, with a title long enough to be cut off at the end of its row", "A third sample",
                     })
                videos.Add(new CardboardXR.Demos.YouTube.YouTubeDemo.Video { Id = "sample", Title = title });
            Call(youTube, "ShowRecents");
            Render(camera, Path.Combine(folder, "youtube.png"), M3Theme.k_PanelPitch, 0f, scene);
            Call(youTube, "ShowPage", CardboardXR.Demos.YouTube.YouTubeDemo.Page.Keyboard);
            Render(camera, Path.Combine(folder, "youtube-keyboard.png"), M3Theme.k_PanelPitch, 0f, scene);
            Call(youTube, "ShowPage", CardboardXR.Demos.YouTube.YouTubeDemo.Page.Site);
            Render(camera, Path.Combine(folder, "youtube-site.png"), M3Theme.k_PanelPitch, 0f, scene);
        }

        // A window over a floor and the end of a table, its shadow straight down, and with a lamp behind it on the left.
        static void RenderFloorShadow(Camera camera, Scene scene, string folder)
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
            var window = WorldUi.Panel("Shadow Window", null, new Vector2(640f, 400f), M3Theme.k_PanelDistance);
            window.position = new Vector3(0f, 0f, M3Theme.k_PanelDistance);
            SceneManager.MoveGameObjectToScene(window.gameObject, scene);
            var corners = new Vector3[4];
            window.GetWorldCorners(corners);
            var mesh = new Mesh();
            var shadow = new GameObject("Shadow", typeof(MeshFilter), typeof(MeshRenderer));
            SceneManager.MoveGameObjectToScene(shadow, scene);
            shadow.GetComponent<MeshFilter>().sharedMesh = mesh;
            shadow.GetComponent<MeshRenderer>().sharedMaterial = FloorShadow.Material;
            FloorShadow.Material.SetFloat("_Alpha", 1f);
            foreach (var (name, slope) in new[] { ("window-shadow", Vector3.zero), ("window-shadow-lamp", new Vector3(0.25f, 0f, -0.3f)) })
            {
                FloorShadow.Build(FloorShadow.From(corners), slope, (from, way) =>
                {
                    var onTable = from + way * ((from.y + 0.775f) / -way.y);
                    return onTable.x is > 0.25f and < 1.25f && onTable.z is > 1.35f and < 2.05f ? -0.775f : -1.3f;
                }, mesh);
                Render(camera, Path.Combine(folder, $"{name}.png"), -22f, 0f, scene);
            }
        }

        static void WithSampleGames(System.Action<string> use)
        {
            var folder = Path.Combine(Path.GetTempPath(), "cardboardxr-sample-games");
            Directory.CreateDirectory(folder);
            foreach (var name in new[] { "Sample One (USA).nds", "Sample Two.gba", "Third Sample With a Long Name.sfc", "Fourth.gb", "Fifth.cue", "Sixth.nes" })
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
            Call(games, "Say", "");
            Render(camera, Path.Combine(folder, "games-two-screens.png"), 0f, 0f, scene);
            Set(games, "m_IsFull", true);
            ((UnityEngine.UI.RawImage)Get(games, "m_Upper")).color = Color.gray;
            Call(games, "LayOut");
            Render(camera, Path.Combine(folder, "games-full.png"), 0f, 0f, scene);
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
        static void RenderDemoPanels(Camera camera, string folder)
        {
            var video = Demo("CardboardXR.Demos.Video.VideoDemo, CardboardXR.Demos.Video");
            if (video != null)
            {
                Call(video, "BuildPanel");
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
                panel.sizeDelta = new Vector2(600f, 536f);
                Render(camera, Path.Combine(folder, "video-library.png"), -12f, 0f);
                ((RectTransform)Get(video, "m_LibraryPage")).gameObject.SetActive(false);
                ((RectTransform)Get(video, "m_ControlsPage")).gameObject.SetActive(true);
                panel.sizeDelta = new Vector2(600f, 352f);
                ((TMP_Text)Get(video, "m_Title")).text = "Sample_180_sbs";
                ((TMP_Text)Get(video, "m_FormatLine")).text = "180 3D side by side";
                ((TMP_Text)Get(video, "m_Time")).text = "0:42 / 2:10";
                ((M3Slider)Get(video, "m_Seek")).Value = 0.32f;
                Render(camera, Path.Combine(folder, "video-controls.png"), -12f, 0f);
                panel.gameObject.SetActive(false);
            }

            var paint = Demo("CardboardXR.Demos.Paint.PaintDemo, CardboardXR.Demos.Paint");
            if (paint != null)
            {
                Call(paint, "BuildPanel");
                ((TMP_Text)Get(paint, "m_Status")).text = "3 strokes. Pinch in the air to paint; look here and pinch to choose.";
                ((M3Button)((System.Collections.IList)Get(paint, "m_Swatches"))[5]).Selected = true;
                ((M3Button[])Get(paint, "m_BrushButtons"))[0].Selected = true;
                ((M3Button[])Get(paint, "m_SizeButtons"))[1].Selected = true;
                var panel = Show(paint, "m_Panel", 1.1f, 0f);
                Render(camera, Path.Combine(folder, "paint.png"), 0f, 0f);
                panel.gameObject.SetActive(false);
            }

            var rush = Demo("CardboardXR.Demos.Rush.RushDemo, CardboardXR.Demos.Rush");
            if (rush != null)
            {
                Call(rush, "BuildMenu");
                Call(rush, "BuildPauseMenu");
                Call(rush, "BuildHud");
                ((TMP_Text)Get(rush, "m_MenuBody")).text = "Orbs fly toward you: hit them with your hand as they reach the rings.\n" +
                                                           "Face the way you want to play, then press Start.\nBest score 1240";
                var menu = Show(rush, "m_Menu", 1.6f, -8f);
                Render(camera, Path.Combine(folder, "rush-menu.png"), -8f, 0f);
                menu.gameObject.SetActive(false);
                ((TMP_Text)Get(rush, "m_PauseBody")).text = "Score 860, 34 s left";
                var pause = Show(rush, "m_PauseMenu", 1.6f, -8f);
                Render(camera, Path.Combine(folder, "rush-pause.png"), -8f, 0f);
                pause.gameObject.SetActive(false);
                ((TMP_Text)Get(rush, "m_HudText")).text = "860    Combo 12 ×2    0:34";
                ((TMP_Text)Get(rush, "m_Callout")).text = "Perfect";
                ((TMP_Text)Get(rush, "m_Callout")).color = M3Theme.Primary;
                Show(rush, "m_Hud", 2.4f, 10f);
                Render(camera, Path.Combine(folder, "rush-hud.png"), 0f, 0f);
            }
        }

        // Detected surfaces as a scan shows them: a floor and a table-height patch, mid-wave and after.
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

        static Component Demo(string typeName)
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

        static void Call(Component target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, k_Private).Invoke(target, arguments);

        static object Get(Component target, string field) => target.GetType().GetField(field, k_Private).GetValue(target);

        static void Set(Component target, string field, object value) => target.GetType().GetField(field, k_Private).SetValue(target, value);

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
