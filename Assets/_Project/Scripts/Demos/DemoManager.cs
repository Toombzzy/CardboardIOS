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
    //   One app is in use, and gets the pinches. Looking at another's window for 1.5 s (WindowFocus), or a pinch on it,
    // moves on to it. The others stay as they are and only update now and then (Demo.BackgroundSeconds).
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
        }

        [SerializeField] DemoCatalog m_Catalog;
        [SerializeField] CoreServices m_Core;
        [Tooltip("The view comes up from black as the app starts.")]
        [SerializeField] ScreenFade m_Fade;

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
            public float Start;
        }

        readonly List<App> m_Apps = new();
        readonly Queue<Func<IEnumerator>> m_Work = new();
        readonly WindowFocus m_Focus = new();
        readonly WindowRow m_Row = new();
        readonly List<Slide> m_Slides = new();
        bool m_MenuShown;
        // The app whose window is full screen, that window, its size then, and where it goes back to.
        App m_Full;
        RectTransform m_FullWindow;
        Vector2 m_FullSize;
        float m_FullDegrees;
        Pose m_BeforeFull;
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
        // Counts scenes loaded, to tell one that was given up on from the latest.
        int m_Attempt;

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

        // An app, or the lobby (null) with none open, finished loading.
        public event System.Action<DemoCatalog.Entry> Loaded;

        App Find(DemoCatalog.Entry entry) => entry == null ? null : m_Apps.Find(app => app.Entry == entry);

        App Find(Demo demo) => m_Apps.Find(app => Array.IndexOf(app.Demos, demo) >= 0);

        App Find(Scene scene) => m_Apps.Find(app => app.Scene == scene);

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
            m_Core.Gaze.IsCovered = () => m_Alone == null && OnTop(hasGaze: true) != null;
            // The lobby starts in 6DoF passthrough, where LobbyFlow scans the room, unless the "dof 3"
            // launch option asks for 3DoF.
            if (LaunchOptions.GetInt("dof", 6) == 6)
            {
                var state = CoreState.Resolve(m_Core.State, m_Catalog.LobbyRequirements);
                Debug.Log($"[Demos] Starting the lobby in {state}");
                m_Core.Apply(state);
            }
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

        // The app library's Lobby: closes every app.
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
            return app.Hidden ? 0f : Mathf.Lerp(k_Faint, 1f, m_Focus.On == app ? m_Focus.Progress : 0f);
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
            var app = new App { Entry = entry, Scene = scene, Demos = Demos(scene) };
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
            foreach (var demo in app.Demos)
                Try(() => demo.OnDemoExit(m_Core));
            if (WindowOf(app) is { } window)
            {
                M3Fade.Hide(window.gameObject);
                yield return new WaitForSecondsRealtime(M3Fade.k_OutSeconds);
            }
            if (m_Full == app)
                m_Full = null;
            m_Apps.Remove(app);
            Changes++;
            if (!app.Entry.Requirements.KeepPlacedObjects)
                m_Core.Placer.RemoveAll(app);
            if (m_InUse == app)
                Use(m_Apps.Count > 0 ? m_Apps[^1] : null);
            UpdateView();
            Arrange();
            var unloading = SceneManager.UnloadSceneAsync(app.Scene);
            if (unloading != null)
                yield return Within(k_MaxLoadSeconds, () => unloading.isDone, () => Time.unscaledDeltaTime, $"unloading {app.Entry.Id}");
            // Demo assets, such as a video's textures, are only unloaded once nothing refers to them.
            yield return Resources.UnloadUnusedAssets();
        }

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
            if (PinchRouter.LastPinch != m_SeenPinch)
            {
                m_SeenPinch = PinchRouter.LastPinch;
                if (on != null)
                    Use(on);
            }
            if (m_Alone != null || m_Scanning || SettingsSummoner.IsPanelOpen)
                m_Focus.Reset();
            else if (m_Focus.Update(on, m_InUse, Time.unscaledDeltaTime) is App next)
                Use(next);
            Refresh();
            GameObject prefab = null;
            if (m_InUse != null && !m_Scanning)
            {
                foreach (var demo in m_InUse.Demos)
                    prefab = demo.ObjectPrefab != null ? demo.ObjectPrefab : prefab;
            }
            m_Core.Placer.ObjectPrefab = prefab;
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
            var alone = Wants(m_InUse) ? m_InUse : m_Apps.Find(Wants);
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
                app.Hidden = hidden;
                foreach (var demo in app.Demos)
                    Try(() => demo.OnHidden(hidden));
            }
        }

        static bool Wants(App app) => app != null && Array.Exists(app.Demos, demo => demo != null && demo.View != AppView.Window);

        // The app that draws over Unity's picture, if there is one, or only if the gaze is on it.
        App OnTop(bool hasGaze) => m_Apps.Find(app => Array.Exists(app.Demos, demo => demo != null && demo.IsOnTop && (!hasGaze || demo.HasGaze)));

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
                m_Row.Aim(head, menu.eulerAngles.y);
            Arrange();
        }

        RectTransform Menu => m_Core.Settings != null ? m_Core.Settings.MenuShown : null;

        // How much of the windows' circle the menu takes up, with the panel under it, or 0 if there is none.
        float MenuWidth()
        {
            if (Menu is not { } menu)
                return 0f;
            var widest = Mathf.Max(menu.rect.width * menu.lossyScale.x, m_Core.Settings.Panel.rect.width * m_Core.Settings.Panel.lossyScale.x);
            return WindowRow.OnCircle(new Vector2(widest * M3Theme.k_PanelDistance / M3Theme.k_OverlayDistance, 0f)).x;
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
                    others.Add(WindowRow.Around(at, Size(window)));
                    continue;
                }
                windows.Add(window);
                places.Add(WindowRow.Around(at, Size(window)));
            }
            var to = WindowRow.Arrange(places, MenuWidth(), others);
            for (var i = 0; i < windows.Count; i++)
                SlideTo(windows[i], m_Row.InWorld(to[i]));
        }

        void SlideTo(RectTransform window, Pose to)
        {
            StopSlide(window);
            if (Vector3.Distance(window.position, to.position) < 0.01f && Quaternion.Angle(window.rotation, to.rotation) < 0.5f)
                return;
            m_Slides.Add(new Slide { Window = window, From = new Pose(window.position, window.rotation), To = to, Start = Time.unscaledTime });
            Stability.Report(StabilityEvent.ScreenMoved, Vector3.Distance(window.position, to.position), $"{window.name} moved along the row");
        }

        void StopSlide(RectTransform window) => m_Slides.RemoveAll(slide => slide.Window == window);

        // Where a window is, or will be once it stops.
        Vector3 SlidesTo(RectTransform window) => m_Slides.Find(slide => slide.Window == window)?.To.position ?? window.position;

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
            var slide = m_Slides.Find(each => each.Window == window);
            m_BeforeFull = slide?.To ?? new Pose(window.position, window.rotation);
            m_KeptBeforeFull = window.TryGetComponent<PanelGrab>(out var grab) && grab.IsKept;
            StopSlide(window);
            m_Full = app;
            m_FullWindow = window;
            var yaw = PanelPlace.HeadYaw(m_Core.Head, window.eulerAngles.y);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            window.SetPositionAndRotation(m_Core.Head.position + turn * Vector3.forward * M3Theme.k_PanelDistance, turn);
            Fill();
            if (grab != null)
                grab.PutInFront(m_Core.Head);
            Debug.Log($"[Demos] {app.Entry.Title} is full screen");
        }

        void Fill()
        {
            m_FullSize = WindowBar.SizeWith(m_FullWindow);
            m_FullDegrees = FullAcross(m_Full);
            if (m_FullWindow.TryGetComponent<M3Canvas>(out var canvas))
                canvas.SetDistance(M3Theme.k_PanelDistance * FullScale(m_FullSize * M3Theme.DpToMeters(1f, M3Theme.k_PanelDistance), m_FullDegrees));
        }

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
            else if (WindowBar.SizeWith(m_FullWindow) != m_FullSize || FullAcross(m_Full) != m_FullDegrees)
                Fill();
        }

        void LeaveFull()
        {
            if (m_Full == null)
                return;
            Debug.Log($"[Demos] {m_Full.Entry.Title} is no longer full screen");
            m_Full = null;
            var window = m_FullWindow;
            m_FullWindow = null;
            if (window == null)
                return;
            if (window.TryGetComponent<M3Canvas>(out var canvas))
                canvas.SetDistance(M3Theme.k_PanelDistance);
            // If recentering has turned the world since, its old place means nothing.
            if (m_RecenteredFrame != m_Core.Fusion.RecenteredFrame)
            {
                PlaceWindow(window);
                return;
            }
            window.SetPositionAndRotation(m_BeforeFull.position, m_BeforeFull.rotation);
            if (!window.TryGetComponent<PanelGrab>(out var grab))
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
            m_Row.Face(head.position, Menu is { } menu ? menu.eulerAngles.y : PanelPlace.HeadYaw(head, 0f));
            if (window.TryGetComponent<M3Canvas>(out var canvas) && canvas.Distance != M3Theme.k_PanelDistance)
                canvas.SetDistance(M3Theme.k_PanelDistance);
            var others = new List<(Vector3, Vector2)>();
            foreach (var app in m_Apps)
            {
                if (WindowOf(app) is { } other && other != window)
                    others.Add((SlidesTo(other), Size(other)));
            }
            var place = m_Row.Place(Size(window), others, MenuWidth());
            var movedBy = Vector3.Distance(window.position, place.position);
            window.SetPositionAndRotation(place.position, place.rotation);
            if (window.TryGetComponent<PanelGrab>(out var grab))
                grab.PutInFront(head);
            if (movedBy > 0.01f)
                Stability.Report(StabilityEvent.ScreenMoved, movedBy, $"{window.name} put in the row");
        }

        // As the row has it (WindowRow.OnCircle).
        static Vector2 Size(RectTransform window) =>
            WindowRow.OnCircle(WindowBar.SizeWith(window) * (window.TryGetComponent<M3Canvas>(out var canvas) ? canvas.Meters(1f) : window.lossyScale.x));

        // Puts an app's window in front again, unless it's in view already.
        public void BringBack(Demo demo)
        {
            if (Find(demo) is { } app)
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
