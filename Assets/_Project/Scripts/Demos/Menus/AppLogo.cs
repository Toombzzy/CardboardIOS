using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // The apps' logos, by their Id in the catalog: pictures of 512 by 512 in Assets/_Project/UI/Resources/Logos, with their round corners in them, sharp up close and smooth
    // from afar (LogoImport). An app without one shows its Material icon.
    public static class AppLogo
    {
        // A corner's radius, by the picture's width.
        public const float k_Corner = 70f / 512f;
        public const string k_Originals = "originals";

        static readonly Dictionary<string, Texture2D> s_Known = new();

        // Null if there's none.
        public static Texture2D For(string app)
        {
            if (string.IsNullOrEmpty(app))
                return null;
            if (!s_Known.TryGetValue(app, out var logo) || logo == null)
                s_Known[app] = logo = Resources.Load<Texture2D>("Logos/" + app);
            return logo;
        }

        // Puts it on a surface, or gives null without one.
        public static RawImage Put(RectTransform parent, string app, float size, Vector2 at)
        {
            if (For(app) is not { } logo)
                return null;
            var image = M3.Group("Logo", parent, at, Vector2.one * size).gameObject.AddComponent<RawImage>();
            image.texture = logo;
            image.raycastTarget = false;
            return image;
        }
    }
}
