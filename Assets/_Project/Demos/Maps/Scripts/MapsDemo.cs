using CardboardXR.Demos.Crunchyroll;
using CardboardXR.Demos.YouTube;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Maps
{
    // Google's map in a window. Pinching and moving the hand pulls it along; two quick pinches on a place put the user there, in Street View all around,
    // which turns with the head. There, a pinch walks on along the street, and looking down at the ground and pinching goes back to the map.
    //   Both are Google's own web page parts, shown by the phone over Unity's picture (CardboardXRMaps.mm, maps-page.html), with the user's own key (MapsKey),
    // which Google asks for. iOS only. Logs [Maps].
    public class MapsDemo : Demo, IPinchHandler, IControllerHandler
    {
        const float k_PageHeight = WorldUi.k_InnerHeight;
        const float k_PageWidth = k_PageHeight * MapsNative.k_Width / MapsNative.k_Height;
        const float k_HintHeight = 28f;
        const float k_ToolbarHeight = 84f;
        const string k_Hint = "Pinch twice on a place to stand there. Pinch and move to pull the map";
        const string k_NoKey = "Google Maps needs a key of your own.\nCopy it on this phone, then press Paste key.";
        // A look that's never drawn, as while a place is still loading, is asked for again after this long.
        const float k_LookAgainSeconds = 0.25f;
        const float k_Far = 100f;

        CoreServices m_Core;
        RectTransform m_Panel;
        RectTransform m_Page;
        RectTransform m_Search;
        SearchKeyboard m_Keyboard;
        VoiceSearch m_Voice;
        TMP_Text m_Words;
        TMP_Text m_Hint;
        M3Button m_Paste;
        M3Button m_Kind;
        bool m_HasKey;
        M3Button m_Again;
        string m_Key = "";
        // How long the map has been awaited, how often it was tried, and whether it ever came.
        float m_WaitedFor;
        int m_Tries;
        bool m_WasReady;
        // When it was opened, and how far the page has got.
        float m_OpenedAt;
        int m_Step;
        bool m_Satellite;
        readonly float[] m_Status = new float[MapsNative.k_Status];

        // The pinch on the map: where it began, on the page and in the room, and how far it has pulled.
        readonly DoublePinch m_Double = new();
        bool m_Pressed;
        bool m_Pulling;
        Vector2 m_PressedAt;
        Vector3 m_From;
        Vector2 m_Sent;

        // Street View: how many times it has opened, and what to add to the head's heading for the way it faces there.
        bool m_InStreet;
        int m_Opened;
        float m_Turn;
        int m_RecenteredFrame;
        // The last look asked for, when, and the way the last one that's drawn faces, in the world.
        int m_Asked;
        float m_AskedAt;
        int m_Shown;
        // The last one before Street View opened, none of which count for this visit.
        int m_Before;
        readonly Vector2[] m_Looks = new Vector2[8];

        readonly Vector3[] m_World = new Vector3[4];
        readonly Vector2[] m_Corners = new Vector2[4];
        readonly Vector2[] m_OnPicture = new Vector2[4];
        readonly float[][] m_Maps = { new float[9], new float[9] };
        readonly float[] m_BothMaps = new float[18];
        readonly float[] m_Shape = new float[16];
        bool m_Placed;

        public override AppView View => m_InStreet ? AppView.Alone : AppView.Window;

        public override float BackgroundSeconds => m_InStreet ? 0f : 0.5f;

        public override bool CanSleep => !m_InStreet;

        public override void OnSleep(bool asleep) => MapsNative.Sleep(asleep);

        // The map is the phone's to draw, over Unity's picture. So that there's something of it while it can't be, as behind the settings panel or while
        // the app rests, a picture of it lies under it, from when the user last went on to something else.
        RawImage m_Last;
        PagePicture m_LastPicture;
        float m_LooksUntil;
        const float k_LookSeconds = 3f;

        public override void OnUseChanged(bool inUse)
        {
            if (inUse)
                return;
            m_Voice?.Stop();
            AskPicture();
        }

        void OnSettingsOpened(bool open)
        {
            if (open)
                AskPicture();
        }

        void AskPicture()
        {
            if (!m_HasKey || m_InStreet)
                return;
            MapsNative.AskPicture();
            m_LooksUntil = Time.unscaledTime + k_LookSeconds;
        }

        void TakePicture()
        {
            if (Time.unscaledTime > m_LooksUntil)
                return;
            m_LastPicture ??= new PagePicture("Map", MapsNative.k_PictureWidth, MapsNative.k_PictureHeight);
            if (!MapsNative.TakePicture(m_LastPicture.Pixels, m_LastPicture.Size))
                return;
            m_LooksUntil = 0f;
            m_LastPicture.Show();
            m_Last.texture = m_LastPicture.Texture;
            m_Last.gameObject.SetActive(true);
        }

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            core.HandTracker.enabled = true;
            Build();
            Open(MapsKey.Read());
            core.Settings.OpenChanged += OnSettingsOpened;
            Application.onBeforeRender += Place;
        }

        public override void OnDemoExit(CoreServices core)
        {
            Application.onBeforeRender -= Place;
            core.Settings.OpenChanged -= OnSettingsOpened;
            m_Voice.Stop();
            MapsNative.Rest();
            m_InStreet = false;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= Place;
            m_LastPicture?.Dispose();
        }

        // With no key there's nothing to load.
        void Open(string key)
        {
            m_HasKey = key.Length > 0;
            m_Opened = 0;
            m_Key = key;
            m_WaitedFor = 0f;
            m_OpenedAt = Time.realtimeSinceStartup;
            m_Step = -1;
            m_WasReady = false;
            m_Paste.gameObject.SetActive(!m_HasKey);
            m_Again.gameObject.SetActive(false);
            m_Words.text = !MapsNative.k_Available ? "Google Maps only works on an iPhone." : m_HasKey ? MapsTrouble.Progress(0) : k_NoKey;
            m_Hint.text = k_Hint;
            if (m_HasKey)
                MapsNative.Prepare(MapsWarmth.Page(), key);
            Debug.Log($"[Maps] {(m_HasKey ? "Opened" : "There's no key yet")}");
        }

        // From the start, with the same key.
        void TryAgain()
        {
            m_Tries = 0;
            Restart();
        }

        void Restart()
        {
            MapsNative.Shutdown();
            Open(m_Key);
        }

        // The map isn't there and won't come by itself: says why, with a button for each thing to do about it.
        void GiveUp(string why, bool isKey)
        {
            MapsNative.Shutdown();
            m_Last.gameObject.SetActive(false);
            m_HasKey = false;
            m_Words.text = why;
            m_Hint.text = isKey ? "Google Maps needs a working key" : "Google Maps isn't there";
            m_Paste.gameObject.SetActive(isKey);
            m_Again.gameObject.SetActive(true);
            m_Paste.transform.localPosition = new Vector3(-96f, m_Paste.transform.localPosition.y);
            m_Again.transform.localPosition = new Vector3(isKey ? 96f : 0f, m_Again.transform.localPosition.y);
            Debug.LogWarning($"[Maps] {why}");
        }

        void Wait()
        {
            var step = (int)m_Status[5];
            if (step != m_Step)
            {
                // It counts from the last thing that came.
                m_WaitedFor = 0f;
                m_Step = step;
                Debug.Log($"[Maps] {(step switch { 0 => "Waiting for the page", MapsTrouble.k_Page => "The page", MapsTrouble.k_Program => "Google's program", _ => "The map's pictures" })}, " +
                          $"{Time.realtimeSinceStartup - m_OpenedAt:F1} s after it was opened");
                if (m_Status[0] <= 0f)
                    m_Words.text = MapsTrouble.Progress(step);
            }
            if (m_Status[0] > 0f)
            {
                if (!m_WasReady)
                    Debug.Log($"[Maps] The map came {Time.realtimeSinceStartup - m_OpenedAt:F1} s after it was opened");
                m_WasReady = true;
                m_Tries = 0;
                m_WaitedFor = 0f;
                return;
            }
            // Loading a page or coming back to the app takes one long frame, which isn't waiting.
            m_WaitedFor += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
            if (m_WaitedFor < MapsTrouble.Patience(m_Tries, step))
                return;
            if (m_Tries++ < MapsTrouble.k_Tries)
            {
                Debug.LogWarning($"[Maps] No map after {m_WaitedFor:F0} s; trying again");
                Restart();
                return;
            }
            GiveUp(MapsTrouble.k_Slow, false);
        }

        // iOS asks the user whether to allow it.
        void PasteKey()
        {
            var key = MapsKey.From(GUIUtility.systemCopyBuffer);
            if (key.Length == 0)
            {
                m_Words.text = "What you copied isn't a Google Maps key.\nCopy only the key, then press Paste key.";
                return;
            }
            if (!MapsKey.Save(key))
                m_Hint.text = "The key couldn't be saved, so it's only for now";
            // One Google refused may still be there.
            m_Tries = 0;
            MapsNative.Shutdown();
            Open(key);
        }

        void Update()
        {
            if (m_Core == null || !m_HasKey)
                return;
            TakePicture();
            m_Voice.Update();
            var note = MapsNative.TakeNote();
            if (note.Length > 0)
                m_Hint.text = note;
            var problem = MapsNative.TakeProblem();
            var badKey = MapsNative.TakeBadKey(out var trouble);
            if (problem.Length > 0)
            {
                Debug.LogWarning($"[Maps] {problem}");
                Leave();
                m_Words.text = m_Hint.text = problem;
                if (!m_WasReady && !badKey)
                {
                    GiveUp(problem, false);
                    return;
                }
            }
            // Google shows its own message over the map; here the user can give another key instead.
            if (badKey)
            {
                Leave();
                GiveUp(MapsTrouble.Explain(trouble, MapsNative.Address), true);
                return;
            }
            MapsNative.Status(m_Status);
            Wait();
            if (!m_HasKey)
                return;
            // The page has started over.
            if (m_Status[1] < m_Opened)
                m_Opened = 0;
            if ((int)m_Status[1] > m_Opened)
            {
                m_Opened = (int)m_Status[1];
                Enter(m_Status[2]);
            }
            if (m_InStreet)
                Look();
            else if (m_Pressed && m_Core.HandRig.IsPinching && m_Core.HandTracker.IsTracking)
                Pull(m_Core.HandTracker.PinchPoint);
        }

        // ---------- in the street ----------

        // The user faces along the street, whichever way they stand.
        void Enter(float heading)
        {
            // Closed or left for another app while it was loading.
            if (!IsInUse)
            {
                MapsNative.Leave();
                m_Hint.text = k_Hint;
                return;
            }
            m_InStreet = true;
            m_Pressed = false;
            m_Turn = heading - StreetPlace.Facing(m_Core.Head.rotation).x;
            m_RecenteredFrame = m_Core.Fusion.RecenteredFrame;
            m_Before = m_Shown = m_Asked;
            m_AskedAt = float.NegativeInfinity;
            m_Panel.gameObject.SetActive(false);
            m_Core.Settings.Close();
            MapsNative.FillView(true);
            Debug.Log("[Maps] In Street View");
        }

        void Leave()
        {
            if (!m_InStreet)
                return;
            m_InStreet = false;
            m_Double.Forget();
            MapsNative.Leave();
            MapsNative.FillView(false);
            m_Hint.text = k_Hint;
            m_Panel.gameObject.SetActive(true);
            m_Core.Demos.BringBack(this);
            Debug.Log("[Maps] Back at the map");
        }

        // One look at a time: the page draws one before it's asked for the next.
        void Look()
        {
            var facing = StreetPlace.Facing(m_Core.Head.rotation);
            // Recentering turns the world, but not the street.
            if (m_RecenteredFrame != m_Core.Fusion.RecenteredFrame)
            {
                m_RecenteredFrame = m_Core.Fusion.RecenteredFrame;
                if (m_Shown > m_Before)
                {
                    var turned = facing.x - m_Looks[m_Asked % m_Looks.Length].x;
                    m_Turn -= turned;
                    for (var i = 0; i < m_Looks.Length; i++)
                        m_Looks[i].x += turned;
                }
            }
            var drawn = (int)m_Status[3];
            // Only one that's still remembered.
            if (drawn > m_Shown && drawn > m_Asked - m_Looks.Length && drawn <= m_Asked)
                m_Shown = drawn;
            if (m_Shown != m_Asked && Time.unscaledTime - m_AskedAt < k_LookAgainSeconds)
                return;
            m_Asked++;
            m_AskedAt = Time.unscaledTime;
            m_Looks[m_Asked % m_Looks.Length] = facing;
            MapsNative.Look(m_Asked, Mathf.Repeat(facing.x + m_Turn, 360f), facing.y);
        }

        // ---------- where it shows ----------

        // Puts the page where each eye sees it in the frame that's about to be drawn.
        [BeforeRenderOrder(150)]
        void Place()
        {
            var eyes = m_Core == null || !CanShow() ? 0 : m_InStreet ? MapStreet() : MapWindow();
            if (eyes == 0)
            {
                if (m_Placed)
                    MapsNative.Place(m_BothMaps, 0, m_Shape, 0, -Vector2.one);
                m_Placed = false;
                return;
            }
            var corners = 0;
            if (eyes == 2)
            {
                foreach (var corner in SheetPlace.Visible(m_Maps[0], m_Maps[1]))
                {
                    if (corners == m_Shape.Length / 2)
                        break;
                    m_Shape[corners * 2] = corner.x;
                    m_Shape[corners++ * 2 + 1] = corner.y;
                }
            }
            m_Maps[0].CopyTo(m_BothMaps, 0);
            m_Maps[1].CopyTo(m_BothMaps, 9);
            MapsNative.Place(m_BothMaps, eyes, m_Shape, corners, IsInUse && TryLookedAt(out var at) ? at : -Vector2.one);
            m_Placed = true;
        }

        // It would cover whatever is in front of it.
        bool CanShow()
        {
            if (!m_HasKey || m_Status[0] <= 0f || !m_Core.Rig.enabled || m_Core.Settings.IsOpen)
                return false;
            return m_InStreet ? m_Shown > m_Before : !m_Search.gameObject.activeSelf && m_Page.gameObject.activeInHierarchy &&
                                              M3Fade.IsShown(m_Panel.gameObject) && m_Core.Demos.Shown(gameObject.scene) > 0f;
        }

        int MapWindow()
        {
            // Bottom left, top left, top right, bottom right.
            m_Page.GetWorldCorners(m_World);
            // Only its front.
            if (Vector3.Dot(m_Page.forward, m_Page.position - m_Core.Head.position) <= 0f)
                return 0;
            var eyes = m_Core.Rig.IsMono ? 1 : 2;
            for (var eye = 0; eye < eyes; eye++)
            {
                for (var i = 0; i < 4; i++)
                {
                    if (!TryToScreen(eye, m_World[(i + 1) % 4], out m_Corners[i]))
                        return 0;
                }
                if (!SheetPlace.TryMap(m_Corners, m_Maps[eye]))
                    return 0;
            }
            return eyes;
        }

        int MapStreet()
        {
            var head = m_Core.Head;
            var half = StreetPlace.HalfWidth(m_Status[4]);
            var eyes = m_Core.Rig.IsMono ? 1 : 2;
            for (var eye = 0; eye < eyes; eye++)
            {
                for (var i = 0; i < 4; i++)
                {
                    var direction = head.rotation * StreetPlace.Fit(i);
                    if (!StreetPlace.TryOnPicture(direction, m_Looks[m_Shown % m_Looks.Length], half, out m_OnPicture[i]) ||
                        !TryToScreen(eye, head.position + direction * k_Far, out m_Corners[i]))
                        return 0;
                }
                if (!StreetPlace.TryMap(m_OnPicture, m_Corners, m_Maps[eye]))
                    return 0;
            }
            return eyes;
        }

        bool TryToScreen(int eye, Vector3 world, out Vector2 at)
        {
            var seen = m_Core.Rig.TryToScreen((Eye)eye, world, out var up);
            at = new Vector2(up.x, 1f - up.y);
            return seen;
        }

        bool TryLookedAt(out Vector2 at)
        {
            if (m_InStreet)
                return StreetPlace.TryOnPicture(m_Core.Head.forward, m_Looks[m_Shown % m_Looks.Length], StreetPlace.HalfWidth(m_Status[4]), out at);
            var eyes = m_Core.Gaze != null ? m_Core.Gaze.transform : m_Core.Head;
            return SiteScreen.TryPoint(m_Page, new Ray(eyes.position, eyes.forward), out at);
        }

        // ---------- pinches ----------

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (m_InStreet)
            {
                Step();
                return true;
            }
            if (!m_HasKey || gazeTarget == null || gazeTarget.GetComponentInParent<PageArea>() == null || !TryLookedAt(out m_PressedAt))
                return false;
            if (source != PinchSource.Hand || !m_Core.HandTracker.IsTracking)
            {
                Pinched(m_PressedAt);
                return true;
            }
            m_Pressed = true;
            m_Pulling = false;
            m_From = m_Core.HandTracker.PinchPoint;
            m_Sent = Vector2.zero;
            return true;
        }

        void Pull(Vector3 hand)
        {
            var by = new Vector2(Vector3.Dot(hand - m_From, m_Core.Head.right), Vector3.Dot(hand - m_From, m_Core.Head.up));
            if (!m_Pulling && by.magnitude < SiteScreen.k_DragMeters)
                return;
            m_Pulling = true;
            m_Double.Forget();
            // As far across as down, though the map is wider than it's high.
            var share = new Vector2(by.x * MapsNative.k_Height / MapsNative.k_Width, -by.y) / SiteScreen.k_MetersPerView;
            if (Vector2.Distance(share, m_Sent) < 0.004f)
                return;
            MapsNative.Pan(share - m_Sent);
            m_Sent = share;
        }

        public void EndPinch()
        {
            if (m_Pressed && !m_Pulling)
                Pinched(m_PressedAt);
            m_Pressed = false;
        }

        // One pinch does nothing, so that pulling the map or a slip never takes the user somewhere.
        void Pinched(Vector2 at)
        {
            if (!m_Double.Add(Time.unscaledTime, at))
                return;
            m_Hint.text = "Going there…";
            MapsNative.Enter(at);
        }

        void Step()
        {
            var facing = StreetPlace.Facing(m_Core.Head.rotation);
            if (facing.y < StreetPlace.k_DownPitch)
                Leave();
            else
                MapsNative.Walk(Mathf.Repeat(facing.x + m_Turn, 360f));
        }

        public bool TryControllerAction(ControllerAction action)
        {
            if (action != ControllerAction.Back)
                return false;
            if (m_InStreet)
                Leave();
            else if (m_Search.gameObject.activeSelf)
                ShowSearch(false);
            else
                return false;
            return true;
        }

        // ---------- the window ----------

        void ShowSearch(bool shown)
        {
            if (!shown)
                m_Voice.Stop();
            m_Search.gameObject.SetActive(shown);
            m_Page.gameObject.SetActive(!shown);
        }

        void Search(string wanted)
        {
            MapsNative.Search(wanted);
            ShowSearch(false);
        }

        // Starts listening for a place, or stops.
        void Speak()
        {
            if (!m_HasKey)
                return;
            ShowSearch(true);
            m_Voice.Toggle();
        }

        void SwitchKind()
        {
            m_Satellite = !m_Satellite;
            m_Kind.Text = m_Satellite ? "Map" : "Satellite";
            MapsNative.Satellite(m_Satellite);
        }

        void Build()
        {
            m_Panel = WorldUi.Panel("Maps Panel", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            M3.Surface("Backing", m_Panel, Vector2.zero, new Vector2(WorldUi.k_InnerWidth, WorldUi.k_InnerHeight), Color.black, WorldUi.k_Radius);
            var page = new GameObject("Page", typeof(RectTransform), typeof(Image), typeof(PageArea));
            m_Page = (RectTransform)page.transform;
            m_Page.SetParent(m_Panel, false);
            m_Page.sizeDelta = new Vector2(k_PageWidth, k_PageHeight);
            page.GetComponent<Image>().color = Color.black;
            page.GetComponent<PageArea>().Clicked = () =>
            {
                if (m_HasKey && TryLookedAt(out var at))
                    Pinched(at);
            };
            // Seen while the map itself isn't over it.
            m_Words = M3.Text("Words", m_Page, k_NoKey, M3Theme.Type.TitleMedium, new Vector2(0f, 40f), new Vector2(k_PageWidth - 64f, 72f),
                M3Theme.OnSurfaceVariant);
            m_Paste = M3.Button("Paste", m_Page, "Paste key", M3Button.Variant.Filled, new Vector2(0f, -36f), PasteKey);
            m_Again = M3.Button("Again", m_Page, "Try again", M3Button.Variant.Tonal, new Vector2(0f, -36f), TryAgain);
            m_Again.gameObject.SetActive(false);

            var last = WorldUi.CreateGroup("Last Look", m_Page);
            m_Last = last.gameObject.AddComponent<RawImage>();
            // Its top row comes first, where Unity's textures start at the bottom.
            m_Last.uvRect = PagePicture.k_UpsideDown;
            m_Last.raycastTarget = false;
            last.gameObject.SetActive(false);

            m_Search = WorldUi.CreateGroup("Search", m_Panel);
            m_Keyboard = SearchKeyboard.InWindow(m_Search, Speak, "Google Maps");
            m_Keyboard.Submitted += Search;
            m_Voice = new VoiceSearch(m_Keyboard);
            m_Voice.Heard += Search;
            m_Search.gameObject.SetActive(false);

            var bar = WorldUi.Bar("Buttons", m_Panel, k_ToolbarHeight + k_HintHeight);
            m_Hint = M3.Text("Hint", bar, k_Hint, M3Theme.Type.BodyMedium, new Vector2(0f, k_ToolbarHeight / 2f - 4f),
                new Vector2(k_PageWidth, k_HintHeight), M3Theme.OnSurfaceVariant);
            var buttons = new (string icon, string label, UnityEngine.Events.UnityAction pressed)[]
            {
                ("zoom_in", "Closer", () => MapsNative.Zoom(1)),
                ("zoom_out", "Farther", () => MapsNative.Zoom(-1)),
                ("layers", "Satellite", SwitchKind),
                ("search", "Search", () => ShowSearch(!m_Search.gameObject.activeSelf)),
                ("mic", "Speak", Speak),
            };
            const float across = WorldUi.k_InnerWidth;
            var width = across / buttons.Length;
            for (var i = 0; i < buttons.Length; i++)
            {
                var (icon, label, pressed) = buttons[i];
                var made = M3.ToolbarItem(label, bar, icon, label, new Vector2(-across / 2f + (i + 0.5f) * width, -k_HintHeight / 2f), width, pressed);
                if (icon == "layers")
                    m_Kind = made;
            }
        }
    }
}
