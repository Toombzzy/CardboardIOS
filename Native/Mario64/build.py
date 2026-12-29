#!/usr/bin/env python3
"""Builds Mario 64 as Mario64.framework, which goes inside CardboardXR.app.

  python3 Native/Mario64/build.py --app Payload/CardboardXR.app     on a Mac with Xcode
  python3 Native/Mario64/build.py --check --zig                     anywhere, only to see that it compiles and links

The game isn't in this repository: it has no license to be passed on under. This downloads the port at one fixed
commit, makes the files its own build would (none of them needs the ROM), and compiles it with the files beside this
script in place of SDL. The pictures, sounds and levels aren't in the framework either: the game reads them on the
phone, from the player's own ROM.
"""
import argparse
import concurrent.futures
import os
import pathlib
import plistlib
import re
import shutil
import subprocess
import sys

REPO = "https://github.com/LeoManrique/sm64coopdx-ios.git"
COMMIT = "c67680a615178103d8670b27dea754c95a70cf5c"
HERE = pathlib.Path(__file__).resolve().parent
MIN_IOS = "15.0"

# The port's own, but for playing online (COOPNET, whose libraries come ready-made) and for touch controls.
DEFINES = """NON_MATCHING AVOID_UB VERSION_US F3DEX_GBI_2E F3DEX_GBI_SHARED _LANGUAGE_C NO_SEGMENTED_MEMORY STDC_HEADERS
WIDESCREEN TEXTURE_FIX BETTERCAMERA EXT_OPTIONS_MENU IMMEDIATELOAD DYNOS COOP USE_GLES RAPI_GL=1 WAPI_SDL2=1
AAPI_SDL2=1 CAPI_SDL2=1 HAVE_SDL2=1 TARGET_IOS HANDHELD""".split()
# The game's sounds are mixed into its own, so miniaudio needs no way to the speaker.
DEFINES += ["MA_NO_COREAUDIO", "GLES_SILENCE_DEPRECATION"]
FLAGS = ["-fsigned-char", "-fno-strict-aliasing", "-fwrapv", "-O2", "-w", "-fvisibility=hidden", "-fPIC",
         "-Wno-error=implicit-function-declaration", "-Wno-error=int-conversion",
         "-Wno-error=incompatible-function-pointer-types", "-Wno-error=incompatible-pointer-types"]

SOURCES = ["src/engine/**/*.c", "src/game/**/*.c", "src/audio/**/*.c", "src/menu/**/*.c", "src/buffers/**/*.c",
           "src/goddard/**/*.c", "src/pc/**/*.c", "src/engine/lighting_engine.cpp", "src/pc/mods/mod_fs.cpp",
           "src/pc/mods/mod_storage.cpp", "src/pc/rom_checker.cpp", "actors/*.c", "levels/entry.c", "levels/scripts.c",
           "levels/*/leveldata.c", "levels/*/script.c", "levels/*/geo.c", "bin/*.c", "data/*.c", "data/*.cpp",
           "sound/sound_data.c", "sound/samples_assets.c", "sound/sequences_assets.c"]
SOURCES += [f"lib/src/{name}.c" for name in ("alBnkfNew", "guLookAtRef", "guMtxF2L", "guNormalize", "guOrthoF",
                                             "guPerspectiveF", "guRotateF", "guScaleF", "guTranslateF", "ldiv")]
LEFT_OUT = re.compile(r"\.inc\.c$|^src/game/main\.c$|^src/pc/discord/|_sdl1\.c$"
                      r"|^src/pc/network/coopnet/|^src/pc/gfx/gfx_sdl\.c$|^src/pc/audio/audio_sdl\.c$")
# Its main() is started by screen.m, and what would end the app only ends the game or closes its window.
RENAMED = {
    "src/pc/pc_main.c": ["main=mario_main", "exit=mario_exit"],
    "src/pc/platform.c": ["exit=mario_exit", "_NSGetExecutablePath=mario_program_path"],
    "src/pc/utils/misc.c": ["exit=mario_exit"],
    "src/pc/djui/djui_panel_main.c": ["game_exit=mario_quit"],
}
OURS = ["sdl.c", "game.c", "screen.m"]
FRAMEWORKS = ["Foundation", "UIKit", "OpenGLES", "CoreVideo", "CoreFoundation", "IOSurface"]


