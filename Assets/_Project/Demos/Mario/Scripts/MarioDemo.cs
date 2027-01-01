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

namespace CardboardXR.Demos.Mario
{
    // Mario 64, the whole game, in a window, played with a Bluetooth controller. The window is all picture, as wide for its
    // height as the view, so its full screen circle makes the game fill it.
    //   The game is a PC port of the original (Native/Mario64) and reads the player's own ROM (MarioRom). While its window
    // is in use the controller is the game's, but for - (ControllerInput). It waits while another window or the settings
    // are in use, and closed, it's where it was when opened again: it can't be started twice.
    // iOS only. Logs [Mario].
    public class MarioDemo : Demo, IControllerGame
    {
        // In dp.
        public const float k_Width = 704f;
        // Its picture, full screen; in the window it's as high as that.
        public const float k_Height = k_Width * MarioNative.k_Height / MarioNative.k_Width;
        const string k_Folder = "Mario64";
        const float k_LookSeconds = 2f;

        CoreServices m_Core;
        RectTransform m_Panel;
        bool m_IsFull;
        RawImage m_Picture;
        TMP_Text m_Words;
        GameObject m_Hint;
        MarioSound m_Sound;
        readonly Dictionary<int, Texture2D> m_Textures = new();
        string m_Path;
        float m_NextLook;
        bool m_Started;
        bool m_Closing;
        bool? m_Paused;
        readonly LookAway m_Away = new();

        // As the console games'.
        public override float BackgroundSeconds => !m_Started ? 1f : m_Paused == true ? 0.1f : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Shelve() => GameShelf.Add("mario", Installed);

        // Its tile among the player's games, once there's a file for it.
        static IEnumerable<InstalledGame> Installed()
        {
            if (MarioRom.IsThere(Path.Combine(Application.persistentDataPath, k_Folder), RomFolder.FullPath, Application.persistentDataPath))
                yield return new InstalledGame { App = "mario", Title = "Mario 64", Console = "Nintendo 64", Tint = new Color(0.78f, 0.12f, 0.12f) };
        }

        public override float DwellSeconds => WindowFocus.k_GameDwellSeconds;

        public override float FullAcross => VisionSettings.GameSize.Value;

        public override Loudness Loudness => Loudness.Slider;
        protected override void OnVolume(float gain)
        {
            if (m_Sound != null)
                m_Sound.Gain = gain;
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildPanel();
            m_Sound = new GameObject("Mario Sound", typeof(AudioSource)).AddComponent<MarioSound>();
            m_Sound.transform.SetParent(transform, false);
            // The game's own folder: its saves, and its copy of the ROM the player put in RomFolder.
            m_Path = Path.Combine(Application.persistentDataPath, k_Folder);
            if (MarioNative.k_Available && MarioNative.IsBuilt)
                Directory.CreateDirectory(m_Path);
            // Open before, and still waiting.
            m_Started = MarioNative.State != MarioState.Off;
            Debug.Log($"[Mario] Ready, {(m_Started ? "going on" : "not started")}");
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_Closing = true;
            m_Sound.On = false;
            Rest();
            foreach (var texture in m_Textures.Values)
                Destroy(texture);
            m_Textures.Clear();
        }

        public override void OnUseChanged(bool inUse)
        {
            // It goes on for a moment (LookAway).
            if (!inUse)
                MarioNative.Pad(0, 0f, 0f, 0f, 0f);
        }

        public override void OnSleep(bool asleep)
        {
            if (asleep)
                Rest();
        }

        // Another app has all of the view.
        public override void OnHidden(bool hidden)
        {
            if (hidden)
                Rest();
        }

        void Rest()
        {
            MarioNative.Pad(0, 0f, 0f, 0f, 0f);
            Pause(true);
        }

        void Pause(bool paused)
        {
            if (m_Paused == paused || !m_Started)
                return;
            m_Paused = paused;
            MarioNative.Pause(paused);
            Debug.Log($"[Mario] {(paused ? "Waiting" : "Playing")}");
        }

        public bool IsPlaying => m_Started && !m_Closing && IsInUse && MarioNative.State == MarioState.Running;

        public void Play(PadButtons buttons, Vector2 left, Vector2 right) =>
            MarioNative.Pad((int)buttons, left.x, left.y, right.x, right.y);

