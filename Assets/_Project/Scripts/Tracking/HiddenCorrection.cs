using System;

namespace CardboardXR.Tracking
{
    // How fast the world may be moved to put it right without its being seen to move: in proportion to how
    // fast the head itself moves, which hides it, and not at all while it's still.
    public static class HiddenCorrection
    {
        const double k_Share = 0.15;
        const double k_MaxSpeed = 0.08;
        // Turning the head hides as much as moving it at this many meters a radian.
        const double k_MetersPerRadian = 0.3;
        // Slower than this, in m/s, is a head at rest.
        const double k_RestSpeed = 0.03;

        // Turning the world: this many radians a second for each m/s of motion, up to about 2.5 degrees a second.
        const double k_TurnShare = 0.06;
        const double k_MaxTurn = 0.044;

        // In m/s, for the head's speed in m/s and turn rate in radians a second.
        public static double Speed(double headSpeed, double headTurn)
        {
            var motion = headSpeed + headTurn * k_MetersPerRadian;
            return motion < k_RestSpeed ? 0 : Math.Min(k_MaxSpeed, (motion - k_RestSpeed) * k_Share);
        }

        // In radians a second, for the same.
        public static double TurnSpeed(double headSpeed, double headTurn)
        {
            var motion = headSpeed + headTurn * k_MetersPerRadian;
            return motion < k_RestSpeed ? 0 : Math.Min(k_MaxTurn, (motion - k_RestSpeed) * k_TurnShare);
        }
    }
}