def run(command, **options):
    done = subprocess.run([str(part) for part in command], capture_output=True, **options)
    if done.returncode != 0:
        words = " ".join(str(part) for part in command[:3])
        raise SystemExit(f"[Mario] Failed: {words} ... {command[-1]}\n{done.stderr.decode(errors='replace')[-6000:]}")
    return done.stdout


def fetch(game):
    if (game / "CMakeLists.txt").exists():
        return
    game.mkdir(parents=True, exist_ok=True)
    git = ["git", "-C", game]
    run(git + ["init", "-q"])
    run(git + ["fetch", "-q", "--depth", "1", REPO, COMMIT])
    run(git + ["-c", "core.autocrlf=false", "checkout", "-q", "FETCH_HEAD"])


def write_if_new(path, text):
    """Leaves a file that's right already, so that what's compiled from it is too."""
    if not path.exists() or path.read_text(encoding="utf-8") != text:
        path.write_text(text, encoding="utf-8", newline="\n")


def in_parallel(work, items):
    with concurrent.futures.ThreadPoolExecutor(os.cpu_count()) as pool:
        return list(pool.map(work, items))


ESCAPES = {"a": "\a", "b": "\b", "f": "\f", "n": "\n", "r": "\r", "t": "\t", "v": "\v", "\\": "\\", "'": "'", '"': '"'}


def unescape(text):
    return re.sub(r"\\(.)", lambda found: ESCAPES[found[1]], text, flags=re.S)


def read_charmap(text):
    """The game's own numbers for characters, from the port's charmap.txt: one line each, such as 'A' = 0x0A."""
    charmap = {}
    for line in text.splitlines():
        found = re.match(r"\s*'((?:\\.|[^'\\])+)'\s*=\s*([^#]+)", line)
        if found:
            charmap[unescape(found[1])] = [int(number, 0) for number in found[2].split(",")]
    return charmap


def convert_text(source, charmap):
    """Turns every _("...") into those numbers, as the port's tools/textconv.c does. __("...") takes characters singly."""
    quoted = r'"(?:\\.|[^"\\])*"'

    def convert(found):
        text = "".join(unescape(part[1:-1]) for part in re.findall(quoted, found["text"], re.S))
        most = 1 if found["single"] else 3
        numbers = []
        at = 0
        while at < len(text):
            length = next((n for n in range(most, 0, -1) if text[at:at + n] in charmap and at + n <= len(text)), 0)
            if length == 0:
                raise SystemExit(f"[Mario] No number for the character {text[at]!r}")
            numbers += charmap[text[at:at + length]]
            at += length
        return "".join(f"0x{number:02X}," for number in numbers) + "0xFF"

    # Comments and other text in quotes are passed over whole, so nothing in them counts.
    pattern = rf'//[^\n]*|/\*.*?\*/|(?<![A-Za-z0-9_])_(?P<single>_?)\(\s*(?P<text>(?:{quoted}\s*)+)\)|{quoted}'
    return re.sub(pattern, lambda found: convert(found) if found["text"] else found[0], source, flags=re.S)


