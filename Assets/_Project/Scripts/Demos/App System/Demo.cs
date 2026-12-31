using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos
{
    // How much of the view an app takes.
    public enum AppView
    {
        // Its window, among the other apps'.
        Window,
        // All of it, drawing or switching what it needs itself. The other windows are hidden.
        Alone,
        // All of it, with its DemoRequirements in full, such as passthrough off. The other windows are hidden.
        Immersive,
    }

    // What the user can do about an app's sound on its own, with the circle beside its window's lock.
    public enum Loudness
    {
        // It has none.
        None,
        // Only on or off: an iPhone doesn't let an app say how loud a web page is, only whether it's heard.
        Switch,
        Slider,
    }

    // The root of a demo scene. DemoManager calls OnDemoEnter once the scene has loaded and Core has
    // switched to what the demo needs, and OnDemoExit before unloading it, while Core is still as
    // the demo left it. Subclass it for each demo; anything a demo changed in Core that DemoManager
    // doesn't put back (see DemoRequirements) is the demo's to put back in OnDemoExit.
    //   Several can be open, each with a window (WorldUi.Panel). One is in use, and gets the pinches if it's an IPinchHandler; the
    // others' Update only runs every BackgroundSeconds. A demo without a class of its own gets a window with its name and
    // description, and places cubes.
    public class Demo : MonoBehaviour
    {
        // Set by DemoManager.
        public bool IsInUse { get; internal set; }

        // What a pinch on a real surface places while this is in use, or null.
        public GameObject ObjectPrefab { get; protected set; }

        public virtual AppView View => AppView.Window;

        // How often it updates while another app is in use, in seconds; 0 for every frame.
        public virtual float BackgroundSeconds => 1f;

        // How much of the view its window fills full screen, across, in degrees: by default no more than is easily looked
        // around in. A game's reaches out of the corners of the eyes.
        public virtual float FullAcross => DemoManager.k_FullAcross;

        // How long its window has to be looked at, in seconds, before it's the one in use.
        public virtual float DwellSeconds => WindowFocus.k_DwellSeconds;

        // Whether it draws over everything Unity does, so what isn't on another window is for it, and whether the gaze is
        // on something it draws there.
        public virtual bool IsOnTop => false;
        public virtual bool HasGaze => false;

        public virtual void OnDemoEnter(CoreServices core)
        {
            ObjectPrefab = core.Demos.DefaultObject;
            var entry = core.Demos.Opening;
            var panel = WorldUi.Panel($"{entry.Title} Window", transform, WorldUi.WindowSize, M3Theme.k_PanelDistance);
            M3.Text("Title", panel, entry.Title, M3Theme.Type.TitleLarge, new Vector2(0f, 54f), new Vector2(352f, 30f));
            M3.Text("Body", panel, "Look at the floor or a table and pinch to put a cube there.", M3Theme.Type.BodyMedium, new Vector2(0f, 12f),
                new Vector2(352f, 44f), M3Theme.OnSurfaceVariant);
            M3.Button("Clear", panel, "Clear", M3Button.Variant.Tonal, new Vector2(0f, -48f), () => core.Demos.RemoveObjects(this), "delete");
        }

        // The player picked one of its games in the app library (InstalledGame.File), which may be the one it's playing.
        public virtual void OnGame(string file) { }

        public virtual void OnDemoExit(CoreServices core) { }

        // Whether it can rest while others are used: only so many run at once (DemoManager.k_Running). One that has the user's view can't.
        public virtual bool CanSleep => true;

        // Whether everything else stops while it's like this, as inside a video that goes all around. They go on by themselves after.
        public virtual bool StopsOthers => false;

        // Whether its Update runs even then, for what it has put in the room.
        public virtual bool RunsAsleep => false;

        // Whether a picture of its window shows what's in it. One the phone draws over Unity's picture isn't in Unity's.
        public virtual bool HasPicture => true;

        // Whether its window can be put away while it goes on, as music and videos do: the menu's line (MusicLine) brings it back.
        public virtual bool CanMinimise => false;

        // The icon of a circle of its own over its window, beside the lock, or null for none; and a pinch on it.
        public virtual string CircleIcon => null;
        public virtual void OnCircle() { }

        // Its sound, apart from the others' and the phone's volume: from 0 to 1, set by DemoManager.
        public virtual Loudness Loudness => Loudness.None;
        public float Volume { get; private set; } = 1f;

        public void SetVolume(float volume)
        {
            Volume = Mathf.Clamp01(volume);
            OnVolume(Gain(Volume));
        }

        // How much of the sound is let through, at once and after it's opened.
        protected virtual void OnVolume(float gain) { }

        // Half way along a slider should sound about half as loud, which takes a quarter of the sound. Public, for testing.
        public static float Gain(float volume) => volume * volume;

        // It rests, with a picture of it in its window's place, or goes on: stop whatever still costs something, and go on from there after.
        public virtual void OnSleep(bool asleep) { }

        // It came into use, or another app did.
        public virtual void OnUseChanged(bool inUse) { }

        // Another app took all of the view, or gave it back: windows hide by themselves, anything else is the demo's to hide.
        public virtual void OnHidden(bool hidden) { }
    }
}
