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
    // Console games from the player's own files (RomFolder), in a window: a list of them, and the one being played, with a
    // Bluetooth controller. Which console a file is for goes by its ending (ConsoleSystem).
    //   A Nintendo DS has two screens. The lower one is touched by looking at it and pinching, or with the right stick and
    // ZR. Pressing the right stick swaps which of them is big, and ZL hides the small one while it's over the big one.
    //   Games save by themselves, as on the console, in the Saves folder beside the ROMs. Logs [Games].
    public class GamesDemo : Demo, IControllerGame, IPinchHandler
    {
        const int k_Rows = 5;
        const float k_RowPitch = 68f;
        const float k_ListWidth = 560f;
        const float k_ListHeight = 492f;
        const float k_BarHeight = 72f;
        const float k_LookSeconds = 2f;
        const string k_Saves = "Saves";
        const string k_System = "System";
        // How long the right stick takes to cross the lower screen, in seconds, and how long its dot stays after.
        const float k_CrossSeconds = 1.1f;
        const float k_DotSeconds = 3f;

        CoreServices m_Core;
        RectTransform m_Panel;
        RectTransform m_List;
        RectTransform m_Player;
        RectTransform m_Bar;
        TMP_Text m_Empty;
        TMP_Text m_PageText;
        TMP_Text m_Words;
        TMP_Text m_Title;
        M3Button m_Previous;
        M3Button m_Next;
        M3Button m_Swap;
        readonly List<(M3Button item, TMP_Text supporting)> m_Items = new();
        // The upper screen, or the only one, and the lower.
        RawImage m_Upper;
        RawImage m_Lower;
        RectTransform m_Dot;
        ConsoleSound m_Sound;

        List<GameFile> m_Games = new();
        int m_Page;
        float m_NextLook;
        GameFile m_Game;
        // To start once the one before has ended.
        GameFile m_Waiting;
        // Why it couldn't even be started, or null.
        string m_Problem;
        Texture2D m_Texture;
        byte[] m_Pixels = new byte[1024 * 1024 * 4];
        readonly int[] m_Size = new int[2];
        float m_Aspect;
        bool m_Paused;
        bool m_IsFull;
        bool m_LowerIsBig;
        bool m_HidesSmall;
        PadButtons m_LastButtons;
        Vector2 m_Touch = new(0.5f, 0.5f);
        float m_TouchedAt = float.NegativeInfinity;
        bool m_Pinching;
        bool m_StickTouching;

        public override float FullAcross => m_Game != null ? VisionSettings.GameSize.Value : base.FullAcross;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildPanel();
            m_Sound = new GameObject("Console Sound", typeof(AudioSource)).AddComponent<ConsoleSound>();
            m_Sound.transform.SetParent(transform, false);
            ShowList();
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
            if (!inUse)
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

        void Rest()
        {
            ConsoleNative.Pad(0, 0f, 0f, 0f, 0f);
            m_Pinching = m_StickTouching = false;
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
            ConsoleNative.Pad((int)(buttons & ~m_Game.System.Kept), left.x, left.y, right.x, right.y);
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
            {
                if (Time.unscaledTime >= m_NextLook)
                    Look();
                return;
            }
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
            Pause(!IsInUse || SettingsSummoner.IsPanelOpen);
            m_Sound.On = state == ConsoleState.Running && !m_Paused;
            if (state == ConsoleState.Running)
            {
                ShowTouch();
                ShowPicture();
            }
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
            var onWhole = ScreenLayout.OnWhole(m_Touch);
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
            var isNew = ConsoleNative.Frame(m_Pixels, m_Size, out var aspect);
            var bytes = m_Size[0] * m_Size[1] * 4;
            if (bytes > m_Pixels.Length)
                m_Pixels = new byte[bytes];
            if (!isNew)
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
            }
            Unity.Collections.NativeArray<byte>.Copy(m_Pixels, m_Texture.GetRawTextureData<byte>(), bytes);
            m_Texture.Apply(false);
            if (Mathf.Abs(aspect - m_Aspect) > 0.001f)
            {
                m_Aspect = aspect;
                LayOut();
            }
            if (m_Words.text.Length > 0)
                Say("");
        }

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
            if (m_Game == null)
                return;
            var two = m_Game.System.HasTouch;
            var aspect = m_Aspect > 0.1f ? m_Aspect : 4f / 3f;
            Vector2 area;
            m_Lower.gameObject.SetActive(two && !(m_IsFull && m_HidesSmall && !m_LowerIsBig));
            m_Upper.gameObject.SetActive(!(two && m_IsFull && m_HidesSmall && m_LowerIsBig));
            if (two)
            {
                // Each is half of the picture.
                Rect big, small;
                (area, big, small) = ScreenLayout.Two(m_Aspect > 0.1f ? m_Aspect * 2f : aspect, m_IsFull);
                Put(m_LowerIsBig ? m_Lower : m_Upper, big);
                Put(m_LowerIsBig ? m_Upper : m_Lower, small);
                (m_LowerIsBig ? m_Upper : m_Lower).transform.SetAsLastSibling();
                m_Upper.uvRect = new Rect(0f, 0.5f, 1f, 0.5f);
                m_Lower.uvRect = new Rect(0f, 0f, 1f, 0.5f);
            }
            else
            {
                area = ScreenLayout.One(aspect);
                var size = ScreenLayout.Fit(aspect, area);
                Put(m_Upper, new Rect(-size / 2f, size));
                m_Upper.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            var bar = m_IsFull ? 0f : k_BarHeight;
            m_Panel.sizeDelta = new Vector2(area.x, area.y + bar);
            m_Player.anchoredPosition = new Vector2(0f, bar / 2f);
            m_Player.sizeDelta = area;
            m_Bar.gameObject.SetActive(!m_IsFull);
            m_Bar.anchoredPosition = new Vector2(0f, -(area.y + bar) / 2f + bar / 2f);
            m_Swap.gameObject.SetActive(two);

            static void Put(RawImage screen, Rect at)
            {
                screen.rectTransform.anchoredPosition = at.center;
                screen.rectTransform.sizeDelta = at.size;
            }
        }

        // ---- The list ----

        void ShowList()
        {
            m_Game = m_Waiting = null;
            m_Sound.On = false;
            ConsoleNative.Stop();
            m_List.gameObject.SetActive(true);
            m_Player.gameObject.SetActive(false);
            m_Bar.gameObject.SetActive(false);
            m_Panel.sizeDelta = new Vector2(k_ListWidth, k_ListHeight);
            Look();
        }

        // Games can be put in the folder while the list shows.
        void Look()
        {
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            try
            {
                m_Games = GameFile.In(RomFolder.FullPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Games] {e.Message}");
            }
            ShowPage(m_Page);
        }

        void ShowPage(int page)
        {
            var pages = Mathf.Max(1, (m_Games.Count + k_Rows - 1) / k_Rows);
            m_Page = Mathf.Clamp(page, 0, pages - 1);
            for (var i = 0; i < k_Rows; i++)
            {
                var index = m_Page * k_Rows + i;
                var (item, supporting) = m_Items[i];
                item.gameObject.SetActive(index < m_Games.Count);
                if (index >= m_Games.Count)
                    continue;
                item.Text = m_Games[index].Title;
                supporting.text = m_Games[index].System.Name;
            }
            m_Empty.gameObject.SetActive(m_Games.Count == 0);
            var paged = pages > 1;
            m_PageText.gameObject.SetActive(paged);
            m_PageText.text = $"{m_Page + 1} of {pages}";
            m_Previous.gameObject.SetActive(paged && m_Page > 0);
            m_Next.gameObject.SetActive(paged && m_Page < pages - 1);
        }

        void Pick(int row)
        {
            var index = m_Page * k_Rows + row;
            if (index >= m_Games.Count)
                return;
            m_Game = m_Waiting = m_Games[index];
            m_Problem = null;
            m_Aspect = 0f;
            m_LowerIsBig = m_HidesSmall = false;
            m_Paused = false;
            m_Touch = new Vector2(0.5f, 0.5f);
            m_TouchedAt = float.NegativeInfinity;
            m_List.gameObject.SetActive(false);
            m_Player.gameObject.SetActive(true);
            m_Title.text = m_Game.Title;
            m_Dot.gameObject.SetActive(false);
            m_IsFull = m_Core.Demos.IsFull(gameObject.scene);
            Say("Starting");
            LayOut();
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
            if (!ConsoleNative.Start(game.System.CorePath, game.Path, saves, system, game.System.Options))
                m_Problem = "The game couldn't be started.";
        }

        // ---- Building ----

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Games Window", transform, new Vector2(k_ListWidth, k_ListHeight), M3Theme.k_PanelDistance);
            m_List = M3.Group("List", m_Panel, Vector2.zero, new Vector2(k_ListWidth, k_ListHeight));
            var top = k_ListHeight / 2f;
            M3.Text("Header", m_List, "Games", M3Theme.Type.TitleLarge, new Vector2(0f, top - 40f), new Vector2(k_ListWidth - 64f, 32f),
                alignment: TextAlignmentOptions.Left);
            for (var i = 0; i < k_Rows; i++)
            {
                var row = i;
                m_Items.Add(M3.ListItem($"Game {i}", m_List, "sports_esports", new Vector2(0f, top - 104f - i * k_RowPitch), k_ListWidth - 48f,
                    () => Pick(row)));
            }
            m_Empty = M3.Text("Empty", m_List,
                $"Put your own game files in here with the Files app:\nOn My iPhone > {Application.productName} > {RomFolder.k_Name}\n\n" +
                "They show up by themselves. Unzip .zip files first. Nintendo DS, Game Boy, Color and Advance, NES, Super Nintendo, Mega Drive, Master System, " +
                "Game Gear, PlayStation and PC Engine games work.",
                M3Theme.Type.BodyLarge, Vector2.zero, new Vector2(k_ListWidth - 96f, 240f), M3Theme.OnSurfaceVariant);
            var foot = -top + 44f;
            m_Previous = M3.IconButton("Previous", m_List, "chevron_left", M3Button.Variant.Tonal, new Vector2(-100f, foot), () => ShowPage(m_Page - 1));
            m_Next = M3.IconButton("Next", m_List, "chevron_right", M3Button.Variant.Tonal, new Vector2(100f, foot), () => ShowPage(m_Page + 1));
            m_PageText = M3.Text("Page", m_List, "", M3Theme.Type.BodyMedium, new Vector2(0f, foot), new Vector2(120f, 24f), M3Theme.OnSurfaceVariant);

            m_Player = M3.Group("Player", m_Panel, Vector2.zero, new Vector2(ScreenLayout.k_Width, 0f));
            m_Upper = Screen("Upper Screen", raycast: false);
            m_Lower = Screen("Lower Screen", raycast: true);
            m_Dot = M3.Surface("Touch", m_Lower.rectTransform, Vector2.zero, Vector2.one * 18f, M3Theme.WithAlpha(M3Theme.Primary, 0.85f),
                M3Theme.k_ShapeFull).rectTransform;
            m_Words = M3.Text("Words", m_Panel, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(ScreenLayout.k_Width - 128f, 200f));

            m_Bar = M3.Group("Bar", m_Panel, Vector2.zero, new Vector2(ScreenLayout.k_Width, k_BarHeight));
            const float side = ScreenLayout.k_Width / 2f - 12f;
            var back = M3.ButtonWidth("Games", "arrow_back");
            M3.Button("Back", m_Bar, "Games", M3Button.Variant.Tonal, new Vector2(-side + back / 2f, 0f), ShowList, "arrow_back");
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