def generate(game, out, host_cc, includes):
    """What the port's Makefile makes before it compiles (its texture, text and animation rules)."""
    made = out / "generated"
    tools = out / "tools"
    tools.mkdir(parents=True, exist_ok=True)
    end = ".exe" if os.name == "nt" else ""
    graphics = tools / f"n64graphics{end}"
    if not graphics.exists():
        run(host_cc + ["-I", game / "include", "-I", game / "tools", "-w", "-O1", "-DN64GRAPHICS_STANDALONE",
                       game / "tools/n64graphics.c", game / "tools/utils.c", "-lm", "-o", graphics])

    def picture(png):
        to = made / png.relative_to(game).with_suffix(".inc.c")
        if to.exists():
            return
        to.parent.mkdir(parents=True, exist_ok=True)
        run([graphics, "-s", "u8", "-i", to, "-g", png, "-f", png.stem.rsplit(".", 1)[-1]])

    pictures = [png for folder in ("actors", "levels", "textures", "bin", "src", "data") for png in (game / folder).glob("**/*.png")
                if re.search(r"\.(rgba16|rgba32|ia1|ia4|ia8|ia16|i4|i8)$", png.stem)]
    in_parallel(picture, pictures)

    def preprocess(source, *more):
        return run(host_cc + ["-E", "-P", "-x", "c", "-Wno-trigraphs", *more, *includes, *[f"-D{d}" for d in DEFINES], source])

    words = made / "text/us"
    words.mkdir(parents=True, exist_ok=True)
    charmap = read_charmap((game / "charmap.txt").read_text(encoding="utf-8"))
    for name in ("define_courses", "define_text"):
        plain = preprocess(game / f"text/{name}.inc.c", "-I", game / "text/us")
        write_if_new(words / f"{name}.inc.c", convert_text(plain.decode(), charmap))
    (made / "include").mkdir(exist_ok=True)
    headers = preprocess(game / "levels/level_headers.h.in").decode().split("\n")
    write_if_new(made / "include/level_headers.h", "".join(f'#include "{line.strip()}"\n' for line in headers if line.strip()))

    python = [sys.executable, "-X", "utf8"]
    # What's left in the port of the game's sounds: tables, with the sounds themselves blank until the ROM is read.
    (made / "sound").mkdir(exist_ok=True)
    for packed, name in (("sound_data_compressed.ctl", "sound_data.ctl"), ("sound_data_compressed.tbl", "sound_data.tbl"),
                         ("bank_sets_compressed", "bank_sets"), ("sequences_compressed.bin", "sequences.bin")):
        run(python + ["tools/decompress.py", f"sound/{packed}", made / "sound" / name], cwd=game)
        data = (made / "sound" / name).read_bytes()
        write_if_new(made / f"sound/{name}.inc.c", ",".join(map(str, data)) + "\n")

    (made / "assets").mkdir(exist_ok=True)
    write_if_new(made / "assets/mario_anim_data.c", run(python + ["tools/mario_anims_converter.py"], cwd=game).decode())
    write_if_new(made / "assets/demo_data.c", run(
        python + ["tools/demo_data_converter.py", "assets/demo_data.json"] + [f"-D{d}" for d in DEFINES], cwd=game).decode())
    print(f"[Mario] Made {len(pictures)} pictures and the text")
    return made


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--app", type=pathlib.Path, help="the .app to put the framework in")
    parser.add_argument("--work", type=pathlib.Path, default=pathlib.Path("build/mario"))
    parser.add_argument("--game", type=pathlib.Path, help="the port, if it's already downloaded")
    parser.add_argument("--check", action="store_true", help="compile and link for a Mac without screen.m, which needs Xcode")
    parser.add_argument("--headers", type=pathlib.Path, help="for --check: a folder with OpenGLES/ES2/gl.h and glext.h, from Khronos")
    parser.add_argument("--zig", action="store_true", help="with Zig's compiler (pip install ziglang)")
    args = parser.parse_args()
    if not args.check and args.app is None:
        parser.error("--app or --check")

    out = args.work.resolve()
    game = (args.game or out / "game").resolve()
    fetch(game)
    if args.zig:
        zig = [sys.executable, "-m", "ziglang"]
        host_cc, cc, cxx = zig + ["cc"], zig + ["cc", "-target", "aarch64-macos"], zig + ["c++", "-target", "aarch64-macos"]
    else:
        sdk = run(["xcrun", "--sdk", "iphoneos", "--show-sdk-path"]).decode().strip()
        phone = ["-arch", "arm64", f"-miphoneos-version-min={MIN_IOS}", "-isysroot", sdk]
        host_cc = ["xcrun", "--sdk", "macosx", "clang"]
        cc = ["xcrun", "--sdk", "iphoneos", "clang"] + phone
        cxx = ["xcrun", "--sdk", "iphoneos", "clang++"] + phone

    made = out / "generated"
    # The port's folders for the game itself, and ours first, so that SDL2 is the stand-in.
    includes = []
    for folder in (HERE / "shim", HERE, made, made / "include", game / "include", game / "src", game, game / "sound", game / "lib/lua/include"):
        includes += ["-I", folder]
    if args.headers:
        includes += ["-I", args.headers.resolve()]
    generate(game, out, host_cc, includes)

    sources = sorted({path for pattern in SOURCES for path in game.glob(pattern)})
    sources = [path for path in sources if not LEFT_OUT.search(path.relative_to(game).as_posix())]
    sources += [made / "assets/mario_anim_data.c", made / "assets/demo_data.c"]
    sources += [HERE / name for name in OURS if not (args.check and name.endswith(".m"))]
    if args.check:
        sources.append(HERE / "test/screen_stand_in.c")
    objects = out / "objects"
    objects.mkdir(parents=True, exist_ok=True)

    # A second try only compiles what has changed.
    ours = max(path.stat().st_mtime for path in [*HERE.rglob("*.h"), HERE / "build.py"])

    def compile_one(source):
        root = next(root for root in (made, game, HERE) if source.is_relative_to(root))
        name = source.relative_to(root).as_posix()
        to = objects / (name.replace("/", "_") + ".o")
        if to.exists() and to.stat().st_mtime > max(ours, source.stat().st_mtime):
            return to, name, 0, ""
        language = {".c": cc + ["-std=gnu11"], ".cpp": cxx + ["-std=gnu++17"], ".m": cc + ["-fobjc-arc"]}[source.suffix]
        defines = [f"-D{d}" for d in DEFINES + (RENAMED.get(name, []) if root == game else [])]
        done = subprocess.run([str(part) for part in language + FLAGS + defines + includes + ["-c", source, "-o", to]], capture_output=True)
        return to, name, done.returncode, done.stderr.decode(errors="replace")

    results = in_parallel(compile_one, sources)
    failed = [(name, words) for _, name, code, words in results if code != 0]
    for name, words in failed[:8]:
        print(f"[Mario] {name}\n{words[-2500:]}", file=sys.stderr)
    if failed:
        raise SystemExit(f"[Mario] {len(failed)} of {len(sources)} files didn't compile: {', '.join(name for name, _ in failed[:40])}")
    print(f"[Mario] Compiled {len(sources)} files")

    # By a list, which is too long for a command line on Windows.
    listed = out / "objects.txt"
    listed.write_text("\n".join('"' + to.as_posix() + '"' for to, *_ in results))
    framework = out / "Mario64.framework"
    shutil.rmtree(framework, ignore_errors=True)
    framework.mkdir()
    lua = game / ("lib/lua/mac_arm/liblua53.a" if args.check else "lib/lua/ios/liblua53.a")
    link = cxx + ["-dynamiclib", "-install_name", "@rpath/Mario64.framework/Mario64", f"@{listed}", lua]
    if args.check:
        # OpenGL and zlib aren't there to link with.
        link += ["-undefined", "dynamic_lookup"]
    else:
        link += ["-lz", "-dead_strip", "-Wl,-exported_symbol,_CardboardMario_*"]
        for name in FRAMEWORKS:
            link += ["-framework", name]
    run(link + ["-o", framework / "Mario64"])

    for folder in ("lang", "palettes"):
        shutil.copytree(game / folder, framework / folder)
    with open(framework / "Info.plist", "wb") as file:
        plistlib.dump({
            "CFBundleDevelopmentRegion": "en",
            "CFBundleExecutable": "Mario64",
            "CFBundleIdentifier": "com.cardboardxr.mario64",
            "CFBundleInfoDictionaryVersion": "6.0",
            "CFBundleName": "Mario64",
            "CFBundlePackageType": "FMWK",
            "CFBundleShortVersionString": "1.0",
            "CFBundleVersion": "1",
            "CFBundleSupportedPlatforms": ["iPhoneOS"],
            "MinimumOSVersion": MIN_IOS,
        }, file, fmt=plistlib.FMT_BINARY)
    size = sum(path.stat().st_size for path in framework.rglob("*") if path.is_file()) / 1e6
    print(f"[Mario] Built {framework.name}, {size:.0f} MB")
    if args.app is not None:
        to = args.app / "Frameworks" / framework.name
        shutil.rmtree(to, ignore_errors=True)
        shutil.copytree(framework, to)
        print(f"[Mario] In {args.app.name}")


if __name__ == "__main__":
    main()
