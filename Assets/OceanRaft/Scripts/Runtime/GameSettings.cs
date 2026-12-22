using System;
using UnityEngine;

namespace OceanRaft
{
    /// 使用者設定，存在 PlayerPrefs。
    public static class GameSettings
    {
        public static event Action Changed;
        static float F(string k, float d) => PlayerPrefs.GetFloat("or." + k, d);
        static void S(string k, float v) { if (Mathf.Approximately(F(k, float.NaN), v)) return; PlayerPrefs.SetFloat("or." + k, v); Changed?.Invoke(); }
        public static float Sway { get => F("sway", .5f); set => S("sway", Mathf.Clamp01(value)); }
        public static float MouseSpeed { get => F("mouse", 1f); set => S("mouse", Mathf.Clamp(value, .1f, 4f)); }
        public static bool InvertY { get => F("invert", 0) > .5f; set => S("invert", value ? 1 : 0); }
        public static float Fov { get => F("fov", 62f); set => S("fov", Mathf.Clamp(value, 45, 95)); }
        public static bool Flash { get => F("flash", 1) > .5f; set => S("flash", value ? 1 : 0); }
        public static bool Taa { get => F("taa", 0) > .5f; set => S("taa", value ? 1 : 0); }
        public static bool VSync { get => F("vsync", 1) > .5f; set => S("vsync", value ? 1 : 0); }
        public static bool Fullscreen { get => F("full", 1) > .5f; set => S("full", value ? 1 : 0); }
        public static int Quality { get => Mathf.RoundToInt(F("quality", -1)); set => S("quality", value); }
        public static float Brightness { get => F("bright", 0); set => S("bright", Mathf.Clamp(value, -1.5f, 1.5f)); }
        public static float Master { get => F("vMaster", .9f); set => S("vMaster", Mathf.Clamp01(value)); }
        public static float Sea { get => F("vSea", 1f); set => S("vSea", Mathf.Clamp01(value)); }
        public static float Weather { get => F("vWeather", 1f); set => S("vWeather", Mathf.Clamp01(value)); }
        public static float Life { get => F("vLife", 1f); set => S("vLife", Mathf.Clamp01(value)); }
        public static float DayMinutes { get => F("dayMin", 24f); set => S("dayMin", Mathf.Clamp(value, 4, 120)); }
        public static bool AutoWeather { get => F("autoW", 1) > .5f; set => S("autoW", value ? 1 : 0); }
        public static void Save() => PlayerPrefs.Save();
    }
}
