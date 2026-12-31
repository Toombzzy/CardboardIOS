namespace CardboardXR.Stereo
{
    public enum RoomState
    {
        // Nothing saved, or 6DoF is off.
        None,
        // AR has been given the saved room, and is comparing it with what it sees. There's no position meanwhile.
        Looking,
        Recognized,
        // It didn't find it, and has started afresh.
        NotRecognized,
    }

    // Whether AR has recognized the saved room. While it looks it says it isn't tracking, and it can go on
    // looking forever, so it's given k_GiveUpSeconds, or less. It may still be tracking from before for a moment after
    // it's given the room, which doesn't count.
    public sealed class RoomRecognition
    {
        public const float k_GiveUpSeconds = 15f;
        // Where the room can be found by its shape as well, which doesn't keep the view waiting for its position.
        public const float k_GiveUpSoonSeconds = 3f;
        // Tracking has to last this long, in seconds.
        const float k_SureSeconds = 0.3f;
        // The most one frame counts, so time in the background doesn't.
        const float k_MaxStep = 0.25f;

        float m_LookedFor;
        float m_TrackedFor;
        bool m_HasLooked;
        float m_GiveUp = k_GiveUpSeconds;

        public RoomState State { get; private set; }

        public void Look(float giveUp = k_GiveUpSeconds)
        {
            m_GiveUp = giveUp;
            State = RoomState.Looking;
            m_LookedFor = m_TrackedFor = 0f;
            m_HasLooked = false;
        }

        public void Stop() => State = RoomState.None;

        // The room was just saved from this very session, so it's known.
        public void Know() => State = RoomState.Recognized;

        // Each frame: true when State has changed.
        public bool Update(bool tracking, float deltaTime)
        {
            if (State != RoomState.Looking)
                return false;
            var step = deltaTime < k_MaxStep ? deltaTime : k_MaxStep;
            m_LookedFor += step;
            m_HasLooked |= !tracking;
            m_TrackedFor = tracking && m_HasLooked ? m_TrackedFor + step : 0f;
            if (m_TrackedFor >= k_SureSeconds)
                State = RoomState.Recognized;
            else if (m_LookedFor >= m_GiveUp && m_TrackedFor <= 0f)
                State = RoomState.NotRecognized;
            return State != RoomState.Looking;
        }
    }
}
