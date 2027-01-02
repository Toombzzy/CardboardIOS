using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The app library, like a game console's home menu: a row of big app tiles under their names above the settings
    // panel, which its Apps button shows and hides. Each demo in the catalog is there, and the app's first own ones are together
    // in a folder, Originals (DemoCatalog.Entry.Original); pick one and that app's window opens beside the library, which stays open for more (the X closes it, and the
    // windows come together: DemoManager.Arrange). Picking one that's open closes the library and brings it
    // back into use. The menu's Lobby button closes them all. Apps that are open are marked with a dot under their tiles.
    // Looking at an app rings its tile and shows its one-line tagline at the bottom. The time and battery are at the top. Entering the lobby opens the
    // settings panel with the library showing (Open, from LobbyFlow), since the lobby is only a room
    // to start from. Part of the settings panel, so it follows the panel and
    // closes with it. Tiles are built at runtime from the catalog, so a new demo needs only a catalog
    // entry. A page holds k_Rows rows, so the library stays as short however many demos there are; with
    // more apps than that, arrows either side of the grid turn the page, dots under it say which page
    // it is, and it opens on the page with the app that's running. The "libraryRows" launch option
    // makes pages shorter, to try paging with few demos.
    //   The round button below the apps shows the player's own games instead, every one a tile that opens straight into it, whichever
    // app plays it (GameShelf), and then goes back to the apps. The apps that only play games aren't among the others.
    //   One with an app's logo beside it shows that app's own page here (HomePage): Steam's, with what the user's gaming PC can start.
    //   Lives on an object that's always active (the
    // Demos object), and shows and hides m_Root. Logs [Demos].
    public class AppLibrary : MonoBehaviour
    {
        // In dp: each app's cell, its icon tile, and the gaps between cells and around the grid.
        public const float k_CellWidth = k_TileSize;
        // The name, the tile, and the dot.
        public const float k_CellHeight = k_NameHeight + k_TileSize + k_DotRoom;
        const float k_TileSize = 132f;
        const float k_TileRadius = 18f;
        const float k_NameHeight = 32f;
        const float k_DotRoom = 16f;
        const float k_RingGap = 5f;
        const float k_Gap = 12f;
        // The time and battery, above the tiles.
        const float k_HeaderHeight = 32f;
        // Around the line between the tiles and the tagline.
        const float k_LineRoom = 12f;
        const float k_Padding = 16f;
        const float k_TaglineHeight = 28f;
        public const int k_Columns = 4;
        // Rows a page: one, as on a console, which keeps the library short enough to sit at eye level with the
        // settings panel close below it.
        public const int k_Rows = 1;
        // When there's more than a page: an arrow either side of the grid, and a row of page dots
        // between the grid and the tagline.
        const float k_ArrowSize = M3Theme.k_Target;
        const float k_ArrowGap = 8f;
        const float k_DotsHeight = 14f;
        const float k_DotSize = 6f;
        const float k_DotSpacing = 12f;
        // The round button under the apps, and its name.
        const float k_CircleSize = M3Theme.k_Target;
        const float k_CircleName = 20f;
        // Between the middles of two of them.
        const float k_CircleApart = 112f;
        const float k_CircleRoom = 8f + k_CircleSize + 4f + k_CircleName;
        // How often games are looked for while they show: files can be copied in meanwhile.
        const float k_LookSeconds = 2f;
        const string k_Prompt = "Look at an app to see what it is";
        const float k_StatusSeconds = 1f;
        // Picks this soon after the library appears are ignored: it opens where the user is looking,
        // and the pinch that opened it (or a flicker of it) landed on a tile 0.6 s later, reopening the
        // demo just left.
        const float k_PickGuardSeconds = 0.8f;

        [SerializeField] DemoManager m_Demos;
        [SerializeField] SettingsSummoner m_Settings;
        [Tooltip("The settings panel's Apps button, shown selected while the library shows.")]
        [SerializeField] M3Button m_AppsButton;
        [Tooltip("The library's surface, under the settings panel, shown and hidden.")]
        [SerializeField] RectTransform m_Root;
        [Tooltip("Where the tiles go.")]
        [SerializeField] RectTransform m_Grid;
        [SerializeField] TMP_Text m_Tagline;
        const string k_FolderTagline = "Cubes, 360 videos, Orb Rush and Portal";
        static readonly Color k_FolderTint = new(0.24f, 0.26f, 0.32f);

        // Which tiles show: the apps, those in the Originals folder, the games, or those of an app with a page of its own.
        enum Shelf { Apps, Originals, Games, Page }

        // One shelf's tiles, in pages.
        sealed class View
        {
            public RectTransform Root;
            public readonly List<(DemoCatalog.Entry entry, string file, GameObject running)> Tiles = new();
            public readonly List<GameObject> Cells = new();
            public readonly List<Image> Dots = new();
            public int Page;
            public int Pages = 1;
        }

        View m_AppsView;
        View m_OriginalsView;
        View m_GamesView;
        List<InstalledGame> m_Games = new();
        // An app's own page, if one has any, that app, its tiles and what's its own.
        HomePage m_Page;
        DemoCatalog.Entry m_PageApp;
        View m_PageView;
        List<InstalledGame> m_PageGames = new();
        RectTransform m_PageOwn;
        RectTransform m_PageWhole;
        bool m_PageShows;
        M3Button m_PageCircle;
        M3Button m_OwnCircle;
        TMP_Text m_PageName;
        string m_LastPrompt;
        Shelf m_Shelf;
        // As many apps as the library is laid out for.
        int m_Room;
        float m_NextLook;
        M3Button m_Circle;
        bool m_HasGames;
        TMP_Text m_CircleName;
        TMP_Text m_Header;
        TMP_Text m_Empty;
        M3Button m_Previous;
        M3Button m_Next;
        int m_Rows = k_Rows;
        float m_ShownAt = float.NegativeInfinity;
        bool m_Built;
        TMP_Text m_Status;
        TMP_Text m_Open;
        float m_NextStatus;
        DemoCatalog.Entry m_Picked;
        string m_PickedFile;
        int m_SeenChanges = -1;

        // The library appeared.
        public event System.Action Shown;
        // The same, for an app that wants to get ready and isn't there yet to ask the library itself.
        public static event System.Action Opened;

        public bool IsShown => m_Root != null && M3Fade.IsShown(m_Root.gameObject);
        // Which page shows, from 0, and how many there are.
        public int Page => Current.Page;
        public int PageCount => Current.Pages;
        // Whether that's the games', and not the apps'.
        public bool ShowsGames => m_Shelf == Shelf.Games;

        View Current => m_Shelf switch { Shelf.Page => m_PageView, Shelf.Games => m_GamesView, Shelf.Originals => m_OriginalsView, _ => m_AppsView };

        public static int PerPage(int rows) => k_Columns * Mathf.Max(1, rows);

        // How many pages this many apps take, at rows a page.
        public static int Pages(int apps, int rows = k_Rows) => Mathf.Max(1, (apps + PerPage(rows) - 1) / PerPage(rows));

        // The page an app is on, by its place in the library.
        public static int PageOf(int index, int rows = k_Rows) => Mathf.Max(0, index) / PerPage(rows);

        // How many apps the library is laid out for: those in the catalog that aren't there only for games, with the first ones as one, their folder.
        // However few, there's room to turn the pages of the games and of the folder.
        public static int Room(DemoCatalog catalog, int rows = k_Rows)
        {
            int apps = 0, originals = 0;
            var plays = false;
            foreach (var entry in catalog.Demos)
            {
                plays |= entry.PlaysGames;
                if (entry.Original && !entry.PlaysGames)
                    originals++;
                else
                    apps += entry.PlaysGames ? 0 : 1;
            }
            apps = Mathf.Max(1, originals > 0 ? apps + 1 : apps);
            return plays || originals > PerPage(rows) ? Mathf.Max(apps, PerPage(rows) + 1) : apps;
        }

        // The library's size in dp for this many apps: the time, the grid, as many rows as a page holds at most,
        // the round button and the tagline under it; with more than a page, the arrows beside the grid and the page
        // dots under it too.
        public static Vector2 Size(int apps, int rows = k_Rows)
        {
            var paged = Pages(apps, rows) > 1;
            var shown = paged ? Mathf.Max(1, rows) : Mathf.Max(1, (apps + k_Columns - 1) / k_Columns);
            var width = k_Columns * k_CellWidth + (k_Columns - 1) * k_Gap + 2f * k_Padding;
            var height = k_HeaderHeight + shown * k_CellHeight + (shown - 1) * k_Gap + k_CircleRoom + k_LineRoom + k_TaglineHeight + 2f * k_Padding;
            if (paged)
            {
                width += 2f * (k_ArrowSize + k_ArrowGap);
                height += k_DotsHeight;
            }
            return new Vector2(width, height);
        }

        // Where an app's cell goes, its middle from the library's middle, in dp: the same place on its
        // own page as the app that many pages before it.
        public static Vector2 CellPosition(int index, int apps, int rows = k_Rows)
        {
            var size = Size(apps, rows);
            var slot = index % PerPage(rows);
            var column = slot % k_Columns;
            var row = slot / k_Columns;
            var left = -size.x / 2f + k_Padding + (Pages(apps, rows) > 1 ? k_ArrowSize + k_ArrowGap : 0f);
            var x = left + k_CellWidth / 2f + column * (k_CellWidth + k_Gap);
            var y = size.y / 2f - k_Padding - k_HeaderHeight - k_CellHeight / 2f - row * (k_CellHeight + k_Gap);
            return new Vector2(x, y);
        }

        // The tagline's middle: at the bottom, under the grid (and the page dots).
        public static Vector2 TaglinePosition(Vector2 size) => new(0f, -size.y / 2f + k_Padding + k_TaglineHeight / 2f);

        void Awake()
        {
            m_Rows = Mathf.Clamp(LaunchOptions.GetInt("libraryRows", k_Rows), 1, 4);
            if (m_Settings != null)
                m_Settings.OpenChanged += OnSettingsOpenChanged;
            if (m_Settings != null)
                m_Settings.AppsAsked += Open;
            if (m_Demos != null)
                m_Demos.GamesAsked += OpenGames;
            if (m_Demos != null)
                m_Demos.PageAsked += OpenPage;
            Layout();
        }

        // Sizes the surface and places the tagline for the catalog's apps at this many rows a page,
        // which the build only knows the default of. Before the panel first opens, so the settings
        // panel is placed below the library's real height.
        void Layout()
        {
            if (m_Demos == null || m_Demos.Catalog == null || m_Root == null)
                return;
            var size = Size(Room(m_Demos.Catalog, m_Rows), m_Rows);
            m_Root.sizeDelta = size;
            if (m_Grid != null)
                m_Grid.sizeDelta = size;
            if (m_Tagline != null)
            {
                // On the left, leaving room for how to open an app on the right.
                const float open = 130f;
                m_Tagline.rectTransform.anchoredPosition = TaglinePosition(size) + new Vector2(4f - open / 2f, 0f);
                m_Tagline.rectTransform.sizeDelta = new Vector2(size.x - 2f * k_Padding - 8f - open, k_TaglineHeight);
                m_Tagline.alignment = TextAlignmentOptions.Left;
                m_Tagline.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        void OnDestroy()
        {
            if (m_Settings != null)
                m_Settings.OpenChanged -= OnSettingsOpenChanged;
            if (m_Settings != null)
                m_Settings.AppsAsked -= Open;
            if (m_Demos != null)
                m_Demos.GamesAsked -= OpenGames;
            if (m_Demos != null)
                m_Demos.PageAsked -= OpenPage;
            if (m_PageShows)
                m_Page.OnShown(false);
        }

        // The Apps button.
        public void Toggle() => Show(!IsShown);

        public void Show(bool show)
        {
            if (show)
                Build();
            if (show && !IsShown)
            {
                Opened?.Invoke();
                m_ShownAt = Time.unscaledTime;
                ShowShelf(m_Demos.Current is { } current && current == m_PageApp ? Shelf.Page : m_Demos.Current switch { { PlaysGames: true } => Shelf.Games, { Original: true } => Shelf.Originals, _ => Shelf.Apps });
                ShowPage(PageOf(RunningIndex(), m_Rows));
            }
            M3Fade.SetShown(m_Root.gameObject, show);
            TellPage(show && m_Shelf == Shelf.Page);
            if (m_AppsButton != null)
                m_AppsButton.Selected = show;
            if (show)
            {
                m_Tagline.text = Prompt;
                MarkRunning();
                Shown?.Invoke();
            }
        }

        // The settings panel, opened in front of the user, with the library showing: how the lobby
        // greets the user (LobbyFlow).
        public void Open()
        {
            if (m_Settings != null)
                m_Settings.Open();
            Show(true);
        }

        // From a game's window.
        void OpenGames()
        {
            Open();
            ShowGames(true);
        }

        // From the window of an app with a page of its own.
        void OpenPage(string app)
        {
            Open();
            if (m_PageApp != null && m_PageApp.Id == app)
                ShowShelf(Shelf.Page);
        }

        // Closed with the panel, so it opens next time as the panel alone.
        void OnSettingsOpenChanged(bool open)
        {
            if (!open && IsShown)
                Show(false);
        }

        void Pick(DemoCatalog.Entry entry, string file, string title)
        {
            if (Time.unscaledTime - m_ShownAt < k_PickGuardSeconds)
            {
                Debug.Log($"[Demos] Ignored a pick of {title} {Time.unscaledTime - m_ShownAt:F2} s after the library appeared");
                return;
            }
            // One pinch is sometimes seen as two.
            if (entry == m_Picked && file == m_PickedFile && m_Demos.IsBusy && !m_Demos.IsOpen(entry, file))
                return;
            m_Picked = entry;
            m_PickedFile = file;
            m_ShownAt = Time.unscaledTime;
            // It stays beside a window that opens, unless that needs the room. One that's open already may be behind it, and a game waits while it shows.
            if (m_Settings != null && (entry.PlaysGames || entry.ClosesMenu || m_Demos.IsOpen(entry)))
                m_Settings.Close();
            Debug.Log($"[Demos] Picked {title} in the app library");
            m_Demos.Enter(entry, file);
        }

        // Apps open and close while it shows.
        void Update()
        {
            if (!IsShown)
                return;
            if (ShowsGames && Time.unscaledTime >= m_NextLook)
                LookForGames();
            if (m_Shelf == Shelf.Page)
            {
                m_Page.Update();
                ShowPageOfApp();
            }
            if (m_Demos.Changes != m_SeenChanges)
                MarkRunning();
            if (Time.unscaledTime >= m_NextStatus)
                ShowStatus();
        }

        // The time and battery, and how to open an app with what's in hand.
        void ShowStatus()
        {
            m_NextStatus = Time.unscaledTime + k_StatusSeconds;
            Set(m_Status, Status(System.DateTime.Now, SystemInfo.batteryLevel));
            Set(m_Open, Controllers.Pads.Count > 0 ? "<b>A</b>  Open" : "Pinch to open");

            static void Set(TMP_Text text, string words)
            {
                if (text != null && text.text != words)
                    text.text = words;
            }
        }

        // The battery is from 0 to 1, or below 0 where there's none. Public, for testing.
        public static string Status(System.DateTime now, float battery) =>
            now.ToString("t") + (battery < 0f ? "" : $"    {Mathf.RoundToInt(battery * 100f)}%");

        void MarkRunning()
        {
            m_SeenChanges = m_Demos.Changes;
            var inFolder = false;
            foreach (var (entry, _, _) in m_OriginalsView.Tiles)
                inFolder |= m_Demos.IsOpen(entry);
            foreach (var view in new[] { m_AppsView, m_OriginalsView, m_GamesView, m_PageView })
            {
                if (view == null)
                    continue;
                // The folder has no app of its own: it's marked for those in it.
                foreach (var (entry, file, running) in view.Tiles)
                    running.SetActive(entry != null ? m_Demos.IsOpen(entry, file) : inFolder);
            }
        }

        // The running app's or game's place among those that show, or 0.
        int RunningIndex()
        {
            var current = m_Demos.Current;
            return current == null ? 0 : Mathf.Max(0, Current.Tiles.FindIndex(tile => tile.entry == current && m_Demos.IsOpen(current, tile.file)));
        }

        // A tile per demo, with the folder after the others, and the arrows and page dots if they take more than a
        // page; once.
        public void Build()
        {
            if (m_Built || m_Demos == null || m_Demos.Catalog == null)
                return;
            m_Built = true;
            m_Room = Room(m_Demos.Catalog, m_Rows);
            var size = Size(m_Room, m_Rows);
            m_AppsView = new View { Root = M3.Group("Apps", m_Grid, Vector2.zero, size) };
            m_OriginalsView = new View { Root = M3.Group("Originals", m_Grid, Vector2.zero, size) };
            m_OriginalsView.Root.gameObject.SetActive(false);
            m_GamesView = new View { Root = M3.Group("Games", m_Grid, Vector2.zero, size) };
            m_GamesView.Root.gameObject.SetActive(false);
            var plays = false;
            foreach (var entry in m_Demos.Catalog.Demos)
            {
                if (m_Page == null && HomePage.Make(entry.Id) is { } page)
                    (m_Page, m_PageApp) = (page, entry);
                plays |= entry.PlaysGames && entry != m_PageApp;
                if (!entry.PlaysGames)
                    Tile(entry.Original ? m_OriginalsView : m_AppsView, entry, null, entry.Title, entry.Tagline, entry.Icon, entry.Tint);
            }
            if (m_OriginalsView.Cells.Count > 0)
                Tile(m_AppsView, null, null, "Originals", k_FolderTagline, "apps", k_FolderTint);
            m_Empty = M3.Text("Empty", m_GamesView.Root,
                $"No games yet. Put your own game files in here with the Files app:\nOn My iPhone > {Application.productName} > {RomFolder.k_Name}\n\n" +
                "They show up by themselves. Unzip .zip files first. Mario 64, Nintendo DS and 3DS, Game Boy, Color and Advance, NES, Super Nintendo, " +
                "Mega Drive, Master System, Game Gear, PlayStation and PC Engine games work.",
                M3Theme.Type.BodyLarge, new Vector2(0f, CellPosition(0, m_Room, m_Rows).y), new Vector2(size.x - 2f * (k_Padding + k_ArrowSize + k_ArrowGap), k_CellHeight),
                M3Theme.OnSurfaceVariant);
            if (m_Page != null)
                BuildPageOfApp(size);
            if (Pages(m_Room, m_Rows) > 1)
                BuildArrows();
            BuildDots(m_AppsView);
            BuildDots(m_OriginalsView);
            BuildDots(m_GamesView);
            BuildFrame(size);
            if (plays || m_Page != null || m_OriginalsView.Cells.Count > 0)
                BuildCircles(size, plays);
            Debug.Log($"[Demos] App library: {m_AppsView.Cells.Count} apps on {m_AppsView.Pages} pages of {PerPage(m_Rows)}");
            ShowPage(0);
        }

        // Under the apps, in the middle: to the games, and back. Beside it, to the page of an app that has one, with its logo; there, to what's that app's own.
        void BuildCircles(Vector2 size, bool plays)
        {
            var y = -size.y / 2f + k_Padding + k_TaglineHeight + k_LineRoom + k_CircleName;
            var middle = y + 4f + k_CircleSize / 2f;
            TMP_Text Name(string name, float x) => M3.Text(name, m_Grid, "", M3Theme.Type.LabelLarge, new Vector2(x, y - k_CircleName / 2f + 2f), new Vector2(k_CircleApart, k_CircleName));
            m_CircleName = Name("Games Name", 0f);
            m_Circle = M3.IconButton("Games Circle", m_Grid, "sports_esports", M3Button.Variant.Tonal, new Vector2(0f, middle),
                () => ShowShelf(m_Shelf == Shelf.Apps && m_HasGames ? Shelf.Games : Shelf.Apps), k_CircleSize);
            m_HasGames = plays;
            if (m_Page != null)
            {
                m_PageName = Name("Page Name", k_CircleApart / 2f);
                // As large as the other one without its ring, which nothing shows here.
                (m_PageCircle, _) = M3.Portrait("Page Circle", m_Grid, AppLogo.For(m_PageApp.Id + "-round"), new Vector2(k_CircleApart / 2f, middle), k_CircleSize + 16f, () => ShowShelf(Shelf.Page));
                m_OwnCircle = M3.IconButton("Own Circle", m_Grid, m_Page.OwnIcon, M3Button.Variant.Tonal, new Vector2(k_CircleApart / 2f, middle), () =>
                {
                    // The pinch that opened the page isn't for this.
                    if (Time.unscaledTime - m_ShownAt >= k_PickGuardSeconds)
                        m_Page.WantsOwn = !m_Page.WantsOwn;
                }, k_CircleSize);
            }
            NameCircle();
        }

        void NameCircle()
        {
            if (m_Circle == null)
                return;
            var home = m_Shelf == Shelf.Apps;
            var hasOther = m_Page != null && (home || m_Shelf == Shelf.Page);
            m_Circle.Icon = home ? "sports_esports" : "apps";
            m_CircleName.text = home ? "Games" : "Apps";
            m_Circle.gameObject.SetActive(!home || m_HasGames);
            m_CircleName.gameObject.SetActive(!home || m_HasGames);
            var x = hasOther && (!home || m_HasGames) ? k_CircleApart / 2f : 0f;
            MoveTo(m_Circle, -x);
            MoveTo(m_CircleName, -x);
            if (m_Page == null)
                return;
            m_PageName.text = home ? m_PageApp.Title : m_Page.OwnName;
            m_PageName.gameObject.SetActive(hasOther);
            m_PageCircle.gameObject.SetActive(home);
            m_OwnCircle.gameObject.SetActive(m_Shelf == Shelf.Page);
            MoveTo(m_PageName, x);
            MoveTo(m_PageCircle, x);
            MoveTo(m_OwnCircle, x);

            static void MoveTo(Component what, float x)
            {
                var rect = (RectTransform)what.transform;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            }
        }

        // ---- The page of an app that has one of its own

        void BuildPageOfApp(Vector2 size)
        {
            m_PageView = new View { Root = M3.Group("Page", m_Grid, Vector2.zero, size) };
            m_PageView.Root.gameObject.SetActive(false);
            m_PageOwn = M3.Group("Own", m_PageView.Root, new Vector2(0f, CellPosition(0, m_Room, m_Rows).y), HomePage.Size);
            m_PageWhole = M3.Group("Whole", m_Root, Vector2.zero, size);
            m_Page.Build(m_PageOwn, m_PageWhole);
            m_PageWhole.gameObject.SetActive(false);
        }

        // Public, for pictures of it taken outside play mode.
        public void ShowAppsPage() => ShowShelf(Shelf.Page);

        void TellPage(bool shows)
        {
            if (m_Page == null || shows == m_PageShows)
                return;
            m_PageShows = shows;
            m_Page.OnShown(shows);
            ShowPageOfApp();
        }

        // Its tiles, if there are others than before, or what's its own.
        void ShowPageOfApp()
        {
            var games = m_Page.Games;
            var same = games.Count == m_PageGames.Count;
            for (var i = 0; same && i < games.Count; i++)
                same = games[i].IsSame(m_PageGames[i]);
            if (!same)
            {
                m_PageGames = new List<InstalledGame>(games);
                // One that comes up under the gaze just now isn't what was pinched.
                m_ShownAt = Time.unscaledTime;
                Fill(m_PageView, m_PageGames, _ => m_PageApp);
                MarkRunning();
            }
            var own = m_Page.ShowsOwn;
            if (!same || own != m_PageOwn.gameObject.activeSelf)
            {
                m_PageOwn.gameObject.SetActive(own);
                if (m_Shelf == Shelf.Page)
                    ShowPage(m_PageView.Page);
            }
            // There's nothing to go back to without games.
            if (m_OwnCircle != null)
            {
                m_OwnCircle.Interactable = games.Count > 0;
                m_OwnCircle.Selected = own;
            }
            var whole = m_PageShows && m_Page.IsWhole;
            if (whole != m_PageWhole.gameObject.activeSelf)
            {
                m_PageWhole.gameObject.SetActive(whole);
                m_Grid.gameObject.SetActive(!whole);
                m_Tagline.gameObject.SetActive(!whole);
            }
            // Only if nothing is looked at.
            if (m_Shelf != Shelf.Page || m_LastPrompt == Prompt)
                return;
            if (m_Tagline.text == m_LastPrompt)
                m_Tagline.text = Prompt;
            m_LastPrompt = Prompt;
        }

        // The player's games instead of the apps, or the apps again.
        public void ShowGames(bool games) => ShowShelf(games ? Shelf.Games : Shelf.Apps);

        // The folder's apps. Public, for pictures of it taken outside play mode.
        public void ShowOriginals() => ShowShelf(Shelf.Originals);

        void ShowShelf(Shelf shelf)
        {
            Build();
            // The pinch that pressed it isn't for the tile that's there now.
            if (shelf != m_Shelf)
                m_ShownAt = Time.unscaledTime;
            m_Shelf = shelf;
            if (shelf == Shelf.Games)
                LookForGames();
            m_AppsView.Root.gameObject.SetActive(shelf == Shelf.Apps);
            m_OriginalsView.Root.gameObject.SetActive(shelf == Shelf.Originals);
            m_GamesView.Root.gameObject.SetActive(shelf == Shelf.Games);
            if (m_PageView != null)
                m_PageView.Root.gameObject.SetActive(shelf == Shelf.Page);
            TellPage(shelf == Shelf.Page && IsShown);
            m_Header.text = shelf switch { Shelf.Page => m_PageApp.Title, Shelf.Games => "Games", Shelf.Originals => "Originals", _ => "Home" };
            NameCircle();
            ShowPage(Current.Page);
            MarkRunning();
        }

        // New tiles, but only if there are others than before.
        void LookForGames()
        {
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            var games = GameShelf.Find();
            games.RemoveAll(game => m_Demos.Catalog.IndexOf(game.App) < 0);
            m_Empty.gameObject.SetActive(games.Count == 0);
            var same = games.Count == m_Games.Count;
            for (var i = 0; same && i < games.Count; i++)
                same = games[i].IsSame(m_Games[i]);
            if (same)
                return;
            m_Games = games;
            Fill(m_GamesView, games, game => m_Demos.Catalog.TryGet(m_Demos.Catalog.IndexOf(game.App), out var entry) ? entry : null);
            Debug.Log($"[Demos] {games.Count} games in the app library");
            ShowPage(m_GamesView.Page);
            MarkRunning();
        }

        // A tile for each of these games instead of those before.
        void Fill(View view, List<InstalledGame> games, System.Func<InstalledGame, DemoCatalog.Entry> app)
        {
            foreach (var old in view.Cells)
                Remove(old);
            foreach (var old in view.Dots)
                Remove(old.gameObject);
            view.Cells.Clear();
            view.Tiles.Clear();
            view.Dots.Clear();
            foreach (var game in games)
                Tile(view, app(game), game.File, game.Title, $"{game.Title}, {game.Console}", game.Icon, game.Tint, game.Console, game.Logo);
            BuildDots(view);

            // Off at once, as destroying waits for the end of the frame.
            static void Remove(GameObject old)
            {
                old.SetActive(false);
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }
        }

        // What's around the tiles: the menu's name, the time and battery above them, and a line under them with how to
        // open one beside the tagline.
        void BuildFrame(Vector2 size)
        {
            const float side = 200f;
            var inner = size.x - 2f * k_Padding;
            var top = size.y / 2f - k_Padding - 12f;
            var x = inner / 2f - side / 2f - 8f;
            m_Header = M3.Text("Home", m_Grid, "Home", M3Theme.Type.TitleMedium, new Vector2(-x, top), new Vector2(side, 24f),
                alignment: TextAlignmentOptions.Left);
            m_Status = M3.Text("Status", m_Grid, "", M3Theme.Type.TitleMedium, new Vector2(x, top), new Vector2(side, 24f),
                alignment: TextAlignmentOptions.Right);
            var bottom = TaglinePosition(size).y;
            M3.Surface("Line", m_Grid, new Vector2(0f, bottom + k_TaglineHeight / 2f + k_LineRoom / 2f), new Vector2(inner, 1.5f),
                M3Theme.OutlineVariant, 0f);
            m_Open = M3.Text("Open", m_Grid, "", M3Theme.Type.LabelLarge, new Vector2(x, bottom), new Vector2(side, k_TaglineHeight),
                alignment: TextAlignmentOptions.Right);
            ShowStatus();
        }

        // The arrows, round and tonal, either side of the grid at its middle height.
        void BuildArrows()
        {
            var size = Size(m_Room, m_Rows);
            var gridHeight = m_Rows * k_CellHeight + (m_Rows - 1) * k_Gap;
            // Level with the tiles, not with the names over them.
            var y = size.y / 2f - k_Padding - k_HeaderHeight - gridHeight / 2f - (k_NameHeight - k_DotRoom) / 2f;
            var x = size.x / 2f - k_Padding - k_ArrowSize / 2f;
            m_Previous = M3.IconButton("Previous Apps", m_Grid, "chevron_left", M3Button.Variant.Tonal, new Vector2(-x, y), () => Turn(-1));
            m_Next = M3.IconButton("Next Apps", m_Grid, "chevron_right", M3Button.Variant.Tonal, new Vector2(x, y), () => Turn(1));
        }

        // A dot per page, centered between the grid and the round button, if there's more than one.
        void BuildDots(View view)
        {
            view.Pages = Pages(view.Cells.Count, m_Rows);
            if (view.Pages < 2)
                return;
            var y = -Size(m_Room, m_Rows).y / 2f + k_Padding + k_TaglineHeight + k_LineRoom + k_CircleRoom + k_DotsHeight / 2f;
            // With a great many games they'd run into each other's pages otherwise.
            var spacing = Mathf.Min(k_DotSpacing, (k_Columns * k_CellWidth) / view.Pages);
            for (var page = 0; page < view.Pages; page++)
            {
                var x = (page - (view.Pages - 1) / 2f) * spacing;
                view.Dots.Add(M3.Surface($"Page {page + 1}", view.Root, new Vector2(x, y), Vector2.one * Mathf.Min(k_DotSize, spacing * 0.6f), M3Theme.Outline,
                    M3Theme.k_ShapeFull));
            }
        }

        // An arrow: the page before or after, stopping at the first and last.
        void Turn(int step)
        {
            var page = Mathf.Clamp(Page + step, 0, PageCount - 1);
            if (page == Page)
                return;
            ShowPage(page);
            Debug.Log($"[Demos] App library page {Page + 1} of {PageCount}");
        }

        // Shows that page's tiles only, marks its dot, and hides an arrow that has no page to go to.
        void ShowPage(int page)
        {
            var view = Current;
            view.Page = Mathf.Clamp(page, 0, view.Pages - 1);
            var perPage = PerPage(m_Rows);
            // What's an app's own is there instead of its tiles.
            var tiles = m_Shelf != Shelf.Page || !m_Page.ShowsOwn;
            for (var i = 0; i < view.Cells.Count; i++)
                view.Cells[i].SetActive(tiles && i / perPage == view.Page);
            for (var i = 0; i < view.Dots.Count; i++)
            {
                view.Dots[i].gameObject.SetActive(tiles);
                view.Dots[i].color = i == view.Page ? M3Theme.Primary : M3Theme.Outline;
            }
            if (m_Previous != null)
                m_Previous.gameObject.SetActive(tiles && view.Page > 0);
            if (m_Next != null)
                m_Next.gameObject.SetActive(tiles && view.Page < view.Pages - 1);
            // A tile on the page just left may have been the one looked at.
            if (m_Tagline != null)
                m_Tagline.text = Prompt;
        }

        string Prompt => m_Shelf == Shelf.Page ? m_Page.ShowsOwn ? "" : m_Page.Prompt : ShowsGames ? "Look at a game to see what it's for" : k_Prompt;

        // One app: a big colored tile with its icon, the target, under its name, with a ring around it while it's looked
        // at and a dot under it while it's running. A game's has its console's name on it too.
        void Tile(View view, DemoCatalog.Entry entry, string file, string title, string tagline, string icon, Color tint, string console = null, string game = null)
        {
            var cell = M3.Group($"App {title}", view.Root, CellPosition(view.Cells.Count, m_Room, m_Rows), new Vector2(k_CellWidth, k_CellHeight));
            view.Cells.Add(cell.gameObject);
            var name = M3.Text("Name", cell, title, M3Theme.Type.TitleMedium, new Vector2(0f, k_CellHeight / 2f - 10f),
                new Vector2(k_CellWidth + k_Gap, 22f), M3Theme.OnSurfaceVariant);
            name.textWrappingMode = TextWrappingModes.NoWrap;

            var middle = new Vector2(0f, k_CellHeight / 2f - k_NameHeight - k_TileSize / 2f);
            var tile = M3.Surface("Tile", cell, middle, Vector2.one * k_TileSize, tint, k_TileRadius, raycastTarget: true);
            var state = M3.Surface("State Layer", tile.rectTransform, Vector2.zero, tile.rectTransform.sizeDelta, Color.clear, k_TileRadius);
            var button = tile.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = tile;
            button.onClick.AddListener(() =>
            {
                if (entry != null)
                    Pick(entry, file, title);
                else if (Time.unscaledTime - m_ShownAt >= k_PickGuardSeconds)
                    ShowOriginals();
            });
            tile.gameObject.AddComponent<M3StateLayer>().Initialize(state, button, Color.white);
            // A game's console is what tells it apart, so it keeps the icon, unless it has a logo of its own.
            var logo = console == null ? AppLogo.Put(tile.rectTransform, entry != null ? entry.Id : AppLogo.k_Originals, k_TileSize, Vector2.zero)
                : game != null ? AppLogo.Put(tile.rectTransform, game, k_TileSize, Vector2.zero) : null;
            if (logo == null)
                M3.Icon("Icon", tile.rectTransform, icon, 72f, new Vector2(0f, console == null ? 0f : 12f), Color.white);
            else
                // The logo has the tile's color, and its corners aren't the tile's.
                tile.color = Color.clear;
            state.transform.SetAsLastSibling();
            if (console != null && logo == null)
                M3.Text("Console", tile.rectTransform, console, M3Theme.Type.LabelLarge, new Vector2(0f, -k_TileSize / 2f + 18f), new Vector2(k_TileSize - 8f, 20f),
                    Color.white).textWrappingMode = TextWrappingModes.NoWrap;

            var ring = M3.Surface("Ring", tile.rectTransform, Vector2.zero, Vector2.one * (k_TileSize + 2f * k_RingGap), M3Theme.Primary,
                k_TileRadius + k_RingGap);
            ring.sprite = M3Shapes.Ring;
            var running = M3.Surface("Running", cell, new Vector2(0f, -k_CellHeight / 2f + 4f), new Vector2(8f, 8f), M3Theme.Primary,
                M3Theme.k_ShapeFull).gameObject;
            running.SetActive(false);
            tile.gameObject.AddComponent<AppTileGaze>().Initialize(m_Tagline, string.IsNullOrEmpty(tagline) ? title : tagline, () => Prompt,
                name, ring.gameObject);
            view.Tiles.Add((entry, file, running));
        }
    }
}
