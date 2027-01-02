# CardboardXR

A Unity phone app for Google Cardboard-style viewers: split-screen stereo with lens distortion,
plus what classic Cardboard never had — 6DoF head tracking from ARCore or ARKit, a camera
passthrough view, detected surfaces with anchored objects, and hand tracking from the phone's rear
camera with pinch, grab and a pointing ray.

Tested on a **Pixel 9 Pro** (Android, ARCore) and an **iPhone 15 Pro** (iOS, ARKit, with LiDAR).

## Video and viewer

**Watch the video** about the project on YouTube:

[![CardboardXR on YouTube](https://img.youtube.com/vi/XtNmiTohUcs/maxresdefault.jpg)](https://youtu.be/XtNmiTohUcs)

**Print the viewer**: the 3D print files for a mobile VR viewer made for modern smartphones are on
MakerWorld: [Mobile VR viewer for modern smartphones](https://makerworld.com/en/models/3511377-mobile-vr-viewer-for-modern-smartphones).
To make the viewer's phone door fit your phone, enter its dimensions in the
[phone door generator](https://brenpoly.github.io/CardboardXR/door-generator/). It makes the 3MF and
STL files in your browser.

## Interactive pages

Three interactive pages go with the project. Click an image to open it.

**From Cardboard to VR glasses**: every headset since 2013, by launch price or form factor, and
where phone VR fell away.

[![The headset timeline: every VR headset from 2013 to 2027 plotted by launch price](docs/images/timeline.png)](https://brenpoly.github.io/CardboardXR/)

**Inside the iPhone build**: how the hardware, Apple's and Unity's frameworks and the app fit
together, layer by layer.

[![The iPhone build's architecture: sensors and camera through ARKit and the AI runtime to head, hand and room tracking, rendering and heat control](docs/images/architecture.png)](https://brenpoly.github.io/CardboardXR/iphone-architecture.html)

**Phone door generator**: enter your phone's dimensions and download a phone door for the
3D-printed viewer that fits it, as 3MF or STL files.

[![The phone door generator: a form for the phone's dimensions beside a 3D preview of the door with its orange TPU corner locators](docs/images/door-generator.png)](https://brenpoly.github.io/CardboardXR/door-generator/)

The pages are in `docs/`, served by GitHub Pages.

## Install

For Android, download the APK from [Releases](https://github.com/brenpoly/CardboardXR/releases) on
an ARCore phone (Android 10 or later, 64-bit, with Vulkan) and open it. Android asks you to allow
installing apps from your browser or file manager. For iOS there's no download yet: build it from
source, below.

## Requirements

- Unity **6000.6.8f1** with the Android and iOS build modules. The scripts expect it where Unity
  Hub puts it; for another location, set `UNITY=/path/to/Unity.app/Contents/MacOS/Unity`
- For Android: `adb` on your `PATH` (it's in `~/Library/Android/sdk/platform-tools`)
- For iOS: full Xcode, signed into an Apple ID (a free personal team is enough)

Close the project in the Editor before running any script: they build in batch mode, which needs
the project lock.

## Build and run

Each script builds the app, installs it, launches it and prints the start of the
session log.

```sh
zsh Tools/build_and_run.sh                                   # Android
zsh Tools/ios_build_and_run.sh                               # iOS
zsh Tools/ios_build_and_run.sh --xcode                       # iOS, reusing the last Unity export
zsh Tools/ios_launch.sh                                      # iOS, relaunch without rebuilding
```

Builds are release builds. For a development build (debuggable, with the Unity Profiler able to
connect over the local network), set `CARDBOARDXR_DEVELOPMENT=1`. The app id is
`com.brenpoly.cardboardxr` on Android and `com.brenpoly.extrudedreality` on iOS. An iOS bundle id
belongs to the Apple team that first signed it, so to build for your own iPhone pick your own, the
same way for every script:

```sh
CARDBOARDXR_BUNDLE_ID=com.example.cardboardxr zsh Tools/ios_build_and_run.sh
```

The Android script also runs the EditMode tests first. On iOS, the first install needs Developer
Mode on the phone (Settings > Privacy & Security, which only appears after a first install attempt)
and trusting the developer (Settings > General > VPN & Device Management). The phone must be
unlocked to launch; a build takes about five minutes, so if it auto-locks in the meantime, unlock
it and run `ios_launch.sh`.

### Releases

`Tools/release_android.sh 1.2.3` builds a release APK from a fresh clone of the public repository
(so it holds only the placeholder videos), signs it with your release keystore, checks the signature
and contents, and makes a draft GitHub release with it to review and publish. The script's header
says where the keystore and its password go.

`CARDBOARDXR_TEAM_ID=ABCDE12345 zsh Tools/release_ios.sh 1.2.3` does the same for TestFlight: it
builds from a fresh clone, checks the app icon, the videos and the Info.plist, and archives the app
signed by your Apple team (the 10-character id under Membership details on developer.apple.com).
The archive opens in Xcode's Organizer, where Distribute App uploads it. App Store Connect takes
each build number once: the build number follows the version (1.2.3 is build 10203), so to upload
another build of the same version add `CARDBOARDXR_BUILD=2` (build 10203.2).

The repository has no app icon; builds without one get Unity's. To give yours one, save a square
1024 px PNG with no transparency as `Assets/_Project/Branding/AppIcon.png`, and optionally
`AppIcon-Dark.png` (transparent background) and `AppIcon-Tinted.png` (grayscale on black) beside it
for the iPhone's dark and tinted icons. Android builds make an adaptive icon from `AppIcon.png`, which
launchers crop to a circle or their own shape, so keep its subject clear of the corners. Git ignores
that folder, and the release scripts copy the icon into their clones. App Store Connect refuses an
upload without the icon.

### Launch options

Development overrides, given the same way on both platforms after the script's own arguments:

```sh
zsh Tools/build_and_run.sh --ei dof 3 --ei mono 1
zsh Tools/ios_launch.sh --ei dof 3 --ei mono 1
```

On Android they're intent extras; on iOS they reach the app as environment variables
(`CARDBOARDXR_<name>`). Either way they only apply to a launch from the Mac, not one from the
phone's home screen. The app logs the options it received at startup (`[Stereo] Launch options`).

| Option | Effect |
|---|---|
| `demo N` | Start in demo N (its index in `Assets/_Project/Demos/DemoCatalog.asset`, from 0) instead of the lobby |
| `pinch 0` | Pinch-to-click off in 3DoF, for measuring its heat (it's otherwise always on) |
| `dof 3` | Start the lobby in 3DoF, with no room scan (it starts in 6DoF passthrough otherwise) |
| `passthrough 1` | Start with the camera passthrough view |
| `mono 1` | One full-screen view with no lens distortion, for use without a viewer |
| `boundaryCm N` | Turn on the boundary warning: in VR, a grid on real surfaces within N cm |
| `arView 1` | Debug view: the AR camera full screen with every detected surface drawn (forces 6DoF) |
| `renderScale N` | Eye texture resolution in percent of the screen's in the middle of the lens (default 140) |
| `msaa N` | Anti-aliasing samples: 1, 2, 4 or 8 (default 2) |
| `handHz N` | Run the hand landmark model at most N times a second (default 0: every camera image) |
| `predictionMs N` | How far ahead head rotation is predicted, in ms (default 30) |
| `tracker 1` | Head rotation from Android's game rotation vector instead of the app's own sensor fusion |
| `nativeImu 0` | Android: read the sensors through the Input System instead of the native plugin |
| `imuPosition 0` | Leave the accelerometer out of 6DoF position, for comparison |
| `handCpu 1` | Keep the hand landmark model on the CPU on iOS, to compare with the Neural Engine |
| `handAxes 1..8` | Override how the camera image's axes lie on screen, for hand tracking |
| `pinchStudy 1` | A prompted run that logs pinch measurements, for tuning pinch detection |
| `uiScale N` | Size of the Material UI in percent of Android XR's dp sizes (default 160, for phone viewers' lower resolution) |
| `brightness N` | Screen brightness while the app is in front, in percent (default 90; 0 leaves it alone) |
| `libraryRows N` | Rows of apps on each page of the app library, 1 to 4 (default 1), four apps to a row |

## Using the app

- **The screen's gear button**, top right, opens a small menu: *Set viewer* scans a viewer's QR
  code; *Phone view* / *Viewer view* switches between the viewer's split-screen view and a single
  full-screen phone view; *Open settings* opens the settings panel; *Reset settings* puts every
  setting in its menu back to normal.
- **The app library**, above the settings panel, has a big tile for each app, the video and music ones first: look at
  one to see what it is, and pinch or tap to open it as a window beside the library, which stays open for the next. It shows a row of four apps; arrows on either side turn the page. The first apps, such as Cube Sandbox and Portal, are together in the *Originals* folder. The round *Games* button below them shows all your own games instead, Mario 64 among them, each a tile that opens straight into the game; press it again for the apps. The time and the phone's battery are at the top. *Apps*
  on the settings panel shows and hides it. The lobby is a checkerboard room
  to start from, and opens with the library showing. As the app starts, the lobby is in 6DoF
  passthrough and first scans your room: look around at the floor and any tables until it says it's
  done (or tap *Skip*), so the demos start with tracking running and surfaces found. Each demo switches on what it needs (6DoF,
  passthrough, hands) and closing the last puts back what you had.
- **Windows**: every app opens in a window as large as the app library, with its buttons in a bar under it. Any number can be open, side by side in a curve around you, level with each other and each facing you. One is in use; the others are
  fainter and only update about once a second (paint and playing videos go on as they are). Look at another for a second and a half, or pinch
  on it, to move on to it. The grey circles above a window's top right corner make it
  full screen, or put it back, and, to the left of that, close it. An app that is playing something also has one with a line, which puts its window away while it goes on: the line in the palm menu brings it back. While the app library or settings menu shows, windows are to either side of it; close it with its X and
  the windows slide together where it was. So do those left when you close one. A window you've moved yourself stays where you put it. The padlock keeps a window exactly where it is: red, no pinch moves it, and in 6DoF it stays at its spot in the room when you recenter too. Pinch the padlock again to free it. The small right angle just off a window's top left corner makes it larger or smaller: look at it, pinch and pull; the circular arrow beside the padlock puts the usual size back. The loudspeaker beside it is for that window's sound alone: games and your own videos get a slider, so a game can be quieter than a video beside it, while YouTube, Netflix, Crunchyroll, Spotify and Safari are only turned off or on, since an iPhone doesn't let an app say how loud a web page is. Large windows and the menu have a soft dark line right under them; *Window shadows* on the Picture page turns it off. Windows and menus are a dark, see-through grey; *Window opacity* there makes them more solid or more see-through. An Orb Rush round, a video in *Surround*, *Walk in* in My Room and
  a room scan take the whole view, and hide the windows until they end. So does a YouTube video on the *Big screen* or in *Theatre*, unless the camera's view is behind it.
  Windows open about 2.6 m away, close together and each turned to you. Once your scanned room is recognized, they go toward the middle of it if that's roughly ahead of you, and never behind a wall.
  Three apps run at once, and go on while you use another. Open a fourth and the one you used longest ago rests: a dulled picture of it stays
  in its place, and looking at that for 1.5 seconds, or pinching it, brings it back where it was. A game goes on after 0.8 seconds, also from behind the settings panel, which then closes. *Open apps* on the settings panel shows a small menu close to
  you with a little square picture of each open app: pinch the red X at its corner to close it, or the picture to go to it.
  While you're inside a 360 video, on YouTube or in the 360 Video app, everything else stops, and goes on when you're out of it.
- **Input is gaze and pinch everywhere**: look at something and pinch in front of the camera to
  click it. A screen tap works too. The reticle turns light blue once a pinch would count: the camera has to see your own hand
  within reach, with the thumb and index finger apart first, so feet and other people's hands don't press anything.
  In 6DoF demos, hand tracking does it (and picks things up); in 3DoF, a lighter detector that only
  watches for pinches, from a plain camera feed, and slows down while no hand is in view.
  Every pinch goes through one order (`PinchRouter`): the palm's settings gear, then a button under
  the gaze, then the demo's own use (painting, hitting orbs), then picking up, then a plain click.
  If you rest your gaze on a button with no hand in the camera's view, a hint under the reticle says
  to raise it.
- **360 Video** plays 360 and VR180 videos, 2D or 3D, in 3DoF or 6DoF, whichever is on. A video plays in its window, where turning your head looks around in it; *Surround* puts it
  all around you, and there a pinch on the video brings up the controls. Two
  small test clips are bundled. To bundle your own in local builds, put them in a `360` folder
  beside the project (or set `CARDBOARDXR_VIDEOS`): the build scripts copy them into
  `Assets/StreamingAssets`, which git ignores apart from the test clips. Or add your own to the app's `Videos` folder on the phone: on
  Android `adb push video.mp4 /storage/emulated/0/Android/data/com.brenpoly.cardboardxr/files/Videos`;
  on iPhone, Finder's Files tab for the phone, then CardboardXR > Videos. Tags in the name set the
  format (`_360`, `_180`, `_sbs`, `_tb`, `_mono`). For Google Drive, put share links in
  `videos.txt` in that folder, one per line; each downloads on first play.
- **3Dpencil** draws in the air with your hand, like Tilt Brush, starting in passthrough
  so you draw in your own room: pinch to draw, also in front of the tool window, and look at one of its buttons and pinch
  to pick a color, pencil (Pencil, Ink, Paint, Metal, Glow; all but the last take light like real things, and get thinner where your hand is quick) and size, or to undo, reset (press twice), or switch
  between passthrough and VR. This window only moves by the bar under it. The menu closes as it opens, and you can draw beside the menu too.
- **Orb Rush** is a one-handed game: orbs fly toward you and you hit them with your
  hand as they reach their rings. Face the way you want to play and press Start; Pause (on the
  score line above the track) resumes, restarts or quits a round. The best score is kept.
- **Portal** opens a doorway on your floor (look at it and pinch) with a night world beyond it.
  Walk through the frame, off the cable, and the world surrounds you, with your room showing
  through the door behind; walk back through to return. It's in passthrough, so all of it is flat.
- **Your room, remembered** (iPhone): *Scan my room* in the phone's gear menu, or in *My Room* in the app library, shows the room through the
  camera while you walk around it, phone in hand, and saves it once it's known well enough. The next time 6DoF starts
  there, the app recognizes the room and puts the screens you moved back where you left them. If it doesn't
  within 3 seconds (15 without LiDAR), it tracks normally, and with LiDAR goes on comparing what it sees with the shape of every room you've scanned.
  The scan works unseen under every app that runs in 6DoF: cubes, portals and paint you leave are held by it once they've
  been at rest for a moment. In a known room it checks its place against the scan each second, and puts any drift right while your head moves. *My room* in the same menu has Rescan and Delete room. The scan stays on the
  phone, in a hidden folder that isn't in Files or in backups.
  With LiDAR it also saves the room's shape, which is only measured during the scan. Once the room is recognized, things
  collide with the real walls and furniture, and passthrough can hide what's behind them (*Hide behind furniture*, off by default).
- **My Room** (iPhone with LiDAR): your scanned room in VR, at its real size and, once it's recognized, lined up with
  the real one, so you can walk around in it: press *Walk in*. Its window opens by itself after a scan, and is in the app library. It says so when it isn't lined up. It only knows the room as it was scanned: watch out for
  anything moved since, and for people and pets.
  The first time a scan is opened, the phone builds a clean model of it: flat walls, floor and roof that share their corners, with holes filled, and the furniture closed and rounded off. Large holes it can't be sure
  about are marked in orange once you walk in, with *Fill* and *Leave open* on a card beside each. Virtual things stand on that model too, while lining up still goes by the scan itself.
- **Pets** (6DoF) live in your room. Pick a face in its window to bring one in, and pick it again to send it home; its ring is lit while it's with you. *Call them over* makes those that are there come.
  They go on wherever you look, and know their way around best in a room you've scanned. Hold your hand to one and it closes its eyes.
  - **Bramble** is a gray and white cat: it walks around, jumps onto the sofa or a table and down again, washes, naps, and comes to sit in front of you every minute or two.
  - **Thistle** is an African grey parrot, as large as a real one: it flies from perch to perch, around you or to you, likes to sit high up, sees to its feathers, stretches a wing, naps on one leg, and flies off when the cat comes too near.
- **Volume by hand** (iPhone, in 6DoF): hold a thumbs up for a moment, then turn it. Upright is full volume, and a quarter
  turn to the left is silent. Keep still at the volume you want and it settles, and stays while you take your hand away; turn your thumb clearly and it
  follows again. It stops when you open your hand or take it away. A wheel beside your hand shows the phone's volume. *Thumbs up volume* on the Controls page turns it off.
- **Photos and screenshots by hand** (iPhone, in 6DoF, with *Second hand model* on): hold still for about half a second with both hands in view. Two C shapes facing each
  other, thumbs below, take a photo with the phone's camera. Two L shapes, thumb and index finger, with one hand upside down so they make a rectangle, take a
  screenshot, with both eyes' pictures as on the phone's screen. You hear a shutter, and both go to your photos: iOS asks once if it may add to them, so allow that with the phone in your hand. Protected videos, like
  Crunchyroll's, stay black in a screenshot. *Photo gestures* on the Controls page turns both off.
- **Stop a gesture** (6DoF): open your hand with its back to you. While you hold it so, nothing it does counts.
- **The settings panel**, in every scene: hold a hand up with its palm toward you and a gear button
  appears between your thumb and index finger; pinch to open the panel in front of you. It has
  *Apps* (the app library), *Settings* (below), *Recenter* and *Scan Room* (in 6DoF: lines a room you scanned before up with the real one at once, and scans again, or ends a scan; with LiDAR the room's shape shows faintly meanwhile, in waves that run out from you), *Lobby*, which closes the apps, and the toggle *Passthrough*. These menus are liquid glass, which bends what the camera sees at its edges. It stays
  where it opened when you turn, and comes along when you walk. To move it, or any other panel, look at an
  empty part of it, pinch and drag. The two arrows above a window (at the ends of a Short's buttons) move it straight up or down, and nothing else. A window's bar does too, anywhere between its buttons and just around it: the short line under it lights up when you're on it. The *X* below it closes it. Look at a button and tap the screen, or
  pinch. Holding a tap recenters.
- **The settings menu** (*Settings* on the panel) has ten pages, in a list that scrolls as the settings beside it do: pinch and move your hand up or down, or press the small arrows. There, a pinch presses a button as you let go. The small round button off its top right corner films what you see (*Recording clips*, below). *Lenses*: *Zoom* (the viewer's lens distance: lower it if everything looks zoomed in), lens
  spacing, picture height and lens correction, starting from the viewer's own numbers. *Camera*: *Camera quality* (Performance, Low, Medium, High or Ultra: High is the usual; Ultra takes the largest picture the camera gives at 60 a second, reads it by a finer filter and draws the eyes larger, and warms the phone more),
  *Motion blur* (how long the camera may take over each image: lower is sharper as you move, it's kept in daylight, and by lamp light the camera takes one whole flicker of the lamps, or two or three in a dark room, so the picture doesn't flash; needs iOS 16),
  how far its live picture reaches (*Live picture size*), and where the camera sits from your eyes. *Spatial*, how virtual things and the real room meet: *Real room depth* (the
  camera's view in true 3D, on iPhones with LiDAR), *Hands over windows* (your real hand shows in front of a window it's in front of), *Real in front* (hands and furniture cover the virtual
  things behind them), *Push with your hand*, *Shadows under things*, *Tidy room shape* (the clean model of your scanned room, for things to stand on and for *My Room*; the room is still recognized by the scan itself; *Tidy copy* in *My Room* shows it over the real one, then the raw scan), the wall warning and *Hide behind furniture*. What's off there costs nothing. *Edges*: how
  far each eye sees outward, inward, up and down, an edge fade, *Fill in the room* (what the camera saw earlier around its
  picture; off by default, so all you see is live, with the picture's own colors fading out around it), and *Full screen size*, 60 to 150%, for videos and windows full screen. *Picture*: brightness, contrast, color, warmth, the screen's light, *Window shadows* and *Window opacity*. *Comfort*:
  3D depth, the size of menus and the pointer, distances, and the hold to recenter. *Speed*: sharpness, crispness, smoothing, hand tracking and pinch camera rates and head prediction. *Controls*: pinch sensitivity, a
  live hand check that shows when your hand and pinches are seen, your hand's joints and bones drawn over it in 6DoF
  (*Show hand joints*), the hand reminder, *Photo gestures* and how long your hand is ignored as 6DoF starts (*Hand wait*, 0 to 6 s, none unless you raise it). *Controllers*: Bluetooth controllers, below. *Room*: holding the
  view steady while your head is still (*Steady when still*; on iPhones in 6DoF the windows are locked to ARKit's own map of the room instead), *Night light* (the phone's own light, which then comes on by itself in a dark room), and how steady
  tracking has been, which `session.log` has in full on its `[Stability]` lines. Changes show at once and are saved on the phone; choosing
  another viewer resets the lens and view numbers. If a change makes the menu unreadable, take the
  phone out and use *Reset settings* in the screen's gear menu. The picture settings, apart from the
  screen's light, and the edge fade apply in the viewer view. YouTube's videos use the same settings,
  read when a video starts.
- **YouTube** (iPhone only) starts in 3DoF or 6DoF, whichever is on, in a window, with *Browse* first. *Recent* lists what you watched last;
  *Browse* shows YouTube's site: look and pinch to press, or scroll by pinching and moving your hand up or down
  (in 6DoF; the arrows work in both). *Search* opens a keyboard and *Speak* takes a search by voice, which
  asks for the microphone the first time. *By touch* shows the site full screen, for signing in. A video plays in the same window, and goes on while you use
  another. A Short opens an upright window, with its buttons at the left and how far it is underneath: pinch on it and move your hand up for the next one or down for the one before, or use *Next* and *Previous*. *Big screen* puts it on a large screen that takes the whole view, with your room behind it if that's showing, and *Theatre* puts you in a cinema (a 360 video has *Look around* instead). A video never opens either by itself. There, pinch for its buttons; pinch away from them to hide them, or, in 6DoF, hold the
  pinch for a moment, then move your hand to move the screen. In 6DoF the screen stays where it is in the room: lean in,
  walk up to it or look at it from the side. In the cinema you're on a sofa in the middle, among rows of seats, with the projector's
  box behind you and only the video and a few dim lamps for light. *Bigger* moves you a row nearer to the screen, so there's one row fewer in front, and *Smaller* a row back.
  *Cinema* among its buttons turns it on or off, and *Camera* shows your room behind it. Looking straight down for 1.5 seconds shows the floor
  through the camera until you look up. The *360* button puts a 360 video all around you, the way it was made, or back on the screen; most do so by themselves.
  Around you, *Bigger* and *Smaller* set how large people and things in it look, down to 60%, and holding a pinch and moving your hand turns the video around you, so you needn't turn all the way yourself.
  With *Show hand joints* on, your hand's skeleton shows over the video. From 3DoF the camera takes a moment longer to start.
- **Crunchyroll** (iPhone only) is Crunchyroll's own site in a window, with your own account: sign in once with *By touch*. Then look and pinch
  to press, and pinch and move your hand to scroll. An episode fills the window as it starts; *Site* goes back to its page.
  It's always the site for computers, by touch too, and links in it never open the Crunchyroll app. Its videos are
  protected, so for an episode the phone shows the page itself over the window instead of a copy, and your hand is behind it. It's bent to look
  flat through the lenses by a part of iOS that Apple doesn't document; if an episode stays black, turn off *Flat site video* on the Speed page.
- **Netflix** (iPhone only) is Netflix's own site in a window, the same way as Crunchyroll. Netflix itself only says its site plays on computers and iPads. Only one of
  the two, or Disney+, is open at a time, since each needs much of the phone's memory: opening one closes the other.
- **Disney+** (iPhone only) is Disney+'s own site in a window, the same way as Netflix, with your own account. Disney lists Safari on a Mac, which the app's page says it is, but not iPhone browsers.
  Its search has no address of its own for words, so the app opens the search page and types them there.
- **Spotify** (iPhone only) is Spotify's own site, signed in once with *By touch*. As a song starts, the window turns into a small player with the cover, and the
  site behind it isn't drawn; *Browse* goes back to it. The music goes on while you use other apps, and while it plays, the menu you open with your palm has
  a second line with the song and *Previous*, *Pause* and *Next*, and its logo, which opens the window. Videos have the same line. Closing its window stops it.
- **Safari** (iPhone only) is a window for any website: *Search* takes an address or words to search for, typed or spoken. It isn't Apple's Safari itself, so it doesn't have your bookmarks or passwords.
- **The same buttons for every video**: YouTube, Netflix, Disney+, Crunchyroll and videos in Safari have one bar, with *Big screen* and *Theatre*, and *Speak* to search by voice.
- YouTube, Crunchyroll, Netflix, Disney+, Spotify and your own videos play **one at a time**: starting one pauses the others, which stay paused. Games aren't part of it: a game goes on for 3 seconds after you look away from it, then waits until you look at it again.
- **Maps** (iPhone only) is Google Maps in a window: pinch and move your hand to pull it along, and pinch twice on a place to stand there in
  Street View, which fills your view and turns with your head. The blue lines show where there is any. There, a pinch walks on along the street the way you look;
  look down at the ground and pinch to go back to the map. Street View is flat pictures from one spot, so there's no depth in it, and leaning doesn't move you.
  Google asks every app for a key: make your own in the Google Cloud console, with the *Maps JavaScript API* on (and the *Geocoding API* for *Search* and *Speak*, which takes a place by voice). Copy it on the
  phone and press *Paste key* in the window, or put it in `google-maps-key.txt` in the app's folder in the Files app. It stays on the phone. Google bills use beyond its
  free amount to you, so set a quota. To limit the key to this app, allow the website `https://com.brenpoly.extrudedreality/*`. If Google refuses the key, the window says why and what to change, also the exact website if signing gave the app another name.
- **Mario 64** (iPhone only) is the whole game in a window, played with a Bluetooth controller; the window's full screen
  circle makes it fill your view. It needs your own copy: in the Files app, put a `.z64` file of the American version in
  *On My iPhone* > the app > *ROMs*, and it's there under *Games* in the app library. The stick moves Mario, A jumps, B punches, ZL is Z, L is L, R or ZR is R,
  the right stick is the C buttons and + is Start. Only - stays the app's: tap it to recenter, or hold it for the settings, where
  the controller works the app again. The game waits while another window or the settings are in use, and after you
  close it. Its saves are in the *Mario64* folder beside it. It's only in an app built with it: after Unity's build, on a Mac,
  `python3 Native/Mario64/build.py --app <the .app>` downloads and compiles it, as `codemagic.yaml` does. The game isn't in
  this repository and has no license, so don't publish an app with it in.
- **Console games** (iPhone only): your own, one at a time in a window, with a Bluetooth controller: Nintendo DS (`.nds`), Game Boy
  Advance, Color and Game Boy (`.gba`, `.gbc`, `.gb`), NES (`.nes`), Super Nintendo (`.sfc`, `.smc`), Mega Drive, Master System and Game
  Gear (`.md`, `.gen`, `.smd`, `.sms`, `.gg`), PlayStation (`.cue`, `.chd`, `.pbp`, `.m3u`) and PC Engine (`.pce`), and Nintendo
  3DS (`.cci`, `.3ds`, `.cxi`, `.3dsx`), which only plays decrypted copies of your own games. The first time something new is drawn it may show a moment late, as it's made ready beside the game; that's kept for the next time. *3DS sharpness* on the *Comfort* page says how finely they're drawn; a game that's too heavy lowers it by itself while it's played. Put them, unzipped, in
  *ROMs* as for Mario 64, in folders if you like, and each is a tile under *Games* in the app library, with its console's name on it. *All games* under the picture goes back there. The buttons are where they are on a Switch, + is Start and a
  tap of - is Select. On a DS or 3DS the lower screen is touched by looking at it and pinching, or with the right stick and ZR; on a 3DS that's R, since its own L and R are played with ZL and ZR, the triggers, as drifting in Mario Kart is. Pressing the
  right stick swaps the big and small screens, the circle beside the padlock changes how they lie (one smaller, the same size side by side, or one above the other), and ZL (L on a 3DS) hides the small one full screen. What a game saves by itself is kept in the *Saves*
  folder beside *ROMs*. Full screen, games and Mario 64 reach around you as far as *Game screen* on the *Comfort* page says. The emulators are RetroArch's, and Azahar for the 3DS, and are only in an
  app that `python3 Native/Consoles/build.py --app <the .app>` has put them in, as `codemagic.yaml` does. `Native/Consoles/test/play.cpp` runs
  the loader on a computer.
- **Steam** (iPhone only) is your own gaming PC, over Tailscale or your home network. The round button with its logo, beside *Games* in the app library, shows what the PC can start, as tiles like your own games: Steam Big Picture,
  the desktop or whatever else Sunshine offers. Each opens with picture and sound, in a window, filling the view or in the cinema. Joy-Cons are an Xbox controller there, by what's printed on their buttons; *Steam menu*
  is its logo button, and Home stays the app's. *Xbox pad* unplugs the PC's controller and plugs in a PlayStation one, and back, for a game that doesn't take the first. A pinch on the picture is a mouse click, and on the desktop the mouse goes where you look. *Your PC* goes back to the list, and picking something else there takes its place. Closing the window ends the picture, and what runs on the PC goes on. *Numbers* shows the frame rate, the delay, whether the PC or
  the network was late, and what got lost. A phone that iOS calls critically hot gets 720p by itself, and a connection that loses a tenth of the pictures the next easier quality. Under the list it says how quickly the PC answers, and so how games will feel. The PC needs [Sunshine](https://github.com/LizardByte/Sunshine). Until it's paired, the same page has the buttons for that, and later they're under *Your PC* there. Press *Address* and type the number Tailscale shows for the PC, or copy it on the phone and press
  *Paste*, then *Pair*, and type the PIN it shows on Sunshine's own page, under *PIN*. If something's in the way, it says what: the PC asleep, Tailscale off, Sunshine not running or the phone
  not paired. The keys are in the iOS Keychain, on this phone only, and *Forget*, pressed twice, deletes them. It's only in an app that `python3 Native/Steam/build.py --app <the .app>` has added it to, as
  `codemagic.yaml` does.
- **Bluetooth controllers** (Nintendo Joy-Cons and the Switch Pro Controller need iOS 16) work every
  menu: the arrows or a stick move a ring from button to button and A presses it, or look at a button and
  press A. Pair one in the iPhone's Settings > Bluetooth; *Settings* > *Controllers* in the app then shows
  it, its battery and which buttons are pressed. A, L, R or a trigger presses, B goes back, + opens and
  closes the settings panel, and - recenters. Home opens and closes the panel with your apps, in a game too, which waits meanwhile, unless iOS keeps that button for itself: holding - in a game opens the settings too. In a YouTube video's window, B goes back to the videos, X plays and pauses, and Y opens Theatre. In Theatre, A or + shows the buttons, which the stick then moves
  between, up to the time bar too. While they're hidden the stick skips 10 seconds left and right and resizes the screen up and down. X plays and
  pauses, and Y steps through dark, cinema and camera. In YouTube's menu the ring also goes from link to
  link on the site, X searches and Y listens. Joy-Cons can't point by being moved: iOS
  doesn't give apps their motion.
- **Surfaces** are found by the lobby's scan at launch, which runs until it finds nothing new. When
  6DoF starts again later (after switching to 3DoF, say) a shorter scan runs until the floor is found,
  to save CPU for the hand models; the Cube Sandbox scans the whole room if the lobby's didn't.
- **Placing and moving objects**: in 6DoF, look at a surface and tap or pinch to place a cube,
  which is anchored there. Your head aims and a pinch clicks; your hand, or its ray, picks cubes
  up. A cube turns cyan when a pinch would grab it. Held, it turns with your hand and knocks other
  cubes aside; open your fingers to let go or throw it. Free cubes have physics: they fall, bounce
  off each other and land on detected surfaces. If the camera loses your hand while you hold one,
  it stays where it was rather than dropping.

## Logs

Every launch writes a session log on the phone, replacing the last one (which is kept as
`session-previous.log`). The scripts print its start; to read the whole thing:

```sh
adb pull /storage/emulated/0/Android/data/com.brenpoly.cardboardxr/files/session.log   # Android
```

On iOS, `ios_launch.sh` copies it to `$TMPDIR/cardboardxr/ios-session.log`.

Lines are tagged by area: `[Pose]` head tracking, `[AR]` the AR session, `[Room]` surfaces and the
floor, `[Anchor]` placed objects, `[Hands]` hand tracking and grabs, `[Pinch]` the pinch study,
`[Passthrough]`, `[Gaze]` clicks, `[Frames]` and `[Hitch]` frame timing, `[Stereo]` setup, and
`[Tracking]` the motion sensors. Most areas log a status line every five seconds. Warnings and
errors are always kept.

## Recording clips

On the iPhone, the round button off the settings menu's top right corner films what you see: one flat, undistorted picture, 1600 by 900 at 30 a second, made on the phone's video chip so the
view stays at 60. It's red while it records. Press it again to stop, and the video goes to your photos, or to the app's folder in Files if it may not add photos. The app's own sounds are in it, but not
those of web pages (YouTube, Spotify and the other sites), nor a web video that fills the view, and protected videos stay black.

To film what one eye sees, without the lens distortion, record the phone's screen while using the
app in the viewer, then flatten one eye with `Tools/record_eye.py`:

- **iPhone**: on the Mac, QuickTime Player > File > New Movie Recording, and pick the iPhone as the
  camera (over USB). The phone writes no file, so it costs little.
- **Android**: `scrcpy --record clip.mp4` over USB, or the phone's own screen recorder.

```sh
python3 Tools/record_eye.py clip.mov --log session.log          # screen and viewer from the run's log
python3 Tools/record_eye.py clip.mov --phone iphone --fov 70    # Cardboard v1; narrower is sharper
```

It crops the left eye (`--eye right` for the other), undoes the distortion with the app's own lens
math, and writes a 1920x1080 (`--size`) H.264 clip next to the input; `--start` and `--duration`
trim it. In passthrough both eyes see the same image, so one eye is the whole experience.

## Tests

```sh
/Applications/Unity/Hub/Editor/6000.6.8f1/Unity.app/Contents/MacOS/Unity -batchmode \
    -projectPath . -runTests -testPlatform EditMode -testResults results.xml
```

EditMode tests cover the parts that don't need a device: lens distortion and viewer QR profiles,
sensor and pose fusion, the camera clock, hand geometry, pinch detection, depth sampling and palm
calibration, floor picking, passthrough, gaze pointing and anchoring. Each demo's own tests are in
its folder, under `Tests`.

## How it's built

Only one XR loader can run at a time, and AR Foundation's (ARCore, ARKit) is the one that provides
6DoF, the camera and surfaces. So the app doesn't use Google's Cardboard plugin: it renders its own
stereo views, with lens distortion ported from the Cardboard SDK.

Code is in `Assets/_Project/Scripts`, one assembly per area:

- **Stereo** — the stereo rig and lens distortion, head tracking (a gyroscope fusion corrected by
  AR poses), passthrough, surfaces, anchors, frame timing and the session log
- **Hands** — hand tracking with MediaPipe's BlazeHand models on Unity Inference Engine, placed in
  3D and fed to XR Hands and the XR Interaction Toolkit; on iOS, LiDAR depth teaches the hand's size
  On iOS, Apple's hand pose model (the Vision framework) watches the same images beside it: it finds and
  keeps the hand, moves it on sooner and has a say in pinches. *Second hand model* in the settings menu's
  Speed page turns it off, and *Hand models* on the Controls page compares the two. MediaPipe's landmark model runs on the
  Neural Engine there, through Core ML (`Tools/make_coreml_hand_model.py` makes its file), and on the CPU if that fails
- **Interaction** — gaze pointing and highlighting
- **UI** — a Material Design for XR kit (Material 3's baseline dark scheme, Roboto, Material
  Icons) sized in Android XR's dp, which every scene's UI is built from
- **Demos** — moving between the lobby and the demos, and what each demo needs from Core
- **Tracking** — sensor fusion and filters with no Unity dependencies

**The app is one Core scene with the lobby and demos loaded on top.** Core holds everything that
has to keep running across demos: the rig, head tracking, AR, hands, gaze and the settings panel. The lobby
and each demo are scenes loaded additively, several at once, and unloaded on closing; `DemoManager` opens their windows and says which is
in use, and demo scripts reach Core through `CoreServices`. Everything a demo has lives in
`Assets/_Project/Demos/<Name>/`: its scene, assets, scripts and tests, and a `DemoSetup` that
gives its entry in `DemoCatalog.asset` (its scene and what it needs) and makes its starter scene.
[ADDING_A_DEMO.md](ADDING_A_DEMO.md) explains how to make one for your own build, either by hand or
with a coding agent and the skill in `Tools/new-demo`. This repository doesn't take new demos.

**Core is generated**, not edited by hand: `Assets/Editor/ProjectBootstrap/StereoBuilder.cs`
builds `Core.unity` and its materials on every build, so changes made to them in the Editor are
lost. **The lobby and demos are edited by hand**: `DemoScenes.cs` makes the lobby and the catalog,
and each demo's setup makes its starter scene and catalog entry. Each is made only when it's
missing, and none is ever overwritten. `ProjectSetup.Apply` sets the player and XR settings for both platforms.

See [KNOWN_ISSUES.md](KNOWN_ISSUES.md) for current limitations and
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for ported code and models.

## Privacy and the network

The app works offline. The camera images used for tracking, passthrough and QR scanning are
processed on the phone and never stored or sent anywhere. It goes online only when you ask:

- **Scanning a viewer's QR code**: short links on the code are followed over HTTPS, at most five
  redirects, until they reach a Cardboard viewer URL, as Google's Cardboard apps do.
- **Google Drive videos** listed in `videos.txt`: each downloads from Google Drive on first play.

Unity's analytics, crash reporting and engine diagnostics are off. The session log stays on the
phone (in the app's own storage) and holds tracking and performance figures, nothing personal.

## License

Apache License 2.0; see [LICENSE](LICENSE). Bundled third-party code, models and fonts keep their
own licenses, listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