        void Update()
        {
            if (m_Core == null || m_Closing)
                return;
            if (m_Core.Demos.IsFull(gameObject.scene) != m_IsFull)
                LayOut(!m_IsFull);
            if (!m_Started)
            {
                Look();
                return;
            }
            if (MarioNative.State == MarioState.Ended)
            {
                m_Sound.On = false;
                m_Hint.SetActive(false);
                Say($"{(MarioNative.Problem is { Length: > 0 } problem ? problem : "Mario 64 has ended.")}\n\nClose the whole app and open it again to play.");
                return;
            }
            if (MarioNative.TakeQuit())
            {
                Debug.Log("[Mario] Quit from its menu");
                m_Core.Demos.Close(this);
                return;
            }
            Pause(!m_Away.Update(m_Core.Demos.IsLookedAt(gameObject.scene), Time.unscaledTime) || SettingsSummoner.IsPanelOpen);
            m_Sound.On = true;
            m_Hint.SetActive(Controllers.Pads.Count == 0);
            ShowPicture();
        }

        // Starts the game once its ROM is there.
        void Look()
        {
            if (Time.unscaledTime < m_NextLook)
                return;
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            if (!MarioNative.k_Available)
            {
                Say("Mario 64 only works on an iPhone.");
                return;
            }
            if (!MarioNative.IsBuilt)
            {
                Say("This copy of the app was made without Mario 64 in it.");
                return;
            }
            MarioRom.Found found;
            try
            {
                found = MarioRom.Find(m_Path, RomFolder.FullPath, Application.persistentDataPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Still being copied. It's looked for again.
                Debug.LogWarning($"[Mario] {e.Message}");
                return;
            }
            Say(Words(found, Application.productName));
            if (found != MarioRom.Found.Right)
                return;
            if (!MarioNative.Start(m_Path))
            {
                Say("Mario 64 couldn't be opened.");
                m_NextLook = float.PositiveInfinity;
                return;
            }
            Debug.Log("[Mario] Started");
            m_Started = true;
            m_Away.Reset();
        }

        // Public, for testing.
        public static string Words(MarioRom.Found found, string app) => found switch
        {
            MarioRom.Found.Right => "Starting",
            MarioRom.Found.Wrong => "That .z64 file isn't one the game can use. It needs the original American version of Super Mario 64, unchanged.",
            _ => "The app can play Mario 64, but the game itself isn't included. It needs your own copy: a .z64 file of the American version.\n\n" +
                 $"Take the phone out, open the Files app, and copy that file into On My iPhone > {app} > {RomFolder.k_Name}. It starts by itself.",
        };

        void Say(string words)
        {
            if (m_Words.text != words)
                m_Words.text = words;
            m_Picture.color = Color.black;
        }

        void ShowPicture()
        {
            var index = MarioNative.Frame();
            if (index < 0)
                return;
            if (!m_Textures.TryGetValue(index, out var texture))
            {
                var native = MarioNative.Texture(index);
                if (native == IntPtr.Zero)
                    return;
                texture = Texture2D.CreateExternalTexture(MarioNative.k_Width, MarioNative.k_Height, TextureFormat.BGRA32, false, false, native);
                texture.name = $"Mario {index}";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                m_Textures[index] = texture;
            }
            m_Picture.texture = texture;
            m_Picture.color = Color.white;
            if (m_Words.text.Length > 0)
                m_Words.text = "";
        }

        void BuildPanel()
        {
            m_Panel = WorldUi.Panel("Mario 64 Window", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance, Color.black);
            var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)picture.transform;
            rect.SetParent(m_Panel, false);
            m_Picture = picture.GetComponent<RawImage>();
            m_Picture.color = Color.black;
            m_Words = M3.Text("Words", m_Panel, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(WorldUi.k_InnerWidth - 128f, WorldUi.k_InnerHeight - 64f), Color.white);
            m_Hint = M3.Text("Hint", m_Panel, "Connect a Bluetooth controller to play", M3Theme.Type.TitleMedium,
                new Vector2(0f, -WorldUi.k_InnerHeight / 2f + 40f), new Vector2(k_Width - 64f, 40f), Color.white).gameObject;
            m_Hint.SetActive(false);
            LayOut(false);
        }

        // The window is only as wide as the picture, with the same thin edge all around it as other windows. Full screen it's only the picture.
        void LayOut(bool full)
        {
            m_IsFull = full;
            var picture = new Vector2(k_Width, k_Height) * (full ? 1f : WorldUi.k_InnerHeight / k_Height);
            m_Picture.rectTransform.sizeDelta = picture;
            m_Panel.sizeDelta = full ? picture : picture + 2f * WorldUi.k_Edge * Vector2.one;
            m_Words.rectTransform.sizeDelta = picture - new Vector2(48f, 48f);
            m_Hint.GetComponent<RectTransform>().sizeDelta = new Vector2(picture.x - 48f, 40f);
        }
    }
}
