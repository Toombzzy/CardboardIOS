using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectGuide
{
    // The buttons for the 3D model (LookAround): views, the colored layers, taking the headset apart, and what the selected object is.
    public class LookAroundWindow : EditorWindow
    {
        Vector2 m_Scroll;

        public static void Open()
        {
            var window = GetWindow<LookAroundWindow>("Look Around");
            window.minSize = new Vector2(270f, 420f);
        }

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            if (LookAround.Root == null)
            {
                EditorGUILayout.HelpBox("The 3D model isn't open.", MessageType.Info);
                if (GUILayout.Button("Look around in 3D", GUILayout.Height(30f)))
                    EditorApplication.delayCall += () => EditorApplication.ExecuteMenuItem("Extruded Reality/Look around in 3D");
                Selected();
                return;
            }
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);

            GUILayout.Label("Views", EditorStyles.boldLabel);
            for (var i = 0; i < LookAround.Views.Length; i += 2)
            {
                EditorGUILayout.BeginHorizontal();
                for (var j = i; j < i + 2 && j < LookAround.Views.Length; j++)
                {
                    var view = LookAround.Views[j];
                    if (GUILayout.Button(new GUIContent(view.Name, view.About), GUILayout.Width(position.width / 2f - 12f), GUILayout.Height(24f)))
                        LookAround.Go(view);
                }
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(8f);
            GUILayout.Label("Layers", EditorStyles.boldLabel);
            foreach (var group in LookAround.Groups)
            {
                EditorGUILayout.BeginHorizontal();
                var row = GUILayoutUtility.GetRect(14f, 18f, GUILayout.Width(14f));
                EditorGUI.DrawRect(new Rect(row.x, row.y + 3f, 12f, 12f), group.Color);
                var was = (Tools.visibleLayers & (1 << group.Layer)) != 0;
                var now = EditorGUILayout.ToggleLeft(new GUIContent(group.Name, group.About), was);
                if (now != was)
                {
                    LookAround.SetVisible(group, now);
                    SceneView.RepaintAll();
                }
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(8f);
            GUILayout.Label("Take the headset apart", EditorStyles.boldLabel);
            var apart = EditorGUILayout.Slider(LookAround.Apart, 0f, 1f);
            if (!Mathf.Approximately(apart, LookAround.Apart))
            {
                LookAround.TakeApart(apart);
                SceneView.RepaintAll();
            }

            GUILayout.Space(8f);
            Selected();

            GUILayout.Space(8f);
            GUILayout.Label("Moving around", EditorStyles.boldLabel);
            GUILayout.Label("Orbit: Alt + left drag\nPan: middle drag\nZoom: scroll wheel\nZoom to what's selected: F\n" +
                            "Fly: hold right mouse button, then W A S D\nMeasure up from the floor: Y is up, Z is ahead, in meters", EditorStyles.wordWrappedMiniLabel);

            GUILayout.Space(8f);
            if (GUILayout.Button("Save a picture of every view"))
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "CardboardXR Look Around");
                LookAround.SavePictures(folder);
                EditorUtility.RevealInFinder(Path.Combine(folder, LookAround.Views[0].Name + ".png"));
            }
            if (GUILayout.Button("Put everything back"))
                EditorApplication.delayCall += () => EditorApplication.ExecuteMenuItem("Extruded Reality/Look around in 3D");
            EditorGUILayout.EndScrollView();
        }

        static void Selected()
        {
            GUILayout.Label("What's selected", EditorStyles.boldLabel);
            var thing = Selection.activeTransform;
            var name = "";
            var note = thing != null && LookAround.Root != null && thing.root == LookAround.Root.transform ? LookAround.NoteOf(thing, out name) : null;
            if (note == null)
            {
                GUILayout.Label("Click something in the 3D view to read what it is.", EditorStyles.wordWrappedMiniLabel);
                return;
            }
            GUILayout.Label(thing.name == name ? name : $"{thing.name}, part of {name}", EditorStyles.wordWrappedLabel);
            GUILayout.Label(note.Long, EditorStyles.wordWrappedMiniLabel);
            if (note.Script != null && GUILayout.Button($"Open the code behind it ({note.Script})"))
                AssetDatabase.OpenAsset(LookAround.ScriptNamed(note.Script));
        }
    }
}
