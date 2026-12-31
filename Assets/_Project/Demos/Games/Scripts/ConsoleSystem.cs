using System;
using System.Collections.Generic;
using System.IO;
using CardboardXR.Hands;
using CardboardXR.Stereo;
using UnityEngine;

namespace CardboardXR.Demos.Games
{
    // A console the app can play the games of: its emulator, and the game files that are for it. To add one, add a line to
    // All and its emulator to Native/Consoles/build.py.
    public class ConsoleSystem
    {
        public readonly string Name;
        // The emulator's name, as in Native/Consoles/build.py.
        public readonly string Core;
        // The game files' endings.
        public readonly string[] Endings;
        // The emulator's own settings that aren't left as they are, "name=value" a line.
        public readonly string Options;
        // One picture that's two screens, one above the other, the lower one for touching.
        public readonly bool HasTouch;
        // How much of the picture's width the lower screen has, in the middle. The rest beside it is black.
        public readonly float LowerShare;
        // It has a stick itself. On the others the controller's works as their direction buttons.
        public readonly bool HasStick;
        // The buttons the emulator doesn't get, since it has uses of its own for them.
        public readonly PadButtons Kept;
        // Its L and R are played with the controller's triggers, ZL and ZR, which are easier to hold as Mario Kart drifts. What those do otherwise goes to L and R.
        public readonly bool PlaysWithTriggers;

        ConsoleSystem(string name, string core, string[] endings, string options = "", bool hasTouch = false, PadButtons kept = PadButtons.None,
            float lowerShare = 1f, bool hasStick = false, bool playsWithTriggers = false)
        {
            Name = name;
            Core = core;
            Endings = endings;
            Options = options;
            HasTouch = hasTouch;
            Kept = kept;
            LowerShare = lowerShare;
            HasStick = hasStick;
            PlaysWithTriggers = playsWithTriggers;
        }

        // Its settings, with the user's own in them.
        public string OptionsNow => Options.Replace("{sharpness}", Mathf.RoundToInt(VisionSettings.GameSharpness.Value).ToString());

        // The controller's buttons as this console has them.
        public PadButtons Mapped(PadButtons buttons)
        {
            if (!PlaysWithTriggers)
                return buttons;
            const PadButtons all = PadButtons.L | PadButtons.R | PadButtons.ZL | PadButtons.ZR;
            var mapped = buttons & ~all;
            if ((buttons & PadButtons.ZL) != 0)
                mapped |= PadButtons.L;
            if ((buttons & PadButtons.ZR) != 0)
                mapped |= PadButtons.R;
            if ((buttons & PadButtons.L) != 0)
                mapped |= PadButtons.ZL;
            if ((buttons & PadButtons.R) != 0)
                mapped |= PadButtons.ZR;
            return mapped;
        }

        // The buttons that the emulator gets: without those kept, and with the stick's directions.
        public PadButtons Pressed(PadButtons buttons, Vector2 stick)
        {
            buttons &= ~Kept;
            if (HasStick)
                return buttons;
            if (stick.y > 0.5f)
                buttons |= PadButtons.Up;
            if (stick.y < -0.5f)
                buttons |= PadButtons.Down;
            if (stick.x < -0.5f)
                buttons |= PadButtons.Left;
            if (stick.x > 0.5f)
                buttons |= PadButtons.Right;
            return buttons;
        }

