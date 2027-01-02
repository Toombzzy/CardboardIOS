# Known issues

## Both platforms

### Hands leave the camera's view

The hands are tracked in the rear camera's image, which covers about 68° across and only 42° up
and down (±21°). A hand reaching for something, or carrying it, often leaves the frame, usually
at a side edge: in one test on the iPhone, 4 of 8 cube drags ended that way. A carried cube stays
where it was while the hand is out of view, rather than dropping.

In 6DoF a soft light shows at the side of the view the hand is about to leave by, and for 1.5 s
after it's lost the search looks closely where it was last seen.

For the same reason nothing is poked with a fingertip: anything within reach would have to sit
inside that narrow cone, which was too cramped to use.

### Hands very close to the camera

At about 15 cm the camera sees a window only about 11 cm tall, so the hand only partly fits and
the hand model's 3D shape collapses on most results (up to 140 of 150 in five seconds). The hand's
depth there comes from the last shape that fit.

### Passthrough is only as deep as the depth behind it

There's one camera. On an iPhone with LiDAR its image is drawn at the depth measured for each part
of it, so each eye sees it from its own place. It's one unbroken sheet (`PictureSheet`), so every part of the image is
drawn exactly once: nothing shows twice, and what only one eye would see, just past the edge of something near, is
the background beside it stretched, in a strip a few pixels of the sensor wide. The eyes look from where the camera is, so what's
very near is a little larger than it is: a hand at 40 cm by a sixth (*Real viewpoint* in the settings gives its real size, and bends more). Looking past a hand at something far, the hand itself is doubled, as in life.

Without LiDAR the image is the same in both eyes, drawn at one distance. It gives no sense of
depth, and how far the hand is from a virtual object can't be judged by eye. A cube turns cyan
when a pinch would grab it, to make up for that.

### Surfaces found after the floor are missed

Surface detection runs until the floor is found and a few seconds more, then stops to leave the
CPU to the hand models. The Cube Sandbox scans the whole room instead, until it finds nothing new;
elsewhere, a table first looked at later isn't a surface until 6DoF starts again.
ARKit took about 45 s to find its first surface in one plain room; ARCore can take minutes.

### Hand size, and so hand depth, is estimated

A hand's distance, joint positions and pinch gap all scale with the size assumed for the palm.

- **iPhone Pro**: LiDAR depth teaches the palm size, from hands 25–70 cm away with a close fit.
  At 30 cm a hand then read 30.5 cm against a ruler. The size learned varies by about ±6% between
  runs with how the hand is held, and LiDAR isn't used directly under 25 cm: at 15 cm it read 7–11%
  off, long in some runs and short in others.
- **Android**: there's no depth sensor, so the palm size comes from the hand model's own
  estimates. On the iPhone, before LiDAR taught it, the palm size left hands 8–12% nearer than a
  ruler said.

### Stray hand detections far away

The palm detector sometimes finds "hands" 0.9–1.7 m away. A hand first found beyond 80 cm is
ignored, since it can't be the user's; one being followed may go farther, since a real hand at
full stretch can. A real hand that first comes into view beyond 80 cm isn't picked up until it's
nearer.

### A missed grab can place a cube

A pinch that doesn't grab clicks whatever the head is looking at, and on a surface that places a
cube. No cube is placed within 15 cm of another, which stops most of these, but a missed grab
farther out still places one.

### Launch options need a launch from the Mac

They're passed by the scripts (intent extras on Android, environment variables on iOS), so opening
the app from the phone's home screen uses the defaults.

### Hands over windows, and things among furniture, haven't been tried on the phone

`HandCover` draws the camera's own picture of the hand once more over a window, at the same place, and `RealThings.hlsl` hides virtual things behind real ones; both find the outline by the depth
and the picture's colors together. Drawn and traced side by side (`NearEdgeTests`), the hand is in place in both eyes, with a noisy sensor too. A sleeve or hand of the
window's surroundings' color, or a dark room, may still give a rough outline: *Spatial* in the settings turns each off. The hand only covers windows while it's tracked, and menus always stay in front.

### The clean model of a scanned room has been tried on one real room

