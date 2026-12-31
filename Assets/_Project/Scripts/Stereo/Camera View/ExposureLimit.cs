using System;
using System.Globalization;

namespace CardboardXR.Stereo
{
    // The longest the camera may take over one image (CameraShutter). Short is sharp while the head turns, but lamps on the mains flicker twice for each of its waves, and an image
    // shorter than one flicker catches them bright or nearly out: the picture then flashes, all the time. Only one that takes a whole number of flickers always gets the same
    // light. So it's the user's own limit in daylight only, and otherwise one, two, or three or four flickers, by how much light there is.
    //   What the camera says it needs can't be compared between one limit and another: on the phone the same dark room took 6 (seconds times gain) with 33 ms and over 50 with 5.
    // Going by that went back and forth every few seconds. So it only goes longer once the gain has run out, and only shorter when there's far less needed than there was, at the same
    // limit, when the shorter one didn't do; and it waits longer each time that was wrong. Pure, for testing.
    public sealed class ExposureLimit
    {
        // Between two images.
        public const float k_Image = 1f / 60f;
        // The most gain (ISO) in daylight, and from where on there's hardly any left. The iPhone's goes to about 5200.
        const float k_DaylightGain = 500f;
        const float k_NotDaylight = 1000f;
        const float k_NoGainLeft = 4500f;
        // So much less has to be needed than when the shorter one didn't do.
        const float k_Lighter = 2.5f;
        // How many measurements in a row have to say so. The first few after a change are the camera's catching up.
        const int k_ToLonger = 2;
        public const int k_ToShorter = 8;
        const int k_MostToShorter = 512;
        const int k_Settling = 3;
        // Longer again within so many measurements: going shorter was wrong.
        const int k_TooSoon = 60;

        // 0 is the user's own limit, in daylight.
        const int k_Steps = 4;
        readonly float[] m_Failed = new float[k_Steps];
        int m_Step = 1;
        int m_Longer;
        int m_Shorter;
        int m_Settling;
        int m_Since = int.MaxValue / 2;
        int m_Wait = k_ToShorter;
        bool m_WentLonger;

        public int Step => m_Step;

        public void Reset()
        {
            Array.Clear(m_Failed, 0, k_Steps);
            m_Step = 1;
            m_Longer = m_Shorter = m_Settling = 0;
            m_Since = int.MaxValue / 2;
            m_Wait = k_ToShorter;
            m_WentLonger = false;
        }

        // In seconds. setting: the longest the user would like. flicker: from one flicker of the lamps to the next.
        public float Seconds(float setting, float flicker) => m_Step switch
        {
            0 => setting,
            1 => flicker,
            2 => 2f * flicker,
            // As near to two images' time as whole flickers get.
            _ => flicker < 0.009f ? 4f * flicker : 3f * flicker,
        };

        // Each second: how long an image takes, in seconds, its gain, and how many stops darker than it should be it comes out. True if the limit changed.
        public bool Update(float now, float gain, float under, float setting, float flicker)
        {
            m_Since = Math.Min(m_Since + 1, int.MaxValue / 2);
            // Still from before the limit.
            if (now > Seconds(setting, flicker) * 1.15f)
                return false;
            if (m_Settling > 0)
            {
                m_Settling--;
                return false;
            }
            var needed = now * gain;
            if (m_WentLonger)
            {
                m_WentLonger = false;
                m_Failed[m_Step - 1] = needed;
            }
            var tooDark = m_Step == 0 ? gain > k_NotDaylight : gain > k_NoGainLeft && under > 0.3f;
            m_Longer = tooDark && m_Step + 1 < k_Steps ? m_Longer + 1 : 0;
            m_Shorter = IsLighter(needed, setting, flicker) ? m_Shorter + 1 : 0;
            if (m_Longer >= k_ToLonger)
            {
                if (m_Since < k_TooSoon)
                    m_Wait = Math.Min(k_MostToShorter, m_Wait * 2);
                m_WentLonger = true;
                Go(m_Step + 1);
                return true;
            }
            if (m_Shorter < m_Wait)
                return false;
            Go(m_Step - 1);
            m_Since = 0;
            return true;
        }

        bool IsLighter(float needed, float setting, float flicker)
        {
            if (m_Step == 0)
                return false;
            if (m_Step == 1 && (setting >= flicker || needed > setting * k_DaylightGain))
                return false;
            var failed = m_Failed[m_Step - 1];
            return failed <= 0f || needed * k_Lighter < failed;
        }

        void Go(int step)
        {
            m_Step = step;
            m_Longer = m_Shorter = 0;
            m_Settling = k_Settling;
        }

        // Where the mains have 60 waves a second. Everywhere else has 50.
        static readonly string[] k_Sixty =
        {
            "US", "CA", "MX", "BR", "CO", "VE", "EC", "PE", "KR", "TW", "PH", "SA", "CU", "DO", "PR", "GT", "HN", "SV", "NI", "CR", "PA", "GY", "SR", "BS", "BZ",
        };

        // From one flicker of the lamps to the next, in seconds, by the phone's region.
        public static float Flicker(string region) => Array.IndexOf(k_Sixty, region) >= 0 ? 1f / 120f : 1f / 100f;

        public static float FlickerHere()
        {
            try
            {
                return Flicker(RegionInfo.CurrentRegion.TwoLetterISORegionName);
            }
            catch (Exception)
            {
                return Flicker("");
            }
        }
    }
}
