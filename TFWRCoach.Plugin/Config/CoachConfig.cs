using BepInEx.Configuration;
using UnityEngine;

namespace TFWRCoach.Plugin
{
    public sealed class CoachConfig
    {
        public ConfigEntry<KeyCode> ToggleKey { get; }
        public ConfigEntry<float> Scale { get; }
        public ConfigEntry<float> Opacity { get; }
        public ConfigEntry<bool> ShowOnStart { get; }
        public ConfigEntry<float> WindowX { get; }
        public ConfigEntry<float> WindowY { get; }

        public CoachConfig(ConfigFile config)
        {
            ToggleKey = config.Bind("Overlay", "ToggleKey", KeyCode.F8, "Key that shows or hides the coach overlay.");
            Scale = config.Bind("Overlay", "Scale", 1.0f, new ConfigDescription("Overlay scale.", new AcceptableValueRange<float>(0.75f, 1.5f)));
            Opacity = config.Bind("Overlay", "Opacity", 1.0f, new ConfigDescription("Overlay opacity.", new AcceptableValueRange<float>(0.7f, 1.0f)));
            ShowOnStart = config.Bind("Overlay", "ShowOnStart", true, "Show the overlay when the game starts.");
            WindowX = config.Bind("Overlay", "WindowX", 40f, "Saved overlay X position.");
            WindowY = config.Bind("Overlay", "WindowY", 220f, "Saved overlay Y position.");
        }
    }
}
