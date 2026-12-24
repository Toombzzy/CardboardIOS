using System;
using System.Collections;
using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CardboardXR.Demos
{
    // Moves between the lobby and the demos. The Core scene (rig, AR, hands, gaze) stays loaded the
    // whole time, so tracking, placed anchors and the viewer's calibration carry across; the lobby
    // and each demo are scenes loaded on top of it and unloaded on leaving. Entering a demo switches
    // Core to what the demo needs (DemoRequirements) and leaving puts back what was on before, so the
    // lobby is as the user left it. Going straight from one demo to another goes straight from one's
    // needs to the next's, from what was on before the first: putting the lobby's 3DoF back in between
    // turned AR off and on again, which restarted tracking. The "demo" launch option (an index into the catalog) starts in a
    // demo instead of the lobby. Demos are picked in the app library (AppLibrary), from the lobby or
    // from another demo. Nothing is placed on surfaces in the lobby, and entering a demo starts it with
    // no objects placed. A pick made while another scene is still opening is opened next, not dropped, and
    // an error while one opens is logged and goes back to the lobby: either once left every later pick
    // doing nothing. Lives in the Core scene.
    public class DemoManager : MonoBehaviour
    {
        [SerializeField] DemoCatalog m_Catalog;
        [SerializeField] CoreServices m_Core;
        [Tooltip("The view fades through black between scenes, rather than cutting.")]
        [SerializeField] ScreenFade m_Fade;

        string m_LoadedScene;
        DemoCatalog.Entry m_Current;
        CoreState m_BeforeDemo;
        // Core has been switched to a demo's needs, and m_BeforeDemo not put back yet.
        bool m_Switched;
        GameObject m_DefaultPrefab;
        bool m_Busy;
        // While busy: what's being opened, and what was picked meanwhile (null for the lobby).
        DemoCatalog.Entry m_Opening;
        bool m_HasNext;
        DemoCatalog.Entry m_Next;
        bool m_Failed;
        // Counts scenes loaded, to tell one that was given up on from the latest.
        int m_Attempt;
        Coroutine m_Fading;

        // Fading out of a scene, quickly, then into the next more slowly, once it has started.
        const float k_FadeOutSeconds = 0.3f;
        const float k_FadeInSeconds = 0.5f;
        // A scene that takes longer than this, in seconds, to load or unload is given up on: the view is black
        // and the hands are held meanwhile.
        const float k_MaxLoadSeconds = 20f;
        // The most one frame counts toward that, so time spent in the background doesn't.
        const float k_MaxWaitStep = 0.5f;

        public DemoCatalog Catalog => m_Catalog;
        // The demo running now, or null in the lobby.
        public DemoCatalog.Entry Current => m_Current;

        // A demo (or the lobby, null) finished loading.
        public event System.Action<DemoCatalog.Entry> Loaded;

        // Each demo's own log lines ([Video] and so on: its scene's name) go to the session log too,
        // so a new demo's do without listing its tag anywhere.
        void Awake()
        {
            if (m_Catalog == null)
                return;
            foreach (var entry in m_Catalog.Demos)
                SessionLog.KeepTag(entry.LogTag);
        }

        // A frame after Core's own Start, so the launch options for 6DoF and passthrough have applied
        // before a demo overrides them.
        IEnumerator Start()
        {
            yield return null;
            if (m_Catalog == null)
            {
                Debug.LogError("[Demos] No demo catalog, so no lobby or demos");
                yield break;
            }
            m_DefaultPrefab = m_Core.Placer.ObjectPrefab;
            m_Core.Placer.ObjectPrefab = null;
            var index = LaunchOptions.GetInt("demo", -1);
            if (m_Catalog.TryGet(index, out var entry))
            {
                Debug.Log($"[Demos] Starting in demo {index} ({entry.Id}), from the launch option");
                yield return Open(entry);
            }
            else
            {
                if (index >= 0)
                    Debug.LogWarning($"[Demos] No demo {index}: the catalog has {m_Catalog.Demos.Count}");
                // The lobby starts in 6DoF passthrough, where LobbyFlow scans the room, unless the "dof 3"
                // launch option asks for 3DoF.
                if (LaunchOptions.GetInt("dof", 6) == 6)
                {
                    var state = CoreState.Resolve(m_Core.State, m_Catalog.LobbyRequirements);
                    Debug.Log($"[Demos] Starting the lobby in {state}");
                    m_Core.Apply(state);
                }
                yield return Open(null);
            }
        }

        public void Enter(int index)
        {
            if (m_Catalog.TryGet(index, out var entry))
                Enter(entry);
        }

        public void Enter(DemoCatalog.Entry entry)
        {
            if (m_Busy)
                OpenNext(entry);
            else if (entry != m_Current)
                StartCoroutine(Open(entry));
        }

        // The app library's Lobby, and a demo's own way out.
        public void ExitToLobby()
        {
            if (m_Busy)
                OpenNext(null);
            else if (m_Current != null)
                StartCoroutine(Open(null));
        }

        // Picked while another scene is opening. The last pick wins.
        void OpenNext(DemoCatalog.Entry entry)
        {
            m_HasNext = entry != m_Opening;
            m_Next = entry;
            Debug.Log($"[Demos] {Name(entry)} picked while {Name(m_Opening)} opens{(m_HasNext ? ": opening it next" : "")}");
        }

        static string Name(DemoCatalog.Entry entry) => entry != null ? entry.Title : "Lobby";

        // Opens a demo, or the lobby for null, and then whatever was picked meanwhile. The view is black, so
        // loading gets as much of each frame as it can use, and the hand models leave it the processor.
        IEnumerator Open(DemoCatalog.Entry entry)
        {
            m_Busy = true;
            var priority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.High;
            m_Core.HandTracker.Held = true;
            while (true)
            {
                m_Opening = entry;
                m_HasNext = false;
                m_Failed = false;
                yield return Safely(Switch(entry), Fail);
                if (m_Failed && entry != null && !m_HasNext)
                {
                    Debug.LogWarning($"[Demos] {entry.Title} didn't open; going back to the lobby");
                    entry = null;
                    continue;
                }
                if (!m_HasNext || m_Next == m_Current && !m_Failed)
                    break;
                entry = m_Next;
            }
            // Nothing opened, not even the lobby: the menu still works, so let it be seen.
            if (m_Failed && m_Fade != null)
                m_Fade.Alpha = 0f;
            Application.backgroundLoadingPriority = priority;
            m_Core.HandTracker.Held = false;
            m_Opening = null;
            m_Busy = false;
        }

        void Fail(Exception e)
        {
            m_Failed = true;
            // A scene still loading is unloaded when it's done, even if the lobby is already on its way.
            m_Attempt++;
            Debug.LogException(e);
        }

        // Runs a coroutine and those it waits on, stopping at an exception, which Unity would otherwise end
        // the whole chain with, leaving m_Busy set for good.
        public static IEnumerator Safely(IEnumerator routine, Action<Exception> failed)
        {
            var running = new Stack<IEnumerator>();
            running.Push(routine);
            while (running.Count > 0)
            {
                object current;
                try
                {
                    var top = running.Peek();
                    if (!top.MoveNext())
                    {
                        running.Pop();
                        continue;
                    }
                    current = top.Current;
                }
                catch (Exception e)
                {
                    failed(e);
                    yield break;
                }
                if (current is IEnumerator inner)
                    running.Push(inner);
                else
                    yield return current;
            }
        }

        // One demo's own mistake on entering or leaving doesn't stop the rest.
        static void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // Unloads what's loaded and loads the demo, or the lobby for null.
        IEnumerator Switch(DemoCatalog.Entry next)
        {
            var started = Time.realtimeSinceStartup;
            // The first scene comes up out of black; any later one fades the last out first.
            if (m_Fade != null)
            {
                StopFade();
                if (m_LoadedScene == null)
                    m_Fade.Alpha = 1f;
                else
                    yield return m_Fade.FadeTo(1f, k_FadeOutSeconds);
            }
            yield return Unload(restore: next == null);

            if (next != null)
            {
                // From the lobby, what to put back on leaving; from another demo, that's kept.
                if (!m_Switched)
                    m_BeforeDemo = m_Core.State;
                m_Switched = true;
                var state = CoreState.Resolve(m_BeforeDemo, next.Requirements);
                Debug.Log($"[Demos] Entering {next.Id}: {state} (was {m_BeforeDemo})");
                // Anything a demo kept on leaving doesn't carry into the next one.
                m_Core.Placer.RemoveAll();
                // Cubes, unless the demo chooses something else in OnDemoEnter.
                m_Core.Placer.ObjectPrefab = m_DefaultPrefab;
                m_Core.Apply(state);
                // Unless the lobby's scan already covered the room.
                if (next.Requirements.ScanSurfaces && state.SixDof && !m_Core.Boundary.HasScannedRoom)
                    m_Core.Boundary.ScanRoom();
            }

            var path = next != null ? next.ScenePath : m_Catalog.LobbyScenePath;
            var loading = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
            if (loading == null)
                throw new InvalidOperationException($"[Demos] Couldn't load {path}: is it in the build?");
            var attempt = ++m_Attempt;
            loading.completed += _ =>
            {
                // Finished after it was given up on.
                if (attempt != m_Attempt)
                    SceneManager.UnloadSceneAsync(SceneManager.GetSceneByPath(path));
            };
            yield return Within(k_MaxLoadSeconds, () => loading.isDone, () => Time.unscaledDeltaTime, $"loading {path}");

            var scene = SceneManager.GetSceneByPath(path);
            // What the demo creates goes into its own scene, so unloading it cleans up.
            SceneManager.SetActiveScene(scene);
            m_LoadedScene = path;
            m_Current = next;
            foreach (var demo in Demos(scene))
                Try(() => demo.OnDemoEnter(m_Core));
            Debug.Log($"[Demos] {(next != null ? next.Title : "Lobby")} loaded in {Time.realtimeSinceStartup - started:F1} s");
            Loaded?.Invoke(next);
            if (m_Fade != null)
                m_Fading = StartCoroutine(FadeIn());
        }

        // A couple of frames late, so the scene and any mode change it made have drawn.
        IEnumerator FadeIn()
        {
            yield return null;
            yield return null;
            yield return m_Fade.FadeTo(0f, k_FadeInSeconds);
            m_Fading = null;
        }

        void StopFade()
        {
            if (m_Fading != null)
                StopCoroutine(m_Fading);
            m_Fading = null;
        }

        // restore: put back what was on before the demo being left; not when another demo follows.
        IEnumerator Unload(bool restore)
        {
            // The settings panel was opened for the scene being left.
            if (m_Core.Settings != null)
                m_Core.Settings.Close();
            if (m_LoadedScene == null)
            {
                // The last demo didn't open, but Core was already switched for it.
                if (restore)
                    Restore();
                yield break;
            }

            var scene = SceneManager.GetSceneByPath(m_LoadedScene);
            foreach (var demo in Demos(scene))
                Try(() => demo.OnDemoExit(m_Core));

            var leaving = m_Current;
            m_Current = null;
            m_LoadedScene = null;
            if (leaving != null)
            {
                if (!leaving.Requirements.KeepPlacedObjects)
                    m_Core.Placer.RemoveAll();
                m_Core.Placer.ObjectPrefab = null;
                PinchRouter.Clear();
                if (restore)
                {
                    Debug.Log($"[Demos] Leaving {leaving.Id}: back to {m_BeforeDemo}");
                    Restore();
                }
                else
                {
                    Debug.Log($"[Demos] Leaving {leaving.Id} for another app");
                }
            }

            SceneManager.SetActiveScene(gameObject.scene);
            var unloading = SceneManager.UnloadSceneAsync(scene);
            if (unloading != null)
                yield return Within(k_MaxLoadSeconds, () => unloading.isDone, () => Time.unscaledDeltaTime, "unloading the last scene");
            // Demo assets, such as a video's textures, are only unloaded once nothing refers to them.
            // Not after the lobby, which has next to nothing: looking through everything loaded for what's
            // unused takes a while, and made the first app opened the slowest.
            if (leaving != null)
                yield return Resources.UnloadUnusedAssets();
        }

        // Puts Core back as it was before the first demo.
        void Restore()
        {
            if (!m_Switched)
                return;
            m_Switched = false;
            m_Core.Placer.ObjectPrefab = null;
            PinchRouter.Clear();
            m_Core.Apply(m_BeforeDemo);
        }

        // Waits until something's done, for at most this many seconds, then throws. Public, for testing.
        public static IEnumerator Within(float seconds, Func<bool> done, Func<float> frameSeconds, string what)
        {
            var waited = 0f;
            while (!done())
            {
                if (waited >= seconds)
                    throw new TimeoutException($"[Demos] Gave up {what} after {waited:F0} s");
                yield return null;
                waited += Mathf.Min(frameSeconds(), k_MaxWaitStep);
            }
        }

        static Demo[] Demos(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return System.Array.Empty<Demo>();
            var found = new List<Demo>();
            foreach (var root in scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<Demo>());
            return found.ToArray();
        }
    }
}
