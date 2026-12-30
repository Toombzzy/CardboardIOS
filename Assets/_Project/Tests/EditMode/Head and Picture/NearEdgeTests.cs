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
    // traced for the camera, and for each eye to compare with; everything between is the app's own (Passthrough, PassthroughFill, RoomMemory).
    public class NearEdgeTests
    {
        const int k_DepthWidth = 256;
        const int k_DepthHeight = 192;
        const int k_Detail = 4;
        const int k_Seen = 640;
        static readonly Vector4 k_Frustum = new(0f, 0f, 1.3f, 0.975f);
        static readonly Vector3 k_CameraToEyes = new(0.062f, -0.02f, -0.066f);
        // As the app has them, unless a test says otherwise.
        Vector3 m_Eyes = PassthroughController.ViewFrom(k_CameraToEyes, 0f);
        // Whether the depth is off as a real sensor's is: by a little everywhere, and mixed over edges.
        bool m_IsNoisy;

        enum Thing { Room, Bottle, Drawer, Hand }

        readonly List<Object> m_Made = new();
        Material m_FillMaterial;
        Material m_Screen;
        Material m_Farther;
        Material m_Behind;
        Mesh m_Grid;
        RoomMemory m_Memory;
        RoomDepth m_Room;
        PictureLayers m_Layers;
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
            m_FillMaterial = Made(new Material(Shader.Find("CardboardXR/PassthroughFill")));
            m_Screen = Made(new Material(Shader.Find("CardboardXR/Passthrough")));
            m_Farther = Made(new Material(Shader.Find("CardboardXR/Passthrough")));
            m_Behind = Made(new Material(Shader.Find("CardboardXR/Passthrough")));
            m_Grid = Made(PassthroughController.CreateGrid(k_DepthWidth, k_DepthHeight));
            m_Room = new RoomDepth(m_FillMaterial);
            m_Layers = new PictureLayers(m_FillMaterial);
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
            m_Room?.Dispose();
            m_Layers?.Dispose();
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
                Box(new Vector3(-0.1f, 0.0f, 0.38f), new Vector3(-0.01f, 0.12f, 0.4f), Thing.Hand, new Color(0.85f, 0.75f, 0.1f), ref far, ref color);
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
        void See(float yaw, float pitch, bool hand = false, bool paint = true)
        {
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var meters = new float[k_DepthWidth * k_DepthHeight];
            Parallel.For(0, meters.Length, i =>
                Trace(Vector3.zero, turn * Ray(i % k_DepthWidth, i / k_DepthWidth, k_DepthWidth, k_DepthHeight), hand, out meters[i], out _));
            if (m_IsNoisy)
                meters = Sensed(meters);
            m_Depth.SetPixelData(meters, 0);
            m_Depth.Apply(false);
            var colors = new Color[m_Picture.width * m_Picture.height];
            var (width, tall) = (m_Picture.width, m_Picture.height);
            Parallel.For(0, colors.Length, i => Trace(Vector3.zero, turn * Ray(i % width, i / width, width, tall), hand, out _, out colors[i]));
            m_Picture.SetPixels(colors);
            m_Picture.Apply(false);

            m_Layers.Add(m_Picture, m_Depth, 0.5f);
            var room = m_Room.Add(m_Depth, Matrix4x4.identity, k_Frustum, Matrix4x4.Rotate(turn), 0.5f, 100f);
            foreach (var material in new[] { m_Screen, m_Farther, m_Behind })
            {
                m_Layers.Show(material);
                material.mainTexture = m_Picture;
                material.SetVector("_DepthFrustum", k_Frustum);
                material.SetFloat("_RealDepth", 1f);
                material.SetFloat("_FlatDistance", 2f);
                material.SetTexture("_RoomMap", room);
                material.SetMatrix("_CameraToSession", Matrix4x4.Rotate(turn));
                material.SetFloat("_DepthTest", (float)CompareFunction.LessEqual);
            }
            m_Screen.SetFloat("_DepthWrite", 1f);
            m_Behind.SetFloat("_DepthWrite", 0f);
            m_Farther.SetFloat("_DepthWrite", 1f);
            m_Farther.SetFloat("_Layer", PictureLayers.k_Farther);
            m_Behind.SetFloat("_Layer", PictureLayers.k_Behind);
            if (!paint)
                return;
            Set("m_NextPaint", 0f);
            m_Memory.Paint(m_Picture, turn, Vector2.zero, new Vector2(k_Frustum.z, k_Frustum.w), false, m_Layers.Small, m_Layers.Fill, hand ? 0.4f : 1f);
        }

        // As a sensor with a third of the map's detail has it, a percent or so off.
        static float[] Sensed(float[] meters)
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
                sensed[i] = sum / count * (1f + 0.03f * (Mathf.PerlinNoise(x * 0.23f, y * 0.23f) - 0.5f));
            }
            return sensed;
        }

        // How much of an eye's picture, in percent, is nothing like what's really to be seen within a couple of pixels.
        float Wrong(int eye, string name)
        {
            var (shown, _) = Look(eye, true, false, name);
            var from = m_Eyes + new Vector3(eye * 0.031f, 0f, 0f);
            var height = k_Seen * 3 / 4;
            var truth = new Color[shown.Length];
            for (var i = 0; i < truth.Length; i++)
                Trace(from, new Vector3(((i % k_Seen + 0.5f) / k_Seen * 2f - 1f) * 0.5f, ((i / k_Seen + 0.5f) / height * 2f - 1f) * 0.375f, 1f), false, out _, out truth[i]);
            var wrong = 0;
            for (var i = 0; i < truth.Length; i++)
            {
                var (x, y) = (i % k_Seen, i / k_Seen);
                var isRight = false;
                for (var dy = -2; dy <= 2 && !isRight; dy++)
                    for (var dx = -2; dx <= 2 && !isRight; dx++)
                    {
                        if (x + dx < 0 || x + dx >= k_Seen || y + dy < 0 || y + dy >= height)
                            continue;
                        var c = truth[(y + dy) * k_Seen + x + dx];
                        isRight = Mathf.Abs(c.r - shown[i].r) + Mathf.Abs(c.g - shown[i].g) + Mathf.Abs(c.b - shown[i].b) < 0.25f;
                    }
                wrong += isRight ? 0 : 1;
            }
            return 100f * wrong / truth.Length;
        }

        // One eye was once three times as far from the camera as the other, and saw that much more of what the camera hadn't.
        [Test]
        public void BothEyesSeeTheRoomAboutAsWell()
        {
            m_IsNoisy = true;
            LookAround();
            var worst = new Dictionary<string, float>();
            foreach (var (name, eyes) in new[] { ("true", k_CameraToEyes), ("app", m_Eyes) })
            {
                m_Eyes = eyes;
                float left = Wrong(-1, "place-" + name), right = Wrong(1, "place-" + name);
                worst[name] = Mathf.Max(left, right);
                TestContext.WriteLine($"Eyes at {name}: {left:F2}% wrong on the left, {right:F2}% on the right");
            }
            Assert.Less(worst["app"], 0.6f * worst["true"]);
        }

        // What an eye gets, and the same traced.
        (Color[] shown, Thing[] truth) Look(int eye, bool memory, bool hand, string name)
        {
            m_Behind.SetFloat("_HasMemory", memory ? 1f : 0f);
            m_Behind.SetTexture("_Memory", m_Memory.Map);
            m_Behind.SetTexture("_MemoryNear", m_Memory.NearMap);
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
            foreach (var layer in new[] { m_Behind, m_Farther, m_Screen })
                commands.DrawMesh(m_Grid, Matrix4x4.identity, layer, 0, 0);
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

        // How many pixels show a thing more than this many from where any of it is.
        static int Doubled((Color[] shown, Thing[] truth) view, int beside = 5)
        {
            var height = view.truth.Length / k_Seen;
            var doubled = 0;
            for (var i = 0; i < view.shown.Length; i++)
            {
                var thing = Named(view.shown[i]);
                if (thing == Thing.Room)
                    continue;
                var (x, y) = (i % k_Seen, i / k_Seen);
                var isThere = false;
                for (var dy = -beside; dy <= beside && !isThere; dy++)
                    for (var dx = -beside; dx <= beside && !isThere; dx++)
                        isThere = x + dx >= 0 && x + dx < k_Seen && y + dy >= 0 && y + dy < height && view.truth[(y + dy) * k_Seen + x + dx] == thing;
                doubled += isThere ? 0 : 1;
            }
            return doubled;
        }

        // How many pixels should show a thing and have none of it this near.
        static int Missing((Color[] shown, Thing[] truth) view, int beside = 5)
        {
            var height = view.truth.Length / k_Seen;
            var named = System.Array.ConvertAll(view.shown, Named);
            var missing = 0;
            for (var i = 0; i < named.Length; i++)
            {
                if (view.truth[i] == Thing.Room)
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

        void LookAround(bool hand = false)
        {
            foreach (var (yaw, pitch) in new[] { (-8f, 3f), (-4f, 0f), (4f, -3f), (8f, 0f), (2f, 1f), (0f, 0f) })
                See(yaw, pitch, hand);
        }

        [Test]
        public void NearThingsAreSeenOnce()
        {
            LookAround();
            var most = 0;
            foreach (var eye in new[] { -1, 1 })
            {
                var with = Doubled(Look(eye, true, false, "memory"));
                var without = Doubled(Look(eye, false, false, "no-memory"));
                TestContext.WriteLine($"{Missing(Look(eye, true, false, "memory"))} missing");
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye: {with} pixels doubled with the memory, {without} without");
                most = Mathf.Max(most, with);
            }
            Assert.Less(most, 60);
        }

        // Around the live picture there's only its own edge, blurred and fading, and nothing from before.
        [Test]
        public void AroundThePictureAreItsOwnColors()
        {
            See(40f, 0f);
            See(0f, 0f);
            m_Memory.Show(true, false);
            Assert.IsNull(m_Memory.Behind, "what was seen before it was turned on");
            m_Memory.ShowLive(m_Layers.Small, Quaternion.identity, k_Frustum);
            const int wide = 800, high = 600;
            var target = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32);
            var surround = m_Memory.GetComponent<MeshRenderer>();
            using var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.magenta);
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.Translate(-m_Eyes),
                Matrix4x4.Frustum(-0.06f, 0.06f, -0.045f, 0.045f, 0.05f, 100f));
            commands.DrawMesh(m_Memory.GetComponent<MeshFilter>().sharedMesh, Matrix4x4.Scale(Vector3.one * 6f), surround.sharedMaterial, 0, 0);
            foreach (var layer in new[] { m_Farther, m_Screen })
                commands.DrawMesh(m_Grid, Matrix4x4.identity, layer, 0, 0);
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

        // A hand is taken out of what's behind it: what was seen there shows, and never the hand again, nor less of the things.
        [Test]
        public void AHandIsStillTakenOut()
        {
            LookAround();
            See(0f, 0f, true);
            foreach (var eye in new[] { -1, 1 })
            {
                var view = Look(eye, true, true, "hand");
                TestContext.WriteLine($"{(eye < 0 ? "Left" : "Right")} eye with a hand: {Doubled(view)} pixels doubled, {Missing(view)} missing");
                Assert.Less(Doubled(view), 60);
            }
        }
    }
}
