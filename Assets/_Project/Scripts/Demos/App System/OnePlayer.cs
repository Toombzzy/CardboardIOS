using System;
using System.Collections.Generic;

namespace CardboardXR.Demos
{
    // Of the apps that stream or play videos and music, one plays at a time: YouTube, Crunchyroll, Netflix, Disney+, Spotify and the user's own videos. The one started last
    // does, and the others are paused, and stay so. Games aren't in it, so music can go with them.
    public static class OnePlayer
    {
        // A page says it plays for a moment after it's told to stop. This long after, in seconds, it's told again, so many times.
        public const float k_AgainSeconds = 2f;
        const int k_Times = 3;

        sealed class Player
        {
            public object Owner;
            public Action Pause;
            public bool Playing;
            public bool Stopping;
            public float AskedAt;
            public int Asked;
        }

        static readonly List<Player> s_Players = new();

        // Each time an app looks whether it plays. pause stops it, if it plays, and keeps it from going on by itself after a rest.
        public static void Report(object owner, bool playing, Action pause, float now)
        {
            var player = Find(owner);
            if (player == null)
            {
                player = new Player { Owner = owner, Pause = pause };
                s_Players.Add(player);
            }
            if (player.Stopping)
            {
                if (!playing)
                {
                    player.Stopping = false;
                    return;
                }
                if (now - player.AskedAt < k_AgainSeconds)
                    return;
                if (player.Asked < k_Times)
                {
                    player.Asked++;
                    player.AskedAt = now;
                    pause();
                    return;
                }
                // It won't. It didn't start just now, though, so what did plays on.
                player.Stopping = false;
                player.Playing = true;
                return;
            }
            var started = playing && !player.Playing;
            player.Playing = playing;
            if (!started)
                return;
            foreach (var other in s_Players)
            {
                if (other == player)
                    continue;
                // Also one that rests, or it would go on once it's looked at.
                other.Pause();
                if (!other.Playing)
                    continue;
                other.Playing = false;
                other.Stopping = true;
                other.AskedAt = now;
                other.Asked = 1;
            }
        }

        // It rests, and doesn't say meanwhile. If it goes on after, that counts as starting.
        public static void Rest(object owner)
        {
            if (Find(owner) is { } player)
                player.Playing = player.Stopping = false;
        }

        // It closes.
        public static void Leave(object owner)
        {
            if (Find(owner) is { } player)
                s_Players.Remove(player);
        }

        static Player Find(object owner)
        {
            foreach (var player in s_Players)
            {
                if (player.Owner == owner)
                    return player;
            }
            return null;
        }
    }
}
