# Third-party notices

## Google Cardboard SDK

Parts of `Assets/_Project/Scripts/Stereo/` are C# ports of the Cardboard SDK
(https://github.com/googlevr/cardboard), licensed under the Apache License 2.0:

- `PolynomialRadialDistortion.cs` — from `sdk/polynomial_radial_distortion.cc`
- `LensDistortion.cs` — from `sdk/lens_distortion.cc` and `sdk/distortion_mesh.cc`
- `ViewerParams.cs` — field layout from `proto/cardboard_device.proto`, Cardboard v1 values from
  `sdk/qrcode/cardboard_v1/cardboard_v1.cc`

Parts of `Assets/_Project/Scripts/Tracking/` port the SDK's head tracking, under the same license:

- `SensorFusionEkf.cs` — from `sdk/sensors/sensor_fusion_ekf.cc`
- `GyroscopeBiasEstimator.cs` — from `sdk/sensors/gyroscope_bias_estimator.cc`
- `SensorFilters.cs` — from `sdk/sensors/lowpass_filter.cc`, `mean_filter.cc`, `median_filter.cc`
- `Rotation.cs`, `Vector3d.cs`, `Matrix3x3d.cs` — from `sdk/util/rotation.cc`, `vector.h`,
  `vectorutils.cc`, `matrix_3x3.cc`, `matrixutils.cc`

`Assets/Plugins/Android/CardboardXRImu.cpp` follows the SDK's Android sensor readers
(`sdk/sensors/android/device_gyroscope_sensor.cc`, `device_accelerometer_sensor.cc` and
`sensor_event_producer.cc`), rewritten to read both sensors on one thread into a buffer.

Changes from the original: translated from C++ to C#, triangle strips replaced with a triangle list,
an iteration cap added to the inverse distortion solver, the sensor fusion's mutex removed (samples
arrive on one thread), and `acos` clamped when reading a rotation's angle.

Copyright 2019 Google LLC. Licensed under the Apache License, Version 2.0:
http://www.apache.org/licenses/LICENSE-2.0

## ZXing.Net