`RoomModel` finds the large flat surfaces of a scan, cuts the space up along them, and decides for each piece whether it's inside the room, so walls, floor and roof close and share their corners. What stands in the room is
closed and rounded apart from that. It's made the first time the room is loaded, off the main thread, and kept beside the scan; if the room can't be made out, `RoomTidy`'s copy is used. On the one real scan it was tried
on, on a PC, it took 5 seconds, left no open edge in the walls, and the scan was 2.3 cm from it in the middle and under 10 cm for nine tenths; cluttered
corners and thin beams are still lumpy. How long an iPhone takes is in `session.log`, on the `[Room] Built the room anew` line. Lining up (`RoomFinder`) reads the scan as it was measured: don't give it the model.

### Tables are guessed whole from what was seen of them

`RoomTops` finds level tops by their height and makes them a rectangle, an oval or what was seen without its holes, if at least about two thirds of that was scanned. A glass table, or one so shiny that the scanner gets
next to nothing back, still isn't there: put a cloth on it while scanning. How much of the tops was scanned is on the `[Room] Built the room anew` line.

### The pets

Bramble works on a phone. The walk it has now, where each paw stays where it's set down until it's lifted, was only tried in the editor, as was its stepping back from walls. Without a scanned room it only knows the surfaces AR finds, which are often only the floor and a table.

Thistle was only tried in the editor: ten minutes in a made-up room, through nothing, and five with the cat. Its feathers are solid sheets with one layer, so it should cost far less than fur, but what it costs on an iPhone isn't known.
It checks its way through the air against the room's scan, so what isn't in the scan, such as a lamp or a mirror, it flies through.

If one of them can't be made, its face says "Couldn't come: pick again", and the log says why once: `[Pets] Thistle couldn't come: …`.

## iPhone 15 Pro

### It runs at 60 fps, as 120 didn't hold with hand tracking or a hot phone

The app is held at 60 fps (`StereoRig.k_FrameRate`), and iOS's critical thermal state still lowers that to 30. What follows was measured
when it aimed for 120. It rendered at 120 fps, in stereo and in 6DoF, but running the hand models needs 7–31 ms of
main-thread time a frame, more than the 8.3 ms a 120 Hz frame allows, so with a hand in view it
runs at 52–103 fps. Heat matters too: Unity's iOS player lowers the frame rate by itself when
the thermal state gets serious or critical, to 60 and 30 fps as this project sets it. From a
cooled phone, the Cube Sandbox reached iOS's "fair" thermal state in about 3½ minutes; a phone
already warm from testing reached "serious" in about 70 s. The `[Thermal]` log lines time each
change, and say when a run didn't start cold.

These numbers are from before the landmark model moved to the Neural Engine, which hasn't been measured on the phone
yet: compare the `[Hands] Landmarker on the Neural Engine` and `[Frames]` log lines with a run with `handCpu 1`.

### Mario 64 can't be started twice

The game keeps its state for as long as the app is open, so closing its window only pauses it. If it ever
stops with an error, the whole app has to be closed and opened again. Playing online and rumble are left out.

### Console games haven't been tried on the phone

The loader was run on a computer with the Nintendo DS, Game Boy Advance, Game Boy and NES emulators; the others, DS touch and saves
weren't. An iPhone doesn't let emulators make code as they run, so Nintendo DS and PlayStation games may be too slow there.
Every ten seconds the log's `[Games]` line says how many pictures a second the game makes and how long each takes. More than 16 ms each
is an emulator too slow for the phone at that moment; less, with its sound drawn out, is the app being late. The sound then keeps more
ready after every gap, and is slowed evenly when the game is.

### Nintendo 3DS games may still stutter

They're the heaviest: the emulator, Azahar, draws with the graphics chip through MoltenVK while the app does too, and the loader's part in that
was only tried against a stand-in before. Mario Kart 7 plays, sounds right and saves on the iPhone, but froze for moments, most likely each time
it first needed another small drawing program. Those are now built beside the game, and what they'd draw is left out until they're ready, so things may
pop in late the first time. That hasn't been confirmed on the phone yet. With it open a log had the whole app at 19 fps and the graphics at 35-49 ms, though
the app was stuck at 30 before it too. So it starts at twice the console's sharpness now instead of three times, and a game that's too slow is made lighter as
it's played (`Ease` in `CardboardXRConsoles.cpp`): less sharp when it waits for the graphics chip, else with a slower 3DS processor, down to half, which is kept only if it helped.
That may make a game that needs all of it move slower. `[Games]` in the log says which it was. None of that has been on the phone. Its 3D is off, and so are motion controls. If the
emulator stops with an error, the app has to be opened again before another 3DS game.

