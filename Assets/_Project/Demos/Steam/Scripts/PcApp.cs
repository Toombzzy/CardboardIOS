using System;
using System.Collections.Generic;
using System.Linq;

namespace CardboardXR.Demos.Steam
{
    // Something the PC can start, as set up in Sunshine.
    public readonly struct PcApp
    {
        public readonly string Id;
        public readonly string Title;

        public PcApp(string id, string title)
        {
            Id = id;
            Title = title;
        }

        public bool IsBigPicture => Title.IndexOf("big picture", StringComparison.OrdinalIgnoreCase) >= 0;
        public bool IsDesktop => Title.Equals("desktop", StringComparison.OrdinalIgnoreCase);

        // One a line, its number and its name with a tab between: Steam's Big Picture first, then the desktop, then the rest in the PC's own order.
        public static List<PcApp> Parse(string text)
        {
            var apps = new List<PcApp>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                var tab = line.IndexOf('\t');
                if (tab > 0 && tab < line.Length - 1)
                    apps.Add(new PcApp(line[..tab], line[(tab + 1)..].Trim()));
            }
            return apps.OrderBy(app => app.IsBigPicture ? 0 : app.IsDesktop ? 1 : 2).ToList();
        }
    }
}