`Assets/Plugins/ZXing/zxing.dll` is ZXing.Net 0.16.11 (https://github.com/micjahn/ZXing.Net),
the `lib/netstandard2.0` build from the NuGet package `ZXing.Net` 0.16.11, unmodified. Used to
decode viewer QR codes. Licensed under the Apache License 2.0.

- Package SHA-256: `7d39234d668e558b3d374d18116ed57021d7c0df482801f1e1db4f1db9314ec3`
- `zxing.dll` SHA-256: `f3b823b6fd6492525a7547989056883def5d43be1e12c4f63fa54df73e3c5cfc`

## BlazeHand models

`Assets/_Project/Hands/Models/hand_detector.onnx` and `hand_landmarks_detector.onnx` come from
https://huggingface.co/unity/inference-engine-blaze-hand, which converts Google's MediaPipe hand
models to ONNX. Licensed under the Apache License 2.0. `hand_landmarks_detector.mlmodel` is the latter's weights as
16-bit floats in Core ML's format, made by `Tools/make_coreml_hand_model.py`.

## Headset photos

The photos in `docs/photos/`, used by the headset timeline page, are from Wikimedia Commons. Each
keeps its own license (CC BY, CC BY-SA, CC0 or public domain), and the page credits its author and
license and links to its Commons page beside it.

## Phone door generator libraries

The phone door generator page bundles three libraries, unmodified, in `docs/door-generator/vendor/`. Their
licenses are in `vendor/LICENSES.txt` beside them.

- `manifold.js` and `manifold.wasm`: Manifold 3.5.4 (https://github.com/elalish/manifold), for the
  door's geometry. Licensed under the Apache License 2.0.
- `three.module.js`, `three.core.js` and `OrbitControls.js`: three.js r187 (https://threejs.org), for
  the 3D preview. MIT License.
- `fflate.js`: fflate 0.8.3 (https://github.com/101arrowz/fflate), for writing the 3MF and zip files.
  MIT License.

## Roboto and Material Icons

`Assets/_Project/UI/Fonts/Roboto-Regular.ttf` and `Roboto-Medium.ttf` are from
https://github.com/googlefonts/roboto (`src/hinted/`), and `MaterialIconsRound-Regular.otf` with its
`.codepoints` list from https://github.com/google/material-design-icons (`font/`), unmodified. The
SDF font assets beside them are generated from these. Copyright Google LLC. Licensed under the
Apache License 2.0.

## HaGRIDv2 (hand pose recogniser)

`Assets/_Project/Scripts/Hands/HandPoseWeights.cs` holds a small network trained by `Tools/train_hand_pose.py` on the hand landmarks and
labels of HaGRIDv2 (https://github.com/hukenovs/hagrid), by Anton Nuzhdin, Alexander Nagaev, Alexander Sautin, Alexander Kapitanov and Karina Kvanchiani. No
photos are included. The dataset is under a variant of the Creative Commons Attribution-ShareAlike 4.0 licence
(https://github.com/hukenovs/hagrid/blob/master/license/en_us.pdf), provided as is and without warranties. The numbers in that file are
an adaptation of it, changed by training, and are offered under the same licence. The rest of the app isn't.

## Mario 64

Not included. `Native/Mario64/build.py` downloads https://github.com/LeoManrique/sm64coopdx-ios (a port of sm64coopdx) at a
fixed commit and compiles it into an app built with it. It comes with no license for the game's code, which is Nintendo's
design, so an app with it in isn't for passing on. The game's pictures, sounds and levels are read on the phone from the
player's own ROM. `Native/Mario64` itself is this project's.

## Console games

`Assets/Plugins/iOS/libretro.h` is libretro's interface, Copyright (C) 2010-2024 The RetroArch team, under the MIT license at its top.
So is `libretro_vulkan.h` beside it, Copyright (C) 2010-2020 The RetroArch team, changed only in how it includes the others. `vulkan_core.h` and
`vk_platform.h` are the Vulkan headers 1.2.162, Copyright (c) 2014-2020 The Khronos Group Inc., under the Apache License 2.0.

The emulators are not included. `Native/Consoles/build.py` takes them from RetroArch 1.22.2 for iOS
(https://buildbot.libretro.com/stable/1.22.2/apple/ios-arm64/) and puts them in an app built with it. They are melonDS DS (GPL 3), mGBA
(MPL 2.0), Gambatte, Nestopia UE, PCSX ReARMed and Beetle PCE Fast (GPL 2), and Snes9x and Genesis Plus GX (not for commercial use). It also
takes MoltenVK 1.3.0 (Apache 2.0) from there, and Azahar 2127.1.1 (GPL 3), for the 3DS, from its makers
(https://github.com/azahar-emu/azahar/releases/tag/2127.1.1). Their
licenses don't all allow being passed on together, so an app with them in isn't for passing on. Games are the player's own.

## Steam from a gaming PC

Not included. `Native/Steam/build.py` downloads moonlight-common-c (https://github.com/moonlight-stream/moonlight-common-c, GPL 3) at a fixed
commit, with the two libraries it's made with: ENet (https://github.com/cgutman/enet, MIT) and nanors (https://github.com/sleepybishop/nanors, MIT).
It joins them with OpenSSL (Apache 2.0), Expat (MIT) and Opus (BSD), ready-made for iPhones by Moonlight
(https://github.com/moonlight-stream/moonlight-mobile-deps/releases/tag/v4), into a framework of its own in an app built with it. The files in
`Native/Steam` that are part of that framework are under the GPL 3 too, as their first lines say. Passing on an app with it in means following the GPL for the
whole of it, which the emulators beside it don't all allow, so such an app isn't for passing on.

## Names and logos

The names and logos of YouTube, Netflix, Disney+, Spotify, Crunchyroll, Google Maps, Safari, Steam and other apps and sites belong to their owners. They are shown only to tell which app or site a tile opens. This project is not made, sponsored or approved by any of them.
