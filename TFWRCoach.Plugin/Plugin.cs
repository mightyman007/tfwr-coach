using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace TFWRCoach.Plugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "mightyman007.tfwrcoach";
        public const string PluginName = "TFWR Coach";
        public const string PluginVersion = "0.0.1";

        internal static ManualLogSource? Log;
        private OverlayController? _overlay;

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo($"{PluginName} v{PluginVersion} loading.");
            Log.LogInfo($"persistentDataPath: {Application.persistentDataPath}");

            var config = new CoachConfig(Config);
            var discovery = SaveLocator.Discover();
            Log.LogInfo(discovery.ToLogString());

            var overlayObject = new GameObject("TFWRCoach_Overlay");
            DontDestroyOnLoad(overlayObject);
            _overlay = overlayObject.AddComponent<OverlayController>();
            _overlay.Initialize(config, discovery, Log);
        }
    }
}
