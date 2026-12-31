using System;
using System.Collections.Generic;
using CardboardXR.Hands;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The open apps, to close them quickly: a small menu close to the user, above the settings panel, whose Open apps button shows and hides it.
    // Each app is a little square picture of its window over its name, with a red X in a circle at the top right corner that closes it. A pinch on the
    // picture brings that app into use instead. It stays open as apps are closed, and only one of this, the app library and the settings menu shows.
    //   Pictures are taken as the menu opens, one a frame; an app that rests has one already (DemoManager). Lives on the Demos object. Logs [Demos].
    public class OpenAppsPanel : MonoBehaviour
    {
        // In dp.
        public const float k_Picture = 112f;
        const float k_Gap = 24f;
        const float k_Padding = 24f;
        const float k_HeaderHeight = 36f;
        const float k_NameHeight = 26f;
        public const int k_Columns = 4;
        const int k_FewestColumns = 3;
        // The X, and what the gaze can hit around it.
        const float k_Cross = 28f;
        const float k_CrossTarget = 46f;
        static readonly Color k_Red = new(0.86f, 0.16f, 0.14f);
        const string k_Prompt = "Pinch an X to close";
        const string k_None = "No apps are open";
        // As in the app library: the pinch that opened it isn't for what's now under it, nor is a flicker of the one that closed the app before.
        const float k_PressGuardSeconds = 0.8f;
        const float k_NextGuardSeconds = 0.3f;

        [SerializeField] DemoManager m_Demos;
        [SerializeField] SettingsSummoner m_Settings;
        [SerializeField] AppLibrary m_Library;
        [SerializeField] VisionPanel m_Vision;
        [Tooltip("The settings panel's Open apps button, shown selected while this shows.")]
        [SerializeField] M3Button m_Button;
        [Tooltip("The menu's surface, under the settings panel, shown and hidden.")]
        [SerializeField] RectTransform m_Root;

        sealed class Cell
        {
            public DemoCatalog.Entry Entry;
            public GameObject Root;
            public RawImage Image;
            public GameObject Icon;
            // Its own, or null for one that isn't: that of an app that rests goes with the app.
            public WindowPicture Picture;
            public bool Asked;
        }

        readonly List<Cell> m_Cells = new();
        TMP_Text m_Words;
        int m_SeenChanges = -1;
        float m_ReadyAt;

        public bool IsShown => m_Root != null && M3Fade.IsShown(m_Root.gameObject);

        // The menu's size for this many apps.
        public static Vector2 Size(int apps)
        {
            var columns = Mathf.Clamp(apps, k_FewestColumns, k_Columns);
            var rows = Mathf.Max(1, (apps + k_Columns - 1) / k_Columns);
            return new Vector2(columns * k_Picture + (columns - 1) * k_Gap + 2f * k_Padding,
                k_HeaderHeight + rows * (k_Picture + k_NameHeight) + (rows - 1) * k_Gap + 2f * k_Padding - 8f);
        }

        // The middle of an app's picture, from the menu's middle. The last row is centered.
        public static Vector2 PictureAt(int index, int apps)
        {
            var row = index / k_Columns;
            var inRow = Mathf.Min(k_Columns, apps - row * k_Columns);
            return new Vector2((index % k_Columns - (inRow - 1) / 2f) * (k_Picture + k_Gap),
                Size(apps).y / 2f - k_Padding - k_HeaderHeight - k_Picture / 2f - row * (k_Picture + k_NameHeight + k_Gap));
        }

        void Awake()
        {
            m_Settings.OpenChanged += OnSettingsOpenChanged;
            m_Library.Shown += Hide;
            m_Vision.Shown += Hide;
        }

        void OnDestroy()
        {
            Clear();
            if (m_Settings != null)
                m_Settings.OpenChanged -= OnSettingsOpenChanged;
            if (m_Library != null)
                m_Library.Shown -= Hide;
            if (m_Vision != null)
                m_Vision.Shown -= Hide;
        }

        void OnSettingsOpenChanged(bool open)
        {
            if (!open)
                Hide();
        }

        void Hide()
        {
            if (IsShown)
                Show(false);
        }

        // The Open apps button.
        public void Toggle() => Show(!IsShown);

        public void Show(bool show)
        {
            if (show)
            {
                if (m_Library.IsShown)
                    m_Library.Show(false);
                if (m_Vision.IsShown)
                    m_Vision.Show(false);
                m_ReadyAt = Time.unscaledTime + k_PressGuardSeconds;
                Fill();
            }
            M3Fade.SetShown(m_Root.gameObject, show);
            if (m_Button != null)
                m_Button.Selected = show;
        }

        void Update()
        {
            if (!IsShown)
            {
                // Once it has faded out: pictures of every app are a lot to keep.
                if (m_Cells.Count > 0 && !m_Root.gameObject.activeSelf)
                    Clear();
                return;
            }
            if (m_Demos.Changes != m_SeenChanges)
                Fill();
            foreach (var cell in m_Cells)
            {
                if (cell.Asked)
                    continue;
                cell.Asked = true;
                Picture(cell);
                break;
            }
        }

        // Keeps the pictures of the apps that are still open.
        void Fill()
        {
            if (m_SeenChanges >= 0 && IsShown)
                m_ReadyAt = Mathf.Max(m_ReadyAt, Time.unscaledTime + k_NextGuardSeconds);
            m_SeenChanges = m_Demos.Changes;
            var entries = new List<DemoCatalog.Entry>();
            for (var i = 0; i < m_Demos.OpenCount; i++)
                entries.Add(m_Demos.OpenEntry(i));
            Fill(entries);
        }

        // Public, for pictures of it taken outside play mode.
        public void Fill(IReadOnlyList<DemoCatalog.Entry> entries)
        {
            for (var i = m_Cells.Count - 1; i >= 0; i--)
            {
                var gone = true;
                foreach (var entry in entries)
                    gone &= entry != m_Cells[i].Entry;
                if (gone)
                    Remove(i);
            }
            foreach (var entry in entries)
            {
                if (!m_Cells.Exists(cell => cell.Entry == entry))
                    m_Cells.Add(Make(entry));
            }
            m_Root.sizeDelta = Size(m_Cells.Count);
            if (m_Words == null)
                m_Words = M3.Text("Words", m_Root, "", M3Theme.Type.TitleMedium, Vector2.zero, new Vector2(320f, 24f));
            m_Words.text = m_Cells.Count > 0 ? k_Prompt : k_None;
            m_Words.rectTransform.anchoredPosition = new Vector2(0f, m_Cells.Count > 0 ? m_Root.sizeDelta.y / 2f - 28f : 0f);
            for (var i = 0; i < m_Cells.Count; i++)
                ((RectTransform)m_Cells[i].Root.transform).anchoredPosition = PictureAt(i, m_Cells.Count);
        }

        Cell Make(DemoCatalog.Entry entry)
        {
            var size = Vector2.one * k_Picture;
            var tile = M3.Surface($"Open {entry.Title}", m_Root, Vector2.zero, size, Color.Lerp(entry.Tint, Color.black, 0.35f), M3Theme.k_ShapeSmall, raycastTarget: true);
            var root = tile.rectTransform;
            var cell = new Cell { Entry = entry, Root = tile.gameObject };
            cell.Icon = (AppLogo.Put(root, entry.Id, k_Picture * 0.6f, Vector2.zero) is { } logo ? (Component)logo : M3.Icon("Icon", root, entry.Icon, 52f, Vector2.zero, Color.white)).gameObject;
            cell.Image = M3.Group("Picture", root, Vector2.zero, size - Vector2.one * 4f).gameObject.AddComponent<RawImage>();
            cell.Image.raycastTarget = false;
            cell.Image.enabled = false;
            var state = M3.Surface("State Layer", root, Vector2.zero, size, Color.clear, M3Theme.k_ShapeSmall);
            Press(tile, state, Color.white, () => Use(entry));
            M3.Text("Name", root, entry.Title, M3Theme.Type.LabelLarge, new Vector2(0f, -k_Picture / 2f - k_NameHeight / 2f), new Vector2(k_Picture + k_Gap - 4f, 20f))
                .textWrappingMode = TextWrappingModes.NoWrap;

            var target = M3.Surface("Close", root, size / 2f, Vector2.one * k_CrossTarget, Color.clear, M3Theme.k_ShapeFull, raycastTarget: true);
            M3.Surface("Edge", target.rectTransform, Vector2.zero, Vector2.one * (k_Cross + 4f), Color.white, M3Theme.k_ShapeFull);
            M3.Surface("Circle", target.rectTransform, Vector2.zero, Vector2.one * k_Cross, k_Red, M3Theme.k_ShapeFull);
            var bright = M3.Surface("State Layer", target.rectTransform, Vector2.zero, Vector2.one * k_Cross, Color.clear, M3Theme.k_ShapeFull);
            M3.Icon("X", target.rectTransform, "close", 20f, Vector2.zero, Color.white);
            Press(target, bright, Color.white, () => Close(entry));
            return cell;
        }

        static void Press(Image target, Image state, Color bright, UnityEngine.Events.UnityAction pressed)
        {
            var button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            button.onClick.AddListener(pressed);
            target.gameObject.AddComponent<M3StateLayer>().Initialize(state, button, bright);
        }

        void Picture(Cell cell)
        {
            var picture = m_Demos.StillOf(cell.Entry) ?? (cell.Picture = m_Demos.TakePicture(cell.Entry));
            if (picture != null)
                Show(cell, picture);
        }

        static void Show(Cell cell, WindowPicture picture)
        {
            cell.Image.texture = picture.Texture;
            cell.Image.uvRect = WindowPicture.Square(picture.WindowPart, picture.Window);
            cell.Image.enabled = true;
            cell.Icon.SetActive(false);
        }

        // Public, for pictures of it taken outside play mode.
        public void Show(DemoCatalog.Entry entry, WindowPicture picture)
        {
            if (m_Cells.Find(cell => cell.Entry == entry) is { } cell)
                Show(cell, picture);
        }

        bool IsReady => Time.unscaledTime >= m_ReadyAt;

        void Use(DemoCatalog.Entry entry)
        {
            if (IsReady)
                m_Demos.Enter(entry);
        }

        void Close(DemoCatalog.Entry entry)
        {
            if (!IsReady)
                return;
            Debug.Log($"[Demos] {entry.Title} closed from the open apps");
            m_Demos.Close(entry);
        }

        void Remove(int index)
        {
            var cell = m_Cells[index];
            m_Cells.RemoveAt(index);
            cell.Picture?.Drop();
            // Off at once, as destroying waits for the end of the frame.
            cell.Root.SetActive(false);
            if (Application.isPlaying)
                Destroy(cell.Root);
            else
                DestroyImmediate(cell.Root);
        }

        void Clear()
        {
            for (var i = m_Cells.Count - 1; i >= 0; i--)
                Remove(i);
        }
    }
}