        public static readonly IReadOnlyList<ConsoleSystem> All = new[]
        {
            // Without Nintendo's own system files, and with the touching done here.
            new ConsoleSystem("Nintendo DS", "melondsds", new[] { ".nds" },
                // Its 3D is drawn on another of the phone's cores, beside the game itself.
                "melonds_threaded_renderer=enabled\nmelonds_sysfile_mode=builtin\nmelonds_touch_mode=touch\nmelonds_mic_input=silence\nmelonds_show_cursor=disabled\nmelonds_show_mic_state=disabled",
                hasTouch: true, kept: PadButtons.ZL | PadButtons.ZR | PadButtons.LeftStick | PadButtons.RightStick),
            new ConsoleSystem("Game Boy Advance", "mgba", new[] { ".gba" }),
            new ConsoleSystem("Game Boy Color", "gambatte", new[] { ".gbc" }),
            new ConsoleSystem("Game Boy", "gambatte", new[] { ".gb" }),
            new ConsoleSystem("NES", "nestopia", new[] { ".nes" }, "nestopia_blargg_ntsc_filter=disabled"),
            new ConsoleSystem("Super Nintendo", "snes9x", new[] { ".sfc", ".smc" }),
            new ConsoleSystem("Mega Drive", "genesis.plus.gx", new[] { ".md", ".gen", ".smd" }),
            new ConsoleSystem("Master System", "genesis.plus.gx", new[] { ".sms" }),
            new ConsoleSystem("Game Gear", "genesis.plus.gx", new[] { ".gg" }),
            new ConsoleSystem("PlayStation", "pcsx.rearmed", new[] { ".cue", ".chd", ".pbp", ".m3u" },
                // An iPhone doesn't let apps make code as they run.
                "pcsx_rearmed_drc=disabled"),
            new ConsoleSystem("PC Engine", "mednafen.pce.fast", new[] { ".pce" }),
            // Drawn with the graphics chip, as many times sharper than the console each way as the user likes. .cci and .3ds are the same kind of file.
            new ConsoleSystem("Nintendo 3DS", "azahar", new[] { ".cci", ".3ds", ".cxi", ".3dsx", ".zcci", ".zcxi" },
                "citra_graphics_api=Vulkan\ncitra_resolution_factor={sharpness}\ncitra_layout_option=default\ncitra_analog_function=c_stick\n" +
                "citra_enable_mouse_touchscreen=disabled\ncitra_enable_motion=disabled\ncitra_input_type=none",
                hasTouch: true, kept: PadButtons.ZL | PadButtons.ZR | PadButtons.LeftStick | PadButtons.RightStick, lowerShare: 0.8f, hasStick: true, playsWithTriggers: true),
        };

        // The console a game file is for, or null.
        public static ConsoleSystem For(string file)
        {
            var ending = Path.GetExtension(file);
            foreach (var system in All)
            {
                if (Array.Exists(system.Endings, each => each.Equals(ending, StringComparison.OrdinalIgnoreCase)))
                    return system;
            }
            return null;
        }

        // The emulators are frameworks in the app, beside Unity's Data folder.
        public string CorePath => Path.GetFullPath(Path.Combine(Application.dataPath, $"../Frameworks/{Core}.libretro.framework/{Core}.libretro"));

        public bool IsBuilt => File.Exists(CorePath);
    }

    // One of the player's game files.
    public class GameFile
    {
        const int k_Depth = 3;

        public readonly string Path;
        public readonly ConsoleSystem System;

        GameFile(string path, ConsoleSystem system)
        {
            Path = path;
            System = system;
        }

        // The file's, or null if it's gone or isn't a game's.
        public static GameFile At(string path) => File.Exists(path) && ConsoleSystem.For(path) is { } system ? new GameFile(path, system) : null;

        // As the app library shows it, each console in a color of its own.
        public InstalledGame Installed()
        {
            var index = 0;
            while (ConsoleSystem.All[index] != System)
                index++;
            // Neighbors in the list are far apart around the color wheel.
            return new InstalledGame { App = "games", File = Path, Title = Title, Console = System.Name, Tint = Color.HSVToRGB(0.72f + index * 0.382f - Mathf.Floor(0.72f + index * 0.382f), 0.6f, 0.62f) };
        }

        public string Title => Clean(global::System.IO.Path.GetFileNameWithoutExtension(Path));

        // Without what collections add to a name, as in "Name (USA) [!]". Public, for testing.
        public static string Clean(string name)
        {
            var end = name.IndexOfAny(new[] { '(', '[' });
            var title = (end > 0 ? name.Substring(0, end) : name).Replace('_', ' ').Trim();
            return title.Length > 0 ? title : name;
        }

        // Those in a folder and the folders in it, by name.
        public static List<GameFile> In(string folder)
        {
            var games = new List<GameFile>();
            Add(folder, k_Depth);
            games.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
            return games;

            void Add(string from, int depth)
            {
                if (!Directory.Exists(from))
                    return;
                foreach (var file in Directory.GetFiles(from))
                {
                    if (!global::System.IO.Path.GetFileName(file).StartsWith(".") && ConsoleSystem.For(file) is { } system)
                        games.Add(new GameFile(file, system));
                }
                if (depth <= 1)
                    return;
                foreach (var inner in Directory.GetDirectories(from))
                    Add(inner, depth - 1);
            }
        }
    }
}
