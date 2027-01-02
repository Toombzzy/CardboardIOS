#!/usr/bin/env python3
"""Builds Steam.framework, which streams a gaming PC's games, and puts it inside CardboardXR.app.

  python3 Native/Steam/build.py --app Payload/CardboardXR.app     on a Mac with Xcode
  python3 Native/Steam/build.py --check --zig                     anywhere, only to see that the library compiles

It's moonlight-common-c at one fixed commit, with the files beside this script. That library has the GPL 3, so it isn't in
this repository and these files are under the same license. What it needs itself (OpenSSL, Expat and Opus) comes ready-made from
Moonlight's own collection for iPhones. Everything downloaded has to be exactly what it was when it was chosen. The app
works without the framework, and says so in Steam's window.
"""
import argparse
import concurrent.futures
import hashlib
import io
import os
import pathlib
import plistlib
import shutil
import subprocess
import sys
import time
import urllib.request
import zipfile

HERE = pathlib.Path(__file__).resolve().parent
MIN_IOS = "15.0"
# The commits are the library's own choice of both.
CODE = {
    "common": ("moonlight-stream/moonlight-common-c", "44e770af3c04c440bca21856785bde3e936bf163"),
    "enet": ("cgutman/enet", "dc2b340ad5014bdda041b331a118410569475e04"),
    "nanors": ("sleepybishop/nanors", "5c1685d972b1b8c9d1d11891d13b446b38d37415"),
}
READY = "https://github.com/moonlight-stream/moonlight-mobile-deps/releases/download/v4/moonlight-apple-deps.zip"
READY_SHA256 = "977ad42fa611ee7556b742b1c6aa7e4661a8b4fa8ddcb076e231806f9c9e8e27"
READY_PARTS = ("openssl/", "libexpat/", "opus/")
LIBRARIES = ("openssl/lib/iOS/libssl.a", "openssl/lib/iOS/libcrypto.a", "libexpat/lib/iOS/libexpat.a", "opus/lib/iOS/libopus.a")
FRAMEWORKS = ("Foundation", "Security", "UIKit", "CoreFoundation", "CoreMedia", "CoreVideo", "VideoToolbox")
OURS = ("pc.m", "stream.m")
# As Moonlight's own project for iPhones.
DEFINES = ("NDEBUG", "__APPLE_USE_RFC_3542", "HAS_SOCKLEN_T")
FLAGS = ("-O2", "-fPIC", "-fvisibility=hidden")
TRIES = 4


def run(command):
    done = subprocess.run([str(part) for part in command], capture_output=True)
    if done.returncode != 0:
        raise SystemExit(f"[Steam] Failed: {command[0]} ... {command[-1]}\n{done.stderr.decode(errors='replace')[-6000:]}")
    return done.stdout


def download(url):
    for attempt in range(TRIES):
        try:
            with urllib.request.urlopen(url, timeout=60) as answer:
                return answer.read()
        except OSError:
            if attempt == TRIES - 1:
                raise
            time.sleep(2 ** attempt)


def fetch_code(work):
    for name, (repo, commit) in CODE.items():
        folder = work / name
        if (folder / commit).exists():
            continue
        shutil.rmtree(folder, ignore_errors=True)
        folder.mkdir(parents=True)
        git = ["git", "-C", folder]
        run(git + ["init", "-q"])
        run(git + ["fetch", "-q", "--depth", "1", f"https://github.com/{repo}.git", commit])
        # Git checks that what came has this very hash.
        run(git + ["-c", "core.autocrlf=false", "checkout", "-q", commit])
        (folder / commit).touch()


