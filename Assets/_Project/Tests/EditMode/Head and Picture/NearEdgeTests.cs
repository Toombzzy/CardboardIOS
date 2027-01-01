using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace CardboardXR.Stereo.Tests
{
    // The camera's picture at its measured depth, as each eye gets it, beside near things: a bottle, and a drawer too large to pass for a hand. The room is
    // traced for the camera, and for each eye to compare with; everything between is the app's own (Passthrough, PassthroughFill, PictureSheet).
    public class NearEdgeTests
    {
        const int k_DepthWidth = 256;
        const int k_DepthHeight = 192;
        const int k_Detail = 4;
        const int k_Seen = 640;
        static readonly Vector4 k_Frustum = new(0f, 0f, 1.3f, 0.975f);
        static readonly Vector3 k_CameraToEyes = new(0.062f, -0.02f, -0.066f);
        // As the app has them, unless a test says otherwise.
        Vector3 m_Eyes;
        bool m_WasAsync = true;
        // Whether the depth is off as a real sensor's is: by a little everywhere, and mixed over edges.
        bool m_IsNoisy;
        // Whether it's off differently in every image, with the depth steadied over them first, as the app does.
        bool m_Flickers;
        DepthSteady m_Steady;

        // How far the hand has moved, and where the sensor has it from there.
        static Vector3 s_HandAt, s_SensorLate;

        enum Thing { Room, Bottle, Drawer, Hand }

        readonly List<Object> m_Made = new();
        Material m_FillMaterial;
        Material m_Screen;
        Mesh m_Grid;
        RoomMemory m_Memory;
        RoomDepth m_Room;
        PictureSheet m_Sheet;
        float m_Time;
        Texture2D m_Depth;
        Texture2D m_Picture;

        T Made<T>(T made) where T : Object
        {
            m_Made.Add(made);
            return made;
        }

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Needs a GPU");
            // The remembered room's own renderer makes a copy of its material, which Unity minds outside play mode.
            LogAssert.ignoreFailingMessages = true;
            // Or what's drawn first is drawn in pink, while its shader is still being made.
            m_WasAsync = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
            m_FillMaterial = Made(new Material(Shader.Find("CardboardXR/PassthroughFill")));
            m_Screen = Made(new Material(Shader.Find("CardboardXR/Passthrough")));
            m_Grid = Made(PassthroughController.CreateGrid(PassthroughController.k_GridWidth, PassthroughController.k_GridHeight));
            m_Eyes = PassthroughController.ViewFrom(k_CameraToEyes, 0f);
            m_Room = new RoomDepth(m_FillMaterial);
            m_Sheet = new PictureSheet(m_FillMaterial) { Eyes = m_Eyes, Apart = 0.062f };
            m_Time = 100f;
            m_Depth = Made(new Texture2D(k_DepthWidth, k_DepthHeight, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            m_Picture = Made(new Texture2D(k_DepthWidth * k_Detail, k_DepthHeight * k_Detail, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp });
            var surround = Made(GameObject.CreatePrimitive(PrimitiveType.Cube));
            surround.GetComponent<MeshRenderer>().sharedMaterial = Made(new Material(Shader.Find("CardboardXR/RoomMemory")));
            m_Memory = surround.AddComponent<RoomMemory>();
            Set("m_Surround", surround.GetComponent<MeshRenderer>());
            Set("m_PaintMaterial", Made(new Material(Shader.Find("CardboardXR/RoomMemoryPaint"))));
        }

        void Set(string field, object value) =>
            typeof(RoomMemory).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(m_Memory, value);

        [TearDown]
        public void TearDown()
        {
            m_After = null;
            UnityEditor.ShaderUtil.allowAsyncCompilation = m_WasAsync;
            s_HandAt = s_SensorLate = Vector3.zero;
            RealThings.Hide();
            m_Room?.Dispose();
            m_Sheet?.Dispose();
            m_Steady?.Dispose();
            m_Steady = null;
            m_Flickers = false;
            foreach (var made in m_Made)
            {
                if (made is RenderTexture texture)
                    texture.Release();
                Object.DestroyImmediate(made);
            }
            m_Made.Clear();
        }

        // What a line of sight meets, and how far along it.
        static Thing Trace(Vector3 from, Vector3 way, bool hand, out float far, out Color color)
        {
            var thing = Thing.Room;
            far = (2.5f - from.z) / Mathf.Max(way.z, 1e-3f);
            var on = from + way * far;
            color = (Mathf.FloorToInt(on.x * 6f) + Mathf.FloorToInt(on.y * 6f) & 1) == 0 ? new Color(0.35f, 0.4f, 0.7f) : new Color(0.55f, 0.6f, 0.85f);
            Box(new Vector3(0.02f, -0.12f, 0.46f), new Vector3(0.09f, 0.18f, 0.52f), Thing.Bottle, new Color(0.8f, 0.1f, 0.1f), ref far, ref color);
            Box(new Vector3(-0.6f, -0.6f, 0.75f), new Vector3(-0.12f, 0.05f, 1.1f), Thing.Drawer, new Color(0.1f, 0.6f, 0.15f), ref far, ref color);
            if (hand)
                Box(s_HandAt + new Vector3(-0.1f, 0.0f, 0.38f), s_HandAt + new Vector3(-0.01f, 0.12f, 0.4f), Thing.Hand, new Color(0.85f, 0.75f, 0.1f), ref far, ref color);
            return thing;

            void Box(Vector3 low, Vector3 high, Thing what, Color paint, ref float nearest, ref Color shown)
            {
                float enter = 0f, leave = 1e9f;
                for (var axis = 0; axis < 3; axis++)
                {
                    var speed = Mathf.Abs(way[axis]) < 1e-6f ? 1e-6f : way[axis];
                    var (a, b) = ((low[axis] - from[axis]) / speed, (high[axis] - from[axis]) / speed);
                    enter = Mathf.Max(enter, Mathf.Min(a, b));
                    leave = Mathf.Min(leave, Mathf.Max(a, b));
                }
                if (enter >= leave || enter >= nearest)
                    return;
                (nearest, shown, thing) = (enter, paint, what);
            }
        }

        static Vector3 Ray(float x, float y, int width, int height) =>
            new(((x + 0.5f) / width - 0.5f) * k_Frustum.z, ((y + 0.5f) / height - 0.5f) * k_Frustum.w, 1f);

        // An image, taken with the camera turned this far, as PassthroughController takes one.
        void See(float yaw, float pitch, bool hand = false)
        {
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var meters = new float[k_DepthWidth * k_DepthHeight];
            s_HandAt += s_SensorLate;
            Parallel.For(0, meters.Length, i =>
                Trace(Vector3.zero, turn * Ray(i % k_DepthWidth, i / k_DepthWidth, k_DepthWidth, k_DepthHeight), hand, out meters[i], out _));
            s_HandAt -= s_SensorLate;
            if (m_IsNoisy)
                meters = Sensed(meters, m_Flickers ? m_Time * 977f % 500f : 0f);
            m_Depth.SetPixelData(meters, 0);
            m_Depth.Apply(false);
            var colors = new Color[m_Picture.width * m_Picture.height];
            var (width, tall) = (m_Picture.width, m_Picture.height);
            Parallel.For(0, colors.Length, i => Trace(Vector3.zero, turn * Ray(i % width, i / width, width, tall), hand, out _, out colors[i]));
            m_Picture.SetPixels(colors);
            m_Picture.Apply(false);

            Texture depth = m_Depth;
            if (m_Flickers)
                depth = (m_Steady ??= new DepthSteady(m_FillMaterial)).Add(m_Depth, Matrix4x4.identity, k_Frustum, Matrix4x4.Rotate(turn));
            var room = m_Room.Add(depth, Matrix4x4.identity, k_Frustum, Matrix4x4.Rotate(turn), 0.5f, m_Time);
            m_Sheet.Add(m_Picture, depth, room, k_Frustum, Matrix4x4.Rotate(turn), 0.5f, m_Time);
            m_Time += 1f / 60f;
            m_Sheet.Show(m_Screen);
            m_Screen.mainTexture = m_Picture;
            m_Screen.SetVector("_DepthFrustum", k_Frustum);
            m_Screen.SetFloat("_RealDepth", 1f);
            m_Screen.SetFloat("_FlatDistance", 2f);
            m_Screen.SetFloat("_DepthTest", (float)CompareFunction.LessEqual);
            m_Screen.SetFloat("_DepthWrite", 1f);
        }

        // As a sensor with a third of the map's detail has it, a percent or so off.
        static float[] Sensed(float[] meters, float flicker)
        {
            var sensed = new float[meters.Length];
            for (var i = 0; i < meters.Length; i++)
            {
                var (x, y) = (i % k_DepthWidth, i / k_DepthWidth);
                float sum = 0f, count = 0f;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (x + dx < 0 || x + dx >= k_DepthWidth || y + dy < 0 || y + dy >= k_DepthHeight)
                            continue;
                        sum += meters[(y + dy) * k_DepthWidth + x + dx];
                        count++;
                    }
                sensed[i] = sum / count * (1f + 0.03f * (Mathf.PerlinNoise(x * 0.23f + flicker, y * 0.23f) - 0.5f));
            }
            return sensed;
        }

        // What's drawn after the picture, with the depth and the picture given to its shader as RealThings does.
        System.Action<CommandBuffer, Vector3> m_After;

        void ShowRealThings()
        {
            var screen = Made(new GameObject("Screen")).transform;
            RealThings.Show(m_Picture, m_Depth, m_Sheet.Map, k_Frustum, 0f, screen);
            Shader.SetGlobalFloat("_RealThingsCover", 1f);
        }

        Mesh Quad() => Made(new Mesh
        {
            vertices = new[] { new Vector3(-3f, -3f), new Vector3(3f, -3f), new Vector3(-3f, 3f), new Vector3(3f, 3f) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        });

        // How many pixels show the room where only the window or thing in front of it should be, or the other way around for what's near: both but for a few beside an outline.
        static int RoomShown((Color[] shown, Thing[] truth) view)
        {
            var count = 0;
            foreach (var color in view.shown)
                count += color.b > 0.5f && color.b > color.r + 0.1f ? 1 : 0;
            return count;
        }

        // The hand over a window that covers all of the view: whole, where the eye would see it, once, and without any of the room around it.
        [Test]
        public void AHandOverAWindowIsWholeAndInPlace([Values] bool noisy)
        {
            m_IsNoisy = noisy;
            LookAround(true);
            ShowRealThings();
            var window = Made(new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.02f, 0.02f, 0.02f) });
            UnityEditor.ShaderUtil.CompilePass(window, 0, true);
            var cover = Made(new Material(Shader.Find("CardboardXR/HandCover")));
            m_Sheet.Show(cover);
            cover.mainTexture = m_Picture;
            cover.SetVector("_DepthFrustum", k_Frustum);
            cover.SetFloat("_RealDepth", 1f);
            cover.SetFloat("_FlatDistance", 2f);
            // The hand's joints are at its corners, a wrist at the middle of its lower edge.
            var joints = new Vector3[21];
            for (var i = 0; i < joints.Length; i++)
                joints[i] = new Vector3(-0.1f + 0.09f * (i % 4) / 3f, 0.12f * (i / 4) / 5f, 0.39f);
            joints[0] = new Vector3(-0.055f, 0f, 0.39f);
            joints[9] = new Vector3(-0.055f, 0.06f, 0.39f);
            Assert.IsTrue(HandCover.TryFind(joints, Matrix4x4.identity, k_Frustum, new Vector2Int(PassthroughController.k_GridWidth, PassthroughController.k_GridHeight), out var box, out var farthest));
            Assert.Less((box.z - box.x) * (box.w - box.y), 0.3f, "only a small part of the picture is drawn again");
            Assert.AreEqual(0.46f, farthest, 1e-3f);
            HandCover.Set(box, farthest, 1f);
            var quad = Quad();
            m_After = (commands, from) =>
            {
                commands.DrawMesh(quad, Matrix4x4.Translate(new Vector3(0f, 0f, 1f)), window, 0, 0);
                commands.DrawMesh(m_Grid, Matrix4x4.identity, cover, 0, 0);
            };
            foreach (var eye in new[] { -1, 1 })
            {
                var view = Look(eye, true, $"hand-over-window{(noisy ? "-noisy" : "")}");
                var named = System.Array.ConvertAll(view.shown, Named);
                // Up to six pixels: its corners are as rough as the sensor has them, and it's a sixth larger from the camera than from the eyes.
                var (astray, missing, room) = (Astray(view, Thing.Hand), Missing(view, Thing.Hand, 6), RoomShown(view));
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {astray} pixels of the hand astray, {missing} missing, {room} of the room");
                Assert.AreEqual(1, Pieces(named, Thing.Hand));
                Assert.Less(astray, 60);
                Assert.Less(missing, 60);
                Assert.Less(room, 400);
            }
        }

        // A virtual wall a meter away, with the bottle, the drawer and the hand in front of it.
        [Test]
        public void RealThingsCoverVirtualOnes([Values] bool noisy)
        {
            m_IsNoisy = noisy;
            LookAround(true);
            ShowRealThings();
            var wall = Made(new Material(Shader.Find("CardboardXR/RoomObject")) { color = new Color(0.02f, 0.02f, 0.02f) });
            var quad = Quad();
            m_After = (commands, from) =>
            {
                commands.SetGlobalVector("_WorldSpaceCameraPos", from);
                commands.DrawMesh(quad, Matrix4x4.Translate(new Vector3(0f, 0f, 1.15f)), wall, 0, 0);
            };
            foreach (var eye in new[] { -1, 1 })
            {
                var view = Look(eye, true, $"real-in-front{(noisy ? "-noisy" : "")}");
                var room = RoomShown(view);
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {room} pixels of the room show through");
                Assert.Less(room, 1500);
                // Up to two pixels along an outline may be fainter: the bottle's is about 900 around.
                foreach (var thing in new[] { Thing.Hand, Thing.Bottle, Thing.Drawer })
                    Assert.Less(Missing(view, thing), thing == Thing.Hand ? 120 : 1800, thing.ToString());
            }
        }

        // What an eye gets, and the same traced.
        (Color[] shown, Thing[] truth) Look(int eye, bool hand, string name)
        {
            var from = m_Eyes + new Vector3(eye * 0.031f, 0f, 0f);
            var height = k_Seen * 3 / 4;
            // A little less than the camera sees.
            const float half = 0.5f;
            var target = new RenderTexture(k_Seen, height, 24, RenderTextureFormat.ARGB32);
            using var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.black);
            commands.SetGlobalVector("_ScreenParams", new Vector4(k_Seen, height, 1f + 1f / k_Seen, 1f + 1f / height));
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(-from),
                Matrix4x4.Frustum(-half * 0.05f, half * 0.05f, -half * 0.0375f, half * 0.0375f, 0.05f, 100f));
            commands.SetGlobalVector("_WorldSpaceCameraPos", from);
            commands.DrawMesh(m_Grid, Matrix4x4.identity, m_Screen, 0, 0);
            m_After?.Invoke(commands, from);
            Graphics.ExecuteCommandBuffer(commands);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var read = new Texture2D(k_Seen, height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, k_Seen, height), 0, 0);
            RenderTexture.active = before;
            var shown = read.GetPixels();
            // To look at, if asked for.
            if (System.Environment.GetEnvironmentVariable("CARDBOARD_SHOTS") is { Length: > 0 } folder)
                File.WriteAllBytes(Path.Combine(folder, $"{name}-{(eye < 0 ? "left" : "right")}.png"), read.EncodeToPNG());
            Object.DestroyImmediate(read);
            target.Release();
            Object.DestroyImmediate(target);
            var truth = new Thing[shown.Length];
            for (var i = 0; i < truth.Length; i++)
                truth[i] = Trace(from, new Vector3(((i % k_Seen + 0.5f) / k_Seen * 2f - 1f) * half, ((i / k_Seen + 0.5f) / height * 2f - 1f) * half * 0.75f, 1f), hand, out _, out _);
            return (shown, truth);
        }

        static Thing Named(Color c) => c.r > 0.5f && c.b < 0.3f ? c.g > 0.45f ? Thing.Hand : Thing.Bottle : c.g > 0.35f && c.b < 0.3f && c.r < 0.3f ? Thing.Drawer : Thing.Room;

        // How many pixels show this thing more than this many from where any of it is.
        static int Astray((Color[] shown, Thing[] truth) view, Thing which, int beside = 5)
        {
            var height = view.truth.Length / k_Seen;
            var astray = 0;
            for (var i = 0; i < view.shown.Length; i++)
            {
                var thing = Named(view.shown[i]);
                if (thing != which)
                    continue;
                var (x, y) = (i % k_Seen, i / k_Seen);
                var isThere = false;
                for (var dy = -beside; dy <= beside && !isThere; dy++)
                    for (var dx = -beside; dx <= beside && !isThere; dx++)
                        isThere = x + dx >= 0 && x + dx < k_Seen && y + dy >= 0 && y + dy < height && view.truth[(y + dy) * k_Seen + x + dx] == thing;
                astray += isThere ? 0 : 1;
            }
            return astray;
        }

        // How many pixels should show it and have none of it this near.
        static int Missing((Color[] shown, Thing[] truth) view, Thing which, int beside = 5)
        {
            var height = view.truth.Length / k_Seen;
            var named = System.Array.ConvertAll(view.shown, Named);
            var missing = 0;
            for (var i = 0; i < named.Length; i++)
            {
                if (view.truth[i] != which)
                    continue;
                var (x, y) = (i % k_Seen, i / k_Seen);
                var isThere = false;
                for (var dy = -beside; dy <= beside && !isThere; dy++)
                    for (var dx = -beside; dx <= beside && !isThere; dx++)
                        isThere = x + dx >= 0 && x + dx < k_Seen && y + dy >= 0 && y + dy < height && named[(y + dy) * k_Seen + x + dx] == view.truth[i];
                missing += isThere ? 0 : 1;
            }
            return missing;
        }

        // In how many separate pieces a thing is seen, but for specks.
        static int Pieces(Thing[] seen, Thing which)
        {
            var height = seen.Length / k_Seen;
            var been = new bool[seen.Length];
            var next = new Stack<int>();
            var pieces = 0;
            for (var start = 0; start < seen.Length; start++)
            {
                if (been[start] || seen[start] != which)
                    continue;
                var size = 0;
                been[start] = true;
                next.Push(start);
                while (next.Count > 0)
                {
                    var at = next.Pop();
                    size++;
                    var (x, y) = (at % k_Seen, at / k_Seen);
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (x + dx < 0 || x + dx >= k_Seen || y + dy < 0 || y + dy >= height)
                            continue;
                        var beside = (y + dy) * k_Seen + x + dx;
                        if (been[beside] || seen[beside] != which)
                            continue;
                        been[beside] = true;
                        next.Push(beside);
                    }
                }
                pieces += size > 12 ? 1 : 0;
            }
            return pieces;
        }

        void LookAround(bool hand = false)
        {
            foreach (var (yaw, pitch) in new[] { (-8f, 3f), (-4f, 0f), (4f, -3f), (8f, 0f), (2f, 1f), (0f, 0f) })
                See(yaw, pitch, hand);
        }

        // Everything is seen once, in one piece, and the nearest thing where the eye would see it, however coarse the sensor's edges are.
        [Test]
        public void NearThingsAreSeenOnceAndInPlace([Values] bool hand, [Values] bool noisy)
        {
            m_IsNoisy = noisy;
            LookAround(hand);
            foreach (var eye in new[] { -1, 1 })
            {
                var view = Look(eye, hand, $"sheet{(hand ? "-hand" : "")}{(noisy ? "-noisy" : "")}");
                var named = System.Array.ConvertAll(view.shown, Named);
                foreach (var thing in new[] { Thing.Bottle, Thing.Drawer, Thing.Hand })
                    Assert.AreEqual(Pieces(view.truth, thing), Pieces(named, thing), $"pieces of the {thing}");
                var nearest = hand ? Thing.Hand : Thing.Bottle;
                var (astray, missing) = (Astray(view, nearest), Missing(view, nearest));
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {astray} pixels of the {nearest} astray, {missing} missing");
                Assert.Less(astray, 60);
                Assert.Less(missing, 60);
            }
        }

        float[] Sheet()
        {
            var before = RenderTexture.active;
            RenderTexture.active = m_Sheet.Map;
            var read = Made(new Texture2D(PictureSheet.k_Width, PictureSheet.k_Height, TextureFormat.RGBAFloat, false, true));
            read.ReadPixels(new Rect(0, 0, PictureSheet.k_Width, PictureSheet.k_Height), 0, 0);
            RenderTexture.active = before;
            return System.Array.ConvertAll(read.GetPixels(), p => p.r);
        }

        // How far the room behind near things is from where an eye would see it, as a tangent: how much of it is off by more than half a degree, how far that is
        // on average over all of it, and how much of the picture's width is left where it's squeezed the most (0 folds over itself) and where it's stretched the most.
        (float bent, float usual, float least, float most) Warp(int eye)
        {
            var sheet = Sheet();
            var from = m_Eyes + new Vector3(eye * 0.031f, 0f, 0f);
            const int width = PictureSheet.k_Width, height = PictureSheet.k_Height;
            Vector2 Seen(int x, int y, float nearness)
            {
                var at = Ray(x, y, width, height) / nearness - from;
                return new Vector2(at.x / at.z, at.y / at.z);
            }
            Vector2 Shown(int x, int y) => Seen(x, y, sheet[y * width + x]);
            int room = 0, bent = 0;
            float sum = 0f, least = 9f, most = 0f;
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var now = Shown(x, y);
                    if (x < width - 1)
                    {
                        var share = (Shown(x + 1, y).x - now.x) / (k_Frustum.z / width);
                        (least, most) = (Mathf.Min(least, share), Mathf.Max(most, share));
                    }
                    if (y < height - 1)
                        least = Mathf.Min(least, (Shown(x, y + 1).y - now.y) / (k_Frustum.w / height));
                    if (Trace(Vector3.zero, Ray(x, y, width, height), true, out var far, out _) != Thing.Room)
                        continue;
                    room++;
                    var off = (now - Seen(x, y, 1f / far)).magnitude;
                    sum += off;
                    bent += off > 0.0087f ? 1 : 0;
                }
            return (bent / (float)room, sum / room, least, most);
        }

        // What of the picture each eye has where, from the app's own shader: across in red, up in green.
        Color[] Places(int eye)
        {
            var from = m_Eyes + new Vector3(eye * 0.031f, 0f, 0f);
            var height = k_Seen * 3 / 4;
            const float half = 0.5f;
            var places = Made(new Texture2D(256, 192, TextureFormat.RGBAFloat, false, true) { wrapMode = TextureWrapMode.Clamp });
            var colors = new Color[256 * 192];
            for (var i = 0; i < colors.Length; i++)
                colors[i] = new Color((i % 256 + 0.5f) / 256f, (i / 256 + 0.5f) / 192f, 0f, 1f);
            places.SetPixels(colors);
            places.Apply(false);
            m_Screen.mainTexture = places;
            var target = Made(new RenderTexture(k_Seen, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            using var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(-from),
                Matrix4x4.Frustum(-half * 0.05f, half * 0.05f, -half * 0.0375f, half * 0.0375f, 0.05f, 100f));
            commands.SetGlobalVector("_WorldSpaceCameraPos", from);
            commands.DrawMesh(m_Grid, Matrix4x4.identity, m_Screen, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var read = Made(new Texture2D(k_Seen, height, TextureFormat.RGBAFloat, false, true));
            read.ReadPixels(new Rect(0, 0, k_Seen, height), 0, 0);
            RenderTexture.active = before;
            m_Screen.mainTexture = m_Picture;
            return read.GetPixels();
        }

        // Between the eyes, of what both see: how far apart it is in height, as a tangent, at most.
        (float height, float change, float most) Apart()
        {
            Color[] left = Places(-1), right = Places(1);
            var high = 0f;
            var changes = new List<float>();
            const float pixel = 1f / k_Seen;
            for (var y = 20; y < k_Seen * 3 / 4 - 20; y++)
            {
                var at = 0;
                float lastPlace = 0f, lastX = -1f;
                for (var x = 20; x < k_Seen - 20; x++)
                {
                    var here = left[y * k_Seen + x];
                    if (here.a < 0.99f)
                        continue;
                    while (at < k_Seen - 2 && (right[y * k_Seen + at + 1].a < 0.99f || right[y * k_Seen + at + 1].r < here.r))
                        at++;
                    Color a = right[y * k_Seen + at], b = right[y * k_Seen + at + 1];
                    if (a.a < 0.99f || b.a < 0.99f || a.r > here.r || b.r <= a.r)
                        continue;
                    var share = (here.r - a.r) / (b.r - a.r);
                    // How much of the picture a pixel up is.
                    var up = (left[(y + 1) * k_Seen + x].g - left[(y - 1) * k_Seen + x].g) / 2f;
                    high = Mathf.Max(high, Mathf.Abs(Mathf.Lerp(a.g, b.g, share) - here.g) / Mathf.Max(up, 1e-4f) * pixel);
                    var place = at + share;
                    if (lastX == x - 1)
                        changes.Add(Mathf.Abs((place - lastPlace) - 1f) / (((place - lastPlace) + 1f) / 2f));
                    (lastPlace, lastX) = (place, x);
                }
            }
            changes.Sort();
            return (high, changes[changes.Count * 99 / 100], changes[^1]);
        }

        // It once bent two thirds of it, by 1.9 degrees on average, and then 38%, by 0.85.
        [Test]
        public void OnlyALittleOfTheRoomBendsAroundNearThings()
        {
            m_IsNoisy = true;
            LookAround(true);
            foreach (var eye in new[] { -1, 1 })
            {
                var warp = Warp(eye);
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {warp.bent:P0} of the room bent, {warp.usual * 57.3f:F2} degrees on average, from {warp.least:F2} to {warp.most:F2} of its width");
                Assert.Less(warp.bent, 0.06f);
                Assert.Less(warp.usual * 57.3f, 0.16f);
            }
        }

        // What the two eyes see has to be at the same height, or it strains them. To the side they differ as much as they should, by how near things are.
        [Test]
        public void TheEyesAgree()
        {
            m_IsNoisy = true;
            LookAround(true);
            var apart = Apart();
            TestContext.WriteLine($"Apart in height by {apart.height * 57.3f:F3} degrees at most");
            Assert.Less(apart.height * 57.3f, 0.07f);
        }

        // With Real viewpoint all the way up too.
        [Test]
        public void FromTheEyesTheHandIsWholeToo()
        {
            m_IsNoisy = true;
            m_Eyes = m_Sheet.Eyes = PassthroughController.ViewFrom(k_CameraToEyes, 1f);
            LookAround(true);
            foreach (var eye in new[] { -1, 1 })
            {
                var view = Look(eye, true, "from-the-eyes");
                var (astray, missing) = (Astray(view, Thing.Hand), Missing(view, Thing.Hand));
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {astray} pixels astray, {missing} missing");
                Assert.Less(astray + missing, 250);
            }
        }

        // A hand that goes by, with the sensor an image late: its outline stays where it is, whether it goes at an ordinary speed, in meters a second, or a high one.
        [Test]
        public void AMovingHandKeepsItsShape([Values(0.5f, 1.2f)] float speed)
        {
            m_IsNoisy = true;
            m_Sheet.Edge = PictureSheet.EdgeFor(speed / 0.38f);
            var step = speed / 60f;
            foreach (var way in new[] { -1f, 1f })
            {
                m_Sheet.Reset();
                for (var i = 0; i < 8; i++)
                {
                    s_HandAt = new Vector3(way * step * (i - 7), 0f, 0f);
                    s_SensorLate = new Vector3(-way * step, 0f, 0f);
                    See(0f, 0f, true);
                }
                foreach (var eye in new[] { -1, 1 })
                {
                    var view = Look(eye, true, $"moving-hand-{speed}-{(way < 0f ? "left" : "right")}");
                    var (astray, missing) = (Astray(view, Thing.Hand), Missing(view, Thing.Hand));
                    TestContext.WriteLine($"To the {(way < 0f ? "left" : "right")} at {speed}, {(eye < 0 ? "left" : "right")} eye: {astray} pixels astray, {missing} missing");
                    Assert.Less(astray + missing, 60);
                }
            }
        }

        [Test]
        public void OnlyAQuickHandGetsAWiderMargin()
        {
            Assert.Less(PictureSheet.EdgeFor(0.1f), 1.3f * PictureSheet.EdgeFor(0f), "a hand that's held out trembles");
            Assert.Greater(PictureSheet.EdgeFor(3f), 3f * PictureSheet.EdgeFor(0f));
            Assert.AreEqual(PictureSheet.EdgeFor(5f), PictureSheet.EdgeFor(20f));
        }

        // What's still stays still, though the sensor has it a little off in another way every time: how much the picture moves from one image to the next, in degrees.
        [Test]
        public void StillThingsDontShiver()
        {
            m_IsNoisy = m_Flickers = true;
            for (var i = 0; i < 40; i++)
                See(0f, 0f, true);
            var before = Sheet();
            float sum = 0f, most = 0f;
            const int images = 10;
            for (var i = 0; i < images; i++)
            {
                See(0f, 0f, true);
                var now = Sheet();
                for (var at = 0; at < now.Length; at++)
                {
                    // As far as an eye to the side and behind the camera sees it move.
                    var moved = Mathf.Abs(now[at] - before[at]) * 0.07f * Mathf.Rad2Deg;
                    sum += moved / now.Length / images;
                    most = Mathf.Max(most, moved);
                }
                before = now;
            }
            TestContext.WriteLine($"Shivers by {sum:F4} degrees, {most:F3} at most");
            Assert.Less(sum, 0.02f);
        }

        // A hand that comes into view is near within a few images, and gone soon after it leaves.
        [Test]
        public void AHandComesAndGoesQuickly()
        {
            float Nearest() => Mathf.Max(System.Array.ConvertAll(Sheet(), n => n));
            LookAround();
            var before = Nearest();
            for (var i = 0; i < 6; i++)
                See(0f, 0f, true);
            Assert.Greater(Nearest(), 2.35f, $"from {before}");
            for (var i = 0; i < 30; i++)
                See(0f, 0f);
            Assert.AreEqual(before, Nearest(), 0.1f);
        }

        // Around the live picture there's only its own edge, blurred and fading, and nothing from before.
        [Test]
        public void AroundThePictureAreItsOwnColors()
        {
            See(40f, 0f);
            See(0f, 0f);
            m_Memory.Show(true, false);
            m_Memory.ShowLive(m_Sheet.Small, Quaternion.identity, k_Frustum);
            const int wide = 800, high = 600;
            var target = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32);
            var surround = m_Memory.GetComponent<MeshRenderer>();
            using var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.magenta);
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(-m_Eyes),
                Matrix4x4.Frustum(-0.06f, 0.06f, -0.045f, 0.045f, 0.05f, 100f));
            commands.DrawMesh(m_Memory.GetComponent<MeshFilter>().sharedMesh, Matrix4x4.Scale(Vector3.one * 6f), surround.sharedMaterial, 0, 0);
            commands.DrawMesh(m_Grid, Matrix4x4.identity, m_Screen, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var read = Made(new Texture2D(wide, high, TextureFormat.RGBA32, false));
            read.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
            RenderTexture.active = before;
            target.Release();
            Object.DestroyImmediate(target);
            if (System.Environment.GetEnvironmentVariable("CARDBOARD_SHOTS") is { Length: > 0 } folder)
                File.WriteAllBytes(Path.Combine(folder, "around-live.png"), read.EncodeToPNG());
            // Tangents of 1.2 across: the picture ends at 0.65.
            Color At(float x, float y) => read.GetPixel((int)((x / 2.4f + 0.5f) * wide), (int)((y / 1.8f + 0.5f) * high));
            Color inside = At(0.5f, 0.2f), beside = At(0.72f, 0.2f), far = At(1.15f, 0.2f);
            TestContext.WriteLine($"Inside {inside}, beside {beside}, far {far}");
            Assert.Greater(beside.b, 0.35f, "the wall's blue goes on");
            Assert.Less(far.grayscale, 0.8f * beside.grayscale, "and fades");
        }

    }
}
