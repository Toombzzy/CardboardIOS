using System;
using System.Collections;
using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CardboardXR.Demos
{
    // Opens apps as windows in the lobby. The Core scene (rig, AR, hands, gaze) and the lobby stay loaded the
    // whole time, so tracking, placed anchors and the viewer's calibration carry across; each app is a scene
    // loaded on top, and any number can be open. Their windows open side by side around the user, each facing them (WindowRow).
    //   One app is in use, and gets the pinches. Looking at another's window for 1.5 s, or a game's for 0.8 (WindowFocus), or a pinch on it,
    // moves on to it. The others go on in the background, and only update now and then (Demo.BackgroundSeconds). At most k_Running run:
    // those used longest ago rest, with a dulled picture of each in its window's place (WindowStill), until they're looked at or pinched like any other.
    //   Opening an app switches on what it needs in Core (DemoRequirements), and closing the last puts back what was on before.
    // An app that takes all of the view (Demo.View), as a round of Orb Rush does, hides the other windows meanwhile, and only then is
    // anything switched off for it. The "demo" launch option (an index into the catalog) opens an app from the start. Apps are picked in
    // the app library (AppLibrary). Picks are opened one after another, and an error in one is logged and
    // leaves the rest working: either once left every later pick doing nothing. Lives in the Core scene.
    [DefaultExecutionOrder(-130)]
    public class DemoManager : MonoBehaviour, IPinchHandler, IControllerHandler, IControllerGame
    {
        sealed class App
        {
            public DemoCatalog.Entry Entry;
            public Scene Scene;
            public Demo[] Demos;
            // The game it was last given, if it plays several.
            public string Game;
            public bool Hidden;
            public float NextRefresh;
            // The last frame it's awake for, while it isn't the one in use.
            public int AwakeUntil;
            // Goes up each time any app comes into use, and what it was when this one last did.
            public int LastUse;
            // What's in its window's place while it rests, or null.
            public WindowStill Still;
            public bool Asleep;
            // Stopped where it is, out of sight, for one that stops the others (Demo.StopsOthers).
            public bool Held;
            // Its window, while that's put away and the app goes on without (Minimise), or null.
            public RectTransform Aside;
            // Its own volume, and what it was before it was turned off.
            public float Volume = 1f;
            public float Loud = 1f;
        }

        [SerializeField] DemoCatalog m_Catalog;
        [SerializeField] CoreServices m_Core;
        [Tooltip("The view comes up from black as the app starts.")]
        [SerializeField] ScreenFade m_Fade;

        // How many apps run at once.
        public const int k_Running = 3;
        const float k_FadeInSeconds = 0.5f;
        // A scene that takes longer than this, in seconds, to load or unload is given up on: the hands are held meanwhile.
        const float k_MaxLoadSeconds = 20f;
        // The most one frame counts toward that, so time spent in the background doesn't.
        const float k_MaxWaitStep = 0.5f;
        // How strongly the windows that aren't in use show.
        const float k_Faint = 0.62f;
        // An open app picked again stays where it is if it's this near the middle of the view, in degrees.
        const float k_InView = 30f;
        // How long windows take to come together or make room for a menu.
        const float k_SlideSeconds = 0.35f;
        // Clearing out what closed apps leave in memory stops the picture for a moment, so with others open it waits for this many.
        const int k_ClosedToClear = 4;
        // How much of the view a window fills full screen, across, in degrees, unless the app says (Demo.FullAcross), and the
        // view's height for its width.
        public const float k_FullAcross = 76f;
        const float k_FullShape = 0.68f;

        // A window on its way to a new place.
        sealed class Slide
        {
            public RectTransform Window;
            public Pose From;
            public Pose To;
            // How far away its canvas is meant to be seen from (M3Canvas).
            public float FromDistance;
            public float ToDistance;
            public float Start;
        }

        readonly List<App> m_Apps = new();
        readonly Queue<Func<IEnumerator>> m_Work = new();
        readonly WindowFocus m_Focus = new();
        // The same for a game that waits while the settings panel is open.
        readonly WindowFocus m_PastPanel = new();
        bool m_SawPanel;
        readonly WindowRow m_Row = new();
        readonly List<Slide> m_Slides = new();
        bool m_MenuShown;
        // The app whose window is full screen, that window, its size then, and where it goes back to.
        App m_Full;
        RectTransform m_FullWindow;
        Vector2 m_FullSize;
        float m_FullDegrees;
        float m_FullShare;
        float m_FullDistance;
        float m_DistanceBeforeFull;
        float m_LargerBeforeFull;
        Pose m_BeforeFull;
        // The same in AR's session space, and which one, and the recentering it's good for.
        Pose m_BeforeFullInSession;
        int m_FullSpace;
        int m_FullRecenteredFrame;
        bool m_KeptBeforeFull;
        App m_InUse;
        // The app that has all of the view, and the one that also switched Core for it, with what was on before.
        App m_Alone;
        App m_Immersed;
        CoreState m_BeforeImmersed;
        bool m_Scanning;
        CoreState m_BeforeApps;
        // Core has been switched for an app, and m_BeforeApps not put back yet.
        bool m_Switched;
        bool m_Busy;
        Scene m_Lobby;
        IPinchHandler m_Claimed;
        float m_SeenPinch = float.NegativeInfinity;
        int m_RecenteredFrame;
        int m_ClosedSince;
        // Counts scenes loaded, to tell one that was given up on from the latest.
        int m_Attempt;
        int m_Uses;

        public DemoCatalog Catalog => m_Catalog;
        // The app in use, or null in the lobby.
        public DemoCatalog.Entry Current => m_InUse?.Entry;
        // The one being opened, and what an app without a use of its own for it places.
        public DemoCatalog.Entry Opening { get; private set; }
        public GameObject DefaultObject { get; private set; }

        public int OpenCount => m_Apps.Count;

        // Whether an app is opening or closing.
        public bool IsBusy => m_Busy;

        public bool IsOpen(DemoCatalog.Entry entry) => Find(entry) != null;

        // Whether an app is open with this one of its games, or null for one that only has the one.
        public bool IsOpen(DemoCatalog.Entry entry, string game) => Find(entry) is { } app && app.Game == game;

        // Goes up whenever an app opens or closes, or another game starts.
        public int Changes { get; private set; }

        // An app's way to the player's other games: the app library shows them.
        public event System.Action GamesAsked;
        public void ShowGames() => GamesAsked?.Invoke();
        // The same for an app's own page in the app library (HomePage), by the app's ID.
        public event System.Action<string> PageAsked;
        public void ShowPage(string app) => PageAsked?.Invoke(app);

        // An app, or the lobby (null) with none open, finished loading.
        public event System.Action<DemoCatalog.Entry> Loaded;

        // These are asked many times a frame, so they're plain loops, which leave no garbage.
        App Find(DemoCatalog.Entry entry)
        {
            foreach (var app in m_Apps)
            {
                if (entry != null && app.Entry == entry)
                    return app;
            }
            return null;
        }

        App Find(Demo demo)
        {
            foreach (var app in m_Apps)
            {
                if (Array.IndexOf(app.Demos, demo) >= 0)
                    return app;
            }
            return null;
        }

        App Find(Scene scene)
        {
            foreach (var app in m_Apps)
            {
                if (app.Scene == scene)
                    return app;
            }
            return null;
        }

        void OnEnable()
        {
            NowPlaying.IsAside = owner => owner is Demo demo && IsAside(demo);
            Application.lowMemory += OnLowMemory;
            if (m_Core != null && m_Core.Fusion != null)
                m_Core.Fusion.Shifted += OnShifted;
        }

        void OnDisable()
        {
            Application.lowMemory -= OnLowMemory;
            if (m_Core != null && m_Core.Fusion != null)
                m_Core.Fusion.Shifted -= OnShifted;
        }

        // The view was moved up or down to meet the floor: windows stay as high as the user sees them, unless they were put somewhere in the room.
        void OnShifted(Pose by)
        {
            var up = by.position.y;
            if (up == 0f)
                return;
            m_Row.Raise(up);
            m_BeforeFull.position.y += m_KeptBeforeFull ? 0f : up;
            foreach (var slide in m_Slides)
            {
                slide.From.position.y += up;
                slide.To.position.y += up;
            }
            foreach (var app in m_Apps)
            {
                if (WindowOf(app) is { } window && !(window.TryGetComponent<PanelGrab>(out var grab) && (grab.IsKept || grab.IsHeld || grab.IsLocked)))
                    window.position += Vector3.up * up;
            }
        }

        // A stopped picture is better than iOS closing the app.
        void OnLowMemory()
        {
            if (m_ClosedSince == 0)
                return;
            m_ClosedSince = 0;
            Resources.UnloadUnusedAssets();
        }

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
            DefaultObject = m_Core.Placer.ObjectPrefab;
            m_Core.Placer.ObjectPrefab = null;
            if (m_Core.RoomMesh != null)
                m_Row.Clear = m_Core.RoomMesh.Clear;
            m_Core.Gaze.IsCovered = () => m_Alone == null && OnTop(hasGaze: true) != null;
            // The lobby starts in 6DoF passthrough, where LobbyFlow scans the room, unless the "dof 3"
            // launch option asks for 3DoF.
            if (LaunchOptions.GetInt("dof", 6) == 6)
            {
                var state = CoreState.Resolve(m_Core.State, m_Catalog.LobbyRequirements);
                Debug.Log($"[Demos] Starting the lobby in {state}");
                m_Core.Apply(state);
            }
            if (m_Core.Settings != null && m_Core.Settings.Panel != null)
                m_Core.Settings.Panel.gameObject.AddComponent<MusicLine>();
            Do(OpenLobby);
            var index = LaunchOptions.GetInt("demo", -1);
            if (m_Catalog.TryGet(index, out var entry))
            {
                Debug.Log($"[Demos] Opening demo {index} ({entry.Id}), from the launch option");
                Enter(entry);
            }
            else if (index >= 0)
            {
                Debug.LogWarning($"[Demos] No demo {index}: the catalog has {m_Catalog.Demos.Count}");
            }
        }

        public void Enter(int index)
        {
            if (m_Catalog.TryGet(index, out var entry))
                Enter(entry);
        }

        // Opens an app's window, or moves on to it if it's open.
        public void Enter(DemoCatalog.Entry entry, string game = null) => Do(() => Open(entry, game));

        // The menu's Lobby button: closes every app.
        public void ExitToLobby() => Do(CloseAll);

        // An app's own way out, and its window's circle.
        public void Close(Demo demo)
        {
            if (Find(demo) is { } app)
                Do(() => Close(app));
        }

        public void Close(Scene scene)
        {
            if (Find(scene) is { } app)
                Do(() => Close(app));
        }

        // ---------- windows put away ----------

        public bool CanMinimise(Scene scene) =>
            Find(scene) is { Aside: null, Asleep: false } app && app != m_Alone && !m_Scanning && Array.Exists(app.Demos, demo => demo != null && demo.CanMinimise);

        // Puts an app's window away while what it plays goes on. The menu's line and the app library bring it back.
        public void Minimise(Scene scene)
        {
            if (!CanMinimise(scene) || Find(scene) is not { } app)
                return;
            if (m_Full == app)
                LeaveFull();
            if (WindowOf(app) is not { } window)
                return;
            StopSlide(window);
            app.Aside = window;
            M3Fade.Hide(window.gameObject);
            Debug.Log($"[Demos] {app.Entry.Title} is put away, and goes on");
            if (m_InUse == app)
                Use(LastUsed());
            Arrange();
        }

        public bool IsAside(Demo demo) => Find(demo) is { Aside: not null };

        void Return(App app)
        {
            var window = app.Aside;
            app.Aside = null;
            if (window == null)
                return;
            M3Fade.Show(window.gameObject);
            PlaceWindow(window);
            Debug.Log($"[Demos] {app.Entry.Title} is back in its window");
        }

        // ---------- each window's own sound ----------

        const string k_VolumeKey = "Volume.";

        public Loudness LoudnessOf(Scene scene)
        {
            var most = Loudness.None;
            if (Find(scene) is not { Asleep: false } app)
                return most;
            foreach (var demo in app.Demos)
            {
                if (demo != null && demo.Loudness > most)
                    most = demo.Loudness;
            }
            return most;
        }

        public float VolumeOf(Scene scene) => Find(scene)?.Volume ?? 1f;

        public void SetVolume(Scene scene, float volume)
        {
            if (Find(scene) is not { } app)
                return;
            app.Volume = Mathf.Clamp01(volume);
            // Kept for the next time it's opened, unless it's off: an app that opens silent looks broken.
            if (app.Volume > 0f)
            {
                app.Loud = app.Volume;
                PlayerPrefs.SetFloat(k_VolumeKey + app.Entry.Id, app.Volume);
            }
            TellVolume(app);
            Debug.Log($"[Demos] {app.Entry.Title}'s own volume is {app.Volume * 100f:F0}%");
        }

        // Off, or as loud as it was.
        public void ToggleSound(Scene scene)
        {
            if (Find(scene) is { } app)
                SetVolume(scene, app.Volume > 0f ? 0f : app.Loud);
        }

        static void TellVolume(App app)
        {
            foreach (var demo in app.Demos)
            {
                if (demo != null)
                    Try(() => demo.SetVolume(app.Volume));
            }
        }

        // The icon of an app's own circle over its window, or null.
        public string CircleIcon(Scene scene)
        {
            if (Find(scene) is not { Asleep: false } app)
                return null;
            foreach (var demo in app.Demos)
            {
                if (demo != null && demo.CircleIcon is { } icon)
                    return icon;
            }
            return null;
        }

        public void PressCircle(Scene scene)
        {
            if (Find(scene) is not { } app)
                return;
            foreach (var demo in app.Demos)
            {
                if (demo == null || demo.CircleIcon == null)
                    continue;
                Try(demo.OnCircle);
                return;
            }
        }

        public void RemoveObjects(Demo demo)
        {
            if (Find(demo) is { } app)
                m_Core.Placer.RemoveAll(app);
        }

        // How strongly a window in this scene shows: fully in use, faint otherwise and coming up as it's looked at, and not
        // at all while another app has the view. Core's own are always there.
        public float Shown(Scene scene)
        {
            var app = Find(scene);
            if (app == null || app == m_InUse && !app.Hidden)
                return 1f;
            // Its picture is there instead.
            return app.Asleep ? 0f : ShownAside(app);
        }

        float ShownAside(App app) => app.Hidden ? 0f : Mathf.Lerp(k_Faint, 1f, Looked(app));

        // How much of the look that brings an app into use has gone by.
        float Looked(App app) => m_Focus.On == app ? m_Focus.Progress : 0f;

        // ---------- the open apps, for the menu that closes them (OpenAppsPanel) ----------

        public DemoCatalog.Entry OpenEntry(int index) => m_Apps[index].Entry;

        public void Close(DemoCatalog.Entry entry)
        {
            if (Find(entry) is { } app)
                Do(() => Close(app));
        }

        // The picture an app that rests has in its window's place, or null.
        public WindowPicture StillOf(DemoCatalog.Entry entry) => Find(entry) is { Still: { } still } ? still.Picture : null;

        // A new picture of an app's window, for whoever asks to drop, or null if there's nothing to see of it now.
        public WindowPicture TakePicture(DemoCatalog.Entry entry) =>
            Find(entry) is { Asleep: false } app && CanPicture(app) && WindowOf(app) is { } window ? WindowPicture.Take(window) : null;

        // Whether it's stopped for one that stops all the others, rather than resting.
        public bool IsHeld(Demo demo) => Find(demo) is { Held: true };

        public bool IsAsleep(Demo demo) => Find(demo) is { Asleep: true } or { Held: true };

        static bool CanPicture(App app) => Array.TrueForAll(app.Demos, demo => demo != null && demo.HasPicture);

        // ---------- resting ----------

        // Which app is to rest next, or -1 while few enough run: of those that can, the one used longest ago. Public, for testing.
        public static int NextToRest(IReadOnlyList<(bool runs, bool canRest, int lastUse)> apps)
        {
            var running = 0;
            var next = -1;
            for (var i = 0; i < apps.Count; i++)
            {
                if (!apps[i].runs)
                    continue;
                running++;
                if (apps[i].canRest && (next < 0 || apps[i].lastUse < apps[next].lastUse))
                    next = i;
            }
            return running > k_Running ? next : -1;
        }

        readonly List<(bool, bool, int)> m_Resting = new();

        // One at a time, as each takes a picture.
        void RestOthers()
        {
            if (m_Apps.Count <= k_Running)
                return;
            m_Resting.Clear();
            foreach (var app in m_Apps)
                m_Resting.Add((!app.Asleep, CanRest(app), app.LastUse));
            var next = NextToRest(m_Resting);
            if (next >= 0)
                Rest(m_Apps[next]);
        }

        void HoldOthers()
        {
            App alone = null;
            foreach (var app in m_Apps)
            {
                foreach (var demo in app.Demos)
                    alone = demo != null && demo.StopsOthers ? app : alone;
            }
            foreach (var app in m_Apps)
            {
                var hold = alone != null && app != alone;
                if (hold == app.Held)
                    continue;
                app.Held = hold;
                // One that rests has stopped already.
                if (app.Asleep)
                    continue;
                foreach (var demo in app.Demos)
                    Try(() => demo.OnSleep(hold));
                Debug.Log($"[Demos] {app.Entry.Title} {(hold ? $"stops for {alone.Entry.Title}" : "goes on")}");
            }
        }

        bool CanRest(App app)
        {
            // One that's hidden now, or still coming up, has no picture yet: a little later, then.
            if (app.Asleep || app.Held || app.Hidden || app == m_InUse || app == m_Alone || app == m_Full || app.Demos.Length == 0)
                return false;
            foreach (var demo in app.Demos)
            {
                if (demo == null || !demo.CanSleep || demo.View != AppView.Window)
                    return false;
            }
            return WindowOf(app) is { } window && (!window.TryGetComponent<CanvasGroup>(out var group) || group.alpha > k_Faint - 0.05f);
        }

        void Rest(App app)
        {
            var window = WindowOf(app);
            app.Still = WindowStill.Make(window, app.Entry, CanPicture(app) ? WindowPicture.Take(window) : null, () => Looked(app));
            // With the app, so it closes along with it, and looking at it is looking at the app.
            SceneManager.MoveGameObjectToScene(app.Still.gameObject, app.Scene);
            WindowBadge.Add((RectTransform)app.Still.transform, () => Do(() => Close(app))).Showing = () => ShownAside(app);
            app.Still.gameObject.AddComponent<WindowShadow>();
            app.Asleep = true;
            foreach (var demo in app.Demos)
                Try(() => demo.OnSleep(true));
            Debug.Log($"[Demos] {app.Entry.Title} rests: {k_Running} others run");
        }

        void Wake(App app)
        {
            if (!app.Asleep)
                return;
            app.Asleep = false;
            DropStill(app);
            // It goes on once nothing stops it (HoldOthers).
            if (app.Held)
                return;
            foreach (var demo in app.Demos)
                Try(() => demo.OnSleep(false));
            Debug.Log($"[Demos] {app.Entry.Title} goes on");
        }

        static void DropStill(App app)
        {
            if (app.Still != null)
            {
                M3Fade.Hide(app.Still.gameObject);
                Destroy(app.Still.gameObject, M3Fade.k_OutSeconds * 2f);
            }
            app.Still = null;
        }

        // One after another, in the order asked for.
        void Do(Func<IEnumerator> work)
        {
            m_Work.Enqueue(work);
            if (!m_Busy)
                StartCoroutine(Work());
        }

        IEnumerator Work()
        {
            m_Busy = true;
            while (m_Work.Count > 0)
            {
                yield return Safely(m_Work.Dequeue()(), e =>
                {
                    // A scene still loading is unloaded when it's done.
                    m_Attempt++;
                    Debug.LogException(e);
                });
                if (m_Apps.Count == 0)
                    Restore();
            }
            m_Busy = false;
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
                    // Those waiting on the one that failed still put back what they changed.
                    foreach (var waiting in running)
                        (waiting as IDisposable)?.Dispose();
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

        // The view comes up out of black with it.
        IEnumerator OpenLobby()
        {
            if (m_Fade != null)
                m_Fade.Alpha = 1f;
            try
            {
                yield return Load(m_Catalog.LobbyScenePath, ThreadPriority.High);
                m_Lobby = SceneManager.GetSceneByPath(m_Catalog.LobbyScenePath);
                SceneManager.SetActiveScene(m_Lobby);
                VirtualEnvironment.ShowOnly(m_Lobby);
                Debug.Log("[Demos] Lobby loaded");
                Loaded?.Invoke(null);
            }
            finally
            {
                // Even if it didn't load: the menu still works, so let it be seen.
                if (m_Fade != null)
                    StartCoroutine(FadeIn());
            }
        }

        // A couple of frames late, so the scene and any mode change it made have drawn.
        IEnumerator FadeIn()
        {
            yield return null;
            yield return null;
            yield return m_Fade.FadeTo(0f, k_FadeInSeconds);
        }

        // The hand models leave it the processor meanwhile.
        IEnumerator Load(string path, ThreadPriority loadingPriority)
        {
            var priority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = loadingPriority;
            m_Core.HandTracker.Held = true;
            try
            {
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
            }
            finally
            {
                Application.backgroundLoadingPriority = priority;
                m_Core.HandTracker.Held = false;
            }
        }

        void Give(App app, string game)
        {
            if (game == null)
                return;
            app.Game = game;
            Changes++;
            foreach (var demo in app.Demos)
                Try(() => demo.OnGame(game));
        }

        IEnumerator Open(DemoCatalog.Entry entry, string game)
        {
            if (m_Full != null && m_Full.Entry != entry)
                LeaveFull();
            if (Find(entry) is { } open)
            {
                CloseSettings();
                if (open.Aside != null)
                    Return(open);
                Use(open);
                Give(open, game);
                BringBack(open);
                yield break;
            }

            var started = Time.realtimeSinceStartup;
            if (!m_Switched)
                m_BeforeApps = m_Core.State;
            var state = CoreState.Resolve(m_Core.State, entry.Requirements.InWindow);
            Debug.Log($"[Demos] Opening {entry.Id} beside {m_Apps.Count} others: {state} (was {m_Core.State})");
            if (!state.Equals(m_Core.State))
            {
                m_Switched = true;
                m_Core.Apply(state);
            }
            // Unless the lobby's scan already covered the room.
            if (entry.Requirements.ScanSurfaces && state.SixDof && !m_Core.Boundary.HasScannedRoom)
                m_Core.Boundary.ScanRoom();

            // The room and the other windows are in view meanwhile, so loading leaves them most of each frame.
            yield return Load(entry.ScenePath, ThreadPriority.BelowNormal);
            var scene = SceneManager.GetSceneByPath(entry.ScenePath);
            var app = new App { Entry = entry, Scene = scene, Demos = Demos(scene), LastUse = ++m_Uses };
            m_Apps.Add(app);
            Changes++;
            if (app.Demos.Length == 0)
            {
                // Left open it would show nothing, and a second try would only close the menu.
                Debug.LogError($"[Demos] {entry.Title}'s scene has no working Demo in it");
                yield return Close(app);
                yield break;
            }
            Opening = entry;
            // What the app creates goes into its own scene, so unloading it cleans up.
            SceneManager.SetActiveScene(scene);
            foreach (var demo in app.Demos)
                Try(() => demo.OnDemoEnter(m_Core));
            app.Volume = app.Loud = Mathf.Clamp(PlayerPrefs.GetFloat(k_VolumeKey + entry.Id, 1f), 0.05f, 1f);
            TellVolume(app);
            Opening = null;
            SceneManager.SetActiveScene(m_Lobby.isLoaded ? m_Lobby : gameObject.scene);
            Use(app);
            Give(app, game);
            if (WindowOf(app) is { } window)
                PlaceWindow(window);
            Debug.Log($"[Demos] {entry.Title} opened in {Time.realtimeSinceStartup - started:F1} s");
            Loaded?.Invoke(entry);
        }

        IEnumerator CloseAll()
        {
            CloseSettings();
            if (m_Apps.Count == 0)
                yield break;
            while (m_Apps.Count > 0)
                yield return Close(m_Apps[^1]);
            Restore();
            Loaded?.Invoke(null);
        }

        IEnumerator Close(App app)
        {
            if (!m_Apps.Contains(app))
                yield break;
            Debug.Log($"[Demos] Closing {app.Entry.Id}");
            DropStill(app);
            foreach (var demo in app.Demos)
                Try(() => demo.OnDemoExit(m_Core));
            if (WindowOf(app) is { } window)
            {
                M3Fade.Hide(window.gameObject);
                yield return new WaitForSecondsRealtime(M3Fade.k_OutSeconds);
            }
            if (m_Full == app)
            {
                CloseCinema();
                m_Full = null;
            }
            m_Apps.Remove(app);
            Changes++;
            if (!app.Entry.Requirements.KeepPlacedObjects)
                m_Core.Placer.RemoveAll(app);
            if (m_InUse == app)
                Use(LastUsed());
            UpdateView();
            Arrange();
            var unloading = SceneManager.UnloadSceneAsync(app.Scene);
            if (unloading != null)
                yield return Within(k_MaxLoadSeconds, () => unloading.isDone, () => Time.unscaledDeltaTime, $"unloading {app.Entry.Id}");
            // Demo assets, such as a video's textures, are only unloaded once nothing refers to them.
            if (!ClearsNow(m_Apps.Count, ++m_ClosedSince))
                yield break;
            m_ClosedSince = 0;
            yield return Resources.UnloadUnusedAssets();
        }

        App LastUsed()
        {
            App last = null;
            foreach (var app in m_Apps)
            {
                if (app.Aside == null && (last == null || app.LastUse > last.LastUse))
                    last = app;
            }
            return last;
        }

        // Public, for testing.
        public static bool ClearsNow(int open, int closed) => open == 0 || closed >= k_ClosedToClear;

        void CloseSettings()
        {
            if (m_Core.Settings != null)
                m_Core.Settings.Close();
        }

        // Puts Core back as it was before the first app.
        void Restore()
        {
            if (!m_Switched)
                return;
            m_Switched = false;
            Debug.Log($"[Demos] No apps left: back to {m_BeforeApps}");
            m_Core.Apply(m_BeforeApps);
        }

        // Moves on to an app, or none.
        void Use(App app)
        {
            m_Focus.Reset();
            if (app == m_InUse)
                return;
            var last = m_InUse;
            m_InUse = app;
            m_Core.Placer.Owner = app;
            if (last != null)
            {
                last.NextRefresh = 0f;
                foreach (var demo in last.Demos)
                    ChangeUse(demo, false);
            }
            if (app == null)
                return;
            Debug.Log($"[Demos] Using {app.Entry.Id}");
            app.LastUse = ++m_Uses;
            Wake(app);
            foreach (var demo in app.Demos)
                ChangeUse(demo, true);
        }

        static void ChangeUse(Demo demo, bool inUse)
        {
            if (demo == null)
                return;
            demo.IsInUse = inUse;
            if (inUse)
                demo.enabled = true;
            Try(() => demo.OnUseChanged(inUse));
        }

        void Update()
        {
            if (!m_Lobby.isLoaded)
                return;
            // Everyone's pinches come here, for the app they're meant for.
            PinchRouter.Handler = this;
            UpdateView();
            FollowMenu();
            FollowFull();
            MoveSlides();
            var on = AppLookedAt();
            m_LookedAt = on;
            if (PinchRouter.LastPinch != m_SeenPinch)
            {
                m_SeenPinch = PinchRouter.LastPinch;
                if (on != null)
                    Use(on);
            }
            // Nor does looking past what a pinch is busy with, such as a line being drawn in front of another window.
            if (m_Alone != null || m_Scanning || SettingsSummoner.IsPanelOpen || m_Claimed != null)
                m_Focus.Reset();
            else if (m_Focus.Update(on, m_InUse, Time.unscaledDeltaTime, DwellOf(on)) is App next)
                Use(next);
            LookPastPanel(on);
            RestOthers();
            HoldOthers();
            Refresh();
            PutNotice();
            GameObject prefab = null;
            if (m_InUse != null && !m_Scanning)
            {
                foreach (var demo in m_InUse.Demos)
                    prefab = demo.ObjectPrefab != null ? demo.ObjectPrefab : prefab;
            }
            m_Core.Placer.ObjectPrefab = prefab;
        }

        static float DwellOf(App app) => app is { Demos: { Length: > 0 } demos } && demos[0] != null ? demos[0].DwellSeconds : WindowFocus.k_DwellSeconds;

        // Games wait while the settings panel is open, also the one in use. Looking at a game again closes the panel, and it goes on.
        void LookPastPanel(App on)
        {
            var isGame = on is { Demos: { Length: > 0 } demos } && demos[0] is IControllerGame;
            if (m_Alone != null || m_Scanning || !SettingsSummoner.IsPanelOpen)
            {
                m_PastPanel.Reset();
                m_SawPanel = false;
                return;
            }
            // Not while the panel is only coming up over the game.
            m_SawPanel |= !isGame;
            if (!m_SawPanel)
                return;
            if (m_PastPanel.Update(isGame ? on : null, null, Time.unscaledDeltaTime, DwellOf(on)) is not App game)
                return;
            CloseSettings();
            Use(game);
        }

        // The room's notice goes just over whatever menu shows, not on it.
        void PutNotice()
        {
            if (m_Core.Room == null)
                return;
            m_Core.Room.NoticePitch = Menu is { } menu
                ? Mathf.Atan(M3Theme.DpToMeters(WindowBar.SizeWith(menu).y / 2f + 40f, 1f)) * Mathf.Rad2Deg : SavedRoom.k_NoticePitch;
        }

        // Those not in use wake for a moment every so often.
        void Refresh()
        {
            foreach (var app in m_Apps)
            {
                foreach (var demo in app.Demos)
                {
                    if (demo == null)
                        continue;
                    if (app.Asleep || app.Held)
                    {
                        if (demo.enabled != demo.RunsAsleep)
                            demo.enabled = demo.RunsAsleep;
                        continue;
                    }
                    var every = demo.BackgroundSeconds;
                    if (app != m_InUse && every > 0f && Time.unscaledTime >= app.NextRefresh)
                    {
                        app.NextRefresh = Time.unscaledTime + every;
                        // Two frames, since turned on in the middle of one it may only run from the next.
                        app.AwakeUntil = Time.frameCount + 1;
                    }
                    var awake = app == m_InUse || every <= 0f || Time.frameCount <= app.AwakeUntil;
                    if (demo.enabled != awake)
                        demo.enabled = awake;
                }
            }
        }

        // Follows which app wants all of the view, if any. Public, for an app that needs it done before it goes on.
        public void UpdateView()
        {
            var alone = Wants(m_InUse) ? m_InUse : FirstThatWants();
            if (alone != null)
                Use(alone);
            // The library an app was opened from would be in the way.
            if (alone != null && alone != m_Alone)
            {
                LeaveFull();
                CloseSettings();
            }
            m_Alone = alone;
            var immersed = alone != null && Array.Exists(alone.Demos, demo => demo.View == AppView.Immersive) ? alone : null;
            if (immersed != m_Immersed)
            {
                if (m_Immersed != null)
                    m_Core.Apply(m_BeforeImmersed);
                m_Immersed = immersed;
                if (immersed != null)
                {
                    m_BeforeImmersed = m_Core.State;
                    m_Core.Apply(CoreState.Resolve(m_BeforeImmersed, immersed.Entry.Requirements));
                }
                Debug.Log($"[Demos] {(immersed != null ? $"{immersed.Entry.Title} has the whole view" : "Back to the windows")}: {m_Core.State}");
                // Its own surroundings and light instead of the lobby's.
                SceneManager.SetActiveScene(immersed != null ? immersed.Scene : m_Lobby);
                VirtualEnvironment.ShowOnly(immersed != null ? immersed.Scene : m_Lobby);
                if (m_Core.RoomMesh != null)
                    m_Core.RoomMesh.StandIn = immersed == null;
            }
            m_Core.Placer.ShowOnly(alone);
            // A room scan has all of the view too, with a panel of Core's.
            m_Scanning = m_Core.RoomScan != null && m_Core.RoomScan.IsOpen;
            foreach (var app in m_Apps)
            {
                var hidden = m_Scanning || alone != null && app != alone || m_Full != null && app != m_Full;
                if (hidden == app.Hidden)
                    continue;
                Hide(app, hidden);
            }
        }

        // On its own, as what it hands on would otherwise be made each frame, hidden or not.
        static void Hide(App app, bool hidden)
        {
            app.Hidden = hidden;
            foreach (var demo in app.Demos)
                Try(() => demo.OnHidden(hidden));
        }

        static bool Wants(App app) => app != null && Array.Exists(app.Demos, demo => demo != null && demo.View != AppView.Window);

        App FirstThatWants()
        {
            foreach (var app in m_Apps)
            {
                if (Wants(app))
                    return app;
            }
            return null;
        }

        // The app that draws over Unity's picture, if there is one, or only if the gaze is on it.
        App OnTop(bool hasGaze)
        {
            foreach (var app in m_Apps)
            {
                foreach (var demo in app.Demos)
                {
                    if (demo != null && demo.IsOnTop && (!hasGaze || demo.HasGaze))
                        return app;
                }
            }
            return null;
        }

        App m_LookedAt;

        // Whether the gaze is on a window of this scene's.
        public bool IsLookedAt(Scene scene) => m_LookedAt != null && m_LookedAt.Scene == scene;

        // The app whose window the gaze is on, or null.
        App AppLookedAt()
        {
            if (OnTop(hasGaze: true) is { } top)
                return top;
            var target = m_Core.Gaze.Target;
            // Only windows: an app's virtual floor, say, is all around.
            return target != null && target.GetComponentInParent<Canvas>() != null ? Find(target.scene) : null;
        }

        // A pinch that isn't on a button: for the app whose window it's on, or else the one in use, or else one drawing over everything.
        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            m_Claimed = null;
            if (m_Scanning)
                return false;
            if (AppLookedAt() is { } on)
            {
                Use(on);
                // For the window's size, and nothing in it (PanelGrab).
                if (WindowCorner.IsOn(gazeTarget) || WindowLift.WayOf(gazeTarget) != 0)
                    return true;
                return Take(on, gazeTarget, source);
            }
            return Take(m_InUse, gazeTarget, source) || OnTop(hasGaze: false) is { } top && top != m_InUse && Take(top, gazeTarget, source);
        }

        bool Take(App app, GameObject gazeTarget, PinchSource source)
        {
            if (app == null)
                return false;
            foreach (var demo in app.Demos)
            {
                if (demo is not IPinchHandler handler || !handler.TryBeginPinch(gazeTarget, source))
                    continue;
                m_Claimed = handler;
                return true;
            }
            return false;
        }

        public void EndPinch()
        {
            var claimed = m_Claimed;
            m_Claimed = null;
            claimed?.EndPinch();
        }

        public bool TryControllerAction(ControllerAction action)
        {
            foreach (var app in new[] { m_InUse, OnTop(hasGaze: false) })
            {
                if (app != null && Array.Exists(app.Demos, demo => demo is IControllerHandler handler && handler.TryControllerAction(action)))
                    return true;
            }
            return false;
        }

        // The game being played, if the app in use is one.
        IControllerGame Game => m_InUse == null || m_Scanning ? null
            : (IControllerGame)Array.Find(m_InUse.Demos, demo => demo is IControllerGame { IsPlaying: true });

        public bool IsPlaying => Game != null;

        public bool UsesMinus => Game is { UsesMinus: true };

        public void Play(PadButtons buttons, Vector2 left, Vector2 right) => Game?.Play(buttons, left, right);

        // An app's window: the first of its panels that shows.
        static RectTransform WindowOf(App app)
        {
            if (!app.Scene.isLoaded)
                return null;
            foreach (var root in app.Scene.GetRootGameObjects())
            {
                foreach (var grab in root.GetComponentsInChildren<PanelGrab>())
                {
                    if (!grab.PlacedByOwner && M3Fade.IsShown(grab.gameObject))
                        return (RectTransform)grab.transform;
                }
            }
            return null;
        }

        // The app library or settings menu came up or went away: the windows make room for it, or come together where it was.
        void FollowMenu()
        {
            var menu = Menu;
            if (menu != null == m_MenuShown)
                return;
            m_MenuShown = menu != null;
            ForgetOldRow();
            var head = m_Core.Head.position;
            // Those left behind the user stay there.
            if (menu != null && (m_Apps.Count == 0 || m_Row.IsToward(head, menu.eulerAngles.y)))
                m_Row.Aim(head, menu.eulerAngles.y, WindowRow.k_Distance);
            else if (menu == null && m_Row.IsToward(head, m_Row.Yaw))
                AimRow(head, m_Row.Yaw);
            Arrange();
        }

        // With no menu in the way, the windows go in the middle of the room, if that's about where the user faces.
        void AimRow(Vector3 head, float facing)
        {
            var (yaw, distance) = WindowRow.Toward(head, facing, m_Core.RoomMesh != null && m_Core.RoomMesh.TryGetMiddle(out var middle) ? middle : null);
            m_Row.Aim(head, yaw, distance);
        }

        RectTransform Menu => m_Core.Settings != null ? m_Core.Settings.MenuShown : null;

        // How much of the windows' circle the menu takes up, with the panel under it, or 0 if there is none.
        float MenuWidth()
        {
            if (Menu is not { } menu)
                return 0f;
            // Every menu is in dp, however near it is.
            var widest = Mathf.Max(menu.rect.width, m_Core.Settings.Panel.rect.width);
            return WindowRow.OnCircle(new Vector2(M3Theme.DpToMeters(widest, M3Theme.k_PanelDistance) / WindowRow.k_Apparent, 0f)).x;
        }

        // Recentering starts the world over.
        void ForgetOldRow()
        {
            if (m_RecenteredFrame == m_Core.Fusion.RecenteredFrame)
                return;
            m_RecenteredFrame = m_Core.Fusion.RecenteredFrame;
            m_Row.Forget();
            m_Slides.Clear();
        }

        // Slides the windows in the row to where they go now (WindowRow.Arrange). Those the user has put somewhere stay.
        void Arrange()
        {
            if (m_Alone != null || m_Full != null || m_Scanning)
                return;
            ForgetOldRow();
            var windows = new List<RectTransform>();
            var places = new List<Rect>();
            var others = new List<Rect>();
            foreach (var app in m_Apps)
            {
                if (WindowOf(app) is not { } window || !m_Row.TryInRow(SlidesTo(window), out var at))
                    continue;
                if (window.TryGetComponent<PanelGrab>(out var grab) && (grab.IsKept || grab.IsHeld))
                {
                    others.Add(WindowRow.Around(at, SizeThere(window)));
                    continue;
                }
                windows.Add(window);
                places.Add(WindowRow.Around(at, Size(window)));
            }
            var to = WindowRow.Arrange(places, MenuWidth(), others);
            for (var i = 0; i < windows.Count; i++)
                SlideTo(windows[i], m_Row.InWorld(to[i]));
        }

        static float DistanceOf(RectTransform window) => window.TryGetComponent<M3Canvas>(out var canvas) ? canvas.Distance : M3Theme.k_PanelDistance;

        // How many times its usual size the user has made it (WindowCorner).
        static float LargerOf(RectTransform window) => window.TryGetComponent<M3Canvas>(out var canvas) ? canvas.Larger : 1f;

        static void SetLarger(RectTransform window, float larger)
        {
            if (window.TryGetComponent<M3Canvas>(out var canvas))
                canvas.Larger = larger;
        }

        static void SetDistance(RectTransform window, float distance)
        {
            if (window.TryGetComponent<M3Canvas>(out var canvas) && canvas.Distance != distance)
                canvas.SetDistance(distance);
        }

        void SlideTo(RectTransform window, Pose to)
        {
            StopSlide(window);
            var (from, distance) = (DistanceOf(window), m_Row.DistanceOf(to.position));
            if (Mathf.Abs(from - distance) < 0.01f && Vector3.Distance(window.position, to.position) < 0.01f && Quaternion.Angle(window.rotation, to.rotation) < 0.5f)
                return;
            m_Slides.Add(new Slide { Window = window, From = new Pose(window.position, window.rotation), To = to, FromDistance = from, ToDistance = distance, Start = Time.unscaledTime });
            Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(window.position, to.position), $"{window.name} moved along the row");
        }

        void StopSlide(RectTransform window) => m_Slides.RemoveAll(slide => slide.Window == window);

        // Where a window is, or will be once it stops.
        Vector3 SlidesTo(RectTransform window) => SlideOf(window)?.To.position ?? window.position;

        Slide SlideOf(RectTransform window)
        {
            foreach (var slide in m_Slides)
            {
                if (slide.Window == window)
                    return slide;
            }
            return null;
        }

        void MoveSlides()
        {
            if (m_Slides.Count == 0)
                return;
            if (m_RecenteredFrame != m_Core.Fusion.RecenteredFrame)
                m_Slides.Clear();
            for (var i = m_Slides.Count - 1; i >= 0; i--)
            {
                var slide = m_Slides[i];
                PanelGrab grab = null;
                // Closed, or taken by the hand or the saved room meanwhile.
                if (slide.Window == null || slide.Window.TryGetComponent(out grab) && (grab.IsHeld || grab.IsKept))
                {
                    m_Slides.RemoveAt(i);
                    continue;
                }
                var share = Mathf.Clamp01((Time.unscaledTime - slide.Start) / k_SlideSeconds);
                var eased = Mathf.SmoothStep(0f, 1f, share);
                slide.Window.SetPositionAndRotation(m_Row.Between(slide.From.position, slide.To.position, eased),
                    Quaternion.Slerp(slide.From.rotation, slide.To.rotation, eased));
                SetDistance(slide.Window, Mathf.Lerp(slide.FromDistance, slide.ToDistance, eased));
                if (share < 1f)
                    continue;
                m_Slides.RemoveAt(i);
                if (grab != null)
                    grab.PutInFront(m_Core.Head);
            }
        }

        // Whether a window here can be full screen: an app's own, while it's among the others.
        public bool CanFill(Scene scene) => Find(scene) is { } app && app != m_Alone && !m_Scanning;

        public bool IsFull(Scene scene) => m_Full != null && m_Full.Scene == scene;

        // The other circle over a window's corner (WindowBadge): it fills the view, with the other windows hidden, or goes back.
        public void ToggleFull(RectTransform window)
        {
            var app = Find(window.gameObject.scene);
            if (app == null)
                return;
            if (m_Full == app)
            {
                LeaveFull();
                return;
            }
            LeaveFull();
            CloseSettings();
            Use(app);
            // Where it was going, if it was still on its way.
            var slide = SlideOf(window);
            m_BeforeFull = slide?.To ?? new Pose(window.position, window.rotation);
            m_DistanceBeforeFull = slide?.ToDistance ?? DistanceOf(window);
            m_LargerBeforeFull = LargerOf(window);
            SetLarger(window, 1f);
            m_BeforeFullInSession = PanelGrab.InSession(m_BeforeFull, m_Core.Fusion.SessionToWorld);
            m_FullSpace = m_Core.Fusion.Spaces;
            m_FullRecenteredFrame = m_Core.Fusion.RecenteredFrame;
            m_KeptBeforeFull = window.TryGetComponent<PanelGrab>(out var grab) && grab.IsKept;
            StopSlide(window);
            m_Full = app;
            m_FullWindow = window;
            var yaw = PanelPlace.HeadYaw(m_Core.Head, window.eulerAngles.y);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var way = turn * Vector3.forward;
            m_FullDistance = m_Row.Reach(m_Core.Head.position, way, WindowRow.k_Distance);
            window.SetPositionAndRotation(m_Core.Head.position + way * m_FullDistance, turn);
            Fill();
            if (grab != null)
                grab.PutInFront(m_Core.Head);
            Debug.Log($"[Demos] {app.Entry.Title} is full screen");
        }

        // ---------- the cinema, for any window that's full screen ----------

        const string k_RowsKey = "Cinema.Rows";
        Cinema m_Cinema;
        Pose m_Seat;
        int m_SeatFrame;

        public bool IsTheatre(Scene scene) => m_Cinema != null && IsFull(scene);

        // Full screen in the cinema, or without it in the room again.
        public void ShowTheatre(RectTransform window, bool on)
        {
            if (!IsFull(window.gameObject.scene))
                ToggleFull(window);
            if (m_FullWindow != window)
                return;
            if (on)
            {
                TakeSeat();
                Debug.Log($"[Demos] {m_Full.Entry.Title} is in the cinema");
                return;
            }
            CloseCinema();
            CenterFull();
        }

        // In front of where the head faces now.
        public void CenterFull()
        {
            if (m_Full == null || m_FullWindow == null)
                return;
            if (m_Cinema != null)
            {
                TakeSeat();
                return;
            }
            var turn = Quaternion.Euler(0f, PanelPlace.HeadYaw(m_Core.Head, m_FullWindow.eulerAngles.y), 0f);
            m_FullDistance = m_Row.Reach(m_Core.Head.position, turn * Vector3.forward, WindowRow.k_Distance);
            m_FullWindow.SetPositionAndRotation(m_Core.Head.position + turn * Vector3.forward * m_FullDistance, turn);
            Fill();
            if (m_FullWindow.TryGetComponent<PanelGrab>(out var grab))
                grab.PutInFront(m_Core.Head);
        }

        // Bigger (1) or smaller (-1): a row nearer or farther in the cinema, or else the size that's in the settings.
        public void ResizeFull(int step)
        {
            if (m_Cinema == null)
            {
                VisionSettings.VideoSize.Value += 2f * step * VisionSettings.VideoSize.Step;
                return;
            }
            PlayerPrefs.SetInt(k_RowsKey, Mathf.Clamp(Rows - step, Cinema.k_FewestRows, Cinema.k_MostRows));
            PlayerPrefs.Save();
            Seat();
        }

        static int Rows => PlayerPrefs.GetInt(k_RowsKey, Cinema.k_Rows);

        void TakeSeat()
        {
            m_Seat = new Pose(m_Core.Head.position, Quaternion.Euler(0f, PanelPlace.HeadYaw(m_Core.Head, m_FullWindow.eulerAngles.y), 0f));
            m_SeatFrame = m_Core.Fusion.RecenteredFrame;
            Seat();
        }

        // The hall around the seat, with the window as its screen, at that size and distance.
        void Seat()
        {
            CloseCinema(keepGrab: true);
            m_FullSize = WindowBar.SizeWith(m_FullWindow);
            m_FullDegrees = FullAcross(m_Full);
            m_FullShare = FullShare(m_Full);
            var far = Cinema.Far(Rows);
            var meters = 2f * Cinema.k_HalfWidth / m_FullWindow.rect.width;
            SetDistance(m_FullWindow, meters / M3Theme.DpToMeters(1f, 1f));
            // The bar hangs under it, so it's a little higher than the eyes.
            var bar = (m_FullSize.y - m_FullWindow.rect.height) / 2f * meters;
            var up = bar / 2f;
            m_FullWindow.SetPositionAndRotation(m_Seat.position + m_Seat.rotation * new Vector3(0f, up, far), m_Seat.rotation);
            var half = m_FullWindow.rect.height / 2f * meters;
            m_Cinema = Cinema.Open(m_Seat, new Rect(-Cinema.k_HalfWidth, up - half - bar, 2f * Cinema.k_HalfWidth, 2f * half + bar), far, Rows, m_Core.Head);
            // Its screen stays where it is.
            if (m_FullWindow.TryGetComponent<PanelGrab>(out var grab))
                grab.enabled = false;
        }

        void CloseCinema(bool keepGrab = false)
        {
            if (m_Cinema != null)
            {
                m_Cinema.gameObject.SetActive(false);
                Destroy(m_Cinema.gameObject);
            }
            m_Cinema = null;
            if (!keepGrab && m_FullWindow != null && m_FullWindow.TryGetComponent<PanelGrab>(out var grab))
                grab.enabled = true;
        }

        // For the light in the hall.
        public void SayPlaying(bool playing)
        {
            if (m_Cinema != null)
                m_Cinema.IsPlaying = playing;
        }

        void Fill()
        {
            if (m_Cinema != null)
            {
                Seat();
                return;
            }
            m_FullSize = WindowBar.SizeWith(m_FullWindow);
            m_FullDegrees = FullAcross(m_Full);
            m_FullShare = FullShare(m_Full);
            SetDistance(m_FullWindow, m_FullDistance * FullScale(m_FullSize * M3Theme.DpToMeters(1f, M3Theme.k_PanelDistance), m_FullDegrees) * m_FullShare);
        }

        // Games have a size of their own.
        static float FullShare(App app) => app.Demos.Length > 0 && app.Demos[0] is IControllerGame ? 1f : VisionSettings.VideoSize.Value / 100f;

        static float FullAcross(App app) => app.Demos.Length > 0 ? app.Demos[0].FullAcross : k_FullAcross;

        // How many times as big a window of this size, in meters, fills the view, without its ends going out of it. Public, for testing.
        public static float FullScale(Vector2 size, float across = k_FullAcross)
        {
            var view = 2f * M3Theme.k_PanelDistance * Mathf.Tan(across / 2f * Mathf.Deg2Rad) * new Vector2(1f, k_FullShape);
            return Mathf.Max(1f, Mathf.Min(view.x / size.x, view.y / size.y));
        }

        // An app may show another panel, or change this one's size, and the user how big games are.
        void FollowFull()
        {
            if (m_Full == null)
                return;
            if (m_FullWindow == null || !M3Fade.IsShown(m_FullWindow.gameObject))
                LeaveFull();
            else if (m_Cinema != null && m_SeatFrame != m_Core.Fusion.RecenteredFrame)
                TakeSeat();
            else if (WindowBar.SizeWith(m_FullWindow) != m_FullSize || FullAcross(m_Full) != m_FullDegrees || FullShare(m_Full) != m_FullShare)
                Fill();
        }

        // Where a window that was full screen goes back to, or null for a new place. If recentering has turned the world since, its old place
        // means nothing, but a locked one goes back to its spot in the room. Public, for testing.
        public static Pose? AfterFull(Pose before, Pose inSession, bool recentered, bool staysInRoom, Pose sessionToWorld) =>
            !recentered ? before : staysInRoom ? inSession.GetTransformedBy(sessionToWorld) : null;

        void LeaveFull()
        {
            if (m_Full == null)
                return;
            Debug.Log($"[Demos] {m_Full.Entry.Title} is no longer full screen");
            CloseCinema();
            m_Full = null;
            var window = m_FullWindow;
            m_FullWindow = null;
            if (window == null)
                return;
            SetDistance(window, m_DistanceBeforeFull);
            SetLarger(window, m_LargerBeforeFull);
            window.TryGetComponent<PanelGrab>(out var grab);
            var fusion = m_Core.Fusion;
            var isSameSpace = m_FullSpace == fusion.Spaces && fusion.CurrentMode == HeadPoseFusion.Mode.SixDof;
            if (AfterFull(m_BeforeFull, m_BeforeFullInSession, m_FullRecenteredFrame != fusion.RecenteredFrame,
                    grab != null && grab.IsLocked && isSameSpace, fusion.SessionToWorld) is not { } back)
            {
                PlaceWindow(window);
                return;
            }
            window.SetPositionAndRotation(back.position, back.rotation);
            if (grab == null)
                return;
            grab.PutInFront(m_Core.Head);
            if (m_KeptBeforeFull)
                grab.Keep();
        }

        // Puts a window beside the others, on a circle around the user, ahead of where the user faces or faced as they opened them, and beside the
        // menu if that's open.
        public void PlaceWindow(RectTransform window)
        {
            // Full screen, it's as it is until the user says otherwise.
            if (m_Full != null && window == m_FullWindow)
                return;
            var head = m_Core.Head;
            ForgetOldRow();
            StopSlide(window);
            // The menu is what's in the middle, wherever the head has turned to look at another window.
            var yaw = Menu is { } menu ? menu.eulerAngles.y : PanelPlace.HeadYaw(head, 0f);
            if (!m_Row.IsToward(head.position, yaw))
            {
                if (Menu != null)
                    m_Row.Aim(head.position, yaw, WindowRow.k_Distance);
                else
                    AimRow(head.position, yaw);
            }
            var others = new List<(Vector3, Vector2)>();
            foreach (var app in m_Apps)
            {
                if (WindowOf(app) is { } other && other != window)
                    others.Add((SlidesTo(other), SizeThere(other)));
            }
            var place = m_Row.Place(Size(window), others, MenuWidth());
            var movedBy = Vector3.Distance(window.position, place.position);
            window.SetPositionAndRotation(place.position, place.rotation);
            SetDistance(window, m_Row.DistanceOf(place.position));
            if (window.TryGetComponent<PanelGrab>(out var grab))
            {
                // The user opened it again from elsewhere, so it's no longer where they locked it.
                if (grab.IsLocked)
                    grab.Lock(false);
                grab.PutInFront(head);
            }
            if (movedBy > 0.01f)
                Stability.Report(StabilityEvent.ScreenMoved, movedBy, $"{window.name} put in the row");
        }

        // As the row has it (WindowRow.OnCircle), for a window that's as far away as its canvas is made for.
        static Vector2 Size(RectTransform window) => WindowRow.OnCircle(WindowBar.SizeWith(window) * M3Theme.DpToMeters(LargerOf(window), M3Theme.k_PanelDistance));

        // The same for one that may be nearer or farther than that, as the user can put it anywhere.
        Vector2 SizeThere(RectTransform window)
        {
            if (!window.TryGetComponent<PanelGrab>(out var grab) || !grab.IsKept && !grab.IsHeld)
                return Size(window);
            var larger = LargerOf(window) * Mathf.Clamp(DistanceOf(window) / Mathf.Max(0.1f, m_Row.DistanceOf(window.position)), 0.25f, 4f);
            return WindowRow.OnCircle(WindowBar.SizeWith(window) * M3Theme.DpToMeters(larger, M3Theme.k_PanelDistance));
        }

        // Puts an app's window in front again, unless it's in view already.
        public void BringBack(Demo demo)
        {
            if (Find(demo) is { } app && !(WindowOf(app) is { } window && window.TryGetComponent<PanelGrab>(out var grab) && grab.IsLocked))
                BringBack(app);
        }

        void BringBack(App app)
        {
            if (WindowOf(app) is not { } window)
                return;
            var head = m_Core.Head;
            if (Vector3.Angle(head.forward, window.position - head.position) > k_InView)
                PlaceWindow(window);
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