def fetch_ready(work):
    folder = work / "ready"
    if (folder / READY_SHA256).exists():
        return folder
    data = download(READY)
    if hashlib.sha256(data).hexdigest() != READY_SHA256:
        raise SystemExit("[Steam] Moonlight's libraries for iPhones aren't the file they were")
    shutil.rmtree(folder, ignore_errors=True)
    with zipfile.ZipFile(io.BytesIO(data)) as packed:
        for name in packed.namelist():
            if name.startswith(READY_PARTS) and ("/include/" in name or "/iOS/" in name):
                packed.extract(name, folder)
    (folder / READY_SHA256).touch()
    return folder


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--app", type=pathlib.Path, help="the .app to put the framework in")
    parser.add_argument("--work", type=pathlib.Path, default=pathlib.Path("build/steam"))
    parser.add_argument("--check", action="store_true", help="compile the library for a Mac without our files, which need Xcode")
    parser.add_argument("--zig", action="store_true", help="with Zig's compiler (pip install ziglang)")
    args = parser.parse_args()
    if not args.check and args.app is None:
        parser.error("--app or --check")
    if args.app is not None and not args.app.is_dir():
        raise SystemExit(f"[Steam] No app at {args.app}")

    work = args.work.resolve()
    fetch_code(work)
    ready = fetch_ready(work)
    if args.zig:
        cc = [sys.executable, "-m", "ziglang", "cc", "-target", "aarch64-macos"]
    else:
        sdk = run(["xcrun", "--sdk", "iphoneos", "--show-sdk-path"]).decode().strip()
        cc = ["xcrun", "--sdk", "iphoneos", "clang", "-arch", "arm64", f"-miphoneos-version-min={MIN_IOS}", "-isysroot", sdk]

    common, enet, nanors = (work / name for name in CODE)
    sources = sorted((common / "src").glob("*.c"))
    sources += [enet / f"{name}.c" for name in ("callbacks", "compress", "host", "list", "packet", "peer", "protocol", "unix")]
    sources += [nanors / name for name in ("rs.c", "deps/obl/oblas_common.c", "deps/obl/oblas_lite.c")]
    sources += [] if args.check else [HERE / name for name in OURS]
    includes = [HERE, common / "src", enet / "include", nanors, nanors / "deps", nanors / "deps/obl", *(ready / name / "include" for name in ("openssl", "libexpat", "opus"))]
    flags = [*FLAGS, *(f"-D{name}" for name in DEFINES), *(part for folder in includes for part in ("-I", folder))]
    objects = work / "objects"
    shutil.rmtree(objects, ignore_errors=True)
    objects.mkdir(parents=True)

    def compile_one(source):
        to = objects / f"{source.parent.name}_{source.name}.o"
        language = ["-fobjc-arc", "-Wall", "-Werror=implicit-function-declaration"] if source.suffix == ".m" else ["-std=gnu11", "-w", "-include", HERE / "quick_threads.h"]
        done = subprocess.run([str(part) for part in [*cc, *language, *flags, "-c", source, "-o", to]], capture_output=True)
        return to, source.name, done.returncode, done.stderr.decode(errors="replace")

    with concurrent.futures.ThreadPoolExecutor(os.cpu_count()) as pool:
        results = list(pool.map(compile_one, sources))
    failed = [(name, words) for _, name, code, words in results if code != 0]
    for name, words in failed[:8]:
        print(f"[Steam] {name}\n{words[-3000:]}", file=sys.stderr)
    if failed:
        raise SystemExit(f"[Steam] {len(failed)} of {len(sources)} files didn't compile")
    print(f"[Steam] Compiled {len(sources)} files")
    if args.check:
        return

    framework = work / "Steam.framework"
    shutil.rmtree(framework, ignore_errors=True)
    framework.mkdir()
    link = [*cc, "-dynamiclib", "-install_name", "@rpath/Steam.framework/Steam", *(to for to, *_ in results), *(ready / name for name in LIBRARIES),
            "-dead_strip", "-Wl,-exported_symbol,_CardboardSteam_*"]
    for name in FRAMEWORKS:
        link += ["-framework", name]
    run([*link, "-o", framework / "Steam"])
    shutil.copy(common / "LICENSE.txt", framework / "LICENSE.txt")
    with open(framework / "Info.plist", "wb") as file:
        plistlib.dump({
            "CFBundleDevelopmentRegion": "en",
            "CFBundleExecutable": "Steam",
            "CFBundleIdentifier": "com.cardboardxr.steam",
            "CFBundleInfoDictionaryVersion": "6.0",
            "CFBundleName": "Steam",
            "CFBundlePackageType": "FMWK",
            "CFBundleShortVersionString": "1.0",
            "CFBundleVersion": "1",
            "CFBundleSupportedPlatforms": ["iPhoneOS"],
            "MinimumOSVersion": MIN_IOS,
        }, file, fmt=plistlib.FMT_BINARY)
    to = args.app / "Frameworks" / framework.name
    shutil.rmtree(to, ignore_errors=True)
    shutil.copytree(framework, to)
    print(f"[Steam] In {args.app.name}, {(framework / 'Steam').stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
