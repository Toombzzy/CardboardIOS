using UnityEngine;

namespace CardboardXR.Demos.Pets
{
    public enum BirdGoal
    {
        Watch,
        Preen,
        Shake,
        Stretch,
        Nap,
        // A few steps on foot.
        Walk,
        // To another perch.
        Fly,
        // Around the room first.
        Lap,
        // To near the user, to look at them.
        Visit,
    }

    // What Thistle feels like doing next, as a parrot would: it likes to sit high and watch, sees to its feathers a lot, flies to another perch now and then, hardly stays on the floor, and
    // comes to see the user. Only the choice: ThistleLife carries it out, in the room as it is. With the same seed it always chooses the same, for testing.
    public sealed class ThistleMind
    {
        // Between two visits, in seconds.
        public const float k_VisitAtLeast = 50f;
        public const float k_VisitAtMost = 120f;

        readonly System.Random m_Random;
        float m_ToVisit = 24f;
        bool m_IsCalled, m_IsStartled;

        public BirdGoal Goal { get; private set; } = BirdGoal.Watch;
        // How long it does it for, in seconds, unless it's over by itself.
        public float Seconds { get; private set; } = 3f;

        public ThistleMind(int seed) => m_Random = new System.Random(seed);

        public float Between(float least, float most) => Mathf.Lerp(least, most, (float)m_Random.NextDouble());

        // It's been called: it comes next.
        public void Call() => m_IsCalled = true;
        // Something came too near, such as a cat: it's off.
        public void Startle() => m_IsStartled = true;
        public void Pass(float seconds) => m_ToVisit -= seconds;

        // What's next, now that the last is over. isHigh: whether it's up on something. did: whether the last worked out, as there may be nowhere to fly to.
        public BirdGoal Next(bool isHigh, bool did = true)
        {
            var last = Goal;
            if (!did)
                Goal = BirdGoal.Watch;
            else if (m_IsStartled)
                Goal = BirdGoal.Fly;
            else if (m_IsCalled || m_ToVisit <= 0f)
            {
                Goal = BirdGoal.Visit;
                m_IsCalled = false;
                m_ToVisit = Between(k_VisitAtLeast, k_VisitAtMost);
            }
            else if (last == BirdGoal.Nap)
                Goal = BirdGoal.Stretch;
            else if (last == BirdGoal.Preen && Between(0f, 1f) < 0.6f)
                // Once its feathers are in order it shakes them into place.
                Goal = BirdGoal.Shake;
            else
            {
                do
                    Goal = Pick(isHigh);
                while (Goal == last);
            }
            m_IsStartled = false;
            Seconds = Goal switch
            {
                BirdGoal.Watch => Between(3f, 9f),
                BirdGoal.Preen => Between(8f, 17f),
                BirdGoal.Shake => 2.3f,
                BirdGoal.Stretch => 5.8f,
                BirdGoal.Nap => Between(25f, 50f),
                BirdGoal.Visit => Between(9f, 18f),
                _ => 12f,
            };
            return Goal;
        }

        BirdGoal Pick(bool isHigh)
        {
            var at = m_Random.NextDouble();
            if (isHigh)
                return at < 0.25 ? BirdGoal.Watch : at < 0.47 ? BirdGoal.Preen : at < 0.53 ? BirdGoal.Shake : at < 0.61 ? BirdGoal.Stretch : at < 0.67 ? BirdGoal.Nap : at < 0.75 ? BirdGoal.Walk
                    : at < 0.94 ? BirdGoal.Fly : BirdGoal.Lap;
            return at < 0.18 ? BirdGoal.Watch : at < 0.24 ? BirdGoal.Preen : at < 0.28 ? BirdGoal.Shake : at < 0.55 ? BirdGoal.Walk : at < 0.94 ? BirdGoal.Fly : BirdGoal.Lap;
        }

        // For under its picture.
        public static string Words(BirdGoal goal, bool isHigh) => goal switch
        {
            BirdGoal.Watch => isHigh ? "Watching from up high" : "Looking around",
            BirdGoal.Preen => "Preening",
            BirdGoal.Shake => "Fluffing up",
            BirdGoal.Stretch => "Having a stretch",
            BirdGoal.Nap => "Asleep",
            BirdGoal.Walk => "Out for a walk",
            BirdGoal.Visit => "Coming to see you",
            _ => "Off to another perch",
        };
    }
}
