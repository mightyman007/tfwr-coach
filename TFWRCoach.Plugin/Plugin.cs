using System;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Core.Progress;
using TFWRCoach.Plugin.Session;
using UnityEngine;

namespace TFWRCoach.Plugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "mightyman007.tfwrcoach";
        public const string PluginName = "TFWR Coach";
        public const string PluginVersion = "0.2.1";

        internal static ManualLogSource? Log;
        private OverlayController? _overlay;

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo($"{PluginName} v{PluginVersion} loading.");
            Log.LogInfo($"persistentDataPath: {Application.persistentDataPath}");

            var config = new CoachConfig(Config);
            var discovery = SaveLocator.Discover(includeSchema: true);
            Log.LogInfo(discovery.ToLogString());

            var progressPath = Path.Combine(Paths.ConfigPath, "TFWRCoach", "progress.json");
            try
            {
                var progressDirectory = Path.GetDirectoryName(progressPath);
                if (!string.IsNullOrEmpty(progressDirectory))
                {
                    Directory.CreateDirectory(progressDirectory);
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning("Could not create progress directory: " + ex.Message);
            }

            ProgressStore store;
            try
            {
                store = new ProgressStore(progressPath);
                if (!string.IsNullOrEmpty(store.LoadWarning))
                {
                    Log.LogWarning(store.LoadWarning);
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Could not open progress store: " + ex.Message);
                store = new ProgressStore(Path.Combine(Paths.ConfigPath, "TFWRCoach", "progress-fallback.json"));
            }

            var lessons = LessonCatalog.All.Where(l => l.Id <= 7).ToList();
            var session = new LessonSession(store, lessons, Log);

            var overlayObject = new GameObject("TFWRCoach_Overlay");
            DontDestroyOnLoad(overlayObject);
            _overlay = overlayObject.AddComponent<OverlayController>();
            _overlay.Initialize(config, session, Log);
        }
    }
}
