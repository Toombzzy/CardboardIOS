using System.Collections.Generic;
using UnityEngine;

namespace CardboardXR.Demos.Steam
{
    // The user's gaming PC: where it is and what it can start. Steam's page in the app library and its window share it. Logs [Steam], without the address or any name.
    public static class SteamPc
    {
        const string k_AddressKey = "Steam.Address";

        static PcAddress? s_Address;
        static (SteamState state, SteamProblem problem) s_Logged;

        public static bool IsBuilt => SteamNative.k_Available && SteamNative.IsBuilt;
        // What it can start, as it last said.
        public static List<PcApp> Apps { get; private set; } = new();
        // Goes up with every new list.
        public static int Changes { get; private set; }
        // A picture is on its way, or shown. Asking the PC who it is would end that.
        public static bool IsPlaying { get; set; }

        public static PcAddress Address
        {
            get
            {
                if (s_Address is { } known)
                    return known;
                PcAddress.TryParse(PlayerPrefs.GetString(k_AddressKey, ""), out var kept);
                s_Address = kept;
                return kept;
            }
            set
            {
                s_Address = value;
                if (value.IsSet)
                    PlayerPrefs.SetString(k_AddressKey, value.ToString());
                else
                    PlayerPrefs.DeleteKey(k_AddressKey);
                PlayerPrefs.Save();
                Set(new List<PcApp>());
            }
        }

        // Asks the PC who it is and what it can start, unless it's busy with something that this would end.
        public static void Look()
        {
            if (IsPlaying || !IsBuilt || !Address.IsSet || SteamNative.State is SteamState.Looking or SteamState.Pairing)
                return;
            SteamNative.Look(Address.Host, Address.Port);
            // An answer that's here before the next Update is still a new one.
            s_Logged = (SteamState.Looking, SteamProblem.None);
        }

        public static void Forget()
        {
            SteamNative.Forget();
            Address = default;
            Debug.Log("[Steam] Forgot the PC and the keys");
        }

        // What it has answered by now. A PC that's no longer there keeps its list until it's known why.
        public static void Update()
        {
            var now = (SteamNative.State, SteamNative.Problem);
            if (now == s_Logged)
                return;
            s_Logged = now;
            Log(now.State, now.Problem);
            if (now.State == SteamState.Ready)
                Set(PcApp.Parse(SteamNative.Apps));
            else if (now.State is SteamState.Failed or SteamState.NotPaired)
                Set(new List<PcApp>());
        }

        // Public, for testing and pictures.
        public static void Set(List<PcApp> apps)
        {
            Apps = apps;
            Changes++;
        }

        // Something picked earlier may have been taken off the PC's list since.
        public static PcApp App(string id)
        {
            foreach (var app in Apps)
            {
                if (app.Id == id)
                    return app;
            }
            return new PcApp(id, "it");
        }

        static void Log(SteamState state, SteamProblem problem)
        {
            if (state == SteamState.Failed)
                Debug.LogWarning($"[Steam] Failed: {problem} ({SteamNative.Detail}), Tailscale {(SteamNative.TailscaleIsOn ? "on" : "off")}");
            else if (state != SteamState.Off)
                Debug.Log($"[Steam] {state}{(problem != SteamProblem.None ? $", {problem}" : "")}, Tailscale {(SteamNative.TailscaleIsOn ? "on" : "off")}");
        }
    }
}
