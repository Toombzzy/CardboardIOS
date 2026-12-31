#!/usr/bin/env python3
"""Puts the consoles' emulators in the built app, for the Games app (Assets/_Project/Demos/Games).

    python3 Native/Consoles/build.py --app <path to the .app>

Most are the ones in RetroArch's own iPhone app, one fixed release of it, which has each as a framework. Only those needed
are downloaded, out of the middle of the file, and each has to be exactly the one it was when it was chosen. The app loads
them with Assets/Plugins/iOS/CardboardXRConsoles.cpp. An app without them works, and says so when a game is opened.

They have licenses of their own (THIRD_PARTY_NOTICES.md), some of which don't allow selling them, so they aren't in this
repository, nor in the apps it publishes.
"""

import argparse
import hashlib
import io
import plistlib
import shutil
import sys
import time
import urllib.request
import zipfile
from pathlib import Path

RELEASE = "https://buildbot.libretro.com/stable/1.22.2/apple/ios-arm64/RetroArch.ipa"
INSIDE = "Payload/RetroArch.app/Frameworks"
# Their names there, and the SHA-256 of each one's program.
CORES = {
    "melondsds": "e0a3dd6e16ab1ac3e497f9f1e39c9c965c2c567786dbc6a07454271ad4e22ed3",
    "mgba": "03f24df3518ad764afe2102c91387980e000d9edb5a682026122bcf66f9535e8",
    "gambatte": "40636a20812a076d97c16167151012c984fc4d81d650ddf8381e5bc5c02a3d04",
    "snes9x": "0bbfc19071020569812d7fa4692094397c9807702cf98aaf33a5213f1a68b514",
    "genesis.plus.gx": "09a054866ede2281c46159d9abc3bbc4d2499583966aa308e8136e7d61dba423",
    "pcsx.rearmed": "d06bbe550b53100e014151c6ec998e3e164cdcb1506f088c3a33aecbb96a9dfa",
    "mednafen.pce.fast": "f52a8c16108aad2bf30302183c0a96bf8ad61c43e535729944b519c93e3f9481",
    "nestopia": "8dce0e24702e1d6bcd02cb4e3a3e1434620d26ef331ed378b01aeb4c6433d8c7",
}
# The 3DS's isn't in that app. Its makers publish it by itself, and it draws through MoltenVK, which is.
AZAHAR = "https://github.com/azahar-emu/azahar/releases/download/2127.1.1/azahar-libretro-ios-arm64-2127.1.1.zip"
MORE = {
    "azahar": "62247042e59e15048a7b4280758bbec7bb2aa3146a4938dcf4876e960ec46840",
    "MoltenVK": "76e5ddc79e14255aff60bdf9c5f0d39ce288b77d86d40f7600387a34ff6efb70",
}
TRIES = 4


def ask(url, **headers):
    for attempt in range(TRIES):
        try:
            return urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=60)
        except OSError:
            if attempt == TRIES - 1:
                raise
            time.sleep(2 ** attempt)


class Remote(io.RawIOBase):
    """A file on a server, read a part at a time."""

    def __init__(self, url):
        self.url = url
        self.at = 0
        with ask(url, Range="bytes=0-0") as answer:
            if answer.status != 206:
                raise SystemExit("[Consoles] The server no longer sends parts of files")
            self.size = int(answer.headers["Content-Range"].rsplit("/", 1)[1])

    def readable(self):
        return True

    def seekable(self):
        return True

    def tell(self):
        return self.at

    def seek(self, to, whence=0):
        self.at = to + (0, self.at, self.size)[whence]
        return self.at

    def readinto(self, into):
        if len(into) == 0 or self.at >= self.size:
            return 0
        with ask(self.url, Range=f"bytes={self.at}-{min(self.size, self.at + len(into)) - 1}") as answer:
            data = answer.read()
        into[:len(data)] = data
        self.at += len(data)
        return len(data)


def check(name, program, expected):
    if hashlib.sha256(program).hexdigest() != expected:
        raise SystemExit(f"[Consoles] {name} isn't the file it was")


def put(app, name, program, about):
    # Without its signature: the whole app is signed again before it's installed.
    folder = app / "Frameworks" / f"{name}.framework"
    shutil.rmtree(folder, ignore_errors=True)
    folder.mkdir(parents=True)
    (folder / name).write_bytes(program)
    (folder / name).chmod(0o755)
    (folder / "Info.plist").write_bytes(about)
    return len(program)


def add_3ds(app, release):
    molten = release.read(f"{INSIDE}/MoltenVK.framework/MoltenVK")
    check("MoltenVK", molten, MORE["MoltenVK"])
    with ask(AZAHAR) as answer, zipfile.ZipFile(io.BytesIO(answer.read())) as files:
        azahar = files.read("azahar_libretro.dylib")
    check("azahar", azahar, MORE["azahar"])
    about = plistlib.dumps({
        "CFBundleDevelopmentRegion": "en",
        "CFBundleExecutable": "azahar.libretro",
        "CFBundleIdentifier": "org.azahar-emu.azahar.libretro",
        "CFBundleInfoDictionaryVersion": "6.0",
        "CFBundleName": "azahar",
        "CFBundlePackageType": "FMWK",
        "CFBundleShortVersionString": "2127.1.1",
        "CFBundleSupportedPlatforms": ["iPhoneOS"],
        "CFBundleVersion": "1",
        "MinimumOSVersion": "14.0",
    })
    return put(app, "azahar.libretro", azahar, about) + put(app, "MoltenVK", molten, release.read(f"{INSIDE}/MoltenVK.framework/Info.plist"))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--app", type=Path, required=True)
    app = parser.parse_args().app
    if not app.is_dir():
        raise SystemExit(f"[Consoles] No app at {app}")
    with zipfile.ZipFile(io.BufferedReader(Remote(RELEASE), 1 << 20)) as release:
        programs = {}
        for name, expected in CORES.items():
            program = release.read(f"{INSIDE}/{name}.libretro.framework/{name}.libretro")
            check(name, program, expected)
            programs[name] = (program, release.read(f"{INSIDE}/{name}.libretro.framework/Info.plist"))
        size = sum(put(app, f"{name}.libretro", program, about) for name, (program, about) in programs.items())
        print(f"[Consoles] {len(programs)} emulators in {app.name}, {size / 1e6:.0f} MB")
        # The others stay if this one can't be had.
        try:
            print(f"[Consoles] The 3DS's too, {add_3ds(app, release) / 1e6:.0f} MB")
        except (Exception, SystemExit) as problem:
            print(f"THE 3DS IS NOT IN THIS APP: {problem}")


if __name__ == "__main__":
    sys.exit(main())
