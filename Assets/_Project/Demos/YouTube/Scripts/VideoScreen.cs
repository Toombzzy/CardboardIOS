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
        PagePicture m_Picture;

        public bool HasPicture { get; private set; }
        // Whether the last picture was of an upright video, such as a Short.
        public bool IsUpright { get; private set; }

        void Awake()
        {
            m_Image = GetComponent<RawImage>();
            m_Image.uvRect = PagePicture.k_UpsideDown;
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
            m_Picture ??= new PagePicture("YouTube Video", YouTubeNative.k_VideoWidth, YouTubeNative.k_VideoHeight);
            var got = YouTubeNative.VideoPicture(m_Picture.Pixels, m_Picture.Size);
            if (got == 0)
                return;
            IsUpright = got == 2;
            if (IsUpright)
                m_Picture.Reshape(YouTubeNative.k_VideoHeight, YouTubeNative.k_VideoWidth);
            else
                m_Picture.Reshape(YouTubeNative.k_VideoWidth, YouTubeNative.k_VideoHeight);
            m_Picture.Show();
            m_Image.texture = m_Picture.Texture;
            m_Image.color = Color.white;
            HasPicture = true;
        }

        void OnDestroy() => m_Picture?.Dispose();
    }
}