### A hot phone halves the camera

From iOS's "serious" heat on, AR gave 30 pictures a second instead of 60, each 80 ms old instead of 45 (log of 2027-01-01, hot after a minute and a half). The room then follows the head less
closely, which looks like shifting. Nothing in the app can ask for more, so what it does is work less: hands are looked for 10 times a second while a game is played with a controller
(`HandTracker.k_PlayingInterval`), a room that isn't found is looked for once a minute in the end, a 3DS game that only just keeps up gets lighter within half a minute, and the recorder copies
its pictures away from the main thread.

### YouTube beside a game

Each picture for the window was drawn on a canvas first, 27 ms of the page's time, and the window got 12 to 22 a second. `eyes.txt` now gives the encoder the video's own pictures, in the video's
size, and the decoder makes them the window's. It goes back to drawing them for captions, and for good if the phone won't. `[YouTube] The video itself for the window` in the log says it works.

### Walking into a room that wasn't scanned

It seems to fit the scan somewhere else every few seconds, and the windows went along seven times in half a minute. Each time takes twice as many comparisons that agree now (`RoomFix`).

### Bramble up close

Ten blended layers of fur, each lit and shadowed for every pixel, took 60 to 130 ms a picture when the cat was near (two logs of 2027-01-01): 26 pictures a second and black flashes. The light is
worked out at the skin's points now, and there are eight layers at most. On a PC that's about half the time; what it is on the iPhone isn't known yet. `FurBudget` takes layers away within a
tenth of a second when pictures come late. `[Pets] Bramble: room for … layers of fur` in the log says how many it got, and `[Camera] … pictures came out dark` whether any flash is the camera's own.

### Tables and chairs in a scan

ARKit's shape of a room leaves out much of thin, dark or shiny tops and of seats. While scanning, `RoomLevels` also collects what faces up in LiDAR's own depth images, and adds what was seen
at least four times and isn't in the scan. Tried with made-up depth images only. A scan of only a part of a room is no longer closed into a tiny one: if less than 70% of it fits in the model,
it's made flat as it is, with its tables whole (`RoomModel.WithTops`). Rooms saved before have to be scanned again for the tables; the rest is built anew by itself.

### Steam games stutter on a slow connection

Streaming works on the iPhone (2027-01-01), at 60 frames a second in the app throughout. What stuttered was the picture, for three reasons the log of that day showed:

- The newest picture was always shown at once, so of 60 that came 3 to 7 were skipped every second and as many repeated. They're now shown as far apart as the PC took them, a frame or two later
  (`TakeDue` in `Native/Steam/stream.m`). In a simulation that leaves 0 to 4 jerks a minute of hundreds, for 15 to 25 ms more delay; on a really bad connection about 60 a minute are left. Not tried on the phone yet.
- 30 Mb was more than the connection carried, which was 18 at most: 11 to 30 whole pictures a second were left in busy scenes. With more than a tenth lost for 15 seconds it now goes to the next easier quality by itself.
- Each press of the quality button started the stream again at once, and the PC refused when it was pressed several times in a row. It waits for the last press now.

`[Steam]` in `session.log` says every ten seconds how many pictures came, were shown and were lost, and whether the PC or the network was late with them. If it's the PC, the game itself doesn't make 60.
moonlight-common-c never fills in its own counts of packets lost and made good for the picture, so lost pictures are counted by their numbers. `Blocked` has the library's stage in front of its error
number (`LiGetStageName`): 400000 and up is the handshake, 800000 and up the ports for the picture and the controls.

### A Steam game that doesn't take the controller

The Quarry didn't take the Joy-Cons where another game did (2027-01-01). It was Steam's own setting for that game, on the PC: in Steam, right-click the game, Properties, Controller, and change Steam Input there. If that isn't it,
*Xbox pad* in the window unplugs the PC's controller and plugs in a PlayStation one instead, and back.

### How the PC's picture is read

The chip gives pictures as BGRA, which needs no shader of its own; reading its two planes directly would save it a little work.

iOS normally stops an app from opening plain `http` and certificates nobody vouches for. Sunshine uses both, at an address only the user knows, so that's switched off for the app
(`NSAllowsArbitraryLoads`), as Moonlight does. Sites in the app's web windows still have their certificates checked, and for the PC the app checks that it has the very key it was paired with.

