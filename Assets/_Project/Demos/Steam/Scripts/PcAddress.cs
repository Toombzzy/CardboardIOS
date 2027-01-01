using System;
using System.Linq;

namespace CardboardXR.Demos.Steam
{
    // Where the gaming PC is: its Tailscale number or name, or its address at home, as typed or pasted.
    public readonly struct PcAddress
    {
        // Sunshine's for plain requests, and its web page's, which is the one people copy.
        public const int k_Port = 47989;
        const int k_PagePort = 47990;

        public readonly string Host;
        public readonly int Port;

        PcAddress(string host, int port)
        {
            Host = host;
            Port = port;
        }

        public bool IsSet => !string.IsNullOrEmpty(Host);

        public override string ToString() => !IsSet ? "" : Port == k_Port ? Host : Host.Contains(':') ? $"[{Host}]:{Port}" : $"{Host}:{Port}";

        // For the log, which doesn't get the address itself.
        public string Kind => !IsSet ? "none" : IsTailscale ? "Tailscale's" : Uri.CheckHostName(Host) == UriHostNameType.Dns ? "a name" : "a number";

        bool IsTailscale
        {
            get
            {
                if (Host.EndsWith(".ts.net") || Host.StartsWith("fd7a:115c:a1e0"))
                    return true;
                // 100.64.0.0/10
                var parts = Host.Split('.');
                return parts.Length == 4 && parts[0] == "100" && int.TryParse(parts[1], out var second) && second is >= 64 and < 128;
            }
        }

        // From what was typed or copied, with or without https:// in front, a page behind it or spaces. False if it can't be an address.
        public static bool TryParse(string text, out PcAddress address)
        {
            address = default;
            var host = new string((text ?? "").Where(c => !char.IsWhiteSpace(c) && c != '\uFEFF').ToArray()).ToLowerInvariant();
            var scheme = host.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0)
                host = host[(scheme + 3)..];
            var end = host.IndexOfAny(new[] { '/', '?', '#' });
            if (end >= 0)
                host = host[..end];

            var port = k_Port;
            var colon = host.LastIndexOf(':');
            if (host.StartsWith("["))
            {
                var close = host.IndexOf(']');
                if (close < 0 || close + 1 < host.Length && !TryPort(host[(close + 1)..], out port))
                    return false;
                host = host[1..close];
            }
            // More than one is an IPv6 address by itself.
            else if (colon >= 0 && host.IndexOf(':') == colon)
            {
                if (!TryPort(host[colon..], out port))
                    return false;
                host = host[..colon];
            }
            host = host.TrimEnd('.');
            if (!IsHost(host))
                return false;
            address = new PcAddress(host, port);
            return true;
        }

        static bool TryPort(string text, out int port)
        {
            port = 0;
            if (text.Length is < 2 or > 6 || text[0] != ':' || !text.Skip(1).All(IsDigit))
                return false;
            port = int.Parse(text[1..]);
            if (port == k_PagePort)
                port = k_Port;
            return port is > 0 and < 65536;
        }

        static bool IsDigit(char c) => c is >= '0' and <= '9';

        static bool IsHost(string host)
        {
            if (host.Length is 0 or > 253)
                return false;
            if (host.Contains(':'))
                return Uri.CheckHostName(host) == UriHostNameType.IPv6 && !host.Contains('%');
            var parts = host.Split('.');
            // Only digits is a number, which has to be whole: 100.101.102 is one that's not finished.
            if (host.All(c => IsDigit(c) || c == '.'))
                return parts.Length == 4 && parts.All(part => part.Length is > 0 and <= 3 && int.Parse(part) < 256);
            return parts.All(part => part.Length is > 0 and <= 63 && part[0] != '-' && part[^1] != '-' && part.All(c => c is >= 'a' and <= 'z' or '-' or '_' || IsDigit(c)));
        }
    }
}
