using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Stereo
{
    // The Menu size setting and "uiScale" launch option: how much bigger than Android XR's sizes the
    // Material UI is drawn, in percent (default M3Theme.k_DefaultCardboardScale). Set before the first
    // scene loads, so every M3Canvas wakes with it, and on every canvas there is when it changes.
    static class UiScaleOption
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            VisionSettings.Changed -= OnSettingChanged;
            VisionSettings.Changed += OnSettingChanged;
            var percent = VisionSettings.MenuSize.Value;
            if (percent <= 0f)
                return;
            M3Theme.CardboardScale = percent / 100f;
            Debug.Log($"[Stereo] UI scale {M3Theme.CardboardScale:F2} times Android XR's sizes");
        }

        static void OnSettingChanged(VisionSetting setting)
        {
            if (setting != VisionSettings.MenuSize)
                return;
            M3Theme.CardboardScale = setting.Value / 100f;
            foreach (var canvas in Object.FindObjectsByType<M3Canvas>(FindObjectsInactive.Include))
                canvas.Apply();
        }
    }
}
