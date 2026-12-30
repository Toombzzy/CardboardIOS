using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using ProjectBootstrap;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectGuide
{
    // A full-size model of the app in use, to look at in Unity's 3D view: someone wearing the headset in a room, with the app's real windows and menu
    // around them, built by the same code as on the phone. Every part is on a named layer with its own color, and there are named cameras, as a CAD
    // assembly has layers and standard views. It's made afresh each time (Extruded Reality > Look around in 3D), so nothing in it can be
    // broken, and none of it goes into the app. LookAroundWindow has its buttons.
    [InitializeOnLoad]
    public static class LookAround
    {
        // One color and one layer for each kind of thing. The layers' names are in ProjectSettings/TagManager.asset.
        public sealed class Group
        {
            public string Name;
            public int Layer;
            public Color Color;
            public string About;
        }

        public sealed class View
        {
            public string Name;
            public string About;
            public Vector3 From;
            public Vector3 To;
            // Half the height it shows, in meters, for a flat view without perspective, as in a drawing; 0 for one with perspective.
            public float Flat;
            public float Angle = 50f;
            public string[] Without = Array.Empty<string>();
            // How far the headset is taken apart, 0 to 1, and whether its lid is on.
            public float Apart;
            public bool Lid = true;
        }

        // What an object is, in plain words, and the script that runs the real one.
        public sealed class Note
        {
            public string Short;
            public string Long;
            public string Script;
        }

        sealed class Label
        {
            public string Text;
            public string Group;
            public Vector3 At;
            // Shown from this near to this far, in meters.
            public float Near;
            public float Far;
            // Names a part of the headset where it is when that's taken apart, and only then.
            public bool IsPart;
        }

        public const string k_Root = "Look Around";
        const string k_Cameras = "Cameras";
        const string k_Headset = "Phone and Headset";
        const float k_EyeHeight = 1.6f;
        const float k_MenuYaw = -105f;
        const float k_WindowYaw = 50f;
        static readonly Vector3 k_Eye = new(0f, k_EyeHeight, 0f);
        static readonly Vector3 k_Hand = new(0.2f, 1.43f, 0.45f);

        public static readonly Group[] Groups =
        {
            new() { Name = "You", Layer = 8, Color = new Color(0.36f, 0.62f, 1f), About = "The person wearing it" },
            new() { Name = "Phone and Headset", Layer = 9, Color = new Color(1f, 0.62f, 0.2f), About = "The iPhone, the lenses and the box around them" },
            new() { Name = "Windows", Layer = 10, Color = new Color(0.72f, 0.5f, 1f), About = "The apps' windows, at their real size and distance" },
            new() { Name = "Menus", Layer = 11, Color = new Color(1f, 0.42f, 0.72f), About = "The app library and the row of buttons under it" },
            new() { Name = "Hands", Layer = 12, Color = new Color(0.3f, 0.85f, 0.45f), About = "The 21 points the app finds on a hand" },
            new() { Name = "Room", Layer = 13, Color = new Color(0.72f, 0.62f, 0.5f), About = "A sample room, standing in for yours" },
            new() { Name = "Sizes and Names", Layer = 14, Color = new Color(1f, 0.85f, 0.25f), About = "Dimensions and labels" },
            new() { Name = "Sight Lines", Layer = 15, Color = new Color(0.3f, 0.85f, 0.9f), About = "Where each eye looks" },
        };

        public static readonly View[] Views =
        {
            new() { Name = "Whole room", About = "Everything at once, from a corner", From = new Vector3(3.9f, 3.9f, -4.4f), To = new Vector3(-0.1f, 0.9f, 0.3f), Angle = 42f },
            new() { Name = "Top", About = "Flat, straight down", From = new Vector3(0f, 6f, 0f), To = Vector3.zero, Flat = 3.3f },
            new() { Name = "Behind you", About = "Flat, facing the windows", From = new Vector3(0f, 1.35f, -6f), To = new Vector3(0f, 1.35f, 0f), Flat = 1.75f },
            new() { Name = "Right side", About = "Flat, from your right", From = new Vector3(6f, 1.35f, 0.3f), To = new Vector3(0f, 1.35f, 0.3f), Flat = 1.75f },
            new()
            {
                Name = "Your view", About = "What you see in the headset", From = k_Eye, To = k_Eye + Vector3.forward, Angle = 62f,
                Without = new[] { "You", "Phone and Headset", "Sizes and Names", "Sight Lines" },
            },
            new()
            {
                Name = "Your menu", About = "The menu, from your eyes", From = k_Eye, To = k_Eye + Quaternion.Euler(12f, k_MenuYaw, 0f) * Vector3.forward, Angle = 62f,
                Without = new[] { "You", "Phone and Headset", "Sizes and Names", "Sight Lines" },
            },
            new() { Name = "One window", About = "Flat, straight at a window", From = new Vector3(0f, 1.6f, 1f), To = new Vector3(0f, 1.6f, 2f), Flat = 0.95f, Without = new[] { "Sight Lines" } },
            new() { Name = "Headset", About = "The headset, close up", From = new Vector3(0.24f, 1.76f, 0.34f), To = new Vector3(0f, 1.6f, 0.04f), Angle = 34f, Without = new[] { "Sight Lines", "Windows", "Menus", "Hands" } },
            new()
            {
                Name = "Headset apart", About = "The same, pulled apart in order", From = new Vector3(0.44f, 1.82f, -0.12f), To = new Vector3(0f, 1.62f, 0.14f), Angle = 38f, Apart = 1f,
                Without = new[] { "Sight Lines", "Windows", "Menus", "Hands" },
            },
            new() { Name = "Inside headset", About = "Flat, from above, lid off", From = new Vector3(0f, 2.2f, 0.035f), To = new Vector3(0f, 1.6f, 0.035f), Flat = 0.085f, Lid = false, Without = new[] { "Sight Lines" } },
            new() { Name = "Hand", About = "A pinch, close up", From = new Vector3(0.02f, 1.53f, 0.12f), To = new Vector3(0.2f, 1.43f, 0.45f), Angle = 30f },
        };

        static readonly Dictionary<string, Note> k_Notes = new()
        {
            [k_Root] = new() { Short = "the whole model", Long = "Everything in this model. Open the arrow beside it to see its parts, like the tree of an assembly." },
            [k_Cameras] = new() { Short = "one for each view", Long = "One camera for each view button. Click one and Unity shows what it sees in a small picture." },
            ["You"] = new() { Short = "wearing the headset", Long = "You, 1.6 m up to the eyes. In the app this is the Head: it turns and moves as the phone does.", Script = "HeadPoseFusion" },
            ["Left Eye"] = new() { Short = "sees the left picture", Long = "Each eye gets its own picture from a slightly different place, which is what makes it 3D.", Script = "StereoRig" },
            ["Right Eye"] = new() { Short = "sees the right picture", Long = "Each eye gets its own picture from a slightly different place, which is what makes it 3D.", Script = "StereoRig" },
            [k_Headset] = new() { Short = "see: Headset apart", Long = "The Cardboard-type viewer with the iPhone in it. Take it apart with the slider in the Look Around window." },
            ["Left Lens"] = new() { Short = "makes the screen look far", Long = "The lens makes a screen a few centimeters away look sharp and large. It also bends the picture, so the app bends it the other way first.", Script = "LensDistortion" },
            ["Right Lens"] = new() { Short = "makes the screen look far", Long = "The lens makes a screen a few centimeters away look sharp and large. It also bends the picture, so the app bends it the other way first.", Script = "LensDistortion" },
            ["iPhone"] = new() { Short = "the computer in it all", Long = "The phone does everything: it tracks your head, sees your hands and draws both pictures 60 times a second." },
            ["Left Picture"] = new() { Short = "for the left eye", Long = "The left half of the phone's screen.", Script = "StereoRig" },
            ["Right Picture"] = new() { Short = "for the right eye", Long = "The right half of the phone's screen.", Script = "StereoRig" },
            ["Back Cameras"] = new() { Short = "see your room and hands", Long = "The phone's cameras and depth sensor (LiDAR). They sit at one end of the phone, not between your eyes, which is why perspective was hard.", Script = "PassthroughController" },
            ["Box"] = new() { Short = "keeps the light out", Long = "The headset's walls." },
            ["Lid"] = new() { Short = "keeps the light out", Long = "The top of the headset. The Inside headset view leaves it off." },
            ["Middle Wall"] = new() { Short = "one picture for each eye", Long = "Stops each eye from seeing the other one's picture." },
            ["Windows"] = new() { Short = "real size and distance", Long = "Windows stand on a circle around you and stay there as you turn.", Script = "WindowRow" },
            ["YouTube Window"] = new() { Short = "the YouTube app", Long = "Built by the app's own code, so it's what you see on the phone.", Script = "YouTubeDemo" },
            ["Crunchyroll Window"] = new() { Short = "the Crunchyroll app", Long = "Built by the app's own code. The site itself only shows on the iPhone.", Script = "CrunchyrollDemo" },
            ["Maps Window"] = new() { Short = "the Maps app", Long = "Built by the app's own code. The map itself only shows on the iPhone.", Script = "MapsDemo" },
            ["Menus"] = new() { Short = "opens in front of you", Long = "It opens straight ahead of you. Here it's off to your left, so it doesn't hide the windows.", Script = "SettingsPlacement" },
            ["Gaze Panel"] = new() { Short = "library and buttons", Long = "The row of buttons, with the app library above it.", Script = "AppLibrary" },
            ["Your Right Hand"] = new() { Short = "making a pinch", Long = "The app finds these 21 points in the camera's picture. Thumb and index finger touching is your click.", Script = "HandTracker" },
            ["Room"] = new() { Short = "a sample, not yours", Long = "A plain 6 by 6 m room, so distances mean something. Two walls are left out so you can see in." },
            ["Sizes and Names"] = new() { Short = "dimensions and labels", Long = "Yellow lines are dimensions, in meters or millimeters. Names turn toward you." },
            ["Sight Lines"] = new() { Short = "from eye to window", Long = "From each eye, through its lens, to the window in front." },
            ["Light"] = new() { Short = "lights the model", Long = "Like the sun: only its direction matters, not where it is." },
            ["Behind the Scenes"] = new() { Short = "leave alone", Long = "Parts of the app that its windows need to be built. They're switched off." },
        };

        static readonly Label[] k_Labels = MakeLabels();

        static Transform s_Labels;

        static LookAround()
        {
            SceneView.duringSceneGui += OnScene;
            EditorApplication.playModeStateChanged += OnPlay;
        }

        public static GameObject Root => SceneManager.GetActiveScene().path == "" ? GameObject.Find("/" + k_Root) : null;

        public static Group GroupOf(GameObject thing) => Array.Find(Groups, group => group.Layer == thing.layer);

        // The note about an object, or about the nearest one above it that has one.
        public static Note NoteOf(Transform thing, out string name)
        {
            for (; thing != null; thing = thing.parent)
            {
                if (!k_Notes.TryGetValue(name = thing.name, out var note))
                    note = Array.Find(Views, view => "Camera: " + view.Name == thing.name) is { } view ? new Note { Short = view.About.ToLowerInvariant(), Long = view.About + "." } : null;
                if (note != null)
                    return note;
            }
            name = null;
            return null;
        }

        [MenuItem("Extruded Reality/Look around in 3D", priority = 0)]
        static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Build();
            LookAroundWindow.Open();
            EditorApplication.delayCall += () => Go(Views[0]);
        }

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Before anything else, so each part's place in the list is as below.
            var root = new GameObject(k_Root).transform;
            var cameras = Child(k_Cameras, root);
            var parts = Groups.ToDictionary(group => group.Name, group => Child(group.Name, root));
            BuildYou(parts["You"]);
            BuildHeadset(parts[k_Headset]);
            BuildHand(parts["Hands"]);
            BuildRoom(parts["Room"]);
            BuildSight(parts["Sight Lines"]);
            BuildSizes(parts["Sizes and Names"]);
            BuildApp(scene, root, parts["Windows"], parts["Menus"]);

            var light = Child("Light", root).gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.SetPositionAndRotation(new Vector3(-2f, 3.2f, -2f), Quaternion.Euler(50f, 25f, 0f));
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.58f);
            DynamicGI.UpdateEnvironment();

            foreach (var view in Views)
                BuildCamera(view, cameras);
            foreach (var group in Groups)
            {
                foreach (var thing in parts[group.Name].GetComponentsInChildren<Transform>(true))
                    thing.gameObject.layer = group.Layer;
            }
            Tools.visibleLayers = ~0;
            Use(Views[0]);
        }

        // Shows a view in the 3D view and the Game view.
        public static void Go(View view)
        {
            var camera = Use(view);
            var window = SceneView.lastActiveSceneView;
            if (camera == null || window == null)
                return;
            window.in2DMode = false;
            var distance = Vector3.Distance(view.From, view.To);
            window.LookAt(view.To, camera.transform.rotation, view.Flat > 0f ? view.Flat : distance * Mathf.Tan(view.Angle / 2f * Mathf.Deg2Rad), view.Flat > 0f, true);
            if (view.Flat <= 0f)
                window.AlignViewToObject(camera.transform);
            Tools.visibleLayers = camera.cullingMask;
            window.Repaint();
        }

        // Switches to a view's camera, with the headset as it wants it.
        static Camera Use(View view)
        {
            var root = Root;
            if (root == null)
                return null;
            Camera used = null;
            foreach (var camera in root.GetComponentsInChildren<Camera>(true))
            {
                camera.enabled = camera.name == "Camera: " + view.Name;
                if (camera.enabled)
                    used = camera;
            }
            TakeApart(view.Apart);
            var lid = root.transform.Find(k_Headset + "/Lid");
            if (lid != null)
                lid.gameObject.SetActive(view.Lid);
            if (used != null)
                TurnLabels(used);
            return used;
        }

        // Shows or hides a group, in the 3D view and for every camera.
        public static void SetVisible(Group group, bool visible)
        {
            var bit = 1 << group.Layer;
            Tools.visibleLayers = visible ? Tools.visibleLayers | bit : Tools.visibleLayers & ~bit;
            var root = Root;
            if (root == null)
                return;
            foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                camera.cullingMask = visible ? camera.cullingMask | bit : camera.cullingMask & ~bit;
        }

        public static float Apart { get; private set; }

        // Moves the headset's parts away from the eyes in order, as in an exploded view.
        public static void TakeApart(float share)
        {
            Apart = share;
            var headset = Root != null ? Root.transform.Find(k_Headset) : null;
            if (headset == null)
                return;
            foreach (var (name, by) in new[]
                     {
                         ("Left Lens", new Vector3(0f, 0f, 0.03f)), ("Right Lens", new Vector3(0f, 0f, 0.03f)), ("Box", new Vector3(0f, 0f, 0.08f)),
                         ("Middle Wall", new Vector3(0f, 0f, 0.08f)), ("Lid", new Vector3(0f, 0.09f, 0.08f)), ("iPhone", new Vector3(0f, 0f, 0.17f)),
                     })
                headset.Find(name).localPosition = by * share;
        }

        // Pictures of every view, to a folder.
        public static void SavePictures(string folder)
        {
            Directory.CreateDirectory(folder);
            // The first is taken twice: Unity's first picture of new materials has the wrong colors.
            foreach (var view in Views.Prepend(Views[0]))
            {
                var camera = Use(view);
                if (camera == null)
                    return;
                var target = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                TurnLabels(camera);
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, view.Name + ".png"), image.EncodeToPNG());
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
            Use(Views[0]);
        }

        // For checking it without opening Unity: -executeMethod ProjectGuide.LookAround.Check -previewPath <folder>
        public static void Check()
        {
            Build();
            var args = Environment.GetCommandLineArgs();
            SavePictures(args[Array.IndexOf(args, "-previewPath") + 1]);
            var root = Root;
            foreach (var name in k_Notes.Keys)
            {
                if (root.GetComponentsInChildren<Transform>(true).All(thing => thing.name != name))
                    Debug.LogError($"[LookAround] Nothing is called {name}");
            }
            foreach (var note in k_Notes.Values)
            {
                if (note.Script != null && ScriptNamed(note.Script) == null)
                    Debug.LogError($"[LookAround] No script {note.Script}");
            }
            foreach (var group in Groups)
            {
                if (LayerMask.LayerToName(group.Layer) != group.Name)
                    Debug.LogError($"[LookAround] Layer {group.Layer} isn't called {group.Name}");
            }
            Debug.Log($"[LookAround] Checked, {root.GetComponentsInChildren<Transform>(true).Length} objects, scene {(SceneManager.GetActiveScene().isDirty ? "asks to be saved" : "closes without asking")}");
        }

        public static MonoScript ScriptNamed(string name) => AssetDatabase.FindAssets(name + " t:MonoScript").Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => Path.GetFileNameWithoutExtension(path) == name).Select(AssetDatabase.LoadAssetAtPath<MonoScript>).FirstOrDefault();

        static void BuildYou(Transform you)
        {
            var skin = Glass(Groups[0].Color, 0.45f);
            Shape(PrimitiveType.Sphere, "Head", you, new Vector3(0f, 1.62f, -0.1f), new Vector3(0.16f, 0.23f, 0.19f), skin);
            Shape(PrimitiveType.Capsule, "Body", you, new Vector3(0f, 1.12f, -0.1f), new Vector3(0.38f, 0.36f, 0.24f), skin);
            Shape(PrimitiveType.Capsule, "Left Leg", you, new Vector3(-0.1f, 0.43f, -0.1f), new Vector3(0.16f, 0.43f, 0.16f), skin);
            Shape(PrimitiveType.Capsule, "Right Leg", you, new Vector3(0.1f, 0.43f, -0.1f), new Vector3(0.16f, 0.43f, 0.16f), skin);
            Between("Right Upper Arm", you, new Vector3(0.21f, 1.38f, -0.1f), new Vector3(0.27f, 1.15f, 0.08f), 0.08f, skin);
            Between("Right Forearm", you, new Vector3(0.27f, 1.15f, 0.08f), k_Hand + new Vector3(0f, -0.09f, -0.02f), 0.06f, skin);
            Between("Left Arm", you, new Vector3(-0.21f, 1.38f, -0.1f), new Vector3(-0.26f, 0.88f, -0.06f), 0.08f, skin);
            var white = Paint(Color.white);
            var dark = Paint(new Color(0.08f, 0.1f, 0.2f));
            foreach (var (name, side) in new[] { ("Left Eye", -1f), ("Right Eye", 1f) })
            {
                var eye = Shape(PrimitiveType.Sphere, name, you, k_Eye + new Vector3(side * EyeAside, 0f, -0.012f), Vector3.one * 0.024f, white);
                Shape(PrimitiveType.Sphere, "Pupil", eye, k_Eye + new Vector3(side * EyeAside, 0f, -0.002f), Vector3.one * 0.008f, dark);
            }
        }

        static float EyeAside => ViewerParams.CardboardV1.interLensDistance / 2f;
        // From the front of the eye to the lens, and from there to the screen.
        const float k_LensAt = 0.018f;
        static float ScreenAt => k_LensAt + ViewerParams.CardboardV1.screenToLensDistance;

        static void BuildHeadset(Transform headset)
        {
            Transform Part(string name) => Child(name, headset);
            var card = Glass(Groups[1].Color, 0.4f);
            var lens = Glass(new Color(0.75f, 0.92f, 1f), 0.6f);
            foreach (var (name, side) in new[] { ("Left Lens", -1f), ("Right Lens", 1f) })
            {
                var glass = Shape(PrimitiveType.Sphere, "Glass", Part(name), k_Eye + new Vector3(side * EyeAside, 0f, k_LensAt), new Vector3(0.034f, 0.034f, 0.009f), lens);
                glass.name = "Glass";
            }
            const float wide = 0.15f, high = 0.076f, wall = 0.002f;
            var middle = (k_LensAt + ScreenAt) / 2f;
            var deep = ScreenAt - k_LensAt;
            var box = Part("Box");
            Shape(PrimitiveType.Cube, "Left Side", box, k_Eye + new Vector3(-wide / 2f, 0f, middle), new Vector3(wall, high, deep), card);
            Shape(PrimitiveType.Cube, "Right Side", box, k_Eye + new Vector3(wide / 2f, 0f, middle), new Vector3(wall, high, deep), card);
            Shape(PrimitiveType.Cube, "Bottom", box, k_Eye + new Vector3(0f, -high / 2f, middle), new Vector3(wide, wall, deep), card);
            Shape(PrimitiveType.Cube, "Wall", Part("Middle Wall"), k_Eye + new Vector3(0f, 0f, middle), new Vector3(wall, high * 0.95f, deep * 0.95f), Paint(Groups[1].Color * 0.8f));
            Shape(PrimitiveType.Cube, "Top", Part("Lid"), k_Eye + new Vector3(0f, high / 2f, middle), new Vector3(wide, wall, deep), card);

            var phone = Part("iPhone");
            const float thick = 0.008f;
            Shape(PrimitiveType.Cube, "Case", phone, k_Eye + new Vector3(0f, 0f, ScreenAt + thick / 2f + 0.0005f), new Vector3(0.1466f, 0.0706f, thick), Paint(new Color(0.22f, 0.23f, 0.26f)));
            // The screen's two halves face the eyes.
            Shape(PrimitiveType.Cube, "Left Picture", phone, k_Eye + new Vector3(-0.0353f, 0f, ScreenAt), new Vector3(0.0696f, 0.064f, 0.0006f), Paint(new Color(0.25f, 0.55f, 1f)));
            Shape(PrimitiveType.Cube, "Right Picture", phone, k_Eye + new Vector3(0.0353f, 0f, ScreenAt), new Vector3(0.0696f, 0.064f, 0.0006f), Paint(new Color(1f, 0.45f, 0.4f)));
            var cameras = Child("Back Cameras", phone);
            var black = Paint(new Color(0.05f, 0.05f, 0.06f));
            foreach (var at in new[] { new Vector2(-0.062f, 0.024f), new Vector2(-0.062f, 0.005f), new Vector2(-0.046f, 0.0145f) })
            {
                var ring = Shape(PrimitiveType.Cylinder, "Camera", cameras, k_Eye + new Vector3(at.x, at.y, ScreenAt + thick + 0.002f), new Vector3(0.014f, 0.0015f, 0.014f), black);
                ring.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        static void BuildHand(Transform hands)
        {
            var hand = Child("Your Right Hand", hands);
            var joints = new Vector3[]
            {
                new(0f, -0.08f, 0f), new(-0.025f, -0.055f, 0.01f), new(-0.042f, -0.03f, 0.022f), new(-0.047f, -0.004f, 0.036f), new(-0.041f, 0.018f, 0.046f),
                new(-0.022f, 0f, 0f), new(-0.03f, 0.036f, 0.016f), new(-0.036f, 0.04f, 0.038f), new(-0.04f, 0.028f, 0.049f),
                new(0f, 0.005f, 0f), new(0f, 0.047f, 0.01f), new(0f, 0.07f, 0.025f), new(0f, 0.088f, 0.038f),
                new(0.02f, 0f, 0f), new(0.022f, 0.04f, 0.012f), new(0.023f, 0.062f, 0.027f), new(0.024f, 0.078f, 0.04f),
                new(0.038f, -0.01f, 0f), new(0.042f, 0.02f, 0.012f), new(0.044f, 0.037f, 0.024f), new(0.045f, 0.05f, 0.034f),
            };
            var fingers = new[] { ("Thumb", Color.red), ("Index", new Color(1f, 0.5f, 0f)), ("Middle", Color.yellow), ("Ring", Color.green), ("Little", new Color(0.2f, 0.4f, 1f)) };
            var white = Paint(Color.white);
            var paints = fingers.Select(finger => Paint(finger.Item2)).ToArray();
            string NameOf(int joint) => joint == 0 ? "Wrist" : $"{fingers[(joint - 1) / 4].Item1} {(joint - 1) % 4 + 1}";
            for (var i = 0; i < joints.Length; i++)
                Shape(PrimitiveType.Sphere, NameOf(i), hand, k_Hand + joints[i], Vector3.one * 0.013f, i == 0 ? white : paints[(i - 1) / 4]);
            foreach (var (from, to) in HandJointsView.k_Bones)
                Between($"{NameOf(from)} to {NameOf(to)}", hand, k_Hand + joints[from], k_Hand + joints[to], 0.006f, to - from == 1 || from == 0 ? paints[(to - 1) / 4] : white);
        }

        static void BuildRoom(Transform room)
        {
            var wall = Paint(new Color(0.62f, 0.6f, 0.58f));
            Shape(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(6f, 0.1f, 6f), Paint(new Color(0.5f, 0.45f, 0.4f)));
            Shape(PrimitiveType.Cube, "Wall Ahead", room, new Vector3(0f, 1.2f, 3.05f), new Vector3(6.2f, 2.4f, 0.1f), wall);
            Shape(PrimitiveType.Cube, "Wall on the Left", room, new Vector3(-3.05f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 6f), wall);
            var line = Paint(new Color(0.4f, 0.36f, 0.32f));
            var grid = Child("Floor Lines, 1 m apart", room);
            for (var i = -3; i <= 3; i++)
            {
                Shape(PrimitiveType.Cube, "Line", grid, new Vector3(i, 0.001f, 0f), new Vector3(0.012f, 0.002f, 6f), line);
                Shape(PrimitiveType.Cube, "Line", grid, new Vector3(0f, 0.001f, i), new Vector3(6f, 0.002f, 0.012f), line);
            }
            var cloth = Paint(new Color(0.36f, 0.4f, 0.46f));
            var sofa = Child("Sofa", room);
            Shape(PrimitiveType.Cube, "Seat", sofa, new Vector3(0f, 0.22f, -1.6f), new Vector3(1.9f, 0.44f, 0.85f), cloth);
            Shape(PrimitiveType.Cube, "Back", sofa, new Vector3(0f, 0.55f, -2.1f), new Vector3(1.9f, 0.8f, 0.2f), cloth);
            var wood = Paint(new Color(0.5f, 0.35f, 0.22f));
            var table = Child("Table", room);
            Shape(PrimitiveType.Cube, "Top", table, new Vector3(1.2f, 0.44f, 0.5f), new Vector3(0.6f, 0.04f, 1f), wood);
            foreach (var (x, z) in new[] { (1.45f, 0.05f), (0.95f, 0.05f), (1.45f, 0.95f), (0.95f, 0.95f) })
                Shape(PrimitiveType.Cube, "Leg", table, new Vector3(x, 0.21f, z), new Vector3(0.04f, 0.42f, 0.04f), wood);
        }

        static void BuildSight(Transform sight)
        {
            var paint = Paint(Groups[7].Color, lit: false);
            foreach (var (name, side) in new[] { ("From the Left Eye", -1f), ("From the Right Eye", 1f) })
            {
                var lines = Child(name, sight);
                var eye = k_Eye + new Vector3(side * EyeAside, 0f, 0f);
                foreach (var x in new[] { -0.85f, 0.85f })
                    Between("Line", lines, eye, new Vector3(x, k_EyeHeight, WindowRow.k_Distance - 0.01f), 0.0035f, paint);
            }
        }

        // The dimensions, as lines with ends.
        static readonly (Vector3 from, Vector3 to, Vector3 end, float thick)[] k_Lines =
        {
            (new Vector3(0f, 0.012f, 0f), new Vector3(0f, 0.012f, WindowRow.k_Distance), Vector3.right, 0.008f),
            (new Vector3(-0.5f, 0f, -0.1f), new Vector3(-0.5f, k_EyeHeight, -0.1f), Vector3.right, 0.008f),
            (new Vector3(-WindowWide / 2f, 2.12f, WindowRow.k_Distance), new Vector3(WindowWide / 2f, 2.12f, WindowRow.k_Distance), Vector3.up, 0.008f),
            (Quaternion.Euler(0f, k_MenuYaw, 0f) * new Vector3(0f, 0f, 0.15f) + Vector3.up * 0.95f, Quaternion.Euler(0f, k_MenuYaw, 0f) * new Vector3(0f, 0f, M3Theme.k_OverlayDistance) + Vector3.up * 0.95f, Vector3.up, 0.008f),
            (k_Eye + new Vector3(-EyeAside, 0.005f, k_LensAt + 0.01f), k_Eye + new Vector3(EyeAside, 0.005f, k_LensAt + 0.01f), Vector3.forward, 0.0006f),
            (k_Eye + new Vector3(0.081f, 0f, k_LensAt), k_Eye + new Vector3(0.081f, 0f, ScreenAt), Vector3.right, 0.0006f),
        };

        static float WindowWide => M3Theme.DpToMeters(WorldUi.k_WindowWidth, M3Theme.k_PanelDistance);

        static void BuildSizes(Transform sizes)
        {
            var paint = Paint(Groups[6].Color, lit: false);
            var (large, small) = (Child("Room Dimensions", sizes), Child("Headset Dimensions", sizes));
            foreach (var (from, to, end, thick) in k_Lines)
            {
                var line = Child("Dimension", thick < 0.001f ? small : large);
                Between("Line", line, from, to, thick, paint);
                Between("End", line, from - end * thick * 6f, from + end * thick * 6f, thick, paint);
                Between("End", line, to - end * thick * 6f, to + end * thick * 6f, thick, paint);
            }
            var names = Child("Names", sizes);
            foreach (var label in k_Labels)
            {
                var text = new GameObject(label.Text).AddComponent<TextMeshPro>();
                text.transform.SetParent(names, false);
                text.transform.position = label.At;
                text.text = label.Text;
                text.fontSize = 10f;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.color = Color.Lerp(Array.Find(Groups, group => group.Name == label.Group).Color, Color.white, 0.35f);
                // Over whatever is in front of it, with a dark edge to read it by.
                var material = new Material(text.fontSharedMaterial) { name = "Name", renderQueue = 4000 };
                material.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                material.EnableKeyword("OUTLINE_ON");
                material.SetFloat("_OutlineWidth", 0.25f);
                material.SetFloat("_FaceDilate", 0.2f);
                material.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.07f));
                text.fontSharedMaterial = material;
                text.renderer.sortingOrder = 100;
                text.ForceMeshUpdate();
            }
        }

        static Label[] MakeLabels()
        {
            var turn = Quaternion.Euler(0f, k_WindowYaw, 0f);
            var back = Quaternion.Euler(0f, -k_WindowYaw, 0f);
            var menu = Quaternion.Euler(0f, k_MenuYaw, 0f);
            return new Label[]
            {
                new() { Text = "You", Group = "You", At = new Vector3(0f, 1.9f, -0.1f), Near = 2f, Far = 20f },
                new() { Text = "YouTube", Group = "Windows", At = new Vector3(0f, 2.36f, 2.5f), Near = 1.5f, Far = 20f },
                new() { Text = "Maps", Group = "Windows", At = turn * new Vector3(0f, 2.28f, 2.2f), Near = 1.5f, Far = 20f },
                new() { Text = "Crunchyroll", Group = "Windows", At = back * new Vector3(0f, 2.28f, 2.2f), Near = 1.5f, Far = 20f },
                new() { Text = "Menu", Group = "Menus", At = menu * new Vector3(0f, 2.08f, 1.4f), Near = 1.5f, Far = 20f },
                new() { Text = $"{WindowRow.k_Distance:0.0} m away", Group = "Sizes and Names", At = new Vector3(0.1f, 0.07f, 1.6f), Near = 1.5f, Far = 20f },
                new() { Text = $"Eyes {k_EyeHeight:0.0} m up", Group = "Sizes and Names", At = new Vector3(-0.5f, 0.4f, -0.42f), Near = 1.5f, Far = 20f },
                new() { Text = $"{WindowWide:0.00} m wide", Group = "Sizes and Names", At = new Vector3(0f, 2.2f, 2.19f), Near = 0f, Far = 20f },
                new() { Text = $"{M3Theme.k_OverlayDistance:0.00} m away", Group = "Sizes and Names", At = menu * new Vector3(0f, 0.84f, 0.8f), Near = 1.5f, Far = 20f },
                new() { Text = "Your hand", Group = "Hands", At = k_Hand + new Vector3(0f, 0.13f, 0f), Near = 0f, Far = 4f },
                new() { Text = "Pinch = click", Group = "Hands", At = k_Hand + new Vector3(-0.075f, 0.035f, 0.045f), Near = 0f, Far = 1f },
                new() { Text = $"Lenses {ViewerParams.CardboardV1.interLensDistance * 1000f:0} mm apart", Group = "Sizes and Names", At = k_Eye + new Vector3(0f, 0.006f, k_LensAt + 0.017f), Near = 0f, Far = 0.35f },
                new() { Text = $"{ViewerParams.CardboardV1.screenToLensDistance * 1000f:0} mm", Group = "Sizes and Names", At = k_Eye + new Vector3(0.096f, 0.006f, (k_LensAt + ScreenAt) / 2f), Near = 0f, Far = 0.35f },
                new() { Text = "Eyes", Group = "You", At = k_Eye + new Vector3(0f, 0.03f, -0.01f), Near = 0f, Far = 1.2f, IsPart = true },
                new() { Text = "Lenses", Group = "Phone and Headset", At = k_Eye + new Vector3(0f, -0.032f, 0.05f), Near = 0f, Far = 1.2f, IsPart = true },
                new() { Text = "Box", Group = "Phone and Headset", At = k_Eye + new Vector3(0.05f, -0.055f, 0.12f), Near = 0f, Far = 1.2f, IsPart = true },
                new() { Text = "Lid", Group = "Phone and Headset", At = k_Eye + new Vector3(0f, 0.145f, 0.12f), Near = 0f, Far = 1.2f, IsPart = true },
                new() { Text = "iPhone: a picture for each eye", Group = "Phone and Headset", At = k_Eye + new Vector3(0f, 0.052f, 0.23f), Near = 0f, Far = 1.2f, IsPart = true },
            };
        }

        // Names face whoever looks, always as large to them.
        static void TurnLabels(Camera camera)
        {
            if (s_Labels == null)
                s_Labels = Root != null ? Root.transform.Find("Sizes and Names/Names") : null;
            if (s_Labels == null)
                return;
            // The room's dimensions only clutter the headset, and the headset's can't be seen from afar.
            var close = camera.orthographic ? camera.orthographicSize < 0.3f : Vector3.Distance(camera.transform.position, k_Eye) < 0.8f && Vector3.Distance(camera.transform.position, k_Eye) > 0.05f;
            foreach (var (set, shown) in new[] { ("Room Dimensions", !close), ("Headset Dimensions", close && Apart < 0.05f) })
            {
                var lines = s_Labels.parent.Find(set).gameObject;
                if (lines.activeSelf != shown)
                    lines.SetActive(shown);
            }
            var tan = Mathf.Tan(camera.fieldOfView / 2f * Mathf.Deg2Rad);
            for (var i = 0; i < k_Labels.Length && i < s_Labels.childCount; i++)
            {
                var label = s_Labels.GetChild(i);
                var away = Vector3.Dot(label.position - camera.transform.position, camera.transform.forward);
                var half = camera.orthographic ? camera.orthographicSize : away * tan;
                var asFar = camera.orthographic ? half / Mathf.Tan(25f * Mathf.Deg2Rad) : away;
                var shown = asFar >= k_Labels[i].Near && asFar <= k_Labels[i].Far && away > 0f && (k_Labels[i].IsPart ? Apart > 0.7f : k_Labels[i].Far > 0.4f || Apart < 0.05f);
                if (label.gameObject.activeSelf != shown)
                    label.gameObject.SetActive(shown);
                if (shown)
                {
                    label.rotation = camera.transform.rotation;
                    label.localScale = Vector3.one * (half * 0.052f);
                }
            }
        }

        static void OnScene(SceneView view)
        {
            if (Event.current.type == EventType.Layout && Root != null)
                TurnLabels(view.camera);
        }

        // Play would start the app's code without the rest of the app, so it isn't let.
        static void OnPlay(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode || Root == null)
                return;
            EditorApplication.isPlaying = false;
            var window = SceneView.lastActiveSceneView;
            if (window != null)
                window.ShowNotification(new GUIContent("This model is for looking at.\nThe real app runs on the iPhone."), 4f);
        }

        // The app's windows and menu, by its own code, as UiPreview has them.
        static void BuildApp(Scene scene, Transform root, Transform windows, Transform menus)
        {
            MaterialAssets.Ensure();
            var catalog = DemoScenes.CopyWithMissingEntries();
            if (catalog == null)
                return;
            var (panel, library, core) = StereoBuilder.BuildPanelForPreview(catalog);
            library.Show(true);
            SettingsSummoner.Place(panel, (RectTransform)panel.Find("App Library"), k_Eye, k_MenuYaw);
            panel.SetParent(menus, true);
            foreach (var (type, build, name, yaw) in new[]
                     {
                         ("YouTube.YouTubeDemo, CardboardXR.Demos.YouTube", "BuildPanel", "YouTube Window", 0f),
                         ("Crunchyroll.CrunchyrollDemo, CardboardXR.Demos.Crunchyroll", "Build", "Crunchyroll Window", -k_WindowYaw),
                         ("Maps.MapsDemo, CardboardXR.Demos.Maps", "Build", "Maps Window", k_WindowYaw),
                     })
            {
                var app = UiPreview.Demo("CardboardXR.Demos." + type);
                if (app == null)
                    continue;
                UiPreview.Set(app, "m_Core", core);
                UiPreview.Call(app, build);
                if (yaw == 0f)
                    UiPreview.ShowSampleVideos(app);
                var window = (RectTransform)UiPreview.Get(app, "m_Panel");
                var way = Quaternion.Euler(0f, yaw, 0f);
                window.SetParent(windows, true);
                window.SetPositionAndRotation(k_Eye + way * Vector3.forward * WindowRow.k_Distance, way);
                window.name = name;
                window.gameObject.SetActive(true);
            }
            foreach (var text in root.GetComponentsInChildren<TMP_Text>())
                text.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            foreach (var window in root.GetComponentsInChildren<M3Window>())
                window.Refresh();
            var rest = Child("Behind the Scenes", root);
            rest.gameObject.SetActive(false);
            foreach (var other in scene.GetRootGameObjects())
            {
                if (other.transform != root)
                    other.transform.SetParent(rest, true);
            }
        }

        static void BuildCamera(View view, Transform cameras)
        {
            var camera = Child("Camera: " + view.Name, cameras).gameObject.AddComponent<Camera>();
            var way = view.To - view.From;
            camera.transform.SetPositionAndRotation(view.From, Quaternion.LookRotation(way, Mathf.Abs(way.normalized.y) > 0.99f ? Vector3.forward : Vector3.up));
            camera.orthographic = view.Flat > 0f;
            if (camera.orthographic)
                camera.orthographicSize = view.Flat;
            else
                camera.fieldOfView = view.Angle;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 30f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
            foreach (var group in Groups)
            {
                if (view.Without.Contains(group.Name))
                    camera.cullingMask &= ~(1 << group.Layer);
            }
            // A colored tag with its name in the 3D view.
            EditorGUIUtility.SetIconForObject(camera.gameObject, (Texture2D)EditorGUIUtility.IconContent("sv_label_1").image);
        }

        static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static Transform Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material paint)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.position = at;
            shape.transform.localScale = size;
            shape.transform.SetParent(parent, true);
            shape.GetComponent<MeshRenderer>().sharedMaterial = paint;
            return shape.transform;
        }

        // A rod from one point to another.
        static void Between(string name, Transform parent, Vector3 from, Vector3 to, float thick, Material paint)
        {
            var rod = Shape(PrimitiveType.Cylinder, name, parent, (from + to) / 2f, new Vector3(thick, Vector3.Distance(from, to) / 2f, thick), paint);
            rod.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }

        static Material Paint(Color color, bool lit = true)
        {
            color.a = 1f;
            return new Material(Shader.Find(lit ? "Universal Render Pipeline/Simple Lit" : "Universal Render Pipeline/Unlit")) { color = color };
        }

        static Material Glass(Color color, float alpha)
        {
            var glass = Paint(color);
            color.a = alpha;
            glass.color = color;
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.renderQueue = 3000;
            return glass;
        }
    }
}
