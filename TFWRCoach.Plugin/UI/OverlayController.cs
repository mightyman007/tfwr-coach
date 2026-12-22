using System;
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
        private bool _inputWarningLogged;
        private bool _inputUnavailable;
        private Rect _windowRect = new Rect(40, 40, 520, 340);
        private string _status = "";
        private GUIStyle? _titleStyle;
        private GUIStyle? _smallStyle;
        private GUIStyle? _windowStyle;
        private Texture2D? _panelTexture;
        private bool _loggedFirstDraw;

        public void Initialize(CoachConfig config, SaveDiscovery discovery, ManualLogSource log)
        {
            _config = config;
            _discovery = discovery;
            _log = log;
            _visible = config.ShowOnStart.Value;
            _windowRect = new Rect(
                Mathf.Max(0f, config.WindowX.Value),
                Mathf.Max(0f, config.WindowY.Value),
                _windowRect.width,
                _windowRect.height);
            _status = "Loaded. F8 toggles the coach.";
        }

        private void Update()
        {
            if (_config == null)
            {
                return;
            }

            try
            {
                if (Input.GetKeyDown(_config.ToggleKey.Value))
                {
                    _visible = !_visible;
                }
            }
            catch (Exception ex)
            {
                _inputUnavailable = true;
                if (!_inputWarningLogged)
                {
                    _inputWarningLogged = true;
                    _log?.LogWarning("Legacy Input is unavailable; relying on the IMGUI key fallback. " + ex.GetType().Name);
                }
            }
        }

        private void OnDestroy()
        {
            if (_config == null)
            {
                return;
            }

            try
            {
                _config.WindowX.Value = _windowRect.x;
                _config.WindowY.Value = _windowRect.y;
            }
            catch
            {
                // Config persistence must never crash shutdown.
            }

            if (_panelTexture != null)
            {
                Destroy(_panelTexture);
                _panelTexture = null;
            }
        }

        private void EnsureStyles()
        {
            if (_smallStyle != null && _windowStyle != null)
            {
                return;
            }

            _panelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _panelTexture.SetPixel(0, 0, new Color(0.055f, 0.1f, 0.075f, 0.97f));
            _panelTexture.Apply();

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(12, 12, 28, 12)
            };
            foreach (var state in new[]
                     {
                         _windowStyle.normal, _windowStyle.hover, _windowStyle.active, _windowStyle.focused,
                         _windowStyle.onNormal, _windowStyle.onHover, _windowStyle.onActive, _windowStyle.onFocused
                     })
            {
                state.background = _panelTexture;
                state.textColor = new Color(1f, 0.86f, 0.6f);
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            _titleStyle.normal.textColor = new Color(1f, 0.86f, 0.6f);

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            _smallStyle.normal.textColor = new Color(0.94f, 0.96f, 0.9f);
        }

        private void OnGUI()
        {
            if (_config == null)
            {
                return;
            }

            // IMGUI fallback only if legacy Input is unavailable; otherwise both paths
            // would see the same keydown and toggle twice in one frame.
            var current = Event.current;
            if (_inputUnavailable &&
                current != null &&
                current.type == EventType.KeyDown &&
                current.keyCode == _config.ToggleKey.Value)
            {
                _visible = !_visible;
                current.Use();
                return;
            }

            if (!_visible)
            {
                return;
            }

            if (Event.current != null && Event.current.type == EventType.MouseDown)
            {
                _log?.LogInfo("Overlay MouseDown gui=" + Event.current.mousePosition + " input=" + Input.mousePosition);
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
            EnsureStyles();
            if (!_loggedFirstDraw)
            {
                _loggedFirstDraw = true;
                _log?.LogInfo("Overlay OnGUI first draw at " + Screen.width + "x" + Screen.height + ".");
            }

            _windowRect = GUILayout.Window(WindowId, _windowRect, DrawWindow, "TFWR COACH — Phase 0", _windowStyle);
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawWindow(int id)
        {
            GUILayout.Label("Read-only overlay discovery build", _titleStyle);
            GUILayout.Label("F8 toggles · drag the title bar to move", _smallStyle);
            GUILayout.Space(4);

            GUILayout.Label("persistentDataPath:", _smallStyle);
            GUILayout.Label(string.IsNullOrEmpty(_discovery.PersistentDataPath)
                ? "(not available)"
                : _discovery.PersistentDataPath, _smallStyle);

            GUILayout.Label("Saves found: " + _discovery.Saves.Count, _smallStyle);
            if (_discovery.Active != null)
            {
                GUILayout.Label("Active save: " + _discovery.Active.Name, _smallStyle);
                GUILayout.Label("Code files: " + _discovery.Active.CodeFiles.Count, _smallStyle);
            }

            if (!string.IsNullOrEmpty(_discovery.Error))
            {
                GUILayout.Label("Error: " + _discovery.Error, _smallStyle);
            }

            GUILayout.Label("Schema keys: " + string.Join(", ", _discovery.SchemaKeys), _smallStyle);
            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Height(24)))
            {
                _log?.LogInfo("Refresh clicked");
                _discovery = SaveLocator.Discover();
                _status = "Refreshed.";
                _log?.LogInfo(_discovery.ToLogString());
            }

            if (GUILayout.Button("Copy diagnostics", GUILayout.Height(24)))
            {
                _log?.LogInfo("Copy clicked");
                GUIUtility.systemCopyBuffer = BuildDiagnostics();
                _status = "Diagnostics copied to clipboard.";
            }

            if (GUILayout.Button("Hide", GUILayout.Height(24)))
            {
                _log?.LogInfo("Hide clicked");
                _visible = false;
            }

            GUILayout.EndHorizontal();

            GUILayout.Label(_status, _smallStyle);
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
