namespace CardboardXR.Demos.Steam
{
    // What Steam's page in the app library and its window say, and what can be done about it.
    public static class SteamWords
    {
        public const string k_NoAddress = "Press Address and type your gaming PC's number from Tailscale. It starts with 100.\nOr copy it on this phone, then press Paste.";
        public const string k_Pick = "Press Your PC and pick what to open.";
        public const string k_BadAddress = "That isn't an address. It looks like 100.101.102.103";
        public const string k_BadPaste = "What you copied isn't a PC's address. In the Tailscale app, press your PC and copy the number that starts with 100.";

        // pc: its name, or "" until it's known.
        public static string For(SteamState state, SteamProblem problem, bool hasPin, string pc)
        {
            var name = string.IsNullOrEmpty(pc) ? "Your PC" : pc;
            return state switch
            {
                SteamState.Looking => "Looking for your PC…",
                SteamState.NotPaired => problem == SteamProblem.Forgotten
                    ? $"{name} no longer knows this phone. Press Pair to let it in again."
                    : $"{name} is there. Press Pair to let this phone in.",
                SteamState.Pairing => hasPin ? "On the PC, open Sunshine's page, choose PIN, and type this number. Any device name will do." : "Getting a PIN ready…",
                SteamState.Ready => $"Paired with {name}.",
                SteamState.Failed => For(problem),
                _ => "Press Connect to look for your PC.",
            };
        }

        // The same in the window, which has only some of the buttons.
        public static string InWindow(SteamState state, SteamProblem problem, string pc) => CanPair(state, problem) ? For(state, problem, false, pc) + "\nThat button is under Your PC, below."
            : state == SteamState.Failed && problem == SteamProblem.NotFound ? For(problem) + "\nIt's under Your PC, below."
            : state == SteamState.Failed ? For(problem).Replace("press Connect", "press Try again") : "Your PC isn't ready yet. Press Try again.";

        static string For(SteamProblem problem) => problem switch
        {
            SteamProblem.NoNetwork => "This phone has no internet. Turn on Wi-Fi or mobile data, then press Connect.",
            SteamProblem.NotAllowed => "iOS is keeping this app off your home network. On the phone, open Settings > Privacy & Security > Local Network, switch this app on, then press Connect.",
            SteamProblem.TailscaleOff => "Tailscale is off on this phone. Open the Tailscale app and switch it on, then press Connect.",
            SteamProblem.NotFound => "There's no PC by that name. Check the address. The number that starts with 100 in Tailscale works best.",
            SteamProblem.NoAnswer => "Your PC isn't answering. It may be asleep or off, or Tailscale may be off on it. Wake it, then press Connect.",
            SteamProblem.Refused => "Your PC is awake, but Sunshine isn't running on it. Start Sunshine there, then press Connect.",
            SteamProblem.WrongPin => "That wasn't the right PIN. Press Pair for a new one.",
            SteamProblem.PinLate => "The PIN wasn't typed in in time, or the connection was cut. Press Pair for a new one.",
            SteamProblem.Declined => "Your PC turned this phone down. Press Pair to try again.",
            SteamProblem.Busy => "Your PC is already pairing with something. Restart Sunshine on it, then press Pair.",
            SteamProblem.OtherPc => "This isn't the PC you paired with, or Sunshine was installed on it again. If it's yours, press Pair.",
            SteamProblem.Keys => "The phone couldn't keep its keys safe. Restart the phone, then press Connect.",
            _ => "Something answered, but not the way Sunshine does. Update Sunshine on your PC, then press Connect.",
        };

        // Why there's no picture, or no longer.
        public static string For(SteamStreamProblem problem) => problem switch
        {
            SteamStreamProblem.NoAnswer => "Your PC stopped answering. Check that it's awake, then press Try again.",
            SteamStreamProblem.Forgotten => "Your PC no longer knows this phone. Press Your PC, then Pair.",
            SteamStreamProblem.NoScreen => "Your PC has no picture to send. Its screen has to be on, and nobody may be locked out at the sign-in page. Then press Try again.",
            SteamStreamProblem.Declined => "Your PC couldn't open that. Try Desktop, or restart Sunshine, then press Try again.",
            SteamStreamProblem.Blocked => "Your PC started it, but the connection for the picture didn't open. Restart Sunshine on it, then press Try again.",
            SteamStreamProblem.NoVideo => "Your PC started it, but no picture came through. Its firewall may be stopping Sunshine. Then press Try again.",
            SteamStreamProblem.EndedThere => "It was ended on the PC. Press Try again to open something again.",
            SteamStreamProblem.Protected => "What's on the PC's screen may not be shown elsewhere. Close it there, then press Try again.",
            _ => "The connection was lost. Press Try again to go on where you were.",
        };

        // Worth trying again by itself, if it ran before.
        //   A PC that still thinks the lost connection is there, or whose screen is only just waking up, says it has no screen.
        public static bool MayComeBack(SteamStreamProblem problem) =>
            problem is SteamStreamProblem.Lost or SteamStreamProblem.NoAnswer or SteamStreamProblem.NoVideo or SteamStreamProblem.Blocked or SteamStreamProblem.NoScreen;

        // How playing over this connection will feel, from how long the PC takes to answer, in milliseconds. 0 while it's being measured.
        public static string Speed(int delay, int worst)
        {
            if (delay <= 0)
                return "Checking the connection…";
            var words = Usual(delay);
            return worst - delay > k_Uneven ? words + $" Up to {worst} ms at times, which stutters." : words;
        }

        // Without what it is at times, where there's only room for one line.
        public static string Usual(int delay) => delay <= 0 ? "Checking the connection…"
            : $"The PC answers in {delay} ms: " + (delay <= k_Quick ? "quick enough for any game." : delay <= k_Fair ? "fine for most games, late for fast ones." : "slow, games will feel late.");

        const int k_Quick = 40;
        const int k_Fair = 80;
        const int k_Uneven = 50;

        public static bool CanPair(SteamState state, SteamProblem problem) => state == SteamState.NotPaired ||
            state == SteamState.Failed && problem is SteamProblem.WrongPin or SteamProblem.PinLate or SteamProblem.Declined or SteamProblem.Busy or SteamProblem.OtherPc;

        // Whether coming back to the app may have mended it: the user was sent to Settings, or to Tailscale.
        public static bool MayBeMended(SteamState state, SteamProblem problem) => state == SteamState.Failed &&
            problem is SteamProblem.NoNetwork or SteamProblem.NotAllowed or SteamProblem.TailscaleOff or SteamProblem.NoAnswer or SteamProblem.Refused;
    }
}
