using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.YouTube
{
    // The video that plays, as a picture on the panel: the player sends each one (eyes.txt). It goes on while another app is in
    // use. A pinch on it carries the window, as on any empty part.
    [RequireComponent(typeof(RawImage))]
    public class VideoScreen : MonoBehaviour
    {
        RawImage m_Image;
        Texture2D m_Texture;
        byte[] m_Pixels;

        public bool HasPicture { get; private set; }
        // Whether the last picture was of an upright video, such as a Short.
        public bool IsUpright { get; private set; }

        void Awake()
        {
            m_Image = GetComponent<RawImage>();
            // Its top row comes first, where Unity's textures start at the bottom.
            m_Image.uvRect = new Rect(0f, 1f, 1f, -1f);
            Clear();
        }

        // Black, until the next video's first picture.
        public void Clear()
        {
            HasPicture = false;
            m_Image.color = Color.black;
        }

        void Update()
        {
            m_Pixels ??= new byte[YouTubeNative.k_VideoWidth * YouTubeNative.k_VideoHeight * 4];
            var got = YouTubeNative.VideoPicture(m_Pixels);
            if (got == 0)
                return;
            IsUpright = got == 2;
            var (width, height) = IsUpright ? (YouTubeNative.k_VideoHeight, YouTubeNative.k_VideoWidth) : (YouTubeNative.k_VideoWidth, YouTubeNative.k_VideoHeight);
            if (m_Texture == null || m_Texture.width != width)
            {
                if (m_Texture != null)
                    Destroy(m_Texture);
                m_Texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "YouTube Video",
                    wrapMode = TextureWrapMode.Clamp,
                };
                m_Image.texture = m_Texture;
            }
            m_Texture.LoadRawTextureData(m_Pixels);
            m_Texture.Apply(false);
            m_Image.color = Color.white;
            HasPicture = true;
        }

        void OnDestroy()
        {
            if (m_Texture != null)
                Destroy(m_Texture);
        }
    }
}
