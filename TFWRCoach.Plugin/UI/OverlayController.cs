using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

namespace TFWRCoach.Plugin
{
    public sealed class OverlayController : MonoBehaviour
    {
        private const int WindowId = 0x5F17C0;
        private CoachConfig? _config;
        private SaveDiscovery _discovery = new SaveDiscovery();
        private ManualLogSource? _log;
        private bool _visible;
        private Rect _windowRect = new Rect(40, 40, 520, 340);
        private string _status = "";

        public void Initialize(CoachConfig config, SaveDiscovery discovery, ManualLogSource log)
        {
            _config = config;
            _discovery = discovery;
            _log = log;
            _visible = config.ShowOnStart.Value;
            _status = "Loaded. F8 toggles the coach.";
        }

        private void Update()
        {
            if (_config == null)
            {
                return;
            }

            if (Input.GetKeyDown(_config.ToggleKey.Value))
            {
                _visible = !_visible;
            }
        }

        private void OnGUI()
        {
            if (!_visible || _config == null)
            {
                return;
            }

            var scale = Mathf.Clamp(_config.Scale.Value, 0.75f, 1.5f);
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            var maxWidth = Screen.width / scale - 20f;
            var maxHeight = Screen.height / scale - 20f;
            _windowRect.width = Mathf.Min(_windowRect.width, Mathf.Max(320f, maxWidth));
            _windowRect.height = Mathf.Min(_windowRect.height, Mathf.Max(200f, maxHeight));
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width / scale - _windowRect.width));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height / scale - _windowRect.height));

            var previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp(_config.Opacity.Value, 0.7f, 1f));
            _windowRect = GUILayout.Window(WindowId, _windowRect, DrawWindow, "TFWR COACH — Phase 0");
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawWindow(int id)
        {
            var title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            var small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };

            GUILayout.Label("Read-only overlay discovery build", title);
            GUILayout.Label("F8 toggles · drag the title bar to move", small);
            GUILayout.Space(4);

            GUILayout.Label("persistentDataPath:", small);
            GUILayout.TextField(_discovery.PersistentDataPath, small);

            GUILayout.Label("Saves found: " + _discovery.Saves.Count, small);
            if (_discovery.Active != null)
            {
                GUILayout.Label("Active save: " + _discovery.Active.Name, small);
                GUILayout.Label("Code files: " + _discovery.Active.CodeFiles.Count, small);
            }

            if (!string.IsNullOrEmpty(_discovery.Error))
            {
                GUILayout.Label("Error: " + _discovery.Error, small);
            }

            GUILayout.Label("Schema keys: " + string.Join(", ", _discovery.SchemaKeys), small);
            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Height(24)))
            {
                _discovery = SaveLocator.Discover();
                _status = "Refreshed.";
                _log?.LogInfo(_discovery.ToLogString());
            }

            if (GUILayout.Button("Copy diagnostics", GUILayout.Height(24)))
            {
                GUIUtility.systemCopyBuffer = BuildDiagnostics();
                _status = "Diagnostics copied to clipboard.";
            }

            if (GUILayout.Button("Hide", GUILayout.Height(24)))
            {
                _visible = false;
            }

            GUILayout.EndHorizontal();

            GUILayout.Label(_status, small);
            GUI.DragWindow(new Rect(0, 0, 10000, 24));
        }

        private string BuildDiagnostics()
        {
            var builder = new StringBuilder();
            builder.AppendLine("TFWR Coach v" + Plugin.PluginVersion);
            builder.AppendLine("Unity: " + Application.unityVersion);
            builder.AppendLine("Screen: " + Screen.width + "x" + Screen.height);
            builder.AppendLine(_discovery.ToLogString());
            return builder.ToString();
        }
    }
}
