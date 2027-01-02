using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectGuide
{
    // Says in plain words what each folder and each object of the main scene is for, in gray beside its name in Unity's Project and Hierarchy
    // windows, and adds the Extruded Reality menu at the top. It's for whoever looks through the project: nothing of it goes into the app.
    [InitializeOnLoad]
    static class FolderNotes
    {
        const string k_Root = "Assets/_Project/";
        const string k_Shown = "ExtrudedReality.FolderNotes";
        const string k_MenuNotes = "Extruded Reality/Show the gray notes";

        static readonly Dictionary<string, string> k_Folders = new()
        {
            ["Assets/_Project"] = "the app itself: start here",
            ["Assets/Editor"] = "tools that build the app, not in it",
            ["Assets/Plugins"] = "code that talks to the phone",
            ["Assets/Settings"] = "graphics quality",
            ["Assets/StreamingAssets"] = "files copied to the phone as they are",
            ["Assets/TextMesh Pro"] = "Unity's text system: leave alone",
            ["Assets/XR"] = "AR settings: leave alone",
            ["Assets/XRI"] = "AR settings: leave alone",
            [k_Root + "Demos"] = "every app, one folder each",
            [k_Root + "Hands"] = "the trained hand models",
            [k_Root + "Scenes"] = "the main scene",
            [k_Root + "Scripts"] = "code that all the apps share",
            [k_Root + "Shaders"] = "how things are drawn",
            [k_Root + "Stereo"] = "materials the build makes",
            [k_Root + "Tests"] = "automatic checks",
            [k_Root + "UI"] = "fonts and licenses",
            [k_Root + "Demos/Pets"] = "the cat and the parrot that live in your room",
            [k_Root + "Demos/Crunchyroll"] = "anime, from its own site; Netflix, Disney+ and Spotify are built on it",
            [k_Root + "Demos/Netflix"] = "films and series, from its own site",
            [k_Root + "Demos/Disney"] = "Disney+, from its own site",
            [k_Root + "Demos/Safari"] = "any website, in a window",
            [k_Root + "Demos/Spotify"] = "music, with a small player and a line in the menu",
            [k_Root + "Demos/Games"] = "your console games",
            [k_Root + "Demos/Lobby"] = "the room you start in",
            [k_Root + "Demos/Maps"] = "Google Maps and Street View",
            [k_Root + "Demos/Mario"] = "Mario 64",
            [k_Root + "Demos/MyRoom"] = "scan your room, walk around in it",
            [k_Root + "Demos/Paint"] = "3Dpencil",
            [k_Root + "Demos/Portal"] = "the doorway",
            [k_Root + "Demos/Rush"] = "Orb Rush",
            [k_Root + "Demos/Sandbox"] = "Cube Sandbox",
            [k_Root + "Demos/Video"] = "360 Video",
            [k_Root + "Demos/YouTube"] = "YouTube",
            [k_Root + "Scripts/Demos"] = "windows, menus and opening apps",
            [k_Root + "Scripts/Demos/App System"] = "opens, rests and closes apps",
            [k_Root + "Scripts/Demos/Hand Extras"] = "volume, photos, skeleton",
            [k_Root + "Scripts/Demos/Menus"] = "app library and settings",
            [k_Root + "Scripts/Demos/Starting Up"] = "what happens at launch",
            [k_Root + "Scripts/Demos/Windows"] = "place, move, lock, shadow",
            [k_Root + "Scripts/Hands"] = "seeing your hands",
            [k_Root + "Scripts/Hands/Controllers"] = "Bluetooth controllers",
            [k_Root + "Scripts/Hands/Gestures"] = "palm, frames, thumbs up shapes",
            [k_Root + "Scripts/Hands/Picking Things Up"] = "grabbing and throwing",
            [k_Root + "Scripts/Hands/Pinches"] = "your click",
            [k_Root + "Scripts/Hands/Seeing Hands"] = "camera to 21 joints",
            [k_Root + "Scripts/Interaction"] = "looking at buttons",
            [k_Root + "Scripts/Stereo"] = "head, eyes, camera and room",
            [k_Root + "Scripts/Stereo/Camera View"] = "your real room on screen",
            [k_Root + "Scripts/Stereo/Eyes and Lenses"] = "a picture for each eye",
            [k_Root + "Scripts/Stereo/Head Tracking"] = "where you look from",
            [k_Root + "Scripts/Stereo/Phone and Logs"] = "heat, speed, volume, logs",
            [k_Root + "Scripts/Stereo/Settings"] = "every slider and switch",
            [k_Root + "Scripts/Stereo/Your Room"] = "scanning and remembering",
            [k_Root + "Scripts/Tracking"] = "the maths of steady turning",
            [k_Root + "Scripts/UI"] = "buttons, sliders, colors",
        };

        // The objects of Core.unity, the main scene.
        static readonly Dictionary<string, string> k_Objects = new()
        {
            ["Head"] = "your head, with both eyes",
            ["AR Session"] = "switches the phone's AR on",
            ["XR Origin"] = "your real room, camera and hands",
            ["Viewer Setup"] = "the gear on the phone's screen",
            ["Demos"] = "opens and closes the apps",
            ["Gaze Panel"] = "the settings panel",
            ["XR Interaction Manager"] = "lets hands hold things",
            ["Hand Ray"] = "the dot on what you can grab",
            ["Hand Joints"] = "the colored hand skeleton",
            ["Settings Button"] = "the gear on your palm",
            ["Main Light"] = "the light",
        };

        // The colors of the same things in the 3D model (LookAround).
        static readonly Dictionary<string, string> k_Colors = new()
        {
            ["Head"] = "You",
            ["AR Session"] = "Room",
            ["XR Origin"] = "Room",
            ["Main Light"] = "Room",
            ["Viewer Setup"] = "Phone and Headset",
            ["Demos"] = "Windows",
            ["Gaze Panel"] = "Menus",
            ["Settings Button"] = "Menus",
            ["XR Interaction Manager"] = "Hands",
            ["Hand Ray"] = "Hands",
            ["Hand Joints"] = "Hands",
        };

        static GUIStyle s_Style;

        static FolderNotes()
        {
            EditorApplication.projectWindowItemOnGUI += OnFolder;
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnObject;
        }

        static bool Shown
        {
            get => EditorPrefs.GetBool(k_Shown, true);
            set => EditorPrefs.SetBool(k_Shown, value);
        }

        public static IEnumerable<string> Folders => k_Folders.Keys;

        [MenuItem("Extruded Reality/Start here", priority = 0)]
        static void StartHere()
        {
            var guide = AssetDatabase.LoadAssetAtPath<Object>(k_Root + "START HERE.md");
            Selection.activeObject = guide;
            EditorGUIUtility.PingObject(guide);
        }

        [MenuItem("Extruded Reality/Open the main scene", priority = 1)]
        static void OpenMain()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(k_Root + "Scenes/Core.unity");
        }

        [MenuItem("Extruded Reality/Show the list of apps", priority = 2)]
        static void ShowApps()
        {
            var apps = AssetDatabase.LoadAssetAtPath<Object>(k_Root + "Demos/DemoCatalog.asset");
            Selection.activeObject = apps;
            EditorGUIUtility.PingObject(apps);
        }

        [MenuItem(k_MenuNotes, priority = 20)]
        static void ToggleNotes()
        {
            Shown = !Shown;
            EditorApplication.RepaintProjectWindow();
            EditorApplication.RepaintHierarchyWindow();
        }

        [MenuItem(k_MenuNotes, true)]
        static bool CheckNotes()
        {
            Menu.SetChecked(k_MenuNotes, Shown);
            return true;
        }

        static void OnFolder(string guid, Rect row)
        {
            // Large icons have no room beside them.
            if (row.height > 20f || !Shown || !k_Folders.TryGetValue(AssetDatabase.GUIDToAssetPath(guid), out var note))
                return;
            var path = AssetDatabase.GUIDToAssetPath(guid);
            Draw(row, path.Substring(path.LastIndexOf('/') + 1), note);
        }

        static void OnObject(EntityId id, Rect row)
        {
            if (!Shown || EditorUtility.EntityIdToObject(id) is not GameObject thing)
                return;
            // The 3D model: every object in its layer's color, and a note where there is one of its own.
            if (LookAround.Root is { } model && thing.transform.root == model.transform)
            {
                if (LookAround.GroupOf(thing) is { } group)
                    Tint(row, group.Color, thing.transform.parent == model.transform);
                if (LookAround.NoteOf(thing.transform, out var name) is { } about && name == thing.name)
                    Draw(row, thing.name, about.Short);
                return;
            }
            if (thing.transform.parent != null || thing.scene.name != "Core" || !k_Objects.TryGetValue(thing.name, out var note))
                return;
            if (k_Colors.TryGetValue(thing.name, out var kind))
                Tint(row, System.Array.Find(LookAround.Groups, group => group.Name == kind).Color, true);
            Draw(row, thing.name, note);
        }

        // A bar at the left edge, and for the top of a group a wash of its color over the row.
        static void Tint(Rect row, Color color, bool isTop)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            EditorGUI.DrawRect(new Rect(32f, row.y + 1f, 4f, row.height - 2f), color);
            if (isTop)
                EditorGUI.DrawRect(new Rect(36f, row.y, row.xMax - 36f, row.height), new Color(color.r, color.g, color.b, 0.14f));
        }

        static void Draw(Rect row, string name, string note)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            s_Style ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.55f, 0.55f, 0.55f) }, clipping = TextClipping.Clip };
            const float icon = 18f, gap = 10f;
            row.xMin += icon + EditorStyles.label.CalcSize(new GUIContent(name)).x + gap;
            if (row.width > 30f)
                s_Style.Draw(row, note, false, false, false, false);
        }
    }
}
