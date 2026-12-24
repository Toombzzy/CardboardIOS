namespace CardboardXR.Hands
{
    // Lets the camera image start a 6DoF pinch that the model's 3D hand shape misses. The shape can fit
    // the palm well and still hold the fingertips apart while the image plainly shows them together.
    // The image must be clear about it, more so than when it's the only witness, on k_Results results in
    // a row; and the shape mustn't read a fully open hand, since a thumb and finger pointing away from the
    // camera can line up in the image without touching. A pinch started this way isn't ended by the
    // shape alone, which was reading open all along: the image has to open too, until the shape has
    // agreed once that the fingers are together. Pure, for testing.
    public class ImagePinch
    {
        public const int k_Results = 2;
        // The image's gap counts below this share of the usual limit (PinchGap.CloseRatio).
        public const float k_ClearShare = 0.75f;
        // And has opened once it's this much past the usual limit, in palm widths.
        public const float k_OpenPast = 0.3f;

        int m_Closes;

        // Whether the current pinch rests on the image alone.
        public bool Holds { get; private set; }

        // One new result while not pinched; returns whether it starts a pinch. canStart is false while the
        // hand is turning or edge-on; shapeOpen, whether the 3D shape reads a fully open hand.
        public bool TryStart(float imageGap, float closeRatio, bool canStart, bool shapeOpen)
        {
            m_Closes = canStart && !shapeOpen && imageGap < closeRatio * k_ClearShare ? m_Closes + 1 : 0;
            if (m_Closes < k_Results)
                return false;
            m_Closes = 0;
            Holds = true;
            return true;
        }

        // Starts one at once, for when a second model agrees with the image (PinchVote).
        public void Start()
        {
            m_Closes = 0;
            Holds = true;
        }

        // While pinched: whether the image still holds a pinch it started. shapeClosed: whether the shape
        // now reads the fingers together too, after which the shape decides as usual.
        public bool StillHolds(float imageGap, float closeRatio, bool shapeClosed)
        {
            if (shapeClosed)
                Holds = false;
            return Holds && imageGap <= closeRatio + k_OpenPast;
        }

        public void Reset()
        {
            m_Closes = 0;
            Holds = false;
        }
    }
}
