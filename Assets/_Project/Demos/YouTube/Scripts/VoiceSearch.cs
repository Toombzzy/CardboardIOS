using System;

namespace CardboardXR.Demos.YouTube
{
    // What the user says, as a search, for an app with a SearchKeyboard: it shows what's being heard, and Heard gets the words once they stop talking.
    // The listening itself is CardboardXRYouTube.mm's, and works without YouTube open.
    public sealed class VoiceSearch
    {
        readonly SearchKeyboard m_Keyboard;

        public VoiceSearch(SearchKeyboard keyboard) => m_Keyboard = keyboard;

        public bool IsListening { get; private set; }
        public event Action<string> Heard;

        // Starts listening, or stops.
        public void Toggle()
        {
            if (IsListening)
            {
                Stop();
                return;
            }
            if (!YouTubeNative.k_Available)
            {
                m_Keyboard.ShowMessage("Searching by voice only works on an iPhone");
                return;
            }
            IsListening = true;
            YouTubeNative.VoiceStart();
            m_Keyboard.ShowListening("");
        }

        public void Stop()
        {
            if (!IsListening)
                return;
            IsListening = false;
            YouTubeNative.VoiceStop();
            m_Keyboard.ShowListening(null);
        }

        // Every frame.
        public void Update()
        {
            if (!IsListening)
                return;
            var state = YouTubeNative.Voice();
            var text = YouTubeNative.VoiceText();
            if (state == VoiceState.Listening)
            {
                m_Keyboard.ShowListening(text);
                return;
            }
            Stop();
            if (state == VoiceState.Done && text.Length > 0)
                Heard?.Invoke(text);
            else if (text.Length > 0)
                m_Keyboard.ShowMessage(text);
        }
    }
}
