using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CardboardXR.Stereo
{
    // Where the room's light comes from. ARKit doesn't say, but the brightest place in what the camera has seen so far (RoomMemory) is a lamp or a
    // window. Every couple of seconds a tiny copy of that is read back, without waiting for it, and looked through; the rest
    // of the time this costs nothing. Without one place that's clearly it, light counts as coming from straight above. CoreServices makes it. Logs [Light].
    public class RoomLight : MonoBehaviour
    {
        public const int k_Width = 64;
        public const int k_Height = 32;
        const float k_LookSeconds = 2f;
        const float k_EaseSeconds = 1.5f;
        // A lamp near eye level would throw a shadow right across the room. At most this far aside for each meter down.
        public const float k_MostSlope = 0.6f;
        // From this much above level, as the sine: lamps and windows, not a shiny floor.
        const float k_LowestUp = 0.08f;
        // The brightest share of what's seen, about a ceiling lamp's, and all that's nearly as bright is the light, if it's so much brighter than
        // the rest and mostly in one place.
        const float k_Share = 0.004f;
        const float k_Nearly = 0.85f;
        const float k_Brighter = 1.5f;
        const float k_OnePlace = 0.8f;
        // Less than this share of the directions above seen says nothing yet.
        const float k_EnoughSeen = 0.08f;

        PassthroughController m_Passthrough;
        float m_NextLook;
        bool m_IsReading;
        // Toward it, in session space.
        Vector3? m_Toward;
        bool m_WasFound;

        // How far a shadow moves aside for each meter it falls, in the world.
        public static Vector3 Slope { get; private set; }

        public void Initialize(PassthroughController passthrough) => m_Passthrough = passthrough;

        void OnDestroy() => Slope = Vector3.zero;

        void Update()
        {
            // Only the windows' shadows need it.
            var on = m_Passthrough.IsLive && VisionSettings.WindowShadows.On;
            var target = on && m_Toward is { } toward ? SlopeFrom(m_Passthrough.SessionRotation * toward) : Vector3.zero;
            Slope = Vector3.Lerp(Slope, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_EaseSeconds));
            if (!on || m_IsReading || Time.unscaledTime < m_NextLook || m_Passthrough.RoomSeen is not { } seen || !SystemInfo.supportsAsyncGPUReadback)
                return;
            m_NextLook = Time.unscaledTime + k_LookSeconds;
            m_IsReading = true;
            Read(seen, request =>
            {
                m_IsReading = false;
                if (this == null || request.hasError)
                    return;
                m_Toward = Find(request.GetData<Color32>(), k_Width, k_Height);
                if (m_Toward.HasValue == m_WasFound)
                    return;
                m_WasFound = m_Toward.HasValue;
                Debug.Log(m_Toward is { } at ? $"[Light] The room's light is {Mathf.Asin(at.y) * Mathf.Rad2Deg:F0} degrees up" : "[Light] No one light stands out in the room");
            });
        }

        // Halves it until it's tiny, so that no lamp falls between the pixels. Public, for testing.
        public static AsyncGPUReadbackRequest Read(Texture map, System.Action<AsyncGPUReadbackRequest> done)
        {
            var from = map;
            RenderTexture last = null;
            var size = new Vector2Int(map.width, map.height);
            do
            {
                size = new Vector2Int(Mathf.Max(k_Width, size.x / 2), Mathf.Max(k_Height, size.y / 2));
                var to = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32);
                to.filterMode = FilterMode.Bilinear;
                Graphics.Blit(from, to);
                if (last != null)
                    RenderTexture.ReleaseTemporary(last);
                from = last = to;
            }
            while (size.x > k_Width || size.y > k_Height);
            var request = AsyncGPUReadback.Request(last, 0, TextureFormat.RGBA32, done);
            RenderTexture.ReleaseTemporary(last);
            return request;
        }

        // Toward the light, in a map of directions laid out as RoomMemory's, or null without a clear one. Public, for testing.
        public static Vector3? Find(NativeArray<Color32> map, int width, int height)
        {
            // How much of the view has each brightness, to know what counts as the brightest.
            var amounts = new float[256];
            float seen = 0f, above = 0f, sum = 0f;
            for (var y = 0; y < height; y++)
            {
                var pitch = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
                if (Mathf.Sin(pitch) < k_LowestUp)
                    continue;
                var weight = Mathf.Cos(pitch);
                for (var x = 0; x < width; x++)
                {
                    above += weight;
                    if (Brightness(map[y * width + x]) is not { } bright)
                        continue;
                    amounts[(int)(bright * 255f)] += weight;
                    seen += weight;
                    sum += weight * bright;
                }
            }
            if (seen < k_EnoughSeen * above)
                return null;
            var least = 255;
            for (var left = seen * k_Share - amounts[255]; left > 0f && least > 0; left -= amounts[least])
                least--;
            least = (int)(least * k_Nearly);

            var toward = Vector3.zero;
            float all = 0f, light = 0f;
            for (var y = 0; y < height; y++)
            {
                var pitch = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
                if (Mathf.Sin(pitch) < k_LowestUp)
                    continue;
                var across = Mathf.Cos(pitch);
                for (var x = 0; x < width; x++)
                {
                    if (Brightness(map[y * width + x]) is not { } bright || (int)(bright * 255f) < least)
                        continue;
                    var yaw = ((x + 0.5f) / width - 0.5f) * 2f * Mathf.PI;
                    toward += across * new Vector3(Mathf.Sin(yaw) * across, Mathf.Sin(pitch), Mathf.Cos(yaw) * across);
                    all += across;
                    light += across * bright;
                }
            }
            if (all <= 0f || light / all < k_Brighter * sum / seen || toward.magnitude < k_OnePlace * all)
                return null;
            return toward.normalized;
        }

        // About as much light as it is, or null where nothing has been seen. The color is already multiplied by the alpha.
        static float? Brightness(Color32 pixel)
        {
            if (pixel.a < 128)
                return null;
            var shown = Mathf.Min(1f, (0.3f * pixel.r + 0.6f * pixel.g + 0.1f * pixel.b) / pixel.a);
            return shown * shown;
        }

        // Public, for testing.
        public static Vector3 SlopeFrom(Vector3 toward)
        {
            var aside = new Vector3(-toward.x, 0f, -toward.z) / Mathf.Max(toward.y, 0.05f);
            return Vector3.ClampMagnitude(aside, k_MostSlope);
        }
    }
}