### The dot seen double

Over a bare wall nothing said how far away the dot should be, and it stayed as far as the last window. It goes by LiDAR there now (`RoomAhead`).

### A sign the font doesn't have once froze the picture

A video's title with a pair of scissors in it stopped the app for half a second as the palm menu opened with it (2026-12-31): TextMesh Pro looks for such a sign in every other font it
has. `M3Readable` leaves them out of every text that `M3.Text` makes, so emoji and letters Roboto lacks, such as Japanese ones, don't show. A title with nothing left is called by its app's name.

### Frames that come a little late once locked it at 30 fps

With `QualitySettings.maxQueuedFrames` at 1, Unity gives its Metal display link a latency of one frame. A frame that misses that takes two, and the iPhone then slows its graphics chip
until the work just fits in 33 ms, so it stays there: 7–10 ms of graphics read as 22–26 ms at the same picture, on a cool phone. It ended when the phone got hot, as Unity then goes over
to its older display link. `FramePace` allows a second frame when that happens, then draws the eyes smaller, never under one pixel for each of the screen's, and undoes both later. When a Bluetooth device comes or goes it allows a second frame for 4 s, since the picture once stopped for a second, twice, as a Joy-Con connected (untested on the phone; look for `[Stereo] Controller`, `Headphones` or `Restarted` in the log).
`[Stereo] Keeping 60 fps` in `session.log` says when. Written from one log, and not measured on the phone yet.

### The camera's picture flashed dark and bright in a dim room

5 ms images (30% *Motion blur*) under lamps on the mains catch them bright or nearly out, all the time, and the limit was also lifted and set again 31 times in 18 minutes. What the camera
says it needs at 5 ms is several times what it says at 33 ms for the same room, so don't compare the two. `ExposureLimit` only uses whole flickers, except in daylight, and remembers what didn't do.
The `[Camera]` lines say the limit and how often the brightness swung: many swings with a limit of 10 ms or more would mean another cause. Not tried on the phone yet.

### The iPhone's notifications can't be shown in the app

iOS doesn't let an app read other apps' notifications. The *Notification Forwarding* of iOS 26.3 is for other makers' accessories.

### AR Foundation's depth texture breaks after one image without depth

`AROcclusionManager.TryGetEnvironmentDepthTexture` (6.x) destroys its texture before it finds that an image came without depth, and throws ever after. On the
iPhone that stopped the camera's picture for good, seconds after the start, and left the start cover up for its full 16 seconds. `DepthTexture` is used instead: don't go back.

### Ultra camera quality hasn't been measured on the phone

Whether ARKit offers a larger 4:3 picture at 60 a second isn't known; the `[Camera]` line in `session.log` says which it runs. If it doesn't, Ultra is only the finer
filter and the larger eyes. It costs more of the graphics chip: if frames are missed or the phone gets hot, go back to High.

## Pixel 9 Pro

### The display drops to 60 Hz while the camera runs

Android holds the display at 60 Hz whenever the camera is in use, and the app can't override it,
so 6DoF, passthrough and hand tracking all run at 60 fps.

### Some screen taps freeze the view for 75–85 ms

About one in eight real finger taps (including a viewer's button) holds up the next frame for
75–85 ms, which shows as a visible hitch in the viewer. The app's own work stays at 3–6 ms per
frame. The time is spent waiting for the display.

What's known:

- Each freeze lines up with the display driver switching its TE2 rate (`hwc-display`
  `DisplayTe2Manager::setTe2Rate` writes 30 Hz, then 120 Hz within ~25 ms).
- The driver's TE2 is in its "changeable" mode (`adb shell dumpsys SurfaceFlinger`), because a
  system client keeps the proximity sensor active. In that mode it follows the display's refresh
  rate, so the pairs suggest the display drops briefly to its 30 Hz idle rate.
- Taps injected with `adb shell input tap` don't trigger it. Only physical touches do.
- No effect: turning off `Window.setFrameRateBoostOnTouchEnabled` and
  `setFrameRatePowerSavingsBalanced`, or turning on the proximity sensor from the app.
- The 120 Hz display mode on a 240 Hz vsync (what `DisplayRefreshRate` picks) avoids the same stall
  when there's no touch. The default 120 Hz mode stalled every 5–25 seconds.

Next step if it matters: record a perfetto trace during real taps to see what drops the refresh
rate.
