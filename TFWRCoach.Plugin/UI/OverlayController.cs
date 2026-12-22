using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using TFWRCoach.Core.Lessons;
using TFWRCoach.Plugin.Session;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TFWRCoach.Plugin
{
    public sealed class OverlayController : MonoBehaviour
    {
        private const float RefreshInterval = 0.75f;
        private const string CourseBaseUrl = "https://mightyman007.github.io/the-farmer-was-replaced-course/#";

        private CoachConfig? _config;
        private LessonSession? _session;
        private ManualLogSource? _log;
        private Canvas? _canvas;
        private RectTransform? _panelRect;
        private RectTransform? _badgeRect;
        private GameObject? _panelGo;
        private GameObject? _badgeGo;
        private GameObject? _ownedEventSystem;
        private CanvasGroup? _panelGroup;
        private Text? _headerText;
        private Text? _titleText;
        private Text? _recapText;
        private Text? _goalsText;
        private Text? _hintsText;
        private Text? _statusText;
        private Text? _footerText;
        private Text? _badgeText;
        private Button? _prevButton;
        private Button? _nextButton;
        private Button? _hintsButton;
        private Font? _font;
        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private bool _visible;
        private bool _collapsed;
        private bool _hintsVisible;
        private bool _inputWarningLogged;
        private float _lastRefresh;
        private float _createdAt;
        private float _nextEventSystemCheck;

        private static readonly Color PanelColor = new Color(0.055f, 0.10f, 0.075f, 0.97f);
        private static readonly Color HeaderColor = new Color(0.09f, 0.16f, 0.12f, 0.98f);
        private static readonly Color Gold = new Color(0.95f, 0.71f, 0.35f, 1f);
        private static readonly Color Cream = new Color(0.96f, 0.95f, 0.82f, 1f);
        private static readonly Color Muted = new Color(0.62f, 0.70f, 0.65f, 1f);
        private static readonly Color Green = new Color(0.16f, 0.31f, 0.20f, 1f);
        private static readonly Color Orange = new Color(0.85f, 0.42f, 0.12f, 1f);

        public void Initialize(CoachConfig config, LessonSession session, ManualLogSource log)
        {
            _config = config;
            _session = session;
            _log = log;
            _visible = config.ShowOnStart.Value;
            _createdAt = Time.unscaledTime;

            BuildUi();
            _session.Refresh(force: true);
            ApplyVisibility();
            UpdateUi();

            _log.LogInfo("TFWR Coach Phase 1 UI initialized (uGUI).");
        }

        private void Update()
        {
            if (_config == null)
            {
                return;
            }

            SyncEventSystem();

            try
            {
                if (Input.GetKeyDown(_config.ToggleKey.Value))
                {
                    ToggleVisible();
                }

                if (_visible && !_collapsed)
                {
                    if (Input.GetKeyDown(KeyCode.F6))
                    {
                        ToggleHints();
                    }

                    if (Input.GetKeyDown(KeyCode.F7))
                    {
                        Navigate(-1);
                    }

                    if (Input.GetKeyDown(KeyCode.F9))
                    {
                        Navigate(1);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_inputWarningLogged)
                {
                    _inputWarningLogged = true;
                    _log?.LogWarning("Legacy Input is unavailable; F8 toggle disabled. " + ex.GetType().Name);
                }
            }

            if (_visible && !_collapsed)
            {
                ClampPanel();
                PositionBadge();
            }

            if (_session == null)
            {
                return;
            }

            if (Time.unscaledTime - _lastRefresh >= RefreshInterval)
            {
                _lastRefresh = Time.unscaledTime;
                _session.Refresh();
                if (_visible)
                {
                    UpdateUi();
                }
            }
        }

        private void OnDestroy()
        {
            if (_config != null && _panelRect != null)
            {
                try
                {
                    _config.WindowX.Value = Mathf.Max(0f, _panelRect.anchoredPosition.x);
                    _config.WindowY.Value = Mathf.Max(0f, -_panelRect.anchoredPosition.y);
                }
                catch
                {
                    // Config writes must never crash shutdown.
                }
            }

            if (_ownedEventSystem != null)
            {
                Destroy(_ownedEventSystem);
                _ownedEventSystem = null;
            }

            foreach (var texture in _textures)
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }

            _textures.Clear();
        }

        private void ToggleVisible()
        {
            _visible = !_visible;
            ApplyVisibility();
            if (_visible)
            {
                _session?.Refresh();
                UpdateUi();
            }
        }

        private void ApplyVisibility()
        {
            if (_panelGo == null || _badgeGo == null)
            {
                return;
            }

            var showPanel = _visible && !_collapsed;
            var showBadge = _visible && _collapsed;
            _panelGo.SetActive(showPanel);
            _badgeGo.SetActive(showBadge);
        }

        private void SyncEventSystem()
        {
            var current = EventSystem.current;
            if (current != null)
            {
                if (_ownedEventSystem != null && current.gameObject != _ownedEventSystem)
                {
                    Destroy(_ownedEventSystem);
                    _ownedEventSystem = null;
                    return;
                }

                if (_ownedEventSystem != null && Time.unscaledTime >= _nextEventSystemCheck)
                {
                    _nextEventSystemCheck = Time.unscaledTime + 0.5f;
                    var foreign = FindForeignEventSystem();
                    if (foreign != null)
                    {
                        EventSystem.current = foreign;
                        Destroy(_ownedEventSystem);
                        _ownedEventSystem = null;
                    }
                }

                return;
            }

            if (_ownedEventSystem != null)
            {
                Destroy(_ownedEventSystem);
                _ownedEventSystem = null;
            }

            var existing = FindForeignEventSystem();
            if (existing != null)
            {
                EventSystem.current = existing;
                return;
            }

            if (Time.unscaledTime - _createdAt < 0.5f)
            {
                return;
            }

            _ownedEventSystem = new GameObject(
                "TFWRCoach_EventSystem",
                typeof(EventSystem),
                typeof(StandaloneInputModule));
            DontDestroyOnLoad(_ownedEventSystem);
        }

        private EventSystem? FindForeignEventSystem()
        {
            foreach (var es in Resources.FindObjectsOfTypeAll<EventSystem>())
            {
                if (es == null || (_ownedEventSystem != null && es.gameObject == _ownedEventSystem))
                {
                    continue;
                }

                if (es.gameObject.scene.IsValid() &&
                    es.gameObject.activeInHierarchy &&
                    es.isActiveAndEnabled)
                {
                    return es;
                }
            }

            return null;
        }

        private Font GetFont()
        {
            if (_font != null)
            {
                return _font;
            }

            try
            {
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                _font = null;
            }

            if (_font == null)
            {
                try
                {
                    _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch
                {
                    _font = null;
                }
            }

            return _font!;
        }

        private Texture2D MakeTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            _textures.Add(texture);
            return texture;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("TFWRCoach_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var raycaster = canvasGo.GetComponent<GraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            BuildPanel(canvasGo.transform);
            BuildBadge(canvasGo.transform);
        }

        private void BuildPanel(Transform canvasTransform)
        {
            _panelGo = new GameObject("TFWRCoach_Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter), typeof(CanvasGroup), typeof(Outline));
            _panelGo.transform.SetParent(canvasTransform, false);
            _panelRect = _panelGo.GetComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(0f, 1f);
            _panelRect.anchorMax = new Vector2(0f, 1f);
            _panelRect.pivot = new Vector2(0f, 1f);
            _panelRect.sizeDelta = new Vector2(620f, 440f);
            _panelRect.anchoredPosition = new Vector2(
                Mathf.Max(0f, _config!.WindowX.Value),
                -Mathf.Max(0f, _config.WindowY.Value));

            var background = _panelGo.GetComponent<Image>();
            background.sprite = Sprite.Create(MakeTexture(PanelColor), new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            background.type = Image.Type.Simple;
            background.color = Color.white;
            background.raycastTarget = true;

            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.useGraphicAlpha = true;

            var layout = _panelGo.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 10, 12);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = _panelGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _panelGroup = _panelGo.GetComponent<CanvasGroup>();
            _panelGroup.alpha = Mathf.Clamp(_config.Opacity.Value, 0.7f, 1f);

            var scale = Mathf.Clamp(_config.Scale.Value, 0.75f, 1.5f);
            _panelRect.localScale = new Vector3(scale, scale, 1f);

            BuildHeader(_panelGo.transform);
            _titleText = CreateText(_panelGo.transform, "Title", "", 22, Gold, FontStyle.Bold);
            _recapText = CreateText(_panelGo.transform, "Recap", "", 14, Cream, FontStyle.Normal);
            _goalsText = CreateText(_panelGo.transform, "Goals", "", 14, Cream, FontStyle.Normal);
            _hintsText = CreateText(_panelGo.transform, "Hints", "", 12, new Color(0.92f, 0.83f, 0.62f, 1f), FontStyle.Italic);
            _hintsText.gameObject.SetActive(false);
            _statusText = CreateText(_panelGo.transform, "Status", "", 12, Cream, FontStyle.Bold);
            BuildButtons(_panelGo.transform);
            _footerText = CreateText(_panelGo.transform, "Footer", "", 10, Muted, FontStyle.Normal);
        }

        private void BuildHeader(Transform parent)
        {
            var header = new GameObject("Header", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            header.transform.SetParent(parent, false);
            var headerImage = header.GetComponent<Image>();
            headerImage.sprite = Sprite.Create(MakeTexture(HeaderColor), new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            headerImage.color = Color.white;
            headerImage.raycastTarget = true;

            var group = header.GetComponent<HorizontalLayoutGroup>();
            group.spacing = 6f;
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = true;

            var element = header.GetComponent<LayoutElement>();
            element.preferredHeight = 26f;
            element.flexibleWidth = 1f;

            _headerText = CreateText(header.transform, "HeaderText", "TFWR COACH", 14, Gold, FontStyle.Bold);
            _headerText.alignment = TextAnchor.MiddleLeft;
            _headerText.GetComponent<LayoutElement>().flexibleWidth = 1f;

            var collapse = CreateButton(header.transform, "—", () =>
            {
                _collapsed = true;
                ApplyVisibility();
                UpdateUi();
            }, HeaderColor, 40f);
            collapse.GetComponent<LayoutElement>().flexibleWidth = 0f;

            var drag = header.AddComponent<PanelDragHandler>();
            drag.Initialize(_panelRect!, _canvas!, _config!, () => UpdateUi());
        }

        private void BuildButtons(Transform parent)
        {
            var row1 = CreateRow(parent, "Row1", 28f);
            _prevButton = CreateButton(row1, "Prev", () => Navigate(-1), Green);
            _nextButton = CreateButton(row1, "Next", () => Navigate(1), Green);
            _hintsButton = CreateButton(row1, "Hints", ToggleHints, Green);
            CreateButton(row1, "Replay", () =>
            {
                _session?.Replay();
                UpdateUi();
            }, Orange);

            var row2 = CreateRow(parent, "Row2", 28f);
            CreateButton(row2, "Read full lesson", OpenLesson, Green);
            CreateButton(row2, "Refresh", () =>
            {
                _session?.Refresh(force: true);
                UpdateUi();
            }, Green);
            CreateButton(row2, "Hide", () =>
            {
                _visible = false;
                ApplyVisibility();
            }, HeaderColor);
        }

        private void BuildBadge(Transform canvasTransform)
        {
            _badgeGo = new GameObject("TFWRCoach_Badge", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            _badgeGo.transform.SetParent(canvasTransform, false);
            var rect = _badgeGo.GetComponent<RectTransform>();
            _badgeRect = rect;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(220f, 32f);
            rect.anchoredPosition = new Vector2(
                Mathf.Max(0f, _config!.WindowX.Value),
                -Mathf.Max(0f, _config.WindowY.Value));

            var image = _badgeGo.GetComponent<Image>();
            image.sprite = Sprite.Create(MakeTexture(HeaderColor), new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            image.color = Color.white;
            image.raycastTarget = true;

            var outline = _badgeGo.GetComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);

            var button = _badgeGo.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                _collapsed = false;
                ApplyVisibility();
                UpdateUi();
            });

            _badgeText = CreateText(_badgeGo.transform, "BadgeText", "TFWR Coach", 13, Gold, FontStyle.Bold);
            _badgeText.alignment = TextAnchor.MiddleCenter;
            var textRect = _badgeText.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            Destroy(_badgeText.GetComponent<LayoutElement>());
            _badgeGo.SetActive(false);
        }

        private RectTransform CreateRow(Transform parent, string name, float height)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            var group = row.GetComponent<HorizontalLayoutGroup>();
            group.spacing = 6f;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = true;
            var element = row.GetComponent<LayoutElement>();
            element.preferredHeight = height;
            element.flexibleWidth = 1f;
            return row.GetComponent<RectTransform>();
        }

        private Text CreateText(Transform parent, string name, string text, int size, Color color, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var uiText = go.GetComponent<Text>();
            uiText.font = GetFont();
            uiText.fontSize = size;
            uiText.color = color;
            uiText.fontStyle = style;
            uiText.alignment = TextAnchor.UpperLeft;
            uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiText.verticalOverflow = VerticalWrapMode.Overflow;
            uiText.supportRichText = true;
            uiText.raycastTarget = false;
            uiText.lineSpacing = 1.05f;
            uiText.text = text;
            var element = go.GetComponent<LayoutElement>();
            element.preferredHeight = -1f;
            element.flexibleWidth = 1f;
            return uiText;
        }

        private Button CreateButton(Transform parent, string label, Action onClick, Color color, float preferredWidth = 0f)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = Sprite.Create(MakeTexture(Color.white), new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            image.color = color;
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());

            var element = go.GetComponent<LayoutElement>();
            element.preferredHeight = 28f;
            element.flexibleWidth = preferredWidth <= 0f ? 1f : 0f;
            if (preferredWidth > 0f)
            {
                element.preferredWidth = preferredWidth;
                element.minWidth = preferredWidth;
            }

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(4f, 0f);
            textRect.offsetMax = new Vector2(-4f, 0f);
            var uiText = textGo.GetComponent<Text>();
            uiText.font = GetFont();
            uiText.fontSize = 12;
            uiText.fontStyle = FontStyle.Bold;
            uiText.color = Cream;
            uiText.alignment = TextAnchor.MiddleCenter;
            uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
            uiText.verticalOverflow = VerticalWrapMode.Overflow;
            uiText.raycastTarget = false;
            uiText.text = label;

            return button;
        }

        private void Navigate(int direction)
        {
            if (_session == null)
            {
                return;
            }

            var target = _session.LessonId + direction;
            if (_session.Lessons.Any(l => l.Id == target))
            {
                _session.SelectLesson(target);
                UpdateUi();
            }
        }

        private void ToggleHints()
        {
            _hintsVisible = !_hintsVisible;
            UpdateUi();
        }

        private void OpenLesson()
        {
            if (_session == null)
            {
                return;
            }

            Application.OpenURL(CourseBaseUrl + _session.CurrentLesson.CourseHash);
        }

        private void UpdateUi()
        {
            if (_session == null || _config == null || _panelRect == null)
            {
                return;
            }

            var lesson = _session.CurrentLesson;
            var lessons = _session.Lessons;
            var firstId = lessons[0].Id;
            var lastId = lessons[lessons.Count - 1].Id;
            var completed = _session.IsLessonCompleted || _session.Evaluation.Complete;

            _panelRect.localScale = Vector3.one * Mathf.Clamp(_config.Scale.Value, 0.75f, 1.5f);
            if (_panelGroup != null)
            {
                _panelGroup.alpha = Mathf.Clamp(_config.Opacity.Value, 0.7f, 1f);
            }

            if (_headerText != null)
            {
                _headerText.text = "TFWR COACH · L" + lesson.Id + "/" + lastId;
            }

            if (_titleText != null)
            {
                _titleText.text = lesson.Id + ". " + lesson.Title;
            }

            if (_recapText != null)
            {
                _recapText.text = lesson.Recap + "\n<color=#C9D8CC>" + lesson.Task + "</color>";
            }

            if (_goalsText != null)
            {
                _goalsText.text = BuildGoalsText();
            }

            if (_hintsText != null)
            {
                _hintsText.gameObject.SetActive(_hintsVisible);
                _hintsText.text = "Hints:\n" + string.Join("\n", lesson.Hints.Select((h, i) => (i + 1) + ". " + h));
            }

            if (_statusText != null)
            {
                _statusText.text = BuildStatusText(completed);
            }

            if (_footerText != null)
            {
                var saveName = _session.HasSave ? _session.Discovery.Active!.Name : "no save";
                var age = _session.HasSave
                    ? Math.Max(0, (int)(DateTime.UtcNow - _session.LastSaveWriteUtc.ToUniversalTime()).TotalSeconds)
                    : 0;
                _footerText.text = "F8 toggle · F6 hints · F7/F9 lesson · " + saveName + " · save " + age + "s ago · " + _session.Code.Files.Count + " code files";
            }

            if (_badgeText != null)
            {
                _badgeText.text = "TFWR Coach · L" + lesson.Id + " · " + _session.CompletedCount + "/" + lessons.Count;
            }

            if (_prevButton != null)
            {
                _prevButton.interactable = lesson.Id > firstId;
            }

            if (_nextButton != null)
            {
                _nextButton.interactable = lesson.Id < lastId;
            }

            if (_hintsButton != null)
            {
                var label = _hintsButton.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.text = _hintsVisible ? "Hide hints" : "Hints";
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_panelRect);
            ClampPanel();
            PositionBadge();
        }

        private void ClampPanel()
        {
            if (_panelRect == null || _canvas == null)
            {
                return;
            }

            var canvasRect = _canvas.GetComponent<RectTransform>();
            if (canvasRect == null)
            {
                return;
            }

            var scale = Mathf.Max(0.01f, _panelRect.localScale.x);
            var width = _panelRect.rect.width * scale;
            var height = _panelRect.rect.height * scale;
            var maxX = Mathf.Max(0f, canvasRect.rect.width - width);
            var maxY = Mathf.Max(0f, canvasRect.rect.height - height);
            var pos = _panelRect.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x, 0f, maxX);
            pos.y = Mathf.Clamp(pos.y, -maxY, 0f);
            _panelRect.anchoredPosition = pos;
        }

        private void PositionBadge()
        {
            if (_badgeRect == null || _panelRect == null || _canvas == null)
            {
                return;
            }

            var canvasRect = _canvas.GetComponent<RectTransform>();
            if (canvasRect == null)
            {
                return;
            }

            var pos = _panelRect.anchoredPosition;
            var maxX = Mathf.Max(0f, canvasRect.rect.width - _badgeRect.rect.width);
            var maxY = Mathf.Max(0f, canvasRect.rect.height - _badgeRect.rect.height);
            pos.x = Mathf.Clamp(pos.x, 0f, maxX);
            pos.y = Mathf.Clamp(pos.y, -maxY, 0f);
            _badgeRect.anchoredPosition = pos;
        }

        private string BuildGoalsText()
        {
            if (!_session!.HasSave)
            {
                return "<color=#F2B65A>Waiting for a save file...</color>";
            }

            if (_session.Evaluation.Goals.Count == 0)
            {
                return _session.Error != null
                    ? "<color=#F2B65A>State unavailable: " + _session.Error + "</color>"
                    : "No goals loaded.";
            }

            var lines = new List<string>();
            foreach (var goal in _session.Evaluation.Goals)
            {
                var mark = goal.Satisfied
                    ? "<color=#9FE0AD>[x]</color>"
                    : "<color=#F2B65A>[ ]</color>";
                lines.Add(mark + " " + goal.Label + "\n    <color=#C9D8CC>" + goal.Detail + "</color>");
            }

            return string.Join("\n", lines);
        }

        private string BuildStatusText(bool completed)
        {
            if (!_session!.HasSave)
            {
                return _session.Error ?? "No save found.";
            }

            if (!string.IsNullOrEmpty(_session.Error))
            {
                return "<color=#F2B65A>" + _session.Error + "</color>";
            }

            if (completed)
            {
                return "<color=#9FE0AD>Lesson complete! Progress saved.</color>";
            }

            return "In progress · " + _session.Evaluation.Summary;
        }
    }

    public sealed class PanelDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private RectTransform? _target;
        private Canvas? _canvas;
        private CoachConfig? _config;
        private Action? _onMoved;

        public void Initialize(RectTransform target, Canvas canvas, CoachConfig config, Action onMoved)
        {
            _target = target;
            _canvas = canvas;
            _config = config;
            _onMoved = onMoved;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_target == null || _canvas == null)
            {
                return;
            }

            var scale = Mathf.Max(0.01f, _canvas.scaleFactor);
            _target.anchoredPosition += eventData.delta / scale;
            Clamp();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_target != null && _config != null)
            {
                _config.WindowX.Value = Mathf.Max(0f, _target.anchoredPosition.x);
                _config.WindowY.Value = Mathf.Max(0f, -_target.anchoredPosition.y);
            }

            _onMoved?.Invoke();
        }

        private void Clamp()
        {
            if (_target == null || _canvas == null)
            {
                return;
            }

            var canvasRect = _canvas.GetComponent<RectTransform>();
            if (canvasRect == null)
            {
                return;
            }

            var width = _target.rect.width * _target.localScale.x;
            var height = _target.rect.height * _target.localScale.y;
            var maxX = Mathf.Max(0f, canvasRect.rect.width - width);
            var maxY = Mathf.Max(0f, canvasRect.rect.height - height);
            var pos = _target.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x, 0f, maxX);
            pos.y = Mathf.Clamp(pos.y, -maxY, 0f);
            _target.anchoredPosition = pos;
        }
    }
}
