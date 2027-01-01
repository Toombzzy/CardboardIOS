using System;
using System.Collections.Generic;
using System.IO;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Games
{
    // Console games from the player's own files (RomFolder), one at a time in a window, with a Bluetooth controller. They're picked in the
    // app library (GameShelf), and another one takes the place of the one that's on. Which console a file is for goes by its ending (ConsoleSystem).
    //   A Nintendo DS and 3DS have two screens. The lower one is touched by looking at it and pinching, or with the right stick and
    // ZR. The circle beside the window's lock changes how the two lie: one smaller, both the same size, or one over the other. Pressing the right stick
    // swaps them, and ZL hides the small one while it's over the big one. On a 3DS those two are on R and L, since ZR and ZL are its own R and L.
    //   Games save by themselves, as on the console, in the Saves folder beside the ROMs. Logs [Games].
    public class GamesDemo : Demo, IControllerGame, IPinchHandler
    {
        const float k_BarHeight = 72f;
        const string k_Saves = "Saves";
        const string k_System = "System";
        // How long the right stick takes to cross the lower screen, in seconds, and how long its dot stays after.
        const float k_CrossSeconds = 1.1f;
        const float k_DotSeconds = 3f;

        CoreServices m_Core;
        RectTransform m_Panel;
        RectTransform m_Player;
        RectTransform m_Bar;
        TMP_Text m_Words;
        TMP_Text m_Title;
        M3Button m_Swap;
        // The upper screen, or the only one, and the lower.
        RawImage m_Upper;
        RawImage m_Lower;
        RectTransform m_Dot;
        ConsoleSound m_Sound;

        GameFile m_Game;
        // To start once the one before has ended.
        GameFile m_Waiting;
        // Why it couldn't even be started, or null.
        string m_Problem;
        Texture2D m_Texture;
        readonly int[] m_Size = new int[2];
        float m_Aspect;
        bool m_Paused;
        readonly LookAway m_Away = new();

        // It goes on for a moment after something else is looked at, and has to be drawn and stopped in time.
        public override float BackgroundSeconds => m_Game == null ? 1f : m_Paused ? 0.1f : 0f;
        bool m_IsFull;
        bool m_LowerIsBig;
        const string k_OrderKey = "Games.ScreenOrder";
        ScreenOrder m_Order;
        M3Button m_All;
        bool m_HidesSmall;
        PadButtons m_LastButtons;
        Vector2 m_Touch = new(0.5f, 0.5f);
        float m_TouchedAt = float.NegativeInfinity;
        bool m_Pinching;
        bool m_StickTouching;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Shelve() => GameShelf.Add("games", Installed);

        static IEnumerable<InstalledGame> Installed()
        {
            foreach (var game in GameFile.In(RomFolder.FullPath))
                yield return game.Installed();
        }

        public override float DwellSeconds => WindowFocus.k_GameDwellSeconds;

        // For games with two screens only.
        public override string CircleIcon => m_Game == null || !m_Game.System.HasTouch ? null : IconOf(ScreenLayout.Next(m_Order));

        // What a pinch on it changes to.
        static string IconOf(ScreenOrder order) => order switch
        {
            ScreenOrder.SameSize => "view_column",
            ScreenOrder.Stacked => "splitscreen",
            _ => "vertical_split",
        };

        public override void OnCircle()
        {
            m_Order = ScreenLayout.Next(m_Order);
            PlayerPrefs.SetInt(k_OrderKey, (int)m_Order);
            PlayerPrefs.Save();
            Debug.Log($"[Games] Screens: {m_Order}");
            LayOut();
        }

        public override float FullAcross => m_Game != null ? VisionSettings.GameSize.Value : base.FullAcross;

        public override Loudness Loudness => Loudness.Slider;
        protected override void OnVolume(float gain)
        {
            if (m_Sound != null)
                m_Sound.Gain = gain;
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Order = (ScreenOrder)Mathf.Clamp(PlayerPrefs.GetInt(k_OrderKey, 0), 0, 2);
            BuildPanel();
            m_Sound = new GameObject("Console Sound", typeof(AudioSource)).AddComponent<ConsoleSound>();
            m_Sound.transform.SetParent(transform, false);
            Say("Pick a game: Games, below the apps");
            LayOut();
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Core = null;
            m_Waiting = null;
            m_Sound.On = false;
            ConsoleNative.Stop();
            if (m_Texture != null)
                Destroy(m_Texture);
        }

        public override void OnUseChanged(bool inUse)
        {
            // It goes on for a moment (LookAway), but what's pressed from here on is another app's.
            if (!inUse)
                LetGo();
        }

        public override void OnSleep(bool asleep)
        {
            if (asleep)
                Rest();
        }

        public override void OnHidden(bool hidden)
        {
            if (hidden)
                Rest();
        }

        // Pausing also saves, and the app may be closed while it's in the background.
        void OnApplicationPause(bool paused)
        {
            if (paused)
                Rest();
        }

        void LetGo()
        {
            ConsoleNative.Pad(0, 0f, 0f, 0f, 0f);
            m_Pinching = m_StickTouching = false;
        }

        void Rest()
        {
            LetGo();
            Pause(true);
        }

        void Pause(bool paused)
        {
            if (m_Paused == paused || m_Game == null)
                return;
            m_Paused = paused;
            ConsoleNative.Pause(paused);
        }

        // ---- Playing ----

        public bool IsPlaying => m_Core != null && m_Game != null && IsInUse && ConsoleNative.State == ConsoleState.Running;

        // It's these consoles' Select.
        public bool UsesMinus => true;

        public void Play(PadButtons buttons, Vector2 left, Vector2 right)
        {
            buttons = m_Game.System.Mapped(buttons);
            var began = buttons & ~m_LastButtons;
            m_LastButtons = buttons;
            if (m_Game.System.HasTouch)
            {
                if ((began & PadButtons.RightStick) != 0)
                    Swap();
                if ((began & PadButtons.ZL) != 0)
                {
                    m_HidesSmall = !m_HidesSmall;
                    LayOut();
                }
                if (right.magnitude > 0.2f)
                {
                    m_Touch += new Vector2(right.x, -right.y) * (Time.unscaledDeltaTime / k_CrossSeconds);
                    m_Touch = new Vector2(Mathf.Clamp01(m_Touch.x), Mathf.Clamp01(m_Touch.y));
                    m_TouchedAt = Time.unscaledTime;
                }
                m_StickTouching = (buttons & PadButtons.ZR) != 0;
                right = Vector2.zero;
            }
            ConsoleNative.Pad((int)m_Game.System.Pressed(buttons, left), left.x, left.y, right.x, right.y);
        }

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (!IsPlaying || !m_Game.System.HasTouch || gazeTarget != m_Lower.gameObject)
                return false;
            m_Pinching = true;
            return true;
        }

        public void EndPinch() => m_Pinching = false;

        void Update()
        {
            if (m_Core == null)
                return;
            if (m_Waiting != null)
            {
                Begin();
                return;
            }
            if (m_Game == null)
                return;
            if (m_Problem != null)
            {
                Say(m_Problem);
                return;
            }
            var state = ConsoleNative.State;
            if (state is ConsoleState.Failed or ConsoleState.Off)
            {
                m_Sound.On = false;
                Say(state == ConsoleState.Failed ? ConsoleNative.Problem : "The game has ended.");
                return;
            }
            var full = m_Core.Demos.IsFull(gameObject.scene);
            if (full != m_IsFull)
            {
                m_IsFull = full;
                LayOut();
            }
            Pause(!m_Away.Update(m_Core.Demos.IsLookedAt(gameObject.scene), Time.unscaledTime) || SettingsSummoner.IsPanelOpen);
            m_Sound.On = state == ConsoleState.Running && !m_Paused;
            if (state == ConsoleState.Running)
            {
                LogStats();
                KeepUp();
                ShowTouch();
                ShowPicture();
            }
        }

        // How the game runs, every so often while it's played: whether the emulator is too slow for the phone, or only late now and then.
        const float k_StatsSeconds = 10f;
        readonly float[] m_Stats = new float[12];
        float m_StatsAt;
        bool m_StatsPaused;

        void LogStats()
        {
            m_StatsPaused |= m_Paused;
            var seconds = Time.unscaledTime - m_StatsAt;
            if (seconds < k_StatsSeconds)
                return;
            m_StatsAt = Time.unscaledTime;
            ConsoleNative.Stats(m_Stats);
            // The first time, and after a stop, it says nothing about how fast it was.
            if (!m_StatsPaused && seconds < 2f * k_StatsSeconds && m_Stats[0] > 0f)
                Debug.Log($"[Games] {m_Game.System.Core}: {m_Stats[0] / seconds:F1} pictures a second, {m_Stats[1]:F1} ms each, longest {m_Stats[2]:F0}, {m_Stats[3]:F0} early; sound drawn " +
                          $"out {m_Stats[4]:F0} times, quiet {m_Stats[5]:F0}, at {m_Stats[6]:P0} speed with {m_Stats[7]:F0} ms ready; {m_Stats[8]:F0} of its threads hurried; " +
                          $"{m_Stats[9]:F1} ms of each waiting for the graphics chip" + (m_Stats[10] > 0f ? $", drawn {m_Stats[10]:F0}x, its processor at {m_Stats[11]:F0}%" : ""));
            m_StatsPaused = false;
        }

        // The game draws with the same graphics chip as the app. When the app falls behind for a few seconds with it, the game is drawn less sharp first.
        const float k_LateSeconds = 4f;
        const float k_LateRate = 54f;
        float m_RateSince;
        int m_RateFrames;

        void KeepUp()
        {
            m_RateFrames++;
            var seconds = Time.unscaledTime - m_RateSince;
            if (seconds < k_LateSeconds)
                return;
            // After a pause there's nothing to go by.
            if (!m_Paused && seconds < k_LateSeconds + 1f && m_RateFrames / seconds < k_LateRate)
                ConsoleNative.Ease();
            m_RateSince = Time.unscaledTime;
            m_RateFrames = 0;
        }

        void ShowTouch()
        {
            if (!m_Game.System.HasTouch)
                return;
            if (m_Pinching && GazeOn(m_Lower.rectTransform) is { } at)
            {
                m_Touch = at;
                m_TouchedAt = Time.unscaledTime;
            }
            var touching = m_Pinching || m_StickTouching;
            var onWhole = ScreenLayout.OnWhole(m_Touch, m_Game.System.LowerShare);
            ConsoleNative.Touch(onWhole.x, onWhole.y, touching);
            if (m_StickTouching)
                m_TouchedAt = Time.unscaledTime;
            var show = Time.unscaledTime - m_TouchedAt < k_DotSeconds;
            if (m_Dot.gameObject.activeSelf != show)
                m_Dot.gameObject.SetActive(show);
            m_Dot.anchorMin = m_Dot.anchorMax = new Vector2(m_Touch.x, 1f - m_Touch.y);
            m_Dot.localScale = Vector3.one * (touching ? 0.7f : 1f);
        }

        // Where the head points on a screen, 0 to 1 from its top left, or null if it's away from it.
        Vector2? GazeOn(RectTransform screen)
        {
            var head = m_Core.Gaze.transform;
            var ray = m_Core.Gaze.RayOverride ?? new Ray(head.position, head.forward);
            if (!new Plane(screen.forward, screen.position).Raycast(ray, out var distance))
                return null;
            var at = Rect.PointToNormalized(screen.rect, screen.InverseTransformPoint(ray.GetPoint(distance)));
            return new Vector2(at.x, 1f - at.y);
        }

        void ShowPicture()
        {
            // Straight into what the chip gets, since a 3DS's picture is large.
            var isNew = ConsoleNative.Frame(m_Texture != null ? PixelsOf(m_Texture) : IntPtr.Zero, m_Size, out var aspect);
            if (m_Size[0] <= 0 || m_Size[1] <= 0)
                return;
            if (m_Texture == null || m_Texture.width != m_Size[0] || m_Texture.height != m_Size[1])
            {
                if (m_Texture != null)
                    Destroy(m_Texture);
                m_Texture = new Texture2D(m_Size[0], m_Size[1], TextureFormat.RGBA32, false)
                {
                    name = "Console Picture",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                m_Upper.texture = m_Lower.texture = m_Texture;
                isNew = ConsoleNative.Frame(PixelsOf(m_Texture), m_Size, out aspect);
            }
            if (!isNew)
                return;
            m_Texture.Apply(false);
            if (Mathf.Abs(aspect - m_Aspect) > 0.001f)
            {
                m_Aspect = aspect;
                LayOut();
            }
            if (m_Words.text.Length > 0)
                Say("");
        }

        static unsafe IntPtr PixelsOf(Texture2D texture) =>
            (IntPtr)Unity.Collections.LowLevel.Unsafe.NativeArrayUnsafeUtility.GetUnsafePtr(texture.GetRawTextureData<byte>());

        void Say(string words)
        {
            if (m_Words.text != words)
                m_Words.text = words;
            var shown = words.Length == 0;
            m_Upper.color = m_Lower.color = shown ? Color.white : Color.clear;
        }

        void Swap()
        {
            m_LowerIsBig = !m_LowerIsBig;
            LayOut();
        }

        // Sizes the window for the game's screens, with the bar under them unless it's full screen.
        void LayOut()
        {
            var two = m_Game != null && m_Game.System.HasTouch;
            var aspect = m_Aspect > 0.1f ? m_Aspect : 4f / 3f;
            Vector2 area;
            var hides = m_IsFull && m_HidesSmall && m_Order == ScreenOrder.OneSmaller;
            m_Lower.gameObject.SetActive(two && !(hides && !m_LowerIsBig));
            m_Upper.gameObject.SetActive(!(two && hides && m_LowerIsBig));
            if (two)
            {
                // Each is half of the picture.
                Rect big, small;
                // A 3DS's lower screen is as high as the upper, and not as wide.
                var share = m_Game.System.LowerShare;
                (area, big, small) = ScreenLayout.Two(m_Aspect > 0.1f ? m_Aspect * 2f : aspect, m_IsFull, m_Order, m_LowerIsBig ? share : 1f, m_LowerIsBig ? 1f : share);
                Put(m_Upper, m_LowerIsBig ? small : big);
                Put(m_Lower, ScreenLayout.Inside(m_LowerIsBig ? big : small, share));
                (m_LowerIsBig ? m_Upper : m_Lower).transform.SetAsLastSibling();
                m_Upper.uvRect = new Rect(0f, 0.5f, 1f, 0.5f);
                m_Lower.uvRect = new Rect((1f - share) / 2f, 0f, share, 0.5f);
            }
            else
            {
                area = ScreenLayout.One(aspect, m_IsFull);
                var size = ScreenLayout.Fit(aspect, area);
                Put(m_Upper, new Rect(-size / 2f, size));
                m_Upper.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            // Without a game its words need the room.
            m_Panel.sizeDelta = m_IsFull ? area : m_Game == null || m_Problem != null ? WorldUi.WindowSize : area + 2f * WorldUi.k_Edge * Vector2.one;
            m_Player.sizeDelta = area;
            m_Bar.gameObject.SetActive(!m_IsFull);
            m_Swap.gameObject.SetActive(two);
            // The bar is never narrower than its buttons, and otherwise as wide as the window.
            const float edge = 12f, gap = 16f;
            float all = ((RectTransform)m_All.transform).rect.width, swap = two ? ((RectTransform)m_Swap.transform).rect.width : 0f;
            var bar = Mathf.Max(m_Panel.sizeDelta.x, all + (two ? swap + gap : 0f) + 2f * edge);
            m_Bar.sizeDelta = new Vector2(bar, k_BarHeight);
            ((RectTransform)m_All.transform).anchoredPosition = new Vector2(-bar / 2f + edge + all / 2f, 0f);
            ((RectTransform)m_Swap.transform).anchoredPosition = new Vector2(bar / 2f - edge - swap / 2f, 0f);
            var left = -bar / 2f + edge + all + gap;
            var right = bar / 2f - edge - (two ? swap + gap : 0f);
            m_Title.gameObject.SetActive(right - left > 60f);
            m_Title.rectTransform.anchoredPosition = new Vector2((left + right) / 2f, 0f);
            m_Title.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, right - left), 24f);

            static void Put(RawImage screen, Rect at)
            {
                screen.rectTransform.anchoredPosition = at.center;
                screen.rectTransform.sizeDelta = at.size;
            }
        }

        // ---- Starting ----

        public override void OnGame(string file)
        {
            if (m_Game != null && m_Game.Path == file && m_Problem == null &&
                (m_Waiting != null || ConsoleNative.State is ConsoleState.Loading or ConsoleState.Running))
                return;
            m_Sound.On = false;
            // It saves as it ends, which Begin waits for.
            ConsoleNative.Stop();
            m_Game = m_Waiting = GameFile.At(file);
            m_Away.Reset();
            m_Problem = null;
            m_Aspect = 0f;
            m_LowerIsBig = m_HidesSmall = false;
            m_Paused = false;
            m_Pinching = m_StickTouching = false;
            m_Touch = new Vector2(0.5f, 0.5f);
            m_TouchedAt = float.NegativeInfinity;
            m_Title.text = m_Game != null ? m_Game.Title : "";
            m_Dot.gameObject.SetActive(false);
            m_IsFull = m_Core.Demos.IsFull(gameObject.scene);
            Say(m_Game != null ? "Starting" : "That game's file isn't there any more.");
            LayOut();
            if (m_Game != null)
                Begin();
        }

        void Begin()
        {
            // The last one is still saving.
            if (ConsoleNative.State is ConsoleState.Loading or ConsoleState.Running)
                return;
            var game = m_Waiting;
            m_Waiting = null;
            // A new one runs, even if the window was left while it waited. Update then pauses it.
            m_Paused = false;
            if (!ConsoleNative.k_Available || !game.System.IsBuilt)
            {
                m_Problem = ConsoleNative.k_Available ? "This copy of the app was made without the consoles in it." : "Console games only work on an iPhone.";
                return;
            }
            var saves = Path.Combine(Application.persistentDataPath, k_Saves);
            var system = Path.Combine(Application.persistentDataPath, k_System);
            try
            {
                Directory.CreateDirectory(saves);
                Directory.CreateDirectory(system);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Games] {e.Message}");
            }
            Debug.Log($"[Games] Starting a {game.System.Name} game with {game.System.Core}");
            if (!ConsoleNative.Start(game.System.CorePath, game.Path, saves, system, game.System.OptionsNow))
                m_Problem = "The game couldn't be started.";
        }

        // ---- Building ----

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Games Window", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            m_Player = M3.Group("Player", m_Panel, Vector2.zero, new Vector2(ScreenLayout.k_Width, 0f));
            m_Upper = Screen("Upper Screen", raycast: false);
            m_Lower = Screen("Lower Screen", raycast: true);
            m_Dot = M3.Surface("Touch", m_Lower.rectTransform, Vector2.zero, Vector2.one * 18f, M3Theme.WithAlpha(M3Theme.Primary, 0.85f),
                M3Theme.k_ShapeFull).rectTransform;
            m_Words = M3.Text("Words", m_Panel, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(ScreenLayout.k_Width - 128f, 200f));

            m_Bar = WorldUi.Bar("Bar", m_Panel, k_BarHeight);
            const float side = ScreenLayout.k_Width / 2f - 12f;
            var back = M3.ButtonWidth("All games", "apps");
            m_All = M3.Button("All Games", m_Bar, "All games", M3Button.Variant.Tonal, new Vector2(-side + back / 2f, 0f), () => m_Core.Demos.ShowGames(), "apps");
            var swap = M3.ButtonWidth("Swap screens", null);
            m_Swap = M3.Button("Swap", m_Bar, "Swap screens", M3Button.Variant.Tonal, new Vector2(side - swap / 2f, 0f), Swap);
            m_Title = M3.Text("Title", m_Bar, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(2f * (side - Mathf.Max(back, swap)) - 16f, 24f));
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;

            RawImage Screen(string name, bool raycast)
            {
                var rect = M3.Group(name, m_Player, Vector2.zero, Vector2.zero);
                var screen = rect.gameObject.AddComponent<RawImage>();
                screen.raycastTarget = raycast;
                return screen;
            }
        }
    }
}
