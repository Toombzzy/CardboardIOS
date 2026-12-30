START HERE
A tour of this project for someone new to Unity. You can't break anything by looking.


THE FOUR WINDOWS YOU'LL USE

Project     (usually at the bottom)  every file, in folders. Like Finder or File Explorer.
Hierarchy   (usually on the left)    the objects in the scene that's open.
Inspector   (usually on the right)   the details of whatever you click.
Scene       (usually in the middle)  a 3D view of the open scene.

The gray words beside folders and objects say what each is for. To hide them:
menu at the top > Extruded Reality > Show the gray notes.


WHERE EVERYTHING IS

_Project
  Demos      every app has its own folder: YouTube, Maps, Paint...
  Scripts    the code that all the apps share (more below)
  Scenes     Core, the main scene. It's always running, under every app.
  Shaders    how things are drawn, such as the bend for your lenses
  Hands      the trained models that find your hand
  Tests      automatic checks that the code still works
  UI         fonts and licenses
  Stereo     materials the build makes by itself

Scripts
  Stereo       your head, both eyes, the camera's view, and your scanned room
  Hands        seeing your hands, pinches, gestures, grabbing, controllers
  Demos        starting up, opening apps, windows and menus
  UI           buttons, sliders and colors
  Interaction  looking at a button
  Tracking     the maths that keeps the view steady


LOOK AROUND IN 3D

Menu at the top > Extruded Reality > Look around in 3D.

It opens a full-size model of the app in use: you in the headset, the real windows
and menu around you, your hand, and a sample room. A small window opens with it:

Views          named cameras: Top, Right side, Your view, Inside headset...
Layers         switch each colored group on and off
Take apart     a slider that pulls the headset apart
What's selected   click anything to read what it is and open the code behind it

The model is made new each time, so you can't break it. Changes to it aren't kept, and
don't change the app. Your changes to the app itself are kept as usual.


IF YOU KNOW CAD OR VIDEO EDITING

Hierarchy                        the assembly tree
Inspector                        the properties of a part
Arrows at the Scene's corner     the view cube: click one for Top, Front or Side
The word under them              click it to switch between perspective and flat (Iso)
Prefab                           a block: change it once, and every copy changes
Layer                            a layer, but each object is on just one
Scene                            a project file; several can be open at once
Material                         a material or appearance
Shader                           an effect, written as code
Game window                      the program monitor: what the camera sees

Three things that differ from most CAD: Y is up, not Z. Everything is in meters.
And a Scene is only the start: most of this app is made by code as it runs.


A GOOD FIRST LOOK

0. Look around in 3D first, as above.
1. Menu at the top > Extruded Reality > Open the main scene.
2. Click the objects in the Hierarchy one at a time, and read the gray notes.
3. Menu > Extruded Reality > Show the list of apps. The Inspector lists every app.
4. Open Demos > YouTube > Scripts and click a file. Most files start with a few
   lines, after //, that say in plain English what they do. Read those and skip the rest.


LAYERS

A layer is a label on an object that lets the app treat a group of them alike.
You'll see it at the top right of the Inspector. The app uses two of its own:

Camera View     the picture from the phone's camera
Real Surfaces   real floors and tables that AR has found

The others with names (You, Phone and Headset, Windows, Menus, Hands, Room, Sizes and
Names, Sight Lines) are only for the 3D model. The main scene's list has the same colors.


GOOD TO KNOW

- Move or rename files inside Unity, not in File Explorer. Every file has a hidden
  partner ending in .meta, and Unity loses track if the two get separated.
- The main scene is made again by a script each time the app is built, so changes
  made to it by hand don't reach your phone. The script is StereoBuilder.
- Pressing Play here won't show the real thing: the camera, AR and hands need the iPhone.
- If something goes wrong, don't save, and close Unity.
