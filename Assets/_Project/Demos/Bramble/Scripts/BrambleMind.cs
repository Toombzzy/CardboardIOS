using UnityEngine;

namespace CardboardXR.Demos.Bramble
{
    public enum Goal
    {
        Wander,
        Sit,
        Groom,
        Lie,
        Sleep,
        Stretch,
        // To the user, to sit in front of them and look at them.
        Visit,
        JumpUp,
        JumpDown,
    }

    // What Bramble feels like doing next, as a cat would: it mostly wanders and rests, likes high places, stretches after lying down, and comes to see the user now and then.
    // Only the choice: BrambleLife carries it out, in the room as it is. With the same seed it always chooses the same, for testing.
    public sealed class BrambleMind
    {
        // Between two visits, in seconds.
        public const float k_VisitAtLeast = 45f;
        public const float k_VisitAtMost = 110f;

        readonly System.Random m_Random;
        float m_ToVisit;
        bool m_IsCalled;

        public Goal Goal { get; private set; } = Goal.Sit;
        // How long it does it for, in seconds, unless it's over by itself, as a walk is.
        public float Seconds { get; private set; } = 2f;
        // Whether it runs there.
        public bool Runs { get; private set; }

        public BrambleMind(int seed)
        {
            m_Random = new System.Random(seed);
            m_ToVisit = 20f;
        }

        public float Between(float least, float most) => Mathf.Lerp(least, most, (float)m_Random.NextDouble());

        // It's been called: it comes next.
        public void Call() => m_IsCalled = true;
        public bool IsCalled => m_IsCalled;

        public void Pass(float seconds) => m_ToVisit -= seconds;

        // What's next, now that the last is over. isHigh: whether it's up on something. did: whether the last worked out, as there may be nothing to jump onto.
        public Goal Next(bool isHigh, bool did = true)
        {
            var last = Goal;
            Runs = false;
            if (!did && last is Goal.JumpUp or Goal.JumpDown)
            {
                // Somewhere else there may be something.
                Goal = Goal.Wander;
            }
            else if (last is Goal.Lie or Goal.Sleep)
            {
                Goal = Goal.Stretch;
            }
            else if (m_IsCalled || m_ToVisit <= 0f)
            {
                // Down first, if it's up.
                Goal = isHigh && last != Goal.JumpDown ? Goal.JumpDown : Goal.Visit;
                Runs = m_IsCalled;
                if (Goal == Goal.Visit)
                {
                    m_IsCalled = false;
                    m_ToVisit = Between(k_VisitAtLeast, k_VisitAtMost);
                }
            }
            else
            {
                do
                    Goal = Pick(isHigh);
                while (Goal == last && Goal != Goal.Wander);
                Runs = Goal == Goal.Wander && m_Random.NextDouble() < 0.12;
            }
            Seconds = Goal switch
            {
                Goal.Sit => Between(4f, 10f),
                Goal.Groom => Between(8f, 15f),
                Goal.Lie => Between(10f, 24f),
                Goal.Sleep => Between(20f, 45f),
                Goal.Stretch => 2.4f,
                Goal.Visit => Between(8f, 18f),
                _ => 14f,
            };
            return Goal;
        }

        // Up on something it mostly rests; on the floor it mostly walks.
        Goal Pick(bool isHigh)
        {
            var at = m_Random.NextDouble();
            if (isHigh)
                return at < 0.14 ? Goal.Wander : at < 0.3 ? Goal.Sit : at < 0.44 ? Goal.Groom : at < 0.6 ? Goal.Lie : at < 0.7 ? Goal.Sleep : Goal.JumpDown;
            return at < 0.42 ? Goal.Wander : at < 0.52 ? Goal.Sit : at < 0.59 ? Goal.Groom : at < 0.65 ? Goal.Lie : at < 0.68 ? Goal.Sleep : Goal.JumpUp;
        }

        public static string Words(Goal goal, bool isHigh) => goal switch
        {
            Goal.Sit => isHigh ? "Bramble is sitting up high, looking around." : "Bramble is sitting and looking around.",
            Goal.Groom => "Bramble is washing.",
            Goal.Lie => isHigh ? "Bramble is lying down, up high." : "Bramble is lying down.",
            Goal.Sleep => "Bramble is asleep.",
            Goal.Stretch => "Bramble is having a stretch.",
            Goal.Visit => "Bramble is coming to see you.",
            Goal.JumpUp => "Bramble has seen something to jump onto.",
            Goal.JumpDown => "Bramble is coming down.",
            _ => "Bramble is having a look around.",
        };
    }
}
